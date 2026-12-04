using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Contracts.Events;
using Collector.Testing;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Integration")]
public sealed class AdminEndpointsTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private const string Password = "Sup3r-Secret!";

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

    [Fact]
    public async Task An_email_listed_in_admin_configuration_gets_the_admin_role()
    {
        HttpClient client = factory.CreateClient();
        await RegisterAsync(client, IdentityApiFactory.AdminEmail);

        HttpResponseMessage login = await client.PostAsJsonAsync("/auth/login", new { Email = IdentityApiFactory.AdminEmail, Password });

        TokenResponse tokens = (await login.Content.ReadFromJsonAsync<TokenResponse>())!;
        Assert.Contains("Admin", tokens.Roles);
    }

    [Fact]
    public async Task A_non_admin_cannot_list_users()
    {
        HttpResponseMessage response = await ClientWithRoles("Buyer", "Seller").GetAsync("/admin/users");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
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
        HttpResponseMessage refresh = await anonymous.PostAsJsonAsync("/auth/refresh", new { tokens.RefreshToken });
        Assert.Equal(HttpStatusCode.Unauthorized, refresh.StatusCode);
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
}
