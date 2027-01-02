using Collector.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderation.Api.Domain;
using Moderation.Api.Infrastructure;

namespace Moderation.Api.Tests;

public sealed class ModerationApiFactory : SqlServerWebApplicationFactory<Program, ModerationDbContext>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IArticlePhotoSource>();
            services.RemoveAll<IPhotoAnalyzer>();
            services.AddSingleton<IArticlePhotoSource, HarmlessPhotos>();
            services.AddSingleton<IPhotoAnalyzer, HarmlessPhotos>();
        });
    }

    private sealed class HarmlessPhotos : IArticlePhotoSource, IPhotoAnalyzer
    {
        public Task<byte[]> ReadAsync(Guid articleId, Guid photoId, CancellationToken cancellationToken) => Task.FromResult<byte[]>([1]);

        public double ScoreShockingContent(byte[] photo) => 0;
    }
}
