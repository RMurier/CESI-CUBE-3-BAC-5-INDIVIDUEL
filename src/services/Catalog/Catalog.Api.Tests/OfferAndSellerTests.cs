using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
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
public sealed class OfferAndSellerTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private readonly Guid _sellerId = Guid.NewGuid();
    private readonly Guid _buyerId = Guid.NewGuid();

    private sealed record CreatedOrder(Guid OrderId);

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer", "Seller"));
        return client;
    }

    private async Task<Article> ArticleAsync(ArticleStatus status = ArticleStatus.Published)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Shop shop = new() { SellerId = _sellerId, Name = "Camille" };
        Article article = new() { ShopId = shop.Id, Title = "Game Boy", Description = "d", Price = 100m, ShippingCost = 5m, Status = status };
        db.Shops.Add(shop);
        db.Articles.Add(article);
        await db.SaveChangesAsync();
        return article;
    }

    private static Task<HttpResponseMessage> OfferAsync(HttpClient client, Guid articleId, decimal amount, Guid? buyerId = null) =>
        client.PostAsJsonAsync($"/articles/{articleId}/offers", new { Amount = amount, BuyerId = buyerId });

    private static async Task<OfferResponse?> LatestAsync(HttpClient client, Guid articleId, Guid? buyerId = null) =>
        (await client.GetFromJsonAsync<LatestOfferResponse>($"/articles/{articleId}/offer{(buyerId is null ? "" : $"?buyerId={buyerId}")}"))!.Offer;

    [Fact]
    public async Task The_buyer_offers_the_seller_counters_and_the_accepted_price_is_paid_by_this_buyer_only()
    {
        Article article = await ArticleAsync();
        HttpClient buyer = ClientFor(_buyerId);
        HttpClient seller = ClientFor(_sellerId);
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
        CreatedOrder fullPrice = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;

        Assert.Equal(HttpStatusCode.OK, (await OfferAsync(buyer, article.Id, 60m)).StatusCode);
        OfferResponse seen = (await LatestAsync(seller, article.Id, _buyerId))!;
        Assert.Equal((60m, "Pending", false), (seen.Amount, seen.Status, seen.Mine));
        Assert.Equal(HttpStatusCode.OK, (await OfferAsync(seller, article.Id, 80m, _buyerId)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await seller.PostAsync($"/offers/{seen.Id}/accept", null)).StatusCode); // remplacée

        OfferResponse counter = (await LatestAsync(buyer, article.Id))!;
        Assert.Equal(HttpStatusCode.Conflict, (await seller.PostAsync($"/offers/{counter.Id}/accept", null)).StatusCode); // la sienne
        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(Guid.NewGuid()).PostAsync($"/offers/{counter.Id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await buyer.PostAsync($"/offers/{counter.Id}/accept", null)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await OfferAsync(buyer, article.Id, 50m)).StatusCode);
        // Le paiement commencé au prix fort est fermé dès l'accord, puis refait au prix accepté.
        Assert.Contains("Cancelled", await buyer.GetStringAsync($"/orders/{fullPrice.OrderId}"));
        CreatedOrder agreed = (await (await buyer.PostAsJsonAsync("/orders", new { ArticleId = article.Id })).Content.ReadFromJsonAsync<CreatedOrder>())!;
        Assert.NotEqual(fullPrice.OrderId, agreed.OrderId);
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Order order = await db.Orders.SingleAsync(o => o.Id == agreed.OrderId);
        Assert.Equal((80m, 4m), (order.ItemPrice, order.CommissionAmount));
        Assert.Equal(OrderStatus.Cancelled, (await db.Orders.SingleAsync(o => o.Id == fullPrice.OrderId)).Status);
        Assert.Equal(100m, await OfferEndpoints.PriceForAsync(db, article, Guid.NewGuid(), default));
        Assert.Equal(
            [("Pending", _buyerId), ("Pending", _sellerId), ("Accepted", _buyerId)],
            factory.EventBus.PublishedOf<OfferChangedEvent>().Where(e => e.ArticleId == article.Id).Select(e => (e.Status, e.ActorId)));
    }

    [Fact]
    public async Task Bad_offers_are_refused()
    {
        Article article = await ArticleAsync();
        Article sold = await ArticleAsync(ArticleStatus.Sold);
        HttpClient buyer = ClientFor(_buyerId);

        Assert.Null(await LatestAsync(buyer, article.Id));
        Assert.Equal(HttpStatusCode.BadRequest, (await OfferAsync(buyer, article.Id, 0.5m)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await OfferAsync(buyer, article.Id, 100m)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await OfferAsync(buyer, article.Id, 10.555m)).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await OfferAsync(buyer, sold.Id, 50m)).StatusCode);
        // Le vendeur ne démarche pas quelqu'un qui n'a rien demandé.
        Assert.Equal(HttpStatusCode.BadRequest, (await OfferAsync(ClientFor(_sellerId), article.Id, 50m, _buyerId)).StatusCode);

        await OfferAsync(buyer, article.Id, 50m);
        OfferResponse offer = (await LatestAsync(buyer, article.Id))!;
        Assert.Equal(HttpStatusCode.OK, (await ClientFor(_sellerId).PostAsync($"/offers/{offer.Id}/refuse", null)).StatusCode);
        Assert.Equal("Refused", (await LatestAsync(buyer, article.Id))!.Status);
        Assert.Null(await LatestAsync(ClientFor(Guid.NewGuid()), article.Id, _buyerId)); // un tiers ne voit rien
    }

    [Fact]
    public async Task The_seller_page_shows_articles_on_sale_and_ratings_but_not_what_the_seller_bought()
    {
        Article onSale = await ArticleAsync();
        await ArticleAsync(ArticleStatus.PendingReview);
        using (IServiceScope scope = factory.Services.CreateScope())
        {
            CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
            Order Paid(Guid seller, Guid buyer, string title) => new()
            {
                ArticleId = Guid.NewGuid(), ArticleTitle = title, SellerId = seller, BuyerId = buyer, ItemPrice = 10m, ShippingCost = 5m,
                CommissionAmount = 0.5m, SellerAccountId = "acct_x", Status = OrderStatus.Paid,
            };
            Order sale = Paid(_sellerId, _buyerId, "Vinyle");
            Order purchase = Paid(_buyerId, _sellerId, "Achat privé");
            db.Orders.AddRange(sale, purchase);
            db.Reviews.Add(new Review { OrderId = sale.Id, AuthorId = _buyerId, SubjectId = _sellerId, Rating = 5 });
            db.Reviews.Add(new Review { OrderId = purchase.Id, AuthorId = _buyerId, SubjectId = _sellerId, Rating = 4 });
            await db.SaveChangesAsync();
        }

        SellerResponse page = (await factory.CreateClient().GetFromJsonAsync<SellerResponse>($"/sellers/{_sellerId}"))!;

        Assert.Equal(("Camille", 1, new Reputation(4.5, 2)), (page.Name, page.SoldCount, page.Reputation));
        Assert.Equal(onSale.Id, Assert.Single(page.Articles).Id);
        Assert.Equal([(4, null), (5, "Vinyle")], page.Reviews.OrderBy(r => r.Rating).Select(r => (r.Rating, r.ArticleTitle)));
        Assert.Equal(HttpStatusCode.NotFound, (await factory.CreateClient().GetAsync($"/sellers/{Guid.NewGuid()}")).StatusCode);
    }
}

