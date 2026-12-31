using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Contracts.Events;
using Collector.Testing;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Integration")]
public sealed class AdminEndpointsTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    // Généré à chaque exécution : un mot de passe littéral dans le code est signalé (à raison) par GitGuardian.
    private static readonly string Password = $"Pw-{Guid.NewGuid():N}!";

    private sealed record TokenResponse(string AccessToken, string RefreshToken, string[] Roles);

    private sealed record RegisterResponse(Guid Id, string Email, string DisplayName);

    private HttpClient ClientWithRoles(params string[] roles)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(Guid.NewGuid(), roles));
        return client;
    }

    private static async Task<(Guid Id, string Email)> RegisterAsync(HttpClient client, string? email = null)
    {
        string address = email ?? $"{Guid.NewGuid()}@collector.shop";
        HttpResponseMessage response = await client.PostAsJsonAsync("/auth/register", new { Email = address, Password, DisplayName = "Test" });
        RegisterResponse created = (await response.Content.ReadFromJsonAsync<RegisterResponse>())!;
        return (created.Id, address);
    }

    private async Task SeedUserAsync(string email, bool emailConfirmed, bool isAdmin = false)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        if (await db.Users.AnyAsync(u => u.Email == email)) return;
        db.Users.Add(new User
        {
            Email = email, DisplayName = "Seed", PasswordHash = BCrypt.Net.BCrypt.HashPassword(Password),
            IsEmailConfirmed = emailConfirmed, IsAdmin = isAdmin,
        });
        await db.SaveChangesAsync();
    }

    private async Task<TokenResponse> LoginAsync(string email)
    {
        HttpResponseMessage login = await factory.CreateClient().PostAsJsonAsync("/auth/login", new { Email = email, Password });
        return (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
    }

    [Fact]
    public async Task An_existing_account_with_a_confirmed_listed_email_becomes_admin_at_login()
    {
        await SeedUserAsync(IdentityApiFactory.AdminEmail, emailConfirmed: true);

        TokenResponse tokens = await LoginAsync(IdentityApiFactory.AdminEmail);

        Assert.Contains("Admin", tokens.Roles);
        using IServiceScope scope = factory.Services.CreateScope();
        IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        Assert.True((await db.Users.AsNoTracking().SingleAsync(u => u.Email == IdentityApiFactory.AdminEmail)).IsAdmin);
    }

    [Fact]
    public async Task Registering_a_listed_email_does_not_grant_admin_before_confirmation()
    {
        HttpClient client = factory.CreateClient();
        await RegisterAsync(client, IdentityApiFactory.UnconfirmedAdminEmail);

        TokenResponse tokens = await LoginAsync(IdentityApiFactory.UnconfirmedAdminEmail);

        Assert.DoesNotContain("Admin", tokens.Roles);
    }

    [Fact]
    public async Task An_admin_whose_email_left_the_list_loses_the_role_at_login()
    {
        string email = $"ancien-admin-{Guid.NewGuid()}@collector.shop";
        await SeedUserAsync(email, emailConfirmed: true, isAdmin: true);

        TokenResponse tokens = await LoginAsync(email);

        Assert.DoesNotContain("Admin", tokens.Roles);
    }

    [Fact]
    public async Task A_non_admin_cannot_list_users()
    {
        HttpResponseMessage response = await ClientWithRoles("Buyer", "Seller").GetAsync("/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private sealed record ErrorResponse(string Message);

    [Fact]
    public async Task An_open_session_learns_that_its_account_was_suspended()
    {
        HttpClient client = factory.CreateClient();
        (Guid userId, string email) = await RegisterAsync(client);
        HttpResponseMessage login = await client.PostAsJsonAsync("/auth/login", new { Email = email, Password });
        TokenResponse tokens = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/auth/session", new { tokens.RefreshToken })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/auth/session", new { RefreshToken = "inconnu" })).StatusCode);

        await ClientWithRoles("Admin").PostAsync($"/admin/users/{userId}/suspend", null);

        HttpResponseMessage session = await client.PostAsJsonAsync("/auth/session", new { tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Forbidden, session.StatusCode);
        Assert.Equal(SuspendedAccount.Message, (await session.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);
    }

    [Fact]
    public async Task Suspending_a_user_blocks_login_and_refresh_and_publishes_an_event()
    {
        HttpClient anonymous = factory.CreateClient();
        (Guid userId, string email) = await RegisterAsync(anonymous);
        HttpResponseMessage firstLogin = await anonymous.PostAsJsonAsync("/auth/login", new { Email = email, Password });
        TokenResponse tokens = (await firstLogin.Content.ReadFromJsonAsync<TokenResponse>())!;

        HttpResponseMessage suspend = await ClientWithRoles("Admin").PostAsync($"/admin/users/{userId}/suspend", null);
        Assert.Equal(HttpStatusCode.OK, suspend.StatusCode);

        HttpResponseMessage login = await anonymous.PostAsJsonAsync("/auth/login", new { Email = email, Password });
        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        Assert.Equal(SuspendedAccount.Message, (await login.Content.ReadFromJsonAsync<ErrorResponse>())!.Message);
        HttpResponseMessage refresh = await anonymous.PostAsJsonAsync("/auth/refresh", new { tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Forbidden, refresh.StatusCode);
        Assert.Contains(factory.EventBus.PublishedOf<UserSuspendedEvent>(), e => e.UserId == userId);

        List<AdminUserView>? users = await ClientWithRoles("Admin").GetFromJsonAsync<List<AdminUserView>>("/admin/users");
        Assert.Contains(users!, u => u.Id == userId && u.IsSuspended);
    }

    [Fact]
    public async Task Reactivating_a_suspended_user_allows_login_again()
    {
        HttpClient anonymous = factory.CreateClient();
        (Guid userId, string email) = await RegisterAsync(anonymous);
        HttpClient admin = ClientWithRoles("Admin");
        await admin.PostAsync($"/admin/users/{userId}/suspend", null);

        HttpResponseMessage reactivate = await admin.PostAsync($"/admin/users/{userId}/reactivate", null);
        Assert.Equal(HttpStatusCode.OK, reactivate.StatusCode);

        HttpResponseMessage login = await anonymous.PostAsJsonAsync("/auth/login", new { Email = email, Password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
    }

    [Fact]
    public async Task An_admin_account_cannot_be_suspended()
    {
        Guid adminId;
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            User other = new() { Email = $"{Guid.NewGuid()}@collector.shop", DisplayName = "Autre admin", PasswordHash = "x", IsAdmin = true };
            db.Users.Add(other);
            await db.SaveChangesAsync();
            adminId = other.Id;
        }

        HttpResponseMessage response = await ClientWithRoles("Admin").PostAsync($"/admin/users/{adminId}/suspend", null);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Suspending_or_reactivating_an_unknown_user_returns_not_found()
    {
        HttpClient admin = ClientWithRoles("Admin");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/admin/users/{Guid.NewGuid()}/suspend", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/admin/users/{Guid.NewGuid()}/reactivate", null)).StatusCode);
    }

    [Fact]
    public async Task Suspending_again_republishes_the_event_so_a_failed_publication_can_be_retried()
    {
        (Guid userId, string _) = await RegisterAsync(factory.CreateClient());
        HttpClient admin = ClientWithRoles("Admin");

        await admin.PostAsync($"/admin/users/{userId}/suspend", null);
        HttpResponseMessage retry = await admin.PostAsync($"/admin/users/{userId}/suspend", null);

        Assert.Equal(HttpStatusCode.OK, retry.StatusCode);
        Assert.Equal(2, factory.EventBus.PublishedOf<UserSuspendedEvent>().Count(e => e.UserId == userId));
    }
}
