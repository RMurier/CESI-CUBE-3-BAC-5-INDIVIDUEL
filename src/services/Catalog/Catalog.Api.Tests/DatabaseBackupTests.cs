using System.IO.Compression;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Collector.Backup;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace Catalog.Api.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseBackupTests(CatalogApiFactory factory) : DatabaseBackupTestsBase<Program, CatalogDbContext>(factory), IClassFixture<CatalogApiFactory>
{
    private static readonly byte[] Photo = [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x80, 0x7F];

    protected override object[] SampleRows()
    {
        Guid sellerId = Guid.NewGuid();
        Guid buyerId = Guid.NewGuid();
        Shop shop = new() { SellerId = sellerId, Name = "Boutique" };
        Article article = new() { ShopId = shop.Id, Title = "Montre", Description = "x", Price = 10.50m, ShippingCost = 0m };
        ArticlePhoto photo = new() { ArticleId = article.Id, Position = 0, ContentType = "image/jpeg" };
        Order order = new()
        {
            ArticleId = article.Id, ArticleTitle = "Montre", BuyerId = buyerId, SellerId = sellerId,
            ItemPrice = 10.50m, ShippingCost = 0m, CommissionAmount = 0.53m, SellerAccountId = "acct_test",
        };
        return
        [
            shop, article, photo, order,
            new ArticlePhotoContent { PhotoId = photo.Id, Data = Photo },
            new Category { Name = $"Montres {Guid.NewGuid():N}" },
            new Offer { ArticleId = article.Id, BuyerId = buyerId, SellerId = sellerId, AuthorId = buyerId, Amount = 9.99m },
            new Review { OrderId = order.Id, AuthorId = buyerId, SubjectId = sellerId, Rating = 5 },
            new DeletedUser { UserId = Guid.NewGuid() },
            new SellerPayoutAccount { SellerId = sellerId, StripeAccountId = "acct_test" },
        ];
    }

    private static async Task<Article> SaveArticleAsync(CatalogDbContext db)
    {
        Shop shop = new() { SellerId = Guid.NewGuid(), Name = "Boutique" };
        Article article = new()
        {
            ShopId = shop.Id, Title = "Épée « rare » 🗡", Description = "Ligne 1\nLigne 2", Price = 1234.56m, ShippingCost = 4.90m,
        };
        db.Shops.Add(shop);
        db.Articles.Add(article);
        db.AddPhotos(article, [Photo]);
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return article;
    }

    [Fact]
    public async Task A_restored_copy_brings_back_the_data_of_that_moment_photos_included()
    {
        await using CatalogDbContext db = await ServiceAccountContextAsync();
        Article saved = await SaveArticleAsync(db);
        using MemoryStream copy = await DownloadBackupAsync();
        await db.ArticlePhotoContents.ExecuteDeleteAsync();
        await db.Articles.ExecuteUpdateAsync(a => a.SetProperty(x => x.Title, "abîmé"));
        Article addedLater = await SaveArticleAsync(db);

        await DatabaseRestore.RunAsync(db, copy, CancellationToken.None);

        Article restored = await db.Articles.AsNoTracking().Include(a => a.Photos).SingleAsync(a => a.Id == saved.Id);
        Assert.Equal(
            (saved.Title, saved.Description, saved.Price, saved.ShippingCost, saved.SubmittedAt, saved.PublishedAt),
            (restored.Title, restored.Description, restored.Price, restored.ShippingCost, restored.SubmittedAt, restored.PublishedAt));
        ArticlePhoto photo = Assert.Single(restored.Photos);
        Assert.Equal(Photo, (await db.ArticlePhotoContents.AsNoTracking().SingleAsync(c => c.PhotoId == photo.Id)).Data);
        Assert.False(await db.Articles.AnyAsync(a => a.Id == addedLater.Id));
    }

    [Theory]
    [InlineData("""{"Database":"ChatDbContext","CreatedAt":"2027-01-02T00:00:00+00:00","Tables":[]}""", "ChatDbContext")]
    [InlineData("""{"Database":"CatalogDbContext","CreatedAt":"2027-01-02T00:00:00+00:00","Tables":[{"Name":"dbo.Articles","Columns":["Id"],"Rows":3}]}""", "dbo.Articles.jsonl")]
    [InlineData(null, "manifeste")]
    public async Task A_copy_that_is_incomplete_or_from_another_service_changes_nothing(string? manifest, string expectedReason)
    {
        await using CatalogDbContext db = await ServiceAccountContextAsync();
        Article article = await SaveArticleAsync(db);
        using MemoryStream copy = new();
        using (ZipArchive archive = new(copy, ZipArchiveMode.Create, leaveOpen: true))
        {
            using StreamWriter entry = new(archive.CreateEntry(manifest is null ? "autre.txt" : "manifest.json").Open());
            entry.Write(manifest ?? "vide");
        }
        copy.Position = 0;

        InvalidDataException error = await Assert.ThrowsAsync<InvalidDataException>(() => DatabaseRestore.RunAsync(db, copy, CancellationToken.None));

        Assert.Contains(expectedReason, error.Message);
        Assert.True(await db.Articles.AnyAsync(a => a.Id == article.Id));
    }
}