/// <summary>Base dédiée : ce test efface tout.</summary>
[Trait("Category", "Integration")]
public sealed class DataResetTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    [Fact]
    public async Task Reset_empties_every_table()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Shop shop = new() { SellerId = Guid.NewGuid(), Name = "Camille" };
        ArticlePhoto photo = new() { Position = 0, ContentType = "image/png" };
        db.Shops.Add(shop);
        db.Articles.Add(new Article { ShopId = shop.Id, Title = "t", Description = "d", Price = 10m, ShippingCost = 5m, Photos = [photo] });
        db.ArticlePhotoContents.Add(new ArticlePhotoContent { PhotoId = photo.Id, Data = TestPhotos.Png });
        db.Categories.Add(new Category { Name = "Jeux" });
        db.Offers.Add(new Offer { ArticleId = Guid.NewGuid(), BuyerId = Guid.NewGuid(), SellerId = shop.SellerId, AuthorId = shop.SellerId, Amount = 5m });
        await db.SaveChangesAsync();
        DataResetConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DataResetConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(consumer, new DataResetRequestedEvent(Guid.NewGuid(), DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal(0, await db.Shops.CountAsync() + await db.Articles.CountAsync() + await db.Categories.CountAsync()
            + await db.ArticlePhotoContents.CountAsync() + await db.Offers.CountAsync());
    }
}
