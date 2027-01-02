using Collector.Messaging;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Testcontainers.MsSql;
using Xunit;

namespace Collector.Testing;

/// <summary>
/// Base de test d'intégration pour un service Collector : démarre un vrai SQL Server (Testcontainers),
/// remplace <see cref="IEventBus"/> par <see cref="FakeEventBus"/> (pas de RabbitMQ requis) et retire
/// les BackgroundService (consumers RabbitMQ) qui échoueraient sans broker.
/// </summary>
/// <typeparam name="TEntryPoint">Classe `Program` partielle du service testé.</typeparam>
/// <typeparam name="TDbContext">DbContext EF Core du service testé.</typeparam>
public abstract class SqlServerWebApplicationFactory<TEntryPoint, TDbContext>
    : WebApplicationFactory<TEntryPoint>, IAsyncLifetime
    where TEntryPoint : class
    where TDbContext : DbContext
{
    // Même image que celle utilisée en dev/uat/prod (infra/helm/collector/values.yaml -> sqlServer.image).
    private readonly MsSqlContainer _sqlContainer = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    // Une base à part, comme en production : les tests ne tournent pas dans la base système master.
    private string ConnectionString =>
        new SqlConnectionStringBuilder(_sqlContainer.GetConnectionString()) { InitialCatalog = "collector_tests" }.ConnectionString;

    public FakeEventBus EventBus { get; } = new();

    async Task IAsyncLifetime.InitializeAsync()
    {
        await _sqlContainer.StartAsync();
        // Mêmes réglages que sql-init.sh.
        await using (SqlConnection connection = new(_sqlContainer.GetConnectionString()))
        {
            await connection.OpenAsync();
            await using SqlCommand command = new(
                "CREATE DATABASE collector_tests; ALTER DATABASE collector_tests SET READ_COMMITTED_SNAPSHOT ON; ALTER DATABASE collector_tests SET ALLOW_SNAPSHOT_ISOLATION ON;",
                connection);
            await command.ExecuteNonQueryAsync();
        }

        // Lu par WebApplication.CreateBuilder(args) au tout début de Program.cs (AddEnvironmentVariables
        // fait partie des sources de config par défaut), doit donc être positionné AVANT que le host
        // lazy de WebApplicationFactory ne soit construit (donc avant le premier CreateClient()/Services).
        Environment.SetEnvironmentVariable("ConnectionStrings__Default", ConnectionString);
        Environment.SetEnvironmentVariable("Jwt__SigningKey", TestJwtTokenFactory.SigningKey);
        Environment.SetEnvironmentVariable("Jwt__Issuer", TestJwtTokenFactory.Issuer);
        Environment.SetEnvironmentVariable("Jwt__Audience", TestJwtTokenFactory.Audience);
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await _sqlContainer.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");

        builder.ConfigureTestServices(services =>
        {
            // Appartient après l'AddDbContext de Program.cs : on force la vraie chaîne de connexion
            // du conteneur de test, indépendamment de la config (voir RemoveAll + re-registration).
            services.RemoveAll<DbContextOptions<TDbContext>>();
            services.AddDbContext<TDbContext>(options => options.UseSqlServer(ConnectionString));

            // Pas de RabbitMQ réel en test d'intégration : double en mémoire + suppression des
            // BackgroundService consumers (qui échoueraient en boucle sans broker disponible).
            services.RemoveAll<IEventBus>();
            services.AddSingleton<IEventBus>(EventBus);
            services.RemoveAll<IHostedService>();
        });
    }
}
