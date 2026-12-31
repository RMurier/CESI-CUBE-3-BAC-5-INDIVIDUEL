using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Contracts.Events;
using Collector.Testing;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

/// <summary>Base dédiée : ce test efface tous les comptes.</summary>
[Trait("Category", "Integration")]
public sealed class DataResetTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    private static HttpClient Authenticate(HttpClient client, Guid userId, string role)
    {
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, role));
        return client;
    }

    private static Task<HttpResponseMessage> ResetAsync(HttpClient client, string confirmation = DataResetEndpoints.Confirmation) =>
        client.PostAsJsonAsync("/admin/reset", new { Confirmation = confirmation });

    [Fact]
    public async Task Only_an_admin_where_it_is_enabled_can_erase_everything_and_admins_stay()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        User admin = new() { Email = "admin-reset@collector.shop", DisplayName = "Admin", PasswordHash = "x", IsAdmin = true };
        User member = new() { Email = "membre@collector.shop", DisplayName = "Membre", PasswordHash = "x" };
        db.Users.AddRange(admin, member);
        foreach (User user in new[] { admin, member })
        {
            db.RefreshTokens.Add(new RefreshToken { UserId = user.Id, TokenHash = Guid.NewGuid().ToString("N"), ExpiresAt = DateTimeOffset.UtcNow.AddDays(1) });
        }
        await db.SaveChangesAsync();
        HttpClient Enabled() => factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["DataReset:Enabled"] = "true" }))).CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await ResetAsync(Authenticate(factory.CreateClient(), admin.Id, "Admin"))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ResetAsync(Authenticate(Enabled(), member.Id, "Buyer"))).StatusCode);
        HttpClient allowed = Authenticate(Enabled(), admin.Id, "Admin");
        Assert.Equal(HttpStatusCode.BadRequest, (await ResetAsync(allowed, "oui")).StatusCode);
        Assert.Equal(2, await db.Users.CountAsync());

        Assert.Equal(HttpStatusCode.OK, (await ResetAsync(allowed)).StatusCode);

        Assert.Equal(admin.Id, (await db.Users.AsNoTracking().SingleAsync()).Id);
        Assert.Equal(admin.Id, (await db.RefreshTokens.AsNoTracking().SingleAsync()).UserId);
        Assert.Equal(admin.Id, Assert.Single(factory.EventBus.PublishedOf<DataResetRequestedEvent>()).RequestedBy);
    }
}
