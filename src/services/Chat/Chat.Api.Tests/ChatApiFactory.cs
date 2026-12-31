using System.Collections.Concurrent;
using Chat.Api.Infrastructure;
using Collector.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Chat.Api.Tests;

public sealed class ChatApiFactory : SqlServerWebApplicationFactory<Program, ChatDbContext>
{
    public FakeCatalogClient Catalog { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ICatalogClient>();
            services.AddSingleton<ICatalogClient>(Catalog);
        });
    }
}

/// <summary>Double de Catalog : connaît seulement les articles ajoutés par le test.</summary>
public sealed class FakeCatalogClient : ICatalogClient
{
    public ConcurrentDictionary<Guid, ArticleSeller> Articles { get; } = [];
    public bool Unreachable { get; set; }

    public Task<ArticleSeller?> GetArticleSellerAsync(Guid articleId, CancellationToken cancellationToken) =>
        Unreachable ? throw new HttpRequestException("panne simulée") : Task.FromResult(Articles.GetValueOrDefault(articleId));
}
