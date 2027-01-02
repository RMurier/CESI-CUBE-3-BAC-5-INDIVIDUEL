using System.Data;
using System.IO.Compression;
using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Collector.Backup;

/// <summary>
/// Remplace TOUT le contenu de la base d'un service par celui d'une copie de <see cref="DatabaseBackup"/>.
/// Une seule transaction : à la moindre erreur, la base reste comme avant.
/// </summary>
public static class DatabaseRestore
{
    // Une photo pèse jusqu'à 2 Mo : la limite en taille évite de dépasser la mémoire du pod.
    private const int BatchRows = 500;
    private const int BatchCharacters = 8_000_000;

    /// <returns>Le nombre de lignes par table ; 0 pour une table plus récente que la copie, qui est vidée.</returns>
    public static async Task<IReadOnlyDictionary<string, long>> RunAsync(DbContext db, Stream archiveFile, CancellationToken cancellationToken)
    {
        await using ZipArchive archive = await ZipArchive.CreateAsync(archiveFile, ZipArchiveMode.Read, leaveOpen: true, entryNameEncoding: null, cancellationToken);
        BackupManifest manifest = await ReadManifestAsync(archive, cancellationToken);
        if (manifest.Database != db.GetType().Name)
        {
            throw new InvalidDataException($"Cette copie vient de {manifest.Database}, pas de {db.GetType().Name}.");
        }

        await db.Database.OpenConnectionAsync(cancellationToken);
        SqlConnection connection = (SqlConnection)db.Database.GetDbConnection();
        await using SqlTransaction transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        List<SqlTable> tables = await SqlTable.ListAsync(connection, transaction, cancellationToken);
        Dictionary<string, BackupTable> saved = manifest.Tables.ToDictionary(t => t.Name);
        if (saved.Count == 0) throw new InvalidDataException("Copie incomplète : aucune table.");
        string[] unknown = saved.Keys.Except(tables.Select(t => t.Key)).ToArray();
        if (unknown.Length > 0) throw new InvalidDataException($"Tables absentes de la base : {string.Join(", ", unknown)}.");

        // Sans contrôle des liens entre tables pendant la copie, leur ordre ne compte pas.
        foreach (SqlTable table in tables)
        {
            await SqlTable.ExecuteAsync(connection, transaction, $"ALTER TABLE {table.QuotedName} NOCHECK CONSTRAINT ALL", cancellationToken);
        }
        foreach (SqlTable table in tables)
        {
            await SqlTable.ExecuteAsync(connection, transaction, $"DELETE FROM {table.QuotedName}", cancellationToken);
            if (saved.TryGetValue(table.Key, out BackupTable? copy)) await FillAsync(archive, connection, transaction, table, copy, cancellationToken);
        }
        // WITH CHECK : SQL Server revérifie tous les liens, une copie incohérente est refusée ici.
        foreach (SqlTable table in tables)
        {
            await SqlTable.ExecuteAsync(connection, transaction, $"ALTER TABLE {table.QuotedName} WITH CHECK CHECK CONSTRAINT ALL", cancellationToken);
        }
        await transaction.CommitAsync(cancellationToken);
        return tables.ToDictionary(t => t.Key, t => saved.GetValueOrDefault(t.Key)?.Rows ?? 0);
    }

    private static async Task<BackupManifest> ReadManifestAsync(ZipArchive archive, CancellationToken cancellationToken)
    {
        ZipArchiveEntry entry = archive.GetEntry(BackupManifest.FileName) ?? throw new InvalidDataException("Copie incomplète : manifeste absent.");
        await using Stream content = await entry.OpenAsync(cancellationToken);
        return await JsonSerializer.DeserializeAsync<BackupManifest>(content, cancellationToken: cancellationToken)
            ?? throw new InvalidDataException("Copie illisible : manifeste vide.");
    }

    private static async Task FillAsync(
        ZipArchive archive, SqlConnection connection, SqlTransaction transaction, SqlTable table, BackupTable copy, CancellationToken cancellationToken)
    {
        string[] unknown = copy.Columns.Except(table.Columns).ToArray();
        if (unknown.Length > 0) throw new InvalidDataException($"Colonnes absentes de {table.Key} : {string.Join(", ", unknown)}.");
        ZipArchiveEntry entry = archive.GetEntry(copy.FileName) ?? throw new InvalidDataException($"Copie incomplète : {copy.FileName} absent.");

        using DataTable batch = await EmptyBatchAsync(connection, transaction, table with { Columns = copy.Columns }, cancellationToken);
        using SqlBulkCopy bulk = new(connection, SqlBulkCopyOptions.KeepIdentity | SqlBulkCopyOptions.KeepNulls, transaction)
        {
            DestinationTableName = table.QuotedName,
            BulkCopyTimeout = 300,
        };
        foreach (string column in copy.Columns) bulk.ColumnMappings.Add(column, column);

        long rows = 0;
        int characters = 0;
        using StreamReader lines = new(await entry.OpenAsync(cancellationToken));
        while (await lines.ReadLineAsync(cancellationToken) is { } line)
        {
            batch.Rows.Add(ReadRow(line, batch.Columns));
            rows++;
            characters += line.Length;
            if (batch.Rows.Count < BatchRows && characters < BatchCharacters) continue;
            await bulk.WriteToServerAsync(batch, cancellationToken);
            batch.Clear();
            characters = 0;
        }
        await bulk.WriteToServerAsync(batch, cancellationToken);
        if (rows != copy.Rows) throw new InvalidDataException($"{table.Key} : {rows} lignes lues, {copy.Rows} attendues.");
    }

    private static async Task<DataTable> EmptyBatchAsync(SqlConnection connection, SqlTransaction transaction, SqlTable table, CancellationToken cancellationToken)
    {
        await using SqlCommand command = new($"SELECT TOP 0 {table.ColumnList} FROM {table.QuotedName}", connection, transaction);
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        DataTable batch = new();
        for (int i = 0; i < reader.FieldCount; i++) batch.Columns.Add(reader.GetName(i), reader.GetFieldType(i));
        return batch;
    }

    private static object[] ReadRow(string line, DataColumnCollection columns)
    {
        JsonElement[] values = JsonSerializer.Deserialize<JsonElement[]>(line) ?? [];
        if (values.Length != columns.Count) throw new InvalidDataException("Ligne de copie illisible.");
        return values.Select((value, i) => value.ValueKind == JsonValueKind.Null ? DBNull.Value : value.Deserialize(columns[i].DataType)!).ToArray();
    }
}
