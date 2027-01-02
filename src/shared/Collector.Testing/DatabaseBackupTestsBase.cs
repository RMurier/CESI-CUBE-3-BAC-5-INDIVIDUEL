using System.IO.Compression;
using System.Net;
using Collector.Backup;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Collector.Testing;

/// <summary>
/// Sauvegarde et restauration d'un service, avec les mêmes droits SQL qu'en production (voir sql-init.sh) : lire, écrire,
/// créer ses tables, sans être administrateur de la base.
/// </summary>
public abstract class DatabaseBackupTestsBase<TEntryPoint, TDbContext>(SqlServerWebApplicationFactory<TEntryPoint, TDbContext> factory)
    where TEntryPoint : class
    where TDbContext : DbContext
{
    private const string Key = "test-maintenance-key";

    /// <summary>Au moins une ligne par table, avec des champs facultatifs vides et d'autres remplis.</summary>
    protected abstract object[] SampleRows();

    private static IEnumerable<object> AllRows(DbContext db, Type type) =>
        (IEnumerable<object>)typeof(DbContext).GetMethod(nameof(DbContext.Set), Type.EmptyTypes)!.MakeGenericMethod(type).Invoke(db, null)!;

    private static Dictionary<string, string[]> ReadTables(MemoryStream copy)
    {
        copy.Position = 0;
        using ZipArchive archive = new(copy, ZipArchiveMode.Read, leaveOpen: true);
        Dictionary<string, string[]> tables = [];
        foreach (ZipArchiveEntry entry in archive.Entries.Where(e => e.Name != "manifest.json"))
        {
            using StreamReader reader = new(entry.Open());
            tables[entry.Name] = reader.ReadToEnd().Split('\n', StringSplitOptions.RemoveEmptyEntries).Order(StringComparer.Ordinal).ToArray();
        }
        return tables;
    }

    protected HttpClient ClientWithKey(string? key)
    {
        HttpClient client = factory
            .WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
                c.AddInMemoryCollection(new Dictionary<string, string?> { ["Maintenance:ApiKey"] = Key })))
            .CreateClient();
        if (key is not null) client.DefaultRequestHeaders.Add("X-Maintenance-Key", key);
        return client;
    }

    protected async Task<MemoryStream> DownloadBackupAsync()
    {
        await AllowSnapshotAsync();
        return new MemoryStream(await ClientWithKey(Key).GetByteArrayAsync("/internal/backup"));
    }

    /// <summary>Fait en production par sql-init.sh.</summary>
    private async Task AllowSnapshotAsync()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        TDbContext admin = scope.ServiceProvider.GetRequiredService<TDbContext>();
        await admin.Database.ExecuteSqlRawAsync("ALTER DATABASE CURRENT SET ALLOW_SNAPSHOT_ISOLATION ON");
    }

    protected async Task<TDbContext> ServiceAccountContextAsync()
    {
        await AllowSnapshotAsync();
        using IServiceScope scope = factory.Services.CreateScope();
        TDbContext admin = scope.ServiceProvider.GetRequiredService<TDbContext>();
        string login = $"service_{Guid.NewGuid():N}";
        string password = $"Aa1!{Guid.NewGuid():N}";
        string statement = $"""
            CREATE LOGIN [{login}] WITH PASSWORD = N'{password}';
            CREATE USER [{login}] FOR LOGIN [{login}];
            ALTER ROLE db_datareader ADD MEMBER [{login}];
            ALTER ROLE db_datawriter ADD MEMBER [{login}];
            ALTER ROLE db_ddladmin ADD MEMBER [{login}];
            """;
        await admin.Database.ExecuteSqlRawAsync(statement);
        SqlConnectionStringBuilder connection = new(admin.Database.GetConnectionString()) { UserID = login, Password = password };
        DbContextOptions<TDbContext> options = new DbContextOptionsBuilder<TDbContext>().UseSqlServer(connection.ConnectionString).Options;
        return (TDbContext)Activator.CreateInstance(typeof(TDbContext), options)!;
    }

    [Fact]
    public async Task The_service_account_can_back_up_and_restore_its_database()
    {
        await using TDbContext db = await ServiceAccountContextAsync();
        db.AddRange(SampleRows());
        await db.SaveChangesAsync();
        using MemoryStream copy = new();
        await DatabaseBackup.WriteAsync(db, copy, CancellationToken.None);
        Dictionary<string, string[]> before = ReadTables(copy);
        db.ChangeTracker.Clear();
        db.RemoveRange(SampleRows().Select(row => row.GetType()).Distinct().SelectMany(type => AllRows(db, type)));
        await db.SaveChangesAsync();

        await DatabaseRestore.RunAsync(db, copy, CancellationToken.None);

        using MemoryStream after = new();
        await DatabaseBackup.WriteAsync(db, after, CancellationToken.None);
        Assert.Equal(before, ReadTables(after));
        Assert.All(db.Model.GetEntityTypes(), type => Assert.NotEmpty(before[$"dbo.{type.GetTableName()}.jsonl"]));
    }

    [Fact]
    public async Task The_backup_route_serves_a_copy_the_service_can_restore()
    {
        using MemoryStream copy = await DownloadBackupAsync();
        await using TDbContext db = await ServiceAccountContextAsync();

        Assert.NotEmpty(await DatabaseRestore.RunAsync(db, copy, CancellationToken.None));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-key")]
    public async Task The_backup_route_rejects_a_missing_or_wrong_key(string? key) =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await ClientWithKey(key).GetAsync("/internal/backup")).StatusCode);

    [Fact]
    public async Task The_backup_route_is_closed_without_a_configured_key() =>
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await factory.CreateClient().GetAsync("/internal/backup")).StatusCode);
}
