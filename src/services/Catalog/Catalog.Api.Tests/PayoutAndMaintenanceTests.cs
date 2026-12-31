using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Integration")]
public sealed class PayoutAndMaintenanceTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string MaintenanceKey = "test-maintenance-key";

    private static HttpClient ClientFor(CatalogApiFactory f, Guid userId, params string[] roles)
    {
        var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, roles));
        return client;
    }

    private HttpClient MaintenanceClient(string? key)
    {
        var client = factory
            .WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
                c.AddInMemoryCollection(new Dictionary<string, string?> { ["Maintenance:ApiKey"] = MaintenanceKey })))
            .CreateClient();
        if (key is not null) client.DefaultRequestHeaders.Add("X-Maintenance-Key", key);
        return client;
    }

    private sealed record PayoutStatus(string State, string PublishableKey);

    [Fact]
    public async Task A_seller_sends_only_tokens_and_becomes_ready()
    {
        Guid sellerId = Guid.NewGuid();
        HttpClient seller = ClientFor(factory, sellerId, "Buyer", "Seller");
        Assert.Equal("None", (await seller.GetFromJsonAsync<PayoutStatus>("/seller/payout-account"))!.State);

        HttpResponseMessage saved = await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        PayoutStatus status = (await seller.GetFromJsonAsync<PayoutStatus>("/seller/payout-account"))!;
        Assert.Equal(new PayoutStatus("Ready", "pk_test_fake"), status);
        Assert.Contains(($"acct_test_{sellerId:N}", new SellerAccountTokens("ct_1", "btok_1")), factory.Payments.SellerTokens);
    }

    [Fact]
    public async Task A_ready_seller_can_replace_only_the_bank_account()
    {
        Guid sellerId = Guid.NewGuid();
        HttpClient seller = ClientFor(factory, sellerId, "Buyer", "Seller");
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });

        HttpResponseMessage changed = await seller.PutAsJsonAsync("/seller/payout-account", new { BankAccountToken = "btok_2" });

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Contains(($"acct_test_{sellerId:N}", new SellerAccountTokens(null, "btok_2")), factory.Payments.SellerTokens);
    }

    [Fact]
    public async Task A_first_setup_without_a_bank_account_is_refused()
    {
        HttpClient seller = ClientFor(factory, Guid.NewGuid(), "Buyer", "Seller");

        HttpResponseMessage response = await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task An_old_Express_account_is_dropped_so_the_seller_can_start_again()
    {
        HttpClient seller = ClientFor(factory, Guid.NewGuid(), "Buyer", "Seller");
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
        SellerAccountStatus? current = factory.Payments.SellerStatus;
        factory.Payments.SellerStatus = null;
        try
        {
            Assert.Equal("None", (await seller.GetFromJsonAsync<PayoutStatus>("/seller/payout-account"))!.State);
        }
        finally
        {
            factory.Payments.SellerStatus = current;
        }

        HttpResponseMessage again = await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_2", BankAccountToken = "btok_2" });
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.UnprocessableEntity)]
    [InlineData(false, HttpStatusCode.BadGateway)]
    public async Task A_refusal_or_an_outage_saves_nothing_and_says_which(bool refusing, HttpStatusCode expected)
    {
        factory.Payments.Refusing = refusing;
        HttpClient seller = ClientFor(factory, Guid.NewGuid(), "Buyer", "Seller");
        factory.Payments.Failing = true;
        try
        {
            HttpResponseMessage response = await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
            Assert.Equal(expected, response.StatusCode);
        }
        finally
        {
            factory.Payments.Failing = false;
        }

        Assert.Equal("None", (await seller.GetFromJsonAsync<PayoutStatus>("/seller/payout-account"))!.State);
    }

    [Fact]
    public async Task A_buyer_who_is_not_a_seller_cannot_set_up_payouts()
    {
        HttpClient buyerOnly = ClientFor(factory, Guid.NewGuid(), "Buyer");

        HttpResponseMessage response = await buyerOnly.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Maintenance_endpoints_are_disabled_when_no_key_is_configured()
    {
        var response = await factory.CreateClient().PostAsync("/internal/maintenance/expire-pending-orders", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("wrong-key")]
    public async Task Maintenance_endpoints_reject_a_missing_or_wrong_key(string? key)
    {
        var response = await MaintenanceClient(key).PostAsync("/internal/maintenance/expire-pending-orders", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Stale_pending_orders_are_cancelled_and_recent_ones_are_left_alone()
    {
        Guid staleId, freshId;
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            Order New(DateTimeOffset createdAt) => new()
            {
                ArticleId = Guid.NewGuid(), ArticleTitle = "x", BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
                ItemPrice = 10m, ShippingCost = 0m, CommissionAmount = 0.50m, SellerAccountId = "acct_x", CreatedAt = createdAt,
            };
            var stale = New(DateTimeOffset.UtcNow.AddHours(-2));
            var fresh = New(DateTimeOffset.UtcNow.AddMinutes(-5));
            (staleId, freshId) = (stale.Id, fresh.Id);
            db.Orders.AddRange(stale, fresh);
            await db.SaveChangesAsync();
        }

        var response = await MaintenanceClient(MaintenanceKey).PostAsync("/internal/maintenance/expire-pending-orders", content: null);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var verify = factory.Services.CreateScope();
        var verifyDb = verify.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Assert.Equal(OrderStatus.Cancelled, (await verifyDb.Orders.FindAsync(staleId))!.Status);
        Assert.Equal(OrderStatus.Pending, (await verifyDb.Orders.FindAsync(freshId))!.Status);
    }

    [Fact]
    public async Task Stale_orders_already_paid_or_out_of_reach_are_not_cancelled()
    {
        Order New() => new()
        {
            ArticleId = Guid.NewGuid(), ArticleTitle = "x", BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
            ItemPrice = 10m, ShippingCost = 0m, CommissionAmount = 0.50m, SellerAccountId = "acct_x",
            CheckoutSessionId = $"cs_{Guid.NewGuid():N}", CreatedAt = DateTimeOffset.UtcNow.AddHours(-2),
        };
        Order abandoned = New();
        Order paid = New();
        Order unreachable = New();
        factory.Payments.PaidSessions.Add(paid.CheckoutSessionId!);
        factory.Payments.UnreachableSessions.Add(unreachable.CheckoutSessionId!);
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        db.Orders.AddRange(abandoned, paid, unreachable);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        HttpResponseMessage response = await MaintenanceClient(MaintenanceKey).PostAsync("/internal/maintenance/expire-pending-orders", content: null);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(abandoned.CheckoutSessionId!, factory.Payments.ExpiredSessions);
        Assert.Equal(OrderStatus.Cancelled, (await db.Orders.FindAsync(abandoned.Id))!.Status);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.FindAsync(paid.Id))!.Status);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.FindAsync(unreachable.Id))!.Status);
    }

    [Fact]
    public async Task The_commission_report_sums_the_paid_orders_of_the_period()
    {
        var paidAt = new DateTimeOffset(2030, 1, 15, 12, 0, 0, TimeSpan.Zero);
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            db.Orders.Add(new Order
            {
                ArticleId = Guid.NewGuid(), ArticleTitle = "x", BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
                ItemPrice = 100m, ShippingCost = 10m, CommissionAmount = 5.50m, SellerAccountId = "acct_x",
                Status = OrderStatus.Paid, PaidAt = paidAt,
            });
            await db.SaveChangesAsync();
        }

        var from = Uri.EscapeDataString("2030-01-15T00:00:00Z");
        var to = Uri.EscapeDataString("2030-01-16T00:00:00Z");
        var report = await MaintenanceClient(MaintenanceKey).GetFromJsonAsync<Report>($"/internal/reports/commissions?from={from}&to={to}");

        Assert.Equal(1, report!.Orders);
        Assert.Equal(110m, report.TotalAmount);
        Assert.Equal(5.50m, report.CommissionAmount);
        Assert.Equal(104.50m, report.SellerAmount);
    }

    private sealed record Report(int Orders, decimal TotalAmount, decimal CommissionAmount, decimal SellerAmount);
}
