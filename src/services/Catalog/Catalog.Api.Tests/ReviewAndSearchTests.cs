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
public sealed class ReviewAndSearchTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private readonly Guid _sellerId = Guid.NewGuid();
    private readonly Guid _buyerId = Guid.NewGuid();

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer"));
        return client;
    }

    private async Task<T> SaveAsync<T>(T entity) where T : class
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        db.Add(entity);
        await db.SaveChangesAsync();
        return entity;
    }

    private Task<Order> OrderAsync(DateTimeOffset? receivedAt) => SaveAsync(new Order
    {
        ArticleId = Guid.NewGuid(), ArticleTitle = "Game Boy", BuyerId = _buyerId, SellerId = _sellerId, ItemPrice = 50m, ShippingCost = 5m,
        CommissionAmount = 2.5m, SellerAccountId = "acct_x", Status = OrderStatus.Paid, PaidAt = DateTimeOffset.UtcNow,
        ShippedAt = DateTimeOffset.UtcNow, ReceivedAt = receivedAt,
    });

    [Fact]
    public async Task Buyer_and_seller_rate_each_other_once_after_the_reception()
    {
        Order order = await OrderAsync(DateTimeOffset.UtcNow);
        HttpClient buyer = ClientFor(_buyerId);
        HttpClient seller = ClientFor(_sellerId);
        string url = $"/orders/{order.Id}/review";
        Assert.Equal(new OrderReviewResponse(null, new Reputation(null, 0)), await buyer.GetFromJsonAsync<OrderReviewResponse>(url));

        Assert.Equal(HttpStatusCode.OK, (await buyer.PostAsJsonAsync(url, new { Rating = 4 })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await buyer.PostAsJsonAsync(url, new { Rating = 1 })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await seller.PostAsJsonAsync(url, new { Rating = 5 })).StatusCode);

        Assert.Equal(new OrderReviewResponse(4, new Reputation(4, 1)), await buyer.GetFromJsonAsync<OrderReviewResponse>(url));
        Assert.Equal(new Reputation(5, 1), await buyer.GetFromJsonAsync<Reputation>("/me/rating"));
    }

    [Fact]
    public async Task A_rating_needs_a_received_parcel_a_valid_value_and_a_party_of_the_order()
    {
        Order shipped = await OrderAsync(receivedAt: null);
        Assert.Equal(HttpStatusCode.Conflict, (await ClientFor(_buyerId).PostAsJsonAsync($"/orders/{shipped.Id}/review", new { Rating = 5 })).StatusCode);

        Order received = await OrderAsync(DateTimeOffset.UtcNow);
        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor(_buyerId).PostAsJsonAsync($"/orders/{received.Id}/review", new { Rating = 6 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(Guid.NewGuid()).PostAsJsonAsync($"/orders/{received.Id}/review", new { Rating = 5 })).StatusCode);
    }

    [Fact]
    public async Task The_catalog_filters_by_words_price_and_category_together()
    {
        // Mot unique : les autres tests partagent la même base.
        string mark = Guid.NewGuid().ToString("N");
        Category category = await SaveAsync(new Category { Name = $"Consoles {mark}"[..40] });
        Shop shop = await SaveAsync(new Shop { SellerId = _sellerId, Name = "Camille" });
        Article Create(string title, decimal price, Guid? categoryId = null) => new()
        {
            ShopId = shop.Id, Title = title, Description = $"Réf {mark}", Price = price, ShippingCost = 5m, CategoryId = categoryId, Status = ArticleStatus.Published,
        };
        await SaveAsync(Create("Manette Électronique", 20m));
        await SaveAsync(Create("Console électronique", 90m, category.Id));
        await SaveAsync(Create("Affiche 100% coton", 10m));
        HttpClient visitor = factory.CreateClient();
        async Task<string[]> Find(string query) =>
            (await visitor.GetFromJsonAsync<List<Article>>($"/articles?{query}"))!.Select(a => a.Title).Order().ToArray();

        Assert.Equal(["Console électronique", "Manette Électronique"], await Find($"q=ELECTRONIQUE%20{mark}"));
        Assert.Equal(["Console électronique"], await Find($"q={mark}&minPrice=50"));
        Assert.Equal(["Affiche 100% coton"], await Find($"q={mark}&maxPrice=10"));
        Assert.Equal(["Console électronique"], await Find($"q={mark}&categoryId={category.Id}"));
        Assert.Equal(["Affiche 100% coton"], await Find($"q={mark}%20100%25")); // % est un caractère comme un autre
        Assert.Empty(await Find($"q={mark}%20introuvable"));
        Assert.Equal(3, (await Find($"q={mark}&minPrice=-5&maxPrice=999999999999")).Length);
    }

    [Fact]
    public async Task Renaming_an_account_renames_its_articles_and_the_seller_shows_a_rating()
    {
        Shop shop = await SaveAsync(new Shop { SellerId = _sellerId, Name = "Ancien" });
        Article article = await SaveAsync(new Article
        {
            ShopId = shop.Id, Title = "Vinyle", Description = "d", Price = 10m, ShippingCost = 5m, Status = ArticleStatus.Published,
        });
        await SaveAsync(new Review { OrderId = Guid.NewGuid(), AuthorId = _buyerId, SubjectId = _sellerId, Rating = 4 });
        await SaveAsync(new Review { OrderId = Guid.NewGuid(), AuthorId = _buyerId, SubjectId = _sellerId, Rating = 5 });
        UserRenamedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<UserRenamedConsumer>.Instance);
        using IServiceScope scope = factory.Services.CreateScope();

        await ConsumerTestHelper.HandleAsync(consumer, new UserRenamedEvent(_sellerId, "Ancien", "Nouveau"), scope.ServiceProvider);

        ArticleSellerResponse seller = (await factory.CreateClient().GetFromJsonAsync<ArticleSellerResponse>($"/articles/{article.Id}/seller"))!;
        Assert.Equal(("Nouveau", new Reputation(4.5, 2)), (seller.ShopName, seller.Reputation));
    }
}
