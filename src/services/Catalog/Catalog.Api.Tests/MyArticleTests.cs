using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Catalog.Api.Domain;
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
public sealed class MyArticleTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string Description = "Console testée et fonctionnelle.";
    private readonly Guid _sellerId = Guid.NewGuid();
    private readonly Guid _categoryId = Guid.NewGuid();

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer", "Seller"));
        return client;
    }

    private async Task<Guid> ArticleAsync(ArticleStatus status = ArticleStatus.Published, string title = "Game Boy")
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        if (!await db.Categories.AnyAsync(c => c.Id == _categoryId)) db.Categories.Add(new Category { Id = _categoryId, Name = $"Rétrogaming {_categoryId}" });
        Shop shop = new() { SellerId = _sellerId, Name = "Camille" };
        Article article = new()
        {
            ShopId = shop.Id, Title = title, Description = Description, Price = 100m, ShippingCost = 4.90m, CategoryId = _categoryId,
            Status = status, PublishedAt = status == ArticleStatus.Published ? DateTimeOffset.UtcNow : null,
        };
        db.Shops.Add(shop);
        db.AddPhotos(article, TestPhotos.One);
        db.Articles.Add(article);
        await db.SaveChangesAsync();
        return article.Id;
    }

    private async Task<Guid> OrderAsync(Guid articleId, OrderStatus status)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Order order = new()
        {
            ArticleId = articleId, ArticleTitle = "Game Boy", BuyerId = Guid.NewGuid(), SellerId = _sellerId, ItemPrice = 100m, ShippingCost = 4.90m,
            CommissionAmount = 5m, SellerAccountId = "acct_1", Status = status, CheckoutSessionId = $"cs_{Guid.NewGuid():N}",
        };
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        return order.Id;
    }

    private async Task<T> ReadAsync<T>(Func<CatalogDbContext, Task<T>> read)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        return await read(scope.ServiceProvider.GetRequiredService<CatalogDbContext>());
    }

    private Task<HttpResponseMessage> EditAsync(
        Guid id, string title = "Game Boy", string description = Description, decimal price = 100m, string? size = "small", byte[][]? photos = null, Guid? userId = null) =>
        ClientFor(userId ?? _sellerId).PutAsJsonAsync(
            $"/articles/{id}", new { Title = title, Description = description, Price = price, ParcelSize = size, CategoryId = _categoryId, Photos = photos });

    [Fact]
    public async Task A_new_price_or_parcel_applies_at_once_and_is_announced()
    {
        Guid id = await ArticleAsync();

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(id, price: 80m, size: "large")).StatusCode);

        Article article = await ReadAsync(db => db.Articles.Include(a => a.Photos).SingleAsync(a => a.Id == id));
        Assert.Equal((ArticleStatus.Published, 80m, 14.90m, 1), (article.Status, article.Price, article.ShippingCost, article.Photos.Count));
        Assert.Contains(factory.EventBus.PublishedOf<PriceChangedEvent>(), e => e.ArticleId == id && e.PreviousPrice == 100m && e.NewPrice == 80m);
        Assert.DoesNotContain(factory.EventBus.PublishedOf<ArticleSubmittedEvent>(), e => e.ArticleId == id);
    }

    [Fact]
    public async Task New_content_goes_back_through_the_control_without_announcing_the_article_twice()
    {
        Guid id = await ArticleAsync();
        Guid orderId = await OrderAsync(id, OrderStatus.Pending);

        HttpResponseMessage response = await EditAsync(id, title: "Game Boy Color", price: 90m, photos: [TestPhotos.One[0], TestPhotos.One[0]]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync<Article>())!.Photos.Count);
        Assert.Equal(OrderStatus.Cancelled, await ReadAsync(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync()));
        Assert.Equal(2, await ReadAsync(db => db.ArticlePhotos.CountAsync(p => p.ArticleId == id)));
        Assert.Contains(factory.EventBus.PublishedOf<ArticleSubmittedEvent>(), e => e.ArticleId == id && e.Title == "Game Boy Color");
        // Le titre pas encore contrôlé ne part pas dans les emails.
        Assert.Contains(factory.EventBus.PublishedOf<PriceChangedEvent>(), e => e.ArticleId == id && e.Title == "Game Boy");
        // Le texte pas encore contrôlé n'est lisible que par son vendeur.
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/articles/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(Guid.NewGuid()).GetAsync($"/articles/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(_sellerId).GetAsync($"/articles/{id}")).StatusCode);
        // Un deuxième changement attend le verdict du premier.
        Assert.Equal(HttpStatusCode.Conflict, (await EditAsync(id)).StatusCode);

        ModerationResultConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ModerationResultConsumer>.Instance);
        using IServiceScope scope = factory.Services.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, new ArticleModerationResultEvent(id, true, null, DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal(ArticleStatus.Published, await ReadAsync(db => db.Articles.Where(a => a.Id == id).Select(a => a.Status).SingleAsync()));
        Assert.DoesNotContain(factory.EventBus.PublishedOf<ArticlePublishedEvent>(), e => e.ArticleId == id);
    }

    [Fact]
    public async Task A_rejected_article_can_be_corrected()
    {
        Guid id = await ArticleAsync(ArticleStatus.Rejected);

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(id, price: 50m)).StatusCode);

        Assert.Equal(ArticleStatus.PendingReview, await ReadAsync(db => db.Articles.Where(a => a.Id == id).Select(a => a.Status).SingleAsync()));
    }

    [Fact]
    public async Task A_doubtful_article_can_be_corrected_once_while_it_waits_for_an_administrator()
    {
        Guid id = await ArticleAsync(ArticleStatus.PendingReview);
        await ReadAsync(db => db.Articles.Where(a => a.Id == id).ExecuteUpdateAsync(a => a.SetProperty(x => x.ReviewReason, "Une photo est peut-être choquante.")));

        Assert.Equal(HttpStatusCode.OK, (await EditAsync(id, photos: TestPhotos.One)).StatusCode);

        Assert.Null(await ReadAsync(db => db.Articles.Where(a => a.Id == id).Select(a => a.ReviewReason).SingleAsync()));
        Assert.Contains(factory.EventBus.PublishedOf<ArticleSubmittedEvent>(), e => e.ArticleId == id && e.PhotoIds!.Count == 1);
        Assert.Equal(HttpStatusCode.Conflict, (await EditAsync(id)).StatusCode);
    }

    [Fact]
    public async Task A_bad_new_article_is_refused_and_not_saved()
    {
        await ArticleAsync();
        int before = await ReadAsync(db => db.Articles.CountAsync());

        foreach ((string? title, string? description, decimal price, string expected) in new (string?, string?, decimal, string)[]
        {
            (null, Description, 10m, "titre"), ("   ", Description, 10m, "titre"), (new string('a', 201), Description, 10m, "titre"),
            ("Game Boy", null, 10m, "description"), ("Game Boy", "court     ", 10m, "description"),
            ("Game Boy", new string('a', 4001), 10m, "description"),
            ("Game Boy", Description, 0m, "prix"), ("Game Boy", Description, 50_001m, "prix"), ("Game Boy", Description, 1.005m, "prix"),
        })
        {
            HttpResponseMessage response = await ClientFor(_sellerId).PostAsJsonAsync("/articles", new
            {
                Title = title, Description = description, Price = price, ParcelSize = "small", CategoryId = _categoryId, Photos = TestPhotos.One,
            });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Contains(expected, (await response.Content.ReadFromJsonAsync<Dictionary<string, string>>())!["message"]);
        }

        Assert.Equal(before, await ReadAsync(db => db.Articles.CountAsync()));
    }

    [Fact]
    public async Task Bad_edits_are_refused()
    {
        Guid id = await ArticleAsync();
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(id, title: " ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(id, description: "court")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(id, price: 0m)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(id, price: 50_001m)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(id, size: "géant")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await EditAsync(id, photos: [])).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await EditAsync(id, userId: Guid.NewGuid())).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await EditAsync(await ArticleAsync(ArticleStatus.Sold))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await EditAsync(await ArticleAsync(ArticleStatus.Removed))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor(_sellerId).PutAsJsonAsync($"/articles/{id}/price", new { NewPrice = -1m })).StatusCode);
    }

    [Fact]
    public async Task The_seller_withdraws_an_article_unless_it_is_bought()
    {
        Guid free = await ArticleAsync();
        Guid bought = await ArticleAsync();
        Guid orderId = await OrderAsync(free, OrderStatus.Pending);
        await OrderAsync(bought, OrderStatus.Paid);

        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(Guid.NewGuid()).DeleteAsync($"/articles/{free}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await ClientFor(_sellerId).DeleteAsync($"/articles/{free}")).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await ClientFor(_sellerId).DeleteAsync($"/articles/{bought}")).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(_sellerId).GetAsync($"/articles/{free}")).StatusCode);
        Assert.Equal(OrderStatus.Cancelled, await ReadAsync(db => db.Orders.Where(o => o.Id == orderId).Select(o => o.Status).SingleAsync()));
    }

    [Fact]
    public async Task Recommendations_follow_the_interests_and_skip_my_own_articles()
    {
        string word = $"Métal{Guid.NewGuid():N}";
        Guid byTitle = await ArticleAsync(title: $"Pin's {word}");
        Guid byCategory = await ArticleAsync(title: "Sans rapport");
        await ArticleAsync(ArticleStatus.Sold, $"Vendu {word}");
        HttpClient buyer = ClientFor(Guid.NewGuid());

        List<Article> found = (await buyer.GetFromJsonAsync<List<Article>>($"/articles/recommended?keywords=zzz&keywords={word.Replace('é', 'e').ToLowerInvariant()}"))!;
        Assert.Equal(byTitle, Assert.Single(found).Id);
        Assert.Single(found[0].Photos);
        Assert.Contains((await buyer.GetFromJsonAsync<List<Article>>($"/articles/recommended?keywords={_categoryId}"))!, a => a.Id == byCategory);

        Assert.Empty((await ClientFor(_sellerId).GetFromJsonAsync<List<Article>>($"/articles/recommended?keywords={word}"))!);
        Assert.Empty((await buyer.GetFromJsonAsync<List<Article>>("/articles/recommended"))!);
        Assert.Equal(HttpStatusCode.Unauthorized, (await factory.CreateClient().GetAsync("/articles/recommended")).StatusCode);
    }
}

[Trait("Category", "Unit")]
public sealed class RecommendedArticlesTests
{
    [Fact]
    public void Useless_keywords_are_dropped_and_the_query_runs_on_sql_server()
    {
        using CatalogDbContext db = new(new DbContextOptionsBuilder<CatalogDbContext>().UseSqlServer("Server=aucun").Options);

        string sql = ArticleSearch.Recommended(db, [" vinyle ", "vinyle", "a", "", new string('x', 101)]).ToQueryString();

        Assert.Equal(2, sql.Split("N'vinyle'").Length);
        Assert.Contains("Latin1_General_CI_AI", sql);
    }
}
