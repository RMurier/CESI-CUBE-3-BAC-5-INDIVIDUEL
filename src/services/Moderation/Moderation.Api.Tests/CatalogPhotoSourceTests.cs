using System.Net;
using Microsoft.Extensions.Configuration;
using Moderation.Api.Infrastructure;
using Xunit;

namespace Moderation.Api.Tests;

[Trait("Category", "Unit")]
public sealed class CatalogPhotoSourceTests
{
    private static async Task<(byte[] Photo, FakeCatalog Catalog)> ReadAsync(params HttpStatusCode[] answers)
    {
        FakeCatalog catalog = new(answers);
        using HttpClient http = new(catalog) { BaseAddress = new Uri("http://catalog") };
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Maintenance:ApiKey"] = "cle-de-test" }).Build();
        return (await new CatalogPhotoSource(http, configuration).ReadAsync(Guid.NewGuid(), Guid.NewGuid(), CancellationToken.None), catalog);
    }

    [Fact]
    public async Task A_photo_not_saved_yet_is_asked_again_with_the_service_key()
    {
        (byte[] photo, FakeCatalog catalog) = await ReadAsync(HttpStatusCode.NotFound, HttpStatusCode.OK);

        Assert.Equal([7], photo);
        Assert.Equal(["cle-de-test", "cle-de-test"], catalog.Keys);
    }

    [Fact]
    public async Task A_refused_call_is_an_error_not_an_empty_photo() =>
        await Assert.ThrowsAsync<HttpRequestException>(() => ReadAsync(HttpStatusCode.Unauthorized));

    private sealed class FakeCatalog(params HttpStatusCode[] answers) : HttpMessageHandler
    {
        private readonly Queue<HttpStatusCode> _answers = new(answers);

        public List<string> Keys { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Keys.Add(request.Headers.GetValues("X-Maintenance-Key").Single());
            return Task.FromResult(new HttpResponseMessage(_answers.Dequeue()) { Content = new ByteArrayContent([7]) });
        }
    }
}
