using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Contracts.Events;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Integration")]
public sealed class PasswordTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private static readonly string OldPassword = $"Pw-{Guid.NewGuid():N}!";
    private static readonly string NewPassword = $"Pw-{Guid.NewGuid():N}!";

    private readonly HttpClient _client = factory.CreateClient();
    private readonly string _email = $"{Guid.NewGuid()}@collector.shop";

    private sealed record RegisterResponse(Guid Id);
    private sealed record TokenResponse(string AccessToken, string RefreshToken);

    private async Task<Guid> RegisterAsync() =>
        (await (await _client.PostAsJsonAsync("/auth/register", new { Email = _email, Password = OldPassword, DisplayName = "Alice" }))
            .Content.ReadFromJsonAsync<RegisterResponse>())!.Id;

    private Task<HttpResponseMessage> LoginAsync(string password) => _client.PostAsJsonAsync("/auth/login", new { Email = _email, Password = password });

    private async Task<TokenResponse> SignInAsync()
    {
        TokenResponse tokens = (await (await LoginAsync(OldPassword)).Content.ReadFromJsonAsync<TokenResponse>())!;
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", tokens.AccessToken);
        return tokens;
    }

    private async Task<string> AskForLinkAsync(Guid userId)
    {
        Assert.Equal(HttpStatusCode.Accepted, (await _client.PostAsJsonAsync("/auth/forgot-password", new { Email = _email })).StatusCode);
        return Assert.Single(factory.EventBus.PublishedOf<PasswordResetRequestedEvent>(), e => e.UserId == userId).ResetToken;
    }

    private Task<HttpResponseMessage> ResetAsync(string token, string password) =>
        _client.PostAsJsonAsync("/auth/reset-password", new { Token = token, Password = password });

    [Fact]
    public async Task The_link_changes_the_password_once_and_closes_the_open_sessions()
    {
        Guid userId = await RegisterAsync();
        TokenResponse session = await SignInAsync();
        string token = await AskForLinkAsync(userId);

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token, "court")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ResetAsync(token, NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token, OldPassword)).StatusCode);

        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(OldPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(NewPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/auth/refresh", new { session.RefreshToken })).StatusCode);
    }

    [Fact]
    public async Task A_link_older_than_15_minutes_is_refused_then_purged()
    {
        Guid userId = await RegisterAsync();
        string token = await AskForLinkAsync(userId);
        using IServiceScope scope = factory.Services.CreateScope();
        IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        DateTimeOffset expiresAt = (await db.PasswordResetTokens.AsNoTracking().SingleAsync(t => t.UserId == userId)).ExpiresAt;
        Assert.InRange(expiresAt, DateTimeOffset.UtcNow.AddMinutes(13), DateTimeOffset.UtcNow.AddMinutes(15));
        await db.PasswordResetTokens.Where(t => t.UserId == userId)
            .ExecuteUpdateAsync(t => t.SetProperty(x => x.ExpiresAt, DateTimeOffset.UtcNow.AddSeconds(-1)));

        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(token, NewPassword)).StatusCode);

        const string key = "test-maintenance-key";
        HttpClient airflow = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["Maintenance:ApiKey"] = key }))).CreateClient();
        airflow.DefaultRequestHeaders.Add("X-Maintenance-Key", key);
        Assert.Equal(HttpStatusCode.OK, (await airflow.PostAsync("/internal/maintenance/purge-password-reset-tokens", null)).StatusCode);
        Assert.False(await db.PasswordResetTokens.AnyAsync(t => t.UserId == userId));
    }

    [Fact]
    public async Task Asking_never_tells_whether_the_account_exists_and_sends_one_email_per_minute()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await _client.PostAsJsonAsync("/auth/forgot-password", new { Email = "inconnu@collector.shop" })).StatusCode);

        Guid userId = await RegisterAsync();
        await AskForLinkAsync(userId);
        await AskForLinkAsync(userId); // toujours un seul évènement
    }

    [Fact]
    public async Task Changing_the_password_needs_the_current_one_and_keeps_only_this_device_connected()
    {
        Guid userId = await RegisterAsync();
        TokenResponse before = await SignInAsync();
        string pendingLink = await AskForLinkAsync(userId);

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync("/me/password", new { CurrentPassword = NewPassword, NewPassword })).StatusCode);
        HttpResponseMessage changed = await _client.PutAsJsonAsync("/me/password", new { CurrentPassword = OldPassword, NewPassword });

        TokenResponse after = (await changed.Content.ReadFromJsonAsync<TokenResponse>())!;
        // L'ancien appareil d'abord : son jeton rejoué ne doit pas fermer la nouvelle session.
        Assert.Equal(HttpStatusCode.Unauthorized, (await _client.PostAsJsonAsync("/auth/refresh", new { before.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PostAsJsonAsync("/auth/refresh", new { after.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(pendingLink, OldPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(NewPassword)).StatusCode);
    }

    [Fact]
    public async Task Renaming_tells_the_other_services()
    {
        Guid userId = await RegisterAsync();
        await SignInAsync();

        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PutAsJsonAsync("/me/profile", new { DisplayName = " " })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _client.PutAsJsonAsync("/me/profile", new { DisplayName = " Alix " })).StatusCode);

        UserRenamedEvent renamed = Assert.Single(factory.EventBus.PublishedOf<UserRenamedEvent>(), e => e.UserId == userId);
        Assert.Equal(("Alice", "Alix"), (renamed.PreviousName, renamed.NewName));
        Assert.Contains("Alix", await _client.GetStringAsync("/me/data"));
    }
}
