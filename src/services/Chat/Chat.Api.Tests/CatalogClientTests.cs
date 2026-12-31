using System.Net;
using Chat.Api.Infrastructure;
using Xunit;

namespace Chat.Api.Tests;

[Trait("Category", "Unit")]
public sealed class CatalogClientTests
{
    private sealed class StubHandler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Requested { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requested = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, System.Text.Encoding.UTF8, "application/json") });
        }
    }

    private static CatalogClient ClientWith(StubHandler handler) => new(new HttpClient(handler) { BaseAddress = new Uri("http://collector-catalog") });

    [Fact]
    public async Task The_seller_is_read_from_Catalog()
    {
        Guid articleId = Guid.NewGuid();
        Guid sellerId = Guid.NewGuid();
        StubHandler handler = new(HttpStatusCode.OK, $$"""{"title":"Game Boy","sellerId":"{{sellerId}}","shopName":"Pixel"}""");

        ArticleSeller? seller = await ClientWith(handler).GetArticleSellerAsync(articleId, default);

        Assert.Equal(new ArticleSeller("Game Boy", sellerId, "Pixel"), seller);
        Assert.Equal($"http://collector-catalog/articles/{articleId}/seller", handler.Requested!.ToString());
    }

    [Fact]
    public async Task An_unknown_article_has_no_seller_and_an_outage_throws()
    {
        Assert.Null(await ClientWith(new StubHandler(HttpStatusCode.NotFound, "")).GetArticleSellerAsync(Guid.NewGuid(), default));
        await Assert.ThrowsAsync<HttpRequestException>(
            () => ClientWith(new StubHandler(HttpStatusCode.InternalServerError, "")).GetArticleSellerAsync(Guid.NewGuid(), default));
    }
}
