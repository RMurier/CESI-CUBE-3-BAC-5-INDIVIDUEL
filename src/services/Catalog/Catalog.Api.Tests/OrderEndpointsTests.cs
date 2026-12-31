using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Contracts.Events;
using Collector.Testing;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Integration")]
public sealed class OrderEndpointsTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private static HttpClient ClientFor(CatalogApiFactory f, Guid userId)
    {
        var client = f.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer", "Seller"));
        return client;
    }

    // Les catégories ne sont créées que par l'admin (POST /categories) : on seed directement en base.
    private static async Task<Guid> SeedCategoryAsync(CatalogApiFactory f)
    {
        using IServiceScope scope = f.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Category category = new() { Name = $"Catégorie {Guid.NewGuid()}" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        return category.Id;
    }

    /// <summary>Crée boutique + article puis force le statut Published (la modération passe par RabbitMQ, absent en test).</summary>
    private async Task<(Guid SellerId, Article Article)> PublishedArticleAsync(decimal price = 100m, decimal shipping = 10m, bool onboarded = true)
    {
        var sellerId = Guid.NewGuid();
        var seller = ClientFor(factory, sellerId);
        if (onboarded) await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
        var shop = (await (await seller.PostAsJsonAsync("/shops", new { Name = "Boutique" })).Content.ReadFromJsonAsync<Shop>())!;
        var article = (await (await seller.PostAsJsonAsync($"/shops/{shop.Id}/articles", new
        {
            Title = "Poster dédicacé",
            Description = "Poster dédicacé authentique, très bon état.",
            Price = price,
            ParcelSize = "medium",
            CategoryId = await SeedCategoryAsync(factory),
            Photos = TestPhotos.One,
        })).Content.ReadFromJsonAsync<Article>())!;

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Article stored = (await db.Articles.FindAsync(article.Id))!;
        stored.Status = ArticleStatus.Published;
        stored.ShippingCost = shipping;
        await db.SaveChangesAsync();
        return (sellerId, stored);
    }

    private static StringContent Webhook(string kind, Guid orderId) => new(
        JsonSerializer.Serialize(new { kind, orderId, sessionId = $"cs_test_{orderId:N}" }), Encoding.UTF8, "application/json");

    private async Task<HttpResponseMessage> PostWebhookAsync(string kind, Guid orderId, string signature = FakePaymentGateway.ValidSignature)
    {
        var anonymous = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Post, "/webhooks/stripe") { Content = Webhook(kind, orderId) };
        request.Headers.Add("Stripe-Signature", signature);
        return await anonymous.SendAsync(request);
    }

    private sealed record CreatedOrder(Guid OrderId);
    private sealed record PaymentView(string PublishableKey, string? ClientSecret, bool Paid);
    private sealed record OrderView(Guid Id, decimal TotalAmount, decimal CommissionAmount, string Status);

    [Fact]
    public async Task Buyer_creates_an_order_and_can_pay_it_on_the_site_with_the_5_percent_commission()
    {
        var (_, article) = await PublishedArticleAsync(price: 100m, shipping: 10m);
        var buyerId = Guid.NewGuid();
        var buyer = ClientFor(factory, buyerId);

        var response = await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var created = (await response.Content.ReadFromJsonAsync<CreatedOrder>())!;
        PaymentView payment = (await buyer.GetFromJsonAsync<PaymentView>($"/orders/{created.OrderId}/payment"))!;
        Assert.Equal("pk_test_fake", payment.PublishableKey);
        Assert.Equal($"cs_test_{created.OrderId:N}_secret", payment.ClientSecret);

        var order = (await buyer.GetFromJsonAsync<OrderView>($"/orders/{created.OrderId}"))!;
        Assert.Equal("Pending", order.Status);
        Assert.Equal(110m, order.TotalAmount);
        Assert.Equal(5.50m, order.CommissionAmount); // 5 % de (100 + 10)
    }

    [Fact]
    public async Task The_seller_is_paid_the_price_minus_the_commission_once_the_buyer_confirms_the_reception()
    {
        var (sellerId, article) = await PublishedArticleAsync(price: 100m, shipping: 10m);
        var buyer = ClientFor(factory, Guid.NewGuid());

        var created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        var checkout = factory.Payments.Requests.Single(r => r.OrderId == created.OrderId);
        Assert.Equal(5.50m, checkout.CommissionAmount);
        Assert.Equal(94.50m, checkout.SellerAmount); // sans les frais de port

        // Rien n'est versé au vendeur avant la réception.
        await PostWebhookAsync("Completed", created.OrderId);
        HttpClient seller = ClientFor(factory, sellerId);
        Assert.Equal(HttpStatusCode.Conflict, (await buyer.PostAsync($"/orders/{created.OrderId}/received", null)).StatusCode);
        Assert.Equal("Shipped", (await (await seller.PostAsync($"/orders/{created.OrderId}/shipped", null)).Content.ReadFromJsonAsync<OrderView>())!.Status);
        Assert.DoesNotContain(factory.Payments.Transfers, t => t.OrderId == created.OrderId);

        Assert.Equal("Received", (await (await buyer.PostAsync($"/orders/{created.OrderId}/received", null)).Content.ReadFromJsonAsync<OrderView>())!.Status);
        await buyer.PostAsync($"/orders/{created.OrderId}/received", null);
        SellerTransferRequest transfer = Assert.Single(factory.Payments.Transfers, t => t.OrderId == created.OrderId);
        Assert.Equal((94.50m, $"acct_test_{sellerId:N}"), (transfer.Amount, transfer.SellerAccountId));
        Assert.Single(factory.EventBus.PublishedOf<OrderReceivedEvent>(), e => e.OrderId == created.OrderId && e.SellerAmount == 94.50m);

        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Assert.Equal(FakePaymentGateway.PaymentFee, (await db.Orders.FindAsync(created.OrderId))!.PaymentFee);
        SalesBreakdown sales = await SalesMetrics.ReadAsync(db, CancellationToken.None);
        Assert.True(sales.PaidToSellers >= 94.50m && sales.Shipping >= 10m);
        Assert.Equal(sales.Total, sales.PaidToSellers + sales.HeldForSellers + sales.Shipping + sales.PaymentFees + sales.Kept);
    }

    [Fact]
    public async Task Only_the_seller_confirms_the_shipping_and_only_the_buyer_the_reception()
    {
        (Guid sellerId, Article article) = await PublishedArticleAsync();
        HttpClient buyer = ClientFor(factory, Guid.NewGuid());
        HttpClient seller = ClientFor(factory, sellerId);
        CreatedOrder created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;
        string url = $"/orders/{created.OrderId}";

        Assert.Equal(HttpStatusCode.Conflict, (await seller.PostAsync($"{url}/shipped", null)).StatusCode); // pas encore payée
        await PostWebhookAsync("Completed", created.OrderId);
        Assert.Equal(HttpStatusCode.NotFound, (await buyer.PostAsync($"{url}/shipped", null)).StatusCode);
        await seller.PostAsync($"{url}/shipped", null);
        await seller.PostAsync($"{url}/shipped", null);
        Assert.Equal(HttpStatusCode.NotFound, (await seller.PostAsync($"{url}/received", null)).StatusCode);

        Assert.Single(factory.EventBus.PublishedOf<OrderShippedEvent>(), e => e.OrderId == created.OrderId);
        Assert.Contains((await seller.GetFromJsonAsync<List<OrderView>>("/orders/sales"))!, o => o.Id == created.OrderId && o.Status == "Shipped");
        Assert.Empty((await buyer.GetFromJsonAsync<List<OrderView>>("/orders/sales"))!);
    }

    [Fact]
    public async Task A_transfer_that_failed_at_reception_is_retried_when_the_seller_opens_the_wallet()
    {
        (Guid sellerId, Article article) = await PublishedArticleAsync();
        HttpClient buyer = ClientFor(factory, Guid.NewGuid());
        HttpClient seller = ClientFor(factory, sellerId);
        CreatedOrder created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;
        await PostWebhookAsync("Completed", created.OrderId);
        await seller.PostAsync($"/orders/{created.OrderId}/shipped", null);

        factory.Payments.Failing = true;
        try
        {
            Assert.Equal(HttpStatusCode.OK, (await buyer.PostAsync($"/orders/{created.OrderId}/received", null)).StatusCode);
        }
        finally
        {
            factory.Payments.Failing = false;
        }
        Assert.DoesNotContain(factory.Payments.Transfers, t => t.OrderId == created.OrderId);

        await seller.GetAsync("/seller/wallet");
        await seller.GetAsync("/seller/wallet");
        Assert.Single(factory.Payments.Transfers, t => t.OrderId == created.OrderId);
    }

    [Fact]
    public async Task An_article_whose_seller_has_not_set_up_payouts_cannot_be_bought()
    {
        var (_, article) = await PublishedArticleAsync(onboarded: false);

        var response = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task An_article_whose_seller_onboarding_is_unfinished_cannot_be_bought()
    {
        factory.Payments.SellerStatus = new SellerAccountStatus(SellerAccountState.Verifying, CanReceiveFunds: false);
        try
        {
            (_, Article article) = await PublishedArticleAsync();
            var response = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });
            Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        }
        finally
        {
            factory.Payments.SellerStatus = new SellerAccountStatus(SellerAccountState.Ready, CanReceiveFunds: true);
        }
    }

    [Fact]
    public async Task A_signed_payment_webhook_marks_the_order_paid_sells_the_article_and_publishes_OrderPaidEvent()
    {
        var (sellerId, article) = await PublishedArticleAsync();
        var buyerId = Guid.NewGuid();
        var buyer = ClientFor(factory, buyerId);
        var created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        var webhook = await PostWebhookAsync("Completed", created.OrderId);
        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);

        var order = (await buyer.GetFromJsonAsync<OrderView>($"/orders/{created.OrderId}"))!;
        Assert.Equal("Paid", order.Status);
        Assert.Contains(factory.EventBus.PublishedOf<OrderPaidEvent>(),
            e => e.OrderId == created.OrderId && e.BuyerId == buyerId && e.SellerId == sellerId);

        var catalog = await buyer.GetFromJsonAsync<List<Article>>("/articles");
        Assert.DoesNotContain(catalog!, a => a.Id == article.Id);
    }

    [Fact]
    public async Task A_replayed_webhook_does_not_publish_a_second_OrderPaidEvent()
    {
        var (_, article) = await PublishedArticleAsync();
        var buyer = ClientFor(factory, Guid.NewGuid());
        var created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        await PostWebhookAsync("Completed", created.OrderId);
        await PostWebhookAsync("Completed", created.OrderId);

        Assert.Single(factory.EventBus.PublishedOf<OrderPaidEvent>(), e => e.OrderId == created.OrderId);
    }

    [Fact]
    public async Task A_webhook_with_an_invalid_signature_is_rejected_and_changes_nothing()
    {
        var (_, article) = await PublishedArticleAsync();
        var buyer = ClientFor(factory, Guid.NewGuid());
        var created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        var webhook = await PostWebhookAsync("Completed", created.OrderId, signature: "forged");

        Assert.Equal(HttpStatusCode.BadRequest, webhook.StatusCode);
        var order = (await buyer.GetFromJsonAsync<OrderView>($"/orders/{created.OrderId}"))!;
        Assert.Equal("Pending", order.Status);
    }

    [Fact]
    public async Task An_expired_checkout_cancels_the_order_and_the_article_stays_for_sale()
    {
        var (_, article) = await PublishedArticleAsync();
        var buyer = ClientFor(factory, Guid.NewGuid());
        var created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        await PostWebhookAsync("Expired", created.OrderId);

        var order = (await buyer.GetFromJsonAsync<OrderView>($"/orders/{created.OrderId}"))!;
        Assert.Equal("Cancelled", order.Status);
        var catalog = await buyer.GetFromJsonAsync<List<Article>>("/articles");
        Assert.Contains(catalog!, a => a.Id == article.Id);
    }

    [Fact]
    public async Task A_seller_cannot_buy_their_own_article()
    {
        var (sellerId, article) = await PublishedArticleAsync();

        var response = await ClientFor(factory, sellerId).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task A_second_buyer_is_refused_while_a_payment_is_already_in_progress()
    {
        var (_, article) = await PublishedArticleAsync();
        await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        var second = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.Conflict, second.StatusCode);
    }

    [Fact]
    public async Task Two_simultaneous_buyers_never_both_reserve_the_same_article()
    {
        (_, Article article) = await PublishedArticleAsync();
        HttpClient[] buyers = [.. Enumerable.Range(0, 6).Select(_ => ClientFor(factory, Guid.NewGuid()))];

        HttpResponseMessage[] responses = await Task.WhenAll(
            buyers.Select(b => b.PostAsJsonAsync("/orders", new { ArticleId = article.Id })));

        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Created);
        Assert.Equal(5, responses.Count(r => r.StatusCode == HttpStatusCode.Conflict));
    }

    [Fact]
    public async Task The_same_buyer_coming_back_finds_the_order_already_started()
    {
        (_, Article article) = await PublishedArticleAsync();
        HttpClient buyer = ClientFor(factory, Guid.NewGuid());
        CreatedOrder first = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        HttpResponseMessage again = await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(first.OrderId, (await again.Content.ReadFromJsonAsync<CreatedOrder>())!.OrderId);
    }

    [Fact]
    public async Task A_payment_provider_failure_frees_the_article_immediately()
    {
        (_, Article article) = await PublishedArticleAsync();
        factory.Payments.Failing = true;
        try
        {
            HttpResponseMessage failed = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });
            Assert.Equal(HttpStatusCode.BadGateway, failed.StatusCode);
        }
        finally
        {
            factory.Payments.Failing = false;
        }

        HttpResponseMessage retry = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });
        Assert.Equal(HttpStatusCode.Created, retry.StatusCode);
    }

    private async Task<Order> SeedAbandonedOrderAsync(Article article)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Order order = new()
        {
            ArticleId = article.Id, ArticleTitle = article.Title, BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
            ItemPrice = 100m, ShippingCost = 10m, CommissionAmount = 5.50m, SellerAccountId = "acct_x",
            CheckoutSessionId = $"cs_test_{Guid.NewGuid():N}", CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-40),
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    [Fact]
    public async Task An_abandoned_payment_is_closed_and_the_article_can_be_bought_by_someone_else()
    {
        (_, Article article) = await PublishedArticleAsync();
        Order abandoned = await SeedAbandonedOrderAsync(article);

        HttpResponseMessage response = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Contains(abandoned.CheckoutSessionId!, factory.Payments.ExpiredSessions);
    }

    [Fact]
    public async Task An_old_order_that_was_actually_paid_is_not_replaced()
    {
        (_, Article article) = await PublishedArticleAsync();
        Order paid = await SeedAbandonedOrderAsync(article);
        factory.Payments.PaidSessions.Add(paid.CheckoutSessionId!);

        HttpResponseMessage response = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A_payment_received_on_a_cancelled_order_does_not_sell_the_article()
    {
        (_, Article article) = await PublishedArticleAsync();
        HttpClient buyer = ClientFor(factory, Guid.NewGuid());
        CreatedOrder created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;
        await PostWebhookAsync("Expired", created.OrderId);

        HttpResponseMessage late = await PostWebhookAsync("Completed", created.OrderId);

        Assert.Equal(HttpStatusCode.OK, late.StatusCode);
        Assert.Equal("Cancelled", (await buyer.GetFromJsonAsync<OrderView>($"/orders/{created.OrderId}"))!.Status);
        Assert.DoesNotContain(factory.EventBus.PublishedOf<OrderPaidEvent>(), e => e.OrderId == created.OrderId);
    }

    [Fact]
    public async Task Only_the_buyer_gets_the_payment_secret_and_only_while_payment_is_expected()
    {
        (Guid sellerId, Article article) = await PublishedArticleAsync();
        HttpClient buyer = ClientFor(factory, Guid.NewGuid());
        CreatedOrder created = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;
        string url = $"/orders/{created.OrderId}/payment";

        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(factory, sellerId).GetAsync(url)).StatusCode);

        await PostWebhookAsync("Completed", created.OrderId);
        Assert.Equal(new PaymentView("pk_test_fake", null, Paid: true), await buyer.GetFromJsonAsync<PaymentView>(url));
    }

    [Fact]
    public async Task Payments_answer_503_when_a_Stripe_key_is_missing()
    {
        (_, Article article) = await PublishedArticleAsync();
        using WebApplicationFactory<Program> withoutKey = factory.WithWebHostBuilder(b => b.ConfigureTestServices(services =>
        {
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(new StripePaymentGateway(
                Options.Create(new StripeOptions { SecretKey = "sk_test_dummy" }), new ConfigurationBuilder().Build()));
        }));
        HttpClient buyer = withoutKey.CreateClient();
        buyer.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(Guid.NewGuid(), "Buyer", "Seller"));

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await buyer.GetAsync("/seller/payout-account")).StatusCode);
    }

    [Fact]
    public async Task An_article_not_yet_published_cannot_be_bought()
    {
        var sellerId = Guid.NewGuid();
        var seller = ClientFor(factory, sellerId);
        var shop = (await (await seller.PostAsJsonAsync("/shops", new { Name = "B" })).Content.ReadFromJsonAsync<Shop>())!;
        var article = (await (await seller.PostAsJsonAsync($"/shops/{shop.Id}/articles", new
        {
            Title = "En attente", Description = "Article en attente de modération.", Price = 10m, ParcelSize = "small",
            CategoryId = await SeedCategoryAsync(factory),
            Photos = TestPhotos.One,
        })).Content.ReadFromJsonAsync<Article>())!;

        var response = await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task A_third_party_cannot_read_someone_elses_order()
    {
        var (_, article) = await PublishedArticleAsync();
        var created = (await (await ClientFor(factory, Guid.NewGuid()).PostAsJsonAsync("/orders", new { ArticleId = article.Id }))
            .Content.ReadFromJsonAsync<CreatedOrder>())!;

        var response = await ClientFor(factory, Guid.NewGuid()).GetAsync($"/orders/{created.OrderId}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Ordering_without_a_token_is_rejected()
    {
        var response = await factory.CreateClient().PostAsJsonAsync("/orders", new { ArticleId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }
}
