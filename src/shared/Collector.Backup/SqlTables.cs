using System.Data;
using Microsoft.Data.SqlClient;

namespace Collector.Backup;

/// <summary>Une table de la base du service, avec les colonnes que l'on peut réécrire (ni calculées, ni rowversion).</summary>
internal sealed record SqlTable(string Schema, string Name, IReadOnlyList<string> Columns)
{
    public string Key => $"{Schema}.{Name}";

    public string QuotedName => $"{Quote(Schema)}.{Quote(Name)}";

    public string ColumnList => string.Join(", ", Columns.Select(Quote));

    private static string Quote(string identifier) => $"[{identifier.Replace("]", "]]")}]";

    public static async Task<List<SqlTable>> ListAsync(SqlConnection connection, SqlTransaction? transaction, CancellationToken cancellationToken)
    {
        const string query = """
            SELECT s.name, t.name, c.name
            FROM sys.tables t
            JOIN sys.schemas s ON s.schema_id = t.schema_id
            JOIN sys.columns c ON c.object_id = t.object_id
            WHERE t.is_ms_shipped = 0 AND c.is_computed = 0 AND c.system_type_id <> 189
            ORDER BY s.name, t.name, c.column_id
            """;
        List<(string Schema, string Table, string Column)> columns = [];
        await using SqlCommand command = new(query, connection, transaction);
        await using SqlDataReader reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            columns.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2)));
        }
        return columns
            .GroupBy(c => (c.Schema, c.Table))
            .Select(g => new SqlTable(g.Key.Schema, g.Key.Table, g.Select(c => c.Column).ToList()))
            .ToList();
    }

    public static async Task ExecuteAsync(SqlConnection connection, SqlTransaction transaction, string sql, CancellationToken cancellationToken)
    {
        await using SqlCommand command = new(sql, connection, transaction) { CommandTimeout = 300 };
        await command.ExecuteNonQueryAsync(cancellationToken);
    }
}

/// <summary>Écrit en dernier dans l'archive : sans lui, la copie est incomplète.</summary>
internal sealed record BackupManifest(string Database, DateTimeOffset CreatedAt, IReadOnlyList<BackupTable> Tables)
{
    public const string FileName = "manifest.json";
}

internal sealed record BackupTable(string Name, IReadOnlyList<string> Columns, long Rows)
{
    public string FileName => $"{Name}.jsonl";
}
