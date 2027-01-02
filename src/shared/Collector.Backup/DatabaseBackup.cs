using System.Data;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Collector.Backup;

/// <summary>
/// Copie la base d'un service dans une archive ZIP : un fichier par table, une ligne JSON par enregistrement, puis un
/// manifeste. L'archive est écrite au fil de la lecture : ni les photos ni les tables ne tiennent en mémoire.
/// </summary>
public static class DatabaseBackup
{
    private static readonly byte[] NewLine = "\n"u8.ToArray();

    public static async Task WriteAsync(DbContext db, Stream output, CancellationToken cancellationToken)
    {
        // Connexion à part, hors du pool : le niveau d'isolation pourrait sinon rester sur une connexion réutilisée par le site.
        SqlConnectionStringBuilder settings = new(db.Database.GetConnectionString()) { Pooling = false };
        await using SqlConnection connection = new(settings.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        if (!await IsSnapshotAllowedAsync(connection, cancellationToken))
        {
            throw new InvalidOperationException("ALLOW_SNAPSHOT_ISOLATION est désactivé sur cette base (voir sql-init.sh) : la copie ne serait pas cohérente.");
        }
        // Instantané : toutes les tables sont lues au même moment, sans bloquer les écritures du site.
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.Snapshot, cancellationToken);

        ZipArchive archive = await ZipArchive.CreateAsync(output, ZipArchiveMode.Create, leaveOpen: true, entryNameEncoding: null, cancellationToken);
        List<BackupTable> tables = [];
        foreach (SqlTable table in await SqlTable.ListAsync(connection, transaction, cancellationToken))
        {
            tables.Add(await WriteTableAsync(archive, connection, transaction, table, cancellationToken));
        }
        await WriteManifestAsync(archive, new BackupManifest(db.GetType().Name, DateTimeOffset.UtcNow, tables), cancellationToken);
        // Pas de « using » : après une erreur, fermer l'archive la ferait passer pour complète.
        await archive.DisposeAsync();
        await transaction.CommitAsync(cancellationToken);
    }

    private static async Task<bool> IsSnapshotAllowedAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        await using SqlCommand command = new("SELECT snapshot_isolation_state FROM sys.databases WHERE database_id = DB_ID()", connection);
        return await command.ExecuteScalarAsync(cancellationToken) is (byte)1;
    }

    private static async Task<BackupTable> WriteTableAsync(
        ZipArchive archive, SqlConnection connection, SqlTransaction transaction, SqlTable table, CancellationToken cancellationToken)
    {
        BackupTable summary = new(table.Key, table.Columns, 0);
        await using Stream entry = await archive.CreateEntry(summary.FileName, CompressionLevel.Fastest).OpenAsync(cancellationToken);
        await using SqlCommand command = new($"SELECT {table.ColumnList} FROM {table.QuotedName}", connection, transaction) { CommandTimeout = 300 };
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        object?[] values = new object?[reader.FieldCount];
        long rows = 0;
        while (await reader.ReadAsync(cancellationToken))
        {
            for (int i = 0; i < values.Length; i++) values[i] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            await JsonSerializer.SerializeAsync(entry, values, cancellationToken: cancellationToken);
            await entry.WriteAsync(NewLine, cancellationToken);
            rows++;
        }
        return summary with { Rows = rows };
    }

    private static async Task WriteManifestAsync(ZipArchive archive, BackupManifest manifest, CancellationToken cancellationToken)
    {
        await using Stream entry = await archive.CreateEntry(BackupManifest.FileName).OpenAsync(cancellationToken);
        await JsonSerializer.SerializeAsync(entry, manifest, cancellationToken: cancellationToken);
    }
}
