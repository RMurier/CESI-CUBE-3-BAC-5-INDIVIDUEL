using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Catalog.Api.Contracts;
using Catalog.Api.Domain;
using Catalog.Api.Endpoints;
using Catalog.Api.Infrastructure;
using Catalog.Api.Messaging;
using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Integration")]
public sealed class AdminBackOfficeTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private HttpClient ClientWithRoles(params string[] roles)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(Guid.NewGuid(), roles));
        return client;
    }

    private async Task<Article> SeedArticleAsync(ArticleStatus status, Guid? sellerId = null, Guid? categoryId = null)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Shop shop = new() { SellerId = sellerId ?? Guid.NewGuid(), Name = "Boutique" };
        Article article = new()
        {
            ShopId = shop.Id, Title = $"Figurine {Guid.NewGuid()}", Description = "Une belle description",
            Price = 10m, ShippingCost = 2m, Status = status, CategoryId = categoryId,
        };
        db.Shops.Add(shop);
        db.Articles.Add(article);
        await db.SaveChangesAsync();
        return article;
    }

    private async Task<ArticleStatus> StatusOfAsync(Guid articleId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        return await db.Articles.AsNoTracking().Where(a => a.Id == articleId).Select(a => a.Status).SingleAsync();
    }

    [Fact]
    public async Task Admin_removes_a_published_article_which_disappears_from_the_catalog()
    {
        Article article = await SeedArticleAsync(ArticleStatus.Published);

        HttpResponseMessage remove = await ClientWithRoles("Admin").PostAsync($"/admin/articles/{article.Id}/remove", null);

        Assert.Equal(HttpStatusCode.NoContent, remove.StatusCode);
        HttpClient anonymous = factory.CreateClient();
        Assert.Equal(HttpStatusCode.NotFound, (await anonymous.GetAsync($"/articles/{article.Id}")).StatusCode);
        List<Article>? published = await anonymous.GetFromJsonAsync<List<Article>>("/articles");
        Assert.DoesNotContain(published!, a => a.Id == article.Id);
        List<AdminArticleView>? removed = await ClientWithRoles("Admin").GetFromJsonAsync<List<AdminArticleView>>("/admin/articles?status=Removed");
        Assert.Contains(removed!, a => a.Id == article.Id);
    }

    [Fact]
    public async Task A_sold_article_cannot_be_removed()
    {
        Article article = await SeedArticleAsync(ArticleStatus.Sold);

        HttpResponseMessage remove = await ClientWithRoles("Admin").PostAsync($"/admin/articles/{article.Id}/remove", null);

        Assert.Equal(HttpStatusCode.Conflict, remove.StatusCode);
    }

    [Fact]
    public async Task A_non_admin_cannot_use_the_back_office()
    {
        Article article = await SeedArticleAsync(ArticleStatus.Published);
        HttpClient seller = ClientWithRoles("Buyer", "Seller");

        Assert.Equal(HttpStatusCode.Forbidden, (await seller.GetAsync("/admin/articles")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await seller.PostAsync($"/admin/articles/{article.Id}/remove", null)).StatusCode);
    }

    [Fact]
    public async Task A_category_in_use_cannot_be_deleted_but_an_unused_one_can()
    {
        HttpClient admin = ClientWithRoles("Admin");
        HttpResponseMessage usedResponse = await admin.PostAsJsonAsync("/categories", new { Name = $"Utilisée {Guid.NewGuid()}" });
        Category used = (await usedResponse.Content.ReadFromJsonAsync<Category>())!;
        await SeedArticleAsync(ArticleStatus.Published, categoryId: used.Id);
        HttpResponseMessage unusedResponse = await admin.PostAsJsonAsync("/categories", new { Name = $"Vide {Guid.NewGuid()}" });
        Category unused = (await unusedResponse.Content.ReadFromJsonAsync<Category>())!;

        Assert.Equal(HttpStatusCode.Conflict, (await admin.DeleteAsync($"/categories/{used.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/categories/{unused.Id}")).StatusCode);
    }

    [Fact]
    public async Task Suspending_a_seller_removes_their_articles_on_sale_but_keeps_sold_ones()
    {
        Guid sellerId = Guid.NewGuid();
        Article published = await SeedArticleAsync(ArticleStatus.Published, sellerId);
        Article pending = await SeedArticleAsync(ArticleStatus.PendingReview, sellerId);
        Article sold = await SeedArticleAsync(ArticleStatus.Sold, sellerId);
        Article otherSeller = await SeedArticleAsync(ArticleStatus.Published);
        UserSuspendedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<UserSuspendedConsumer>.Instance);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            await ConsumerTestHelper.HandleAsync(consumer, new UserSuspendedEvent(sellerId, DateTimeOffset.UtcNow), scope.ServiceProvider);
        }

        Assert.Equal(ArticleStatus.Removed, await StatusOfAsync(published.Id));
        Assert.Equal(ArticleStatus.Removed, await StatusOfAsync(pending.Id));
        Assert.Equal(ArticleStatus.Sold, await StatusOfAsync(sold.Id));
        Assert.Equal(ArticleStatus.Published, await StatusOfAsync(otherSeller.Id));
    }

    [Fact]
    public async Task A_late_moderation_verdict_does_not_republish_a_removed_article()
    {
        Article article = await SeedArticleAsync(ArticleStatus.Removed);
        ModerationResultConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ModerationResultConsumer>.Instance);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            await ConsumerTestHelper.HandleAsync(consumer, new ArticleModerationResultEvent(article.Id, true, null, DateTimeOffset.UtcNow), scope.ServiceProvider);
        }

        Assert.Equal(ArticleStatus.Removed, await StatusOfAsync(article.Id));
    }

    private async Task<Order> SeedPendingOrderAsync(Article article)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Order order = new()
        {
            ArticleId = article.Id, ArticleTitle = article.Title, BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
            ItemPrice = article.Price, ShippingCost = article.ShippingCost, CommissionAmount = 0.6m,
            SellerAccountId = "acct_test", CheckoutSessionId = $"cs_test_{Guid.NewGuid():N}",
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order;
    }

    private async Task<OrderStatus> OrderStatusOfAsync(Guid orderId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        return await db.Orders.AsNoTracking().Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync();
    }

    [Fact]
    public async Task Removing_an_article_cancels_its_pending_order_and_closes_the_payment_session()
    {
        Article article = await SeedArticleAsync(ArticleStatus.Published);
        Order order = await SeedPendingOrderAsync(article);

        await ClientWithRoles("Admin").PostAsync($"/admin/articles/{article.Id}/remove", null);

        Assert.Equal(OrderStatus.Cancelled, await OrderStatusOfAsync(order.Id));
        Assert.Contains(order.CheckoutSessionId!, factory.Payments.ExpiredSessions);
    }

    [Fact]
    public async Task A_payment_completed_after_removal_keeps_the_article_removed()
    {
        Article article = await SeedArticleAsync(ArticleStatus.Removed);
        Order order = await SeedPendingOrderAsync(article);
        HttpRequestMessage request = new(HttpMethod.Post, "/webhooks/stripe")
        {
            Content = JsonContent.Create(new { kind = "Completed", orderId = order.Id, sessionId = order.CheckoutSessionId }),
        };
        request.Headers.Add("Stripe-Signature", FakePaymentGateway.ValidSignature);

        HttpResponseMessage webhook = await factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, webhook.StatusCode);
        Assert.Equal(ArticleStatus.Removed, await StatusOfAsync(article.Id));
        Assert.Equal(OrderStatus.Paid, await OrderStatusOfAsync(order.Id));
    }

    [Fact]
    public async Task Suspending_a_seller_cancels_pending_orders_on_their_articles()
    {
        Guid sellerId = Guid.NewGuid();
        Article article = await SeedArticleAsync(ArticleStatus.Published, sellerId);
        Order order = await SeedPendingOrderAsync(article);
        UserSuspendedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<UserSuspendedConsumer>.Instance);

        using (IServiceScope scope = factory.Services.CreateScope())
        {
            await ConsumerTestHelper.HandleAsync(consumer, new UserSuspendedEvent(sellerId, DateTimeOffset.UtcNow), scope.ServiceProvider);
        }

        Assert.Equal(OrderStatus.Cancelled, await OrderStatusOfAsync(order.Id));
    }

    [Fact]
    public async Task A_removed_article_is_hidden_from_its_public_shop_page()
    {
        Guid sellerId = Guid.NewGuid();
        Article removed = await SeedArticleAsync(ArticleStatus.Removed, sellerId);

        HttpResponseMessage response = await factory.CreateClient().GetAsync($"/shops/{removed.ShopId}");

        string body = await response.Content.ReadAsStringAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain(removed.Id.ToString(), body, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData(ArticleStatus.Published, HttpStatusCode.OK)]
    [InlineData(ArticleStatus.Sold, HttpStatusCode.OK)]
    [InlineData(ArticleStatus.PendingReview, HttpStatusCode.NotFound)]
    [InlineData(ArticleStatus.Removed, HttpStatusCode.NotFound)]
    public async Task The_seller_of_an_article_is_given_only_when_the_article_is_public(ArticleStatus status, HttpStatusCode expected)
    {
        Guid sellerId = Guid.NewGuid();
        Article article = await SeedArticleAsync(status, sellerId);

        HttpResponseMessage response = await factory.CreateClient().GetAsync($"/articles/{article.Id}/seller");

        Assert.Equal(expected, response.StatusCode);
        if (expected == HttpStatusCode.OK)
        {
            Assert.Equal(sellerId, (await response.Content.ReadFromJsonAsync<ArticleSellerResponse>())!.SellerId);
        }
    }

    [Fact]
    public async Task A_removed_article_is_not_counted_in_the_sellers_shops()
    {
        Guid sellerId = Guid.NewGuid();
        await SeedArticleAsync(ArticleStatus.Removed, sellerId);
        HttpClient seller = factory.CreateClient();
        seller.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(sellerId, "Buyer", "Seller"));

        List<MyShopResponse> shops = (await seller.GetFromJsonAsync<List<MyShopResponse>>("/shops/mine"))!;

        Assert.Equal(0, Assert.Single(shops).ArticleCount);
    }

    [Fact]
    public async Task The_seller_cannot_reprice_a_removed_article()
    {
        Guid sellerId = Guid.NewGuid();
        Article removed = await SeedArticleAsync(ArticleStatus.Removed, sellerId);
        HttpClient seller = factory.CreateClient();
        seller.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(sellerId, "Buyer", "Seller"));

        HttpResponseMessage response = await seller.PutAsJsonAsync($"/articles/{removed.Id}/price", new { NewPrice = 5m });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.DoesNotContain(factory.EventBus.PublishedOf<PriceChangedEvent>(), e => e.ArticleId == removed.Id);
    }

    [Fact]
    public async Task Removing_an_unknown_article_or_category_returns_not_found()
    {
        HttpClient admin = ClientWithRoles("Admin");

        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/admin/articles/{Guid.NewGuid()}/remove", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.DeleteAsync($"/categories/{Guid.NewGuid()}")).StatusCode);
    }

    [Fact]
    public async Task A_non_admin_cannot_delete_a_category()
    {
        HttpResponseMessage created = await ClientWithRoles("Admin").PostAsJsonAsync("/categories", new { Name = $"Protégée {Guid.NewGuid()}" });
        Category category = (await created.Content.ReadFromJsonAsync<Category>())!;

        HttpResponseMessage response = await ClientWithRoles("Buyer", "Seller").DeleteAsync($"/categories/{category.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        List<Category>? categories = await factory.CreateClient().GetFromJsonAsync<List<Category>>("/categories");
        Assert.Contains(categories!, c => c.Id == category.Id);
    }
}
