using Chat.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure;

public sealed class ChatDbContext(DbContextOptions<ChatDbContext> options) : DbContext(options)
{
    public DbSet<ChatMessage> Messages => Set<ChatMessage>();
    public DbSet<Conversation> Conversations => Set<Conversation>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.HasKey(m => m.Id);
            entity.HasIndex(m => m.ConversationId);
            entity.Property(m => m.OrderStep).HasMaxLength(16);
            entity.Property(m => m.Content).HasMaxLength(4000).IsRequired();
        });

        modelBuilder.Entity<Conversation>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.OrderStep).HasMaxLength(16);
            entity.HasIndex(c => new { c.ArticleId, c.BuyerId }).IsUnique();
            entity.HasIndex(c => c.BuyerId);
            entity.HasIndex(c => c.SellerId);
        });
    }
}
