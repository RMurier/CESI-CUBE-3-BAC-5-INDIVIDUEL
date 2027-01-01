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

/// <summary>Vente sans boutique visible, export des données et suppression du compte.</summary>
[Trait("Category", "Integration")]
public sealed class PersonalDataTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private readonly Guid _userId = Guid.NewGuid();

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer", "Seller"));
        return client;
    }

    private async Task<Article> SellAsync(HttpClient seller, string title)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Category category = new() { Name = $"Catégorie {Guid.NewGuid()}" };
        db.Categories.Add(category);
        await db.SaveChangesAsync();
        HttpResponseMessage response = await seller.PostAsJsonAsync("/articles", new
        {
            Title = title, Description = "Objet testé et fonctionnel.", Price = 20m, ParcelSize = "small", CategoryId = category.Id, Photos = TestPhotos.One,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Article>())!;
    }

    private async Task SeedOrderAsync(Guid buyerId, Guid sellerId, OrderStatus status, string? transferId = null)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        db.Orders.Add(new Order
        {
            ArticleId = Guid.NewGuid(), ArticleTitle = "Game Boy", BuyerId = buyerId, SellerId = sellerId, ItemPrice = 90m,
            ShippingCost = 10m, CommissionAmount = 5m, SellerAccountId = "acct_x", Status = status, PaidAt = DateTimeOffset.UtcNow, TransferId = transferId,
        });
        await db.SaveChangesAsync();
    }

    private static async Task<IReadOnlyList<string>> BlockersAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<DeletionBlockersResponse>("/me/deletion-blockers"))!.Reasons;

    [Fact]
    public async Task A_seller_publishes_without_creating_a_shop_and_finds_only_their_own_articles()
    {
        HttpClient seller = ClientFor(_userId);
        Article first = await SellAsync(seller, "Console");
        Article second = await SellAsync(seller, "Manette");
        await SellAsync(ClientFor(Guid.NewGuid()), "Article d'un autre");

        Assert.Equal(first.ShopId, second.ShopId);
        Assert.Contains(factory.EventBus.PublishedOf<ArticleSubmittedEvent>(), e => e.ArticleId == first.Id && e.SellerId == _userId);
        List<Article> mine = (await seller.GetFromJsonAsync<List<Article>>("/articles/mine"))!;
        Assert.Equal(["Manette", "Console"], mine.Select(a => a.Title));
    }

    [Fact]
    public async Task Exported_data_contain_ones_articles_and_orders_only()
    {
        HttpClient seller = ClientFor(_userId);
        await SellAsync(seller, "Console");
        await SeedOrderAsync(buyerId: _userId, sellerId: Guid.NewGuid(), OrderStatus.Paid);

        string mine = await seller.GetStringAsync("/me/data");
        string others = await ClientFor(Guid.NewGuid()).GetStringAsync("/me/data");

        Assert.Contains("Console", mine);
        Assert.Contains("Game Boy", mine);
        Assert.DoesNotContain("Console", others);
        Assert.DoesNotContain("Game Boy", others);
    }

    [Fact]
    public async Task An_unfinished_order_or_money_in_the_wallet_blocks_the_deletion()
    {
        Guid sellerId = Guid.NewGuid();
        Assert.Empty(await BlockersAsync(ClientFor(_userId)));

        await SeedOrderAsync(buyerId: _userId, sellerId, OrderStatus.Paid);
        HttpClient seller = ClientFor(sellerId);
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });

        Assert.Equal(["un achat n'est pas encore reçu"], await BlockersAsync(ClientFor(_userId)));
        Assert.Contains("une vente n'est pas terminée", await BlockersAsync(seller));
    }

    [Fact]
    public async Task A_buyer_paying_right_now_blocks_the_deletion_of_the_sellers_account()
    {
        await SeedOrderAsync(buyerId: Guid.NewGuid(), sellerId: _userId, OrderStatus.Pending);

        Assert.Equal(["un paiement est en cours"], await BlockersAsync(ClientFor(_userId)));
    }

    [Fact]
    public async Task A_payment_received_during_the_deletion_keeps_the_payment_account_open()
    {
        HttpClient seller = ClientFor(_userId);
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
        await SeedOrderAsync(buyerId: Guid.NewGuid(), sellerId: _userId, OrderStatus.Paid);

        await DeleteAccountAsync();

        Assert.DoesNotContain($"acct_test_{_userId:N}", factory.Payments.DeletedAccounts);
    }

    private async Task DeleteAccountAsync()
    {
        UserDeletedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<UserDeletedConsumer>.Instance);
        using IServiceScope scope = factory.Services.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, new UserDeletedEvent(_userId, DateTimeOffset.UtcNow), scope.ServiceProvider);
    }

    [Fact]
    public async Task Deleting_an_account_erases_its_articles_photos_name_and_payment_account_but_keeps_its_orders()
    {
        HttpClient seller = ClientFor(_userId);
        Article article = await SellAsync(seller, "Console");
        await seller.PutAsJsonAsync("/seller/payout-account", new { AccountToken = "ct_1", BankAccountToken = "btok_1" });
        await SeedOrderAsync(buyerId: Guid.NewGuid(), sellerId: _userId, OrderStatus.Paid, transferId: "tr_1");
        await SeedOrderAsync(buyerId: _userId, sellerId: Guid.NewGuid(), OrderStatus.Pending);

        await DeleteAccountAsync();
        await DeleteAccountAsync();

        using IServiceScope scope = factory.Services.CreateScope();
        CatalogDbContext db = scope.ServiceProvider.GetRequiredService<CatalogDbContext>();
        Article erased = await db.Articles.Include(a => a.Photos).SingleAsync(a => a.Id == article.Id);
        Assert.Equal((ArticleStatus.Removed, "Article supprimé", "", 0), (erased.Status, erased.Title, erased.Description, erased.Photos.Count));
        Assert.False(await db.ArticlePhotoContents.AnyAsync(c => c.PhotoId == article.Photos[0].Id));
        Assert.Equal(UserDeletedConsumer.DeletedName, (await db.Shops.SingleAsync(s => s.SellerId == _userId)).Name);
        Assert.False(await db.SellerPayoutAccounts.AnyAsync(a => a.SellerId == _userId));
        Assert.Contains($"acct_test_{_userId:N}", factory.Payments.DeletedAccounts);
        Assert.True(await db.Orders.AnyAsync(o => o.SellerId == _userId));
        Assert.Equal(OrderStatus.Cancelled, (await db.Orders.SingleAsync(o => o.BuyerId == _userId)).Status);
        // Le jeton du compte supprimé est encore valable, mais ne permet plus de vendre.
        Assert.Equal(HttpStatusCode.Forbidden, (await seller.PostAsJsonAsync("/shops", new { Name = "Retour" })).StatusCode);
    }
}
