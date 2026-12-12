using System.Net;
using System.Net.Http.Json;
using Collector.Observability;
using Collector.Testing;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

/// <summary>
/// Le forwarder Omnia ne tourne pas en test (IHostedService retirés par la factory) : on lit directement
/// la file <see cref="OmniaLogBuffer"/>, c'est-à-dire exactement ce qui partirait vers Omnia.
/// </summary>
[Trait("Category", "Integration")]
public sealed class LoginFailureTrackingTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    // Généré à chaque exécution : un mot de passe littéral dans le code est signalé (à raison) par GitGuardian.
    private static readonly string Password = $"Pw-{Guid.NewGuid():N}!";

    private static string NewEmail() => $"{Guid.NewGuid()}@collector.shop";

    private static List<OmniaLogEntry> DrainLoginFailures(IServiceProvider services)
    {
        OmniaLogBuffer buffer = services.GetRequiredService<OmniaLogBuffer>();
        List<OmniaLogEntry> entries = [];
        while (buffer.Reader.TryRead(out OmniaLogEntry? entry))
        {
            if (entry.Category == LoginFailureLog.Category) entries.Add(entry);
        }
        return entries;
    }

    private static OmniaLogEntry SingleFor(List<OmniaLogEntry> entries, string email)
    {
        string hash = LoginFailureLog.EmailHash(email, TestJwtTokenFactory.SigningKey);
        return Assert.Single(entries, e => e.Message.Contains(hash, StringComparison.Ordinal));
    }

    private static void AssertNoPersonalData(OmniaLogEntry entry, string email, string password)
    {
        Assert.DoesNotContain(email, entry.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(email.Split('@')[0], entry.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(password, entry.Message, StringComparison.Ordinal);
    }

    private async Task RegisterAsync(string email)
    {
        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync("/auth/register", new { Email = email, Password, DisplayName = "Test" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task Wrong_password_logs_a_warning_for_invalid_credentials_with_the_hashed_email()
    {
        string email = NewEmail();
        await RegisterAsync(email);
        string wrongPassword = $"Wrong-{Guid.NewGuid():N}";

        HttpResponseMessage login = await factory.CreateClient().PostAsJsonAsync("/auth/login", new { Email = email, Password = wrongPassword });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        OmniaLogEntry entry = SingleFor(DrainLoginFailures(factory.Services), email);
        Assert.Equal("warning", entry.Level);
        Assert.Contains(LoginFailureLog.InvalidCredentialsCause, entry.Message, StringComparison.Ordinal);
        AssertNoPersonalData(entry, email, wrongPassword);
    }

    [Fact]
    public async Task Unknown_email_logs_a_warning_for_invalid_credentials_with_the_hashed_email()
    {
        string email = NewEmail();

        HttpResponseMessage login = await factory.CreateClient().PostAsJsonAsync("/auth/login", new { Email = email, Password });

        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        OmniaLogEntry entry = SingleFor(DrainLoginFailures(factory.Services), email);
        Assert.Equal("warning", entry.Level);
        Assert.Contains(LoginFailureLog.InvalidCredentialsCause, entry.Message, StringComparison.Ordinal);
        AssertNoPersonalData(entry, email, Password);
    }

    [Fact]
    public async Task Suspended_account_logs_a_distinct_warning_with_the_hashed_email()
    {
        string email = NewEmail();
        await RegisterAsync(email);
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
            User user = await db.Users.SingleAsync(u => u.Email == email);
            user.IsSuspended = true;
            await db.SaveChangesAsync();
        }

        HttpResponseMessage login = await factory.CreateClient().PostAsJsonAsync("/auth/login", new { Email = email, Password });

        Assert.Equal(HttpStatusCode.Forbidden, login.StatusCode);
        OmniaLogEntry entry = SingleFor(DrainLoginFailures(factory.Services), email);
        Assert.Equal("warning", entry.Level);
        Assert.Contains(LoginFailureLog.SuspendedCause, entry.Message, StringComparison.Ordinal);
        AssertNoPersonalData(entry, email, Password);
    }

    [Fact]
    public async Task Rate_limited_login_logs_a_warning_with_the_hashed_attempted_email()
    {
        WebApplicationFactory<Program> limited = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimiting:AuthPermitLimit"] = "3" })));
        HttpClient client = limited.CreateClient();
        string email = NewEmail();
        string attemptedPassword = $"Try-{Guid.NewGuid():N}";

        List<HttpStatusCode> statuses = [];
        for (int i = 0; i < 5; i++)
        {
            // Corps de taille déclarée, comme un navigateur (fetch + JSON.stringify) : PostAsJsonAsync
            // l'enverrait en chunked, sans Content-Length, et OnRejected ne lirait pas l'email.
            using StringContent body = new(
                System.Text.Json.JsonSerializer.Serialize(new { email, password = attemptedPassword }),
                System.Text.Encoding.UTF8, "application/json");
            HttpResponseMessage response = await client.PostAsync("/auth/login", body);
            statuses.Add(response.StatusCode);
        }

        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        string hash = LoginFailureLog.EmailHash(email, TestJwtTokenFactory.SigningKey);
        List<OmniaLogEntry> limitedEntries = DrainLoginFailures(limited.Services)
            .Where(e => e.Message.Contains(LoginFailureLog.RateLimitedCause, StringComparison.Ordinal))
            .ToList();
        Assert.Equal(statuses.Count(s => s == HttpStatusCode.TooManyRequests), limitedEntries.Count);
        Assert.All(limitedEntries, entry =>
        {
            Assert.Equal("warning", entry.Level);
            Assert.Contains(hash, entry.Message, StringComparison.Ordinal);
            AssertNoPersonalData(entry, email, attemptedPassword);
        });
    }

    [Fact]
    public async Task Rate_limited_login_with_an_unreadable_body_logs_without_hash_and_still_returns_429()
    {
        WebApplicationFactory<Program> limited = factory.WithWebHostBuilder(builder => builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?> { ["RateLimiting:AuthPermitLimit"] = "1" })));
        HttpClient client = limited.CreateClient();

        List<HttpStatusCode> statuses = [];
        for (int i = 0; i < 3; i++)
        {
            using StringContent body = new("{ pas du json", System.Text.Encoding.UTF8, "application/json");
            HttpResponseMessage response = await client.PostAsync("/auth/login", body);
            statuses.Add(response.StatusCode);
        }

        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
        List<OmniaLogEntry> limitedEntries = DrainLoginFailures(limited.Services)
            .Where(e => e.Message.Contains(LoginFailureLog.RateLimitedCause, StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(limitedEntries);
        Assert.All(limitedEntries, entry =>
        {
            Assert.Contains("route /auth/login", entry.Message, StringComparison.Ordinal);
            Assert.DoesNotContain("(email ", entry.Message, StringComparison.Ordinal);
        });
    }
}
