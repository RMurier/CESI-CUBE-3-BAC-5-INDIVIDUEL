using Microsoft.EntityFrameworkCore;
using Notification.Api.Domain;

namespace Notification.Api.Infrastructure;

public sealed class NotificationDbContext(DbContextOptions<NotificationDbContext> options) : DbContext(options)
{
    public DbSet<InterestSubscription> Subscriptions => Set<InterestSubscription>();
    public DbSet<UserNotification> Notifications => Set<UserNotification>();

    public DbSet<NotificationPreference> Preferences => Set<NotificationPreference>();
    public DbSet<PendingDigestItem> PendingDigestItems => Set<PendingDigestItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<InterestSubscription>(entity =>
        {
            entity.HasKey(s => s.Id);
            entity.HasIndex(s => s.UserId);
            entity.Property(s => s.Keyword).HasMaxLength(100).IsRequired();
        });

        modelBuilder.Entity<UserNotification>(entity =>
        {
            entity.HasKey(n => n.Id);
            entity.HasIndex(n => n.UserId);
            entity.Property(n => n.Link).HasMaxLength(200);
        });

        modelBuilder.Entity<NotificationPreference>(entity =>
        {
            entity.HasKey(p => p.UserId);
            entity.Property(p => p.InterestsEmail).HasConversion<string>().HasMaxLength(16);
            entity.Property(p => p.OffersEmail).HasConversion<string>().HasMaxLength(16);
        });

        modelBuilder.Entity<PendingDigestItem>(entity =>
        {
            entity.HasKey(i => i.Id);
            entity.HasIndex(i => i.UserId);
            entity.Property(i => i.Topic).HasConversion<string>().HasMaxLength(16);
            entity.Property(i => i.Link).HasMaxLength(200);
        });
    }
}
