using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Contracts.Events;
using Identity.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Integration")]
public sealed class PersonalDataTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private static readonly string Password = $"Pw-{Guid.NewGuid():N}!";

    private sealed record TokenResponse(string AccessToken, string RefreshToken);
    private sealed record RegisterResponse(Guid Id);
    private sealed record ErrorResponse(string Message);

    private async Task<(Guid Id, string Email, TokenResponse Tokens, HttpClient Client)> OpenAccountAsync()
    {
        HttpClient client = factory.CreateClient();
        string email = $"{Guid.NewGuid()}@collector.shop";
        HttpResponseMessage created = await client.PostAsJsonAsync("/auth/register", new { email, Password, DisplayName = "Alice" });
        Guid id = (await created.Content.ReadFromJsonAsync<RegisterResponse>())!.Id;
        HttpResponseMessage login = await client.PostAsJsonAsync("/auth/login", new { email, Password });
        TokenResponse tokens = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return (id, email, tokens, client);
    }

    private async Task<bool> ExistsAsync(Guid userId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<IdentityDbContext>().Users.AnyAsync(u => u.Id == userId);
    }

    [Fact]
    public async Task Exported_data_contain_the_account_but_never_the_password()
    {
        (Guid _, string email, TokenResponse _, HttpClient client) = await OpenAccountAsync();

        string data = await client.GetStringAsync("/me/data");

        Assert.Contains(email, data);
        Assert.DoesNotContain("password", data, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Deleting_an_account_erases_it_closes_its_sessions_and_tells_the_other_services()
    {
        (Guid id, string email, TokenResponse tokens, HttpClient client) = await OpenAccountAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync("/me/delete", new { Password });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.False(await ExistsAsync(id));
        Assert.Single(factory.EventBus.PublishedOf<UserDeletedEvent>(), e => e.UserId == id);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/auth/refresh", new { tokens.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/auth/login", new { email, Password })).StatusCode);
    }

    [Fact]
    public async Task A_wrong_password_keeps_the_account()
    {
        (Guid id, string _, TokenResponse _, HttpClient client) = await OpenAccountAsync();

        HttpResponseMessage response = await client.PostAsJsonAsync("/me/delete", new { Password = Guid.NewGuid().ToString() });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await ExistsAsync(id));
    }

    [Fact]
    public async Task An_order_in_progress_or_a_Catalog_outage_keeps_the_account()
    {
        (Guid id, string _, TokenResponse _, HttpClient client) = await OpenAccountAsync();
        try
        {
            factory.Catalog.Blockers = ["un achat n'est pas encore reçu"];
            HttpResponseMessage blocked = await client.PostAsJsonAsync("/me/delete", new { Password });
            Assert.Equal(HttpStatusCode.Conflict, blocked.StatusCode);
            Assert.Contains("un achat n'est pas encore reçu", (await blocked.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);

            factory.Catalog.Blockers = null;
            Assert.Equal(HttpStatusCode.BadGateway, (await client.PostAsJsonAsync("/me/delete", new { Password })).StatusCode);
        }
        finally
        {
            factory.Catalog.Blockers = [];
        }

        Assert.True(await ExistsAsync(id));
    }
}
