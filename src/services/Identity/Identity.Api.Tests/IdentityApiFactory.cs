using Collector.Testing;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Identity.Api.Tests;

public sealed class IdentityApiFactory : SqlServerWebApplicationFactory<Program, IdentityDbContext>
{
    public FakeCatalogAccountClient Catalog { get; } = new();

    /// <summary>Email déclaré admin par configuration (Admin:Emails) pour les tests du back-office.</summary>
    public const string AdminEmail = "admin-bootstrap@collector.shop";

    /// <summary>Email listé mais jamais confirmé : ne doit pas obtenir le rôle Admin.</summary>
    public const string UnconfirmedAdminEmail = "admin-non-confirme@collector.shop";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICatalogAccountClient>();
            services.AddSingleton<ICatalogAccountClient>(Catalog);
        });

        // Limite très haute par défaut : les tests partagent la même IP (loopback) et enchaînent
        // beaucoup d'appels d'auth. Le test de rate limiting la rabaisse via WithWebHostBuilder.
        builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["RateLimiting:AuthPermitLimit"] = "1000",
            ["Admin:Emails"] = $"{AdminEmail};{UnconfirmedAdminEmail}",
        }));
    }
}

/// <summary>Double de Catalog : les raisons de refus sont choisies par le test ; null simule une panne.</summary>
public sealed class FakeCatalogAccountClient : ICatalogAccountClient
{
    public IReadOnlyList<string>? Blockers { get; set; } = [];

    public Task<IReadOnlyList<string>> GetDeletionBlockersAsync(string authorization, CancellationToken cancellationToken) =>
        Task.FromResult(Blockers ?? throw new HttpRequestException("panne simulée"));
}
