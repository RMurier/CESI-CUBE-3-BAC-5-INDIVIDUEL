using System.Net;
using Moderation.Api.Domain;

namespace Moderation.Api.Infrastructure;

/// <summary>Demande les photos à Catalog : Moderation ne lit jamais sa base.</summary>
public sealed class CatalogPhotoSource(HttpClient http, IConfiguration configuration) : IArticlePhotoSource
{
    private const int Retries = 3;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(500);

    public async Task<byte[]> ReadAsync(Guid articleId, Guid photoId, CancellationToken cancellationToken)
    {
        HttpResponseMessage response = await SendAsync(articleId, photoId, cancellationToken);
        for (int retry = 0; retry < Retries && response.StatusCode == HttpStatusCode.NotFound; retry++)
        {
            // Une modification est annoncée juste avant d'être enregistrée : la photo peut arriver un instant plus tard.
            response.Dispose();
            await Task.Delay(RetryDelay, cancellationToken);
            response = await SendAsync(articleId, photoId, cancellationToken);
        }

        using (response)
        {
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync(cancellationToken);
        }
    }

    private async Task<HttpResponseMessage> SendAsync(Guid articleId, Guid photoId, CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, new Uri($"internal/articles/{articleId}/photos/{photoId}", UriKind.Relative));
        request.Headers.Add("X-Maintenance-Key", configuration["Maintenance:ApiKey"]);
        return await http.SendAsync(request, cancellationToken);
    }
}
