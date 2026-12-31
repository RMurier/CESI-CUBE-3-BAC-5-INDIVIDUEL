using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Integration")]
public sealed class ArticlePhotoEndpointsTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private async Task<HttpResponseMessage> SubmitAsync(byte[][] photos)
    {
        HttpClient seller = factory.CreateClient();
        seller.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(Guid.NewGuid(), "Buyer", "Seller"));
        Shop shop = (await (await seller.PostAsJsonAsync("/shops", new { Name = "Boutique" })).Content.ReadFromJsonAsync<Shop>())!;

        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Category category = new() { Name = $"Catégorie {Guid.NewGuid()}" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        return await seller.PostAsJsonAsync($"/shops/{shop.Id}/articles", new
        {
            Title = "Figurine",
            Description = "Figurine en très bon état.",
            Price = 40m,
            ParcelSize = "medium",
            CategoryId = category.Id,
            Photos = photos,
        });
    }

    private async Task<Article> CreatedAsync(byte[][] photos)
    {
        HttpResponseMessage response = await SubmitAsync(photos);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Article>())!;
    }

    private async Task SetStatusAsync(Guid articleId, ArticleStatus status)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await db.Articles.Where(a => a.Id == articleId).ExecuteUpdateAsync(s => s.SetProperty(a => a.Status, status));
    }

    [Fact]
    public async Task Submitted_photos_are_listed_in_order_and_served_with_their_real_type()
    {
        Article created = await CreatedAsync([TestPhotos.Png, TestPhotos.Jpeg]);
        await SetStatusAsync(created.Id, ArticleStatus.Published);
        HttpClient visitor = factory.CreateClient();

        Article article = (await visitor.GetFromJsonAsync<List<Article>>("/articles"))!.Single(a => a.Id == created.Id);
        Assert.Equal(["image/png", "image/jpeg"], article.Photos.Select(p => p.ContentType));

        HttpResponseMessage photo = await visitor.GetAsync($"/articles/{article.Id}/photos/{article.Photos[1].Id}");
        Assert.Equal("image/jpeg", photo.Content.Headers.ContentType!.MediaType);
        Assert.Equal("nosniff", photo.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal(TestPhotos.Jpeg, await photo.Content.ReadAsByteArrayAsync());
    }

    [Fact]
    public async Task An_article_without_a_photo_is_refused_by_the_api() =>
        Assert.Equal(HttpStatusCode.BadRequest, (await SubmitAsync([])).StatusCode);

    [Theory]
    [InlineData(ArticleStatus.PendingReview)]
    [InlineData(ArticleStatus.Rejected)]
    [InlineData(ArticleStatus.Removed)]
    public async Task Photos_of_an_article_that_is_not_approved_are_not_served(ArticleStatus status)
    {
        Article article = await CreatedAsync(TestPhotos.One);
        await SetStatusAsync(article.Id, status);

        HttpResponseMessage photo = await factory.CreateClient().GetAsync($"/articles/{article.Id}/photos/{article.Photos[0].Id}");

        Assert.Equal(HttpStatusCode.NotFound, photo.StatusCode);
    }

    [Fact]
    public async Task A_photo_is_not_served_under_another_article()
    {
        Article first = await CreatedAsync(TestPhotos.One);
        Article second = await CreatedAsync(TestPhotos.One);
        await SetStatusAsync(first.Id, ArticleStatus.Published);
        await SetStatusAsync(second.Id, ArticleStatus.Published);

        HttpResponseMessage photo = await factory.CreateClient().GetAsync($"/articles/{second.Id}/photos/{first.Photos[0].Id}");

        Assert.Equal(HttpStatusCode.NotFound, photo.StatusCode);
    }
}

/// <summary>Base dédiée : ce test supprime des tables.</summary>
[Trait("Category", "Integration")]
public sealed class CatalogSchemaUpgradesTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    [Fact]
    public async Task Upgrade_adds_the_photo_tables_to_an_existing_database_and_is_idempotent()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE [ArticlePhotoContents]; DROP TABLE [ArticlePhotos]; DROP TABLE [Reviews]; DROP TABLE [Offers]; DROP TABLE [DeletedUsers];");

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        db.Reviews.Add(new Review { OrderId = Guid.NewGuid(), AuthorId = Guid.NewGuid(), SubjectId = Guid.NewGuid(), Rating = 5 });
        db.Offers.Add(new Offer { ArticleId = Guid.NewGuid(), BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(), AuthorId = Guid.NewGuid(), Amount = 5m });
        db.DeletedUsers.Add(new DeletedUser { UserId = Guid.NewGuid() });
        Shop shop = new() { SellerId = Guid.NewGuid(), Name = "Boutique" };
        ArticlePhoto photo = new() { Position = 0, ContentType = "image/png" };
        db.Shops.Add(shop);
        db.Articles.Add(new Article
        {
            ShopId = shop.Id, Title = "Figurine", Description = "Figurine en très bon état.", Price = 1m, ShippingCost = 0m, Photos = [photo],
        });
        db.ArticlePhotoContents.Add(new ArticlePhotoContent { PhotoId = photo.Id, Data = TestPhotos.Png });
        await db.SaveChangesAsync();
        Assert.Equal(TestPhotos.Png, (await db.ArticlePhotoContents.AsNoTracking().SingleAsync(c => c.PhotoId == photo.Id)).Data);
    }

    [Fact]
    public async Task Upgrade_keeps_a_single_active_order_per_article_before_enforcing_it()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        await db.Database.ExecuteSqlRawAsync("DROP INDEX [UX_Orders_ArticleId_Active] ON [Orders];");
        Guid articleId = Guid.NewGuid();
        Order older = PendingOrder(articleId, DateTimeOffset.UtcNow.AddHours(-1));
        Order newer = PendingOrder(articleId, DateTimeOffset.UtcNow);
        db.Orders.AddRange(older, newer);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        Assert.Equal(OrderStatus.Cancelled, (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == older.Id)).Status);
        Assert.Equal(OrderStatus.Pending, (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == newer.Id)).Status);
        db.Orders.Add(PendingOrder(articleId, DateTimeOffset.UtcNow));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Orders_paid_before_the_reception_step_are_never_transferred_again()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Order order = PendingOrder(Guid.NewGuid(), DateTimeOffset.UtcNow);
        db.Orders.Add(order);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE [Orders] DROP COLUMN [ShippedAt], [ReceivedAt], [TransferId], [PaymentFee];");

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        Assert.Equal(Order.TransferredAtPayment, (await db.Orders.AsNoTracking().SingleAsync(o => o.Id == order.Id)).TransferId);
    }

    private static Order PendingOrder(Guid articleId, DateTimeOffset createdAt) => new()
    {
        ArticleId = articleId, ArticleTitle = "Figurine", BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(),
        ItemPrice = 10m, ShippingCost = 0m, CommissionAmount = 0.50m, SellerAccountId = "acct_x", CreatedAt = createdAt,
    };
}
