using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Catalog.Api.Domain;
using Catalog.Api.Endpoints;
using Catalog.Api.Infrastructure;
using Collector.Testing;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Integration")]
public sealed class WalletEndpointsTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private HttpClient ClientFor(Guid userId, params string[] roles)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, roles));
        return client;
    }

    private async Task<HttpClient> SellerWithBankAccountAsync(Guid sellerId, decimal available)
    {
        HttpClient seller = ClientFor(sellerId, "Buyer", "Seller");
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
        if (available > 0m) factory.Payments.AvailableBalances[$"acct_test_{sellerId:N}"] = available;
        return seller;
    }

    private async Task SeedOrderAsync(Guid sellerId, OrderStatus status)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        db.Orders.Add(new Order
        {
            ArticleId = Guid.NewGuid(), ArticleTitle = "Game Boy", BuyerId = Guid.NewGuid(), SellerId = sellerId, ItemPrice = 90m,
            ShippingCost = 10m, CommissionAmount = 5m, SellerAccountId = "acct_x", Status = status, PaidAt = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task The_wallet_shows_only_the_sellers_own_paid_sales_net_of_commission()
    {
        Guid sellerId = Guid.NewGuid();
        HttpClient seller = await SellerWithBankAccountAsync(sellerId, available: 95m);
        await SeedOrderAsync(sellerId, OrderStatus.Paid);
        await SeedOrderAsync(sellerId, OrderStatus.Cancelled);
        await SeedOrderAsync(Guid.NewGuid(), OrderStatus.Paid);

        WalletResponse wallet = (await seller.GetFromJsonAsync<WalletResponse>("/seller/wallet"))!;

        // 90 d'article moins 5 de commission : les 10 de port ne vont pas au vendeur.
        Assert.Equal((95m, 5m, 85m, 85m), (wallet.Available, wallet.Pending, wallet.AwaitingReception, wallet.TotalEarned));
        WalletSale sale = Assert.Single(wallet.Sales);
        Assert.Equal(("Game Boy", 85m, "Paid"), (sale.ArticleTitle, sale.Amount, sale.Status));
        Assert.Empty(wallet.Payouts);
    }

    [Fact]
    public async Task A_seller_transfers_the_available_balance_once()
    {
        HttpClient seller = await SellerWithBankAccountAsync(Guid.NewGuid(), available: 42.50m);

        HttpResponseMessage first = await seller.PostAsync("/seller/wallet/payouts", content: null);
        HttpResponseMessage second = await seller.PostAsync("/seller/wallet/payouts", content: null);

        Assert.Equal(42.50m, (await first.Content.ReadFromJsonAsync<PayoutRequestedResponse>())!.Amount);
        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
        WalletResponse wallet = (await seller.GetFromJsonAsync<WalletResponse>("/seller/wallet"))!;
        Assert.Equal(0m, wallet.Available);
        Assert.Equal((42.50m, "InProgress"), (wallet.Payouts.Single().Amount, wallet.Payouts.Single().State));
    }

    [Fact]
    public async Task Without_a_bank_account_the_wallet_is_empty_and_nothing_can_be_transferred()
    {
        HttpClient seller = ClientFor(Guid.NewGuid(), "Buyer", "Seller");

        Assert.Equal(0m, (await seller.GetFromJsonAsync<WalletResponse>("/seller/wallet"))!.Available);
        Assert.Equal(HttpStatusCode.Conflict, (await seller.PostAsync("/seller/wallet/payouts", content: null)).StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.UnprocessableEntity)]
    [InlineData(false, HttpStatusCode.BadGateway)]
    public async Task A_refused_transfer_is_told_from_an_outage(bool refusing, HttpStatusCode expected)
    {
        HttpClient seller = await SellerWithBankAccountAsync(Guid.NewGuid(), available: 10m);
        factory.Payments.Refusing = refusing;
        factory.Payments.Failing = true;
        try
        {
            Assert.Equal(expected, (await seller.PostAsync("/seller/wallet/payouts", content: null)).StatusCode);
        }
        finally
        {
            factory.Payments.Failing = false;
        }
    }

    [Fact]
    public async Task A_buyer_has_no_wallet()
    {
        HttpResponseMessage response = await ClientFor(Guid.NewGuid(), "Buyer").GetAsync("/seller/wallet");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
}
