using Catalog.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Infrastructure;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    private const string MoneyColumnType = "decimal(10,2)";

    public const string ActiveOrderIndex = "UX_Orders_ArticleId_Active";
    public const string ActiveOfferIndex = "UX_Offers_ArticleId_BuyerId_Active";

    public DbSet<Shop> Shops => Set<Shop>();
    public DbSet<Article> Articles => Set<Article>();
    public DbSet<ArticlePhoto> ArticlePhotos => Set<ArticlePhoto>();
    public DbSet<ArticlePhotoContent> ArticlePhotoContents => Set<ArticlePhotoContent>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<Review> Reviews => Set<Review>();
    public DbSet<DeletedUser> DeletedUsers => Set<DeletedUser>();
    public DbSet<SellerPayoutAccount> SellerPayoutAccounts => Set<SellerPayoutAccount>();

    /// <summary>Ajoute les photos, déjà vérifiées, dans l'ordre d'envoi.</summary>
    public void AddPhotos(Article article, IReadOnlyList<byte[]> photos)
    {
        foreach ((int position, byte[] data) in photos.Index())
        {
            ArticlePhoto photo = new()
            {
                ArticleId = article.Id,
                Position = position,
                ContentType = ArticlePhotoValidator.DetectContentType(data)!,
            };
            // Ajout explicite : un identifiant déjà rempli ferait croire à EF que la photo existe.
            ArticlePhotos.Add(photo);
            // Déjà rattachée par EF si l'article est suivi.
            if (!article.Photos.Contains(photo)) article.Photos.Add(photo);
            ArticlePhotoContents.Add(new ArticlePhotoContent { PhotoId = photo.Id, Data = data });
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Shop>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.Property(s => s.Name).HasMaxLength(128).IsRequired();
            entity.HasMany(s => s.Articles).WithOne().HasForeignKey(a => a.ShopId);
        });

        modelBuilder.Entity<Article>(entity =>
        {
            entity.HasKey(a => a.Id);
            entity.Property(a => a.Title).HasMaxLength(200).IsRequired();
            entity.Property(a => a.Price).HasColumnType(MoneyColumnType);
            entity.Property(a => a.ShippingCost).HasColumnType(MoneyColumnType);
            entity.HasMany(a => a.Photos).WithOne().HasForeignKey(p => p.ArticleId);
        });

        modelBuilder.Entity<ArticlePhoto>(entity =>
        {
            entity.ToTable("ArticlePhotos");
            entity.HasKey(p => p.Id);
            entity.Property(p => p.ContentType).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<ArticlePhotoContent>(entity =>
        {
            entity.ToTable("ArticlePhotoContents");
            entity.HasKey(c => c.PhotoId);
            entity.Property(c => c.Data).IsRequired();
            entity.HasOne<ArticlePhoto>().WithOne().HasForeignKey<ArticlePhotoContent>(c => c.PhotoId);
        });

        modelBuilder.Entity<Category>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.HasIndex(c => c.Name).IsUnique();
            entity.Property(c => c.Name).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<Order>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.HasIndex(o => o.BuyerId);
            entity.HasIndex(o => o.ArticleId);
            // Un article est unique : une seule commande en attente ou payée à la fois, garanti par la base
            // même si deux acheteurs cliquent au même instant.
            entity.HasIndex(o => o.ArticleId, ActiveOrderIndex).IsUnique().HasFilter("[Status] <> N'Cancelled'");
            entity.HasIndex(o => o.CheckoutSessionId);
            entity.Property(o => o.ArticleTitle).HasMaxLength(200).IsRequired();
            entity.Property(o => o.ItemPrice).HasColumnType(MoneyColumnType);
            entity.Property(o => o.ShippingCost).HasColumnType(MoneyColumnType);
            entity.Property(o => o.CheckoutSessionId).HasMaxLength(255);
            entity.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(o => o.CommissionAmount).HasColumnType(MoneyColumnType);
            entity.Property(o => o.PaymentFee).HasColumnType(MoneyColumnType);
            entity.Property(o => o.TransferId).HasMaxLength(64);
            entity.Property(o => o.SellerAccountId).HasMaxLength(64).IsRequired();
            // Montants dérivés des valeurs figées : non persistés.
            entity.Ignore(o => o.TotalAmount);
            entity.Ignore(o => o.SellerAmount);
            entity.Ignore(o => o.TrackingNumber);
        });

        modelBuilder.Entity<Offer>(entity =>
        {
            entity.HasKey(o => o.Id);
            entity.Property(o => o.Amount).HasColumnType(MoneyColumnType);
            entity.Property(o => o.Status).HasConversion<string>().HasMaxLength(16);
            // Une seule offre en cours ou acceptée par acheteur et par article, garanti par la base.
            entity.HasIndex(o => new { o.ArticleId, o.BuyerId }, ActiveOfferIndex).IsUnique().HasFilter("[Status] IN (N'Pending', N'Accepted')");
        });

        modelBuilder.Entity<Review>(entity =>
        {
            entity.HasKey(r => r.Id);
            // Une seule note par personne et par commande, garanti par la base.
            entity.HasIndex(r => new { r.OrderId, r.AuthorId }).IsUnique();
            entity.HasIndex(r => r.SubjectId);
        });

        modelBuilder.Entity<DeletedUser>().HasKey(u => u.UserId);

        modelBuilder.Entity<SellerPayoutAccount>(entity =>
        {
            entity.HasKey(a => a.SellerId);
            entity.Property(a => a.StripeAccountId).HasMaxLength(64).IsRequired();
        });
    }
}
