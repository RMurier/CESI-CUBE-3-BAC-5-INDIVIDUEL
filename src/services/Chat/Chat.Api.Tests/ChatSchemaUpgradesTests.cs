using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Chat.Api.Tests;

/// <summary>
/// Les bases de test sont toujours neuves (EnsureCreated crée tout) : sans ce test, la branche ALTER
/// qui met à niveau une base déjà déployée ne s'exécuterait jamais avant la prod.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ChatSchemaUpgradesTests(ChatApiFactory factory) : IClassFixture<ChatApiFactory>
{
    [Fact]
    public async Task Upgrade_adds_what_is_missing_to_an_existing_database_and_is_idempotent()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ChatDbContext db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE [Messages] DROP COLUMN [DeletedAt]");

        await db.Database.ExecuteSqlRawAsync("ALTER TABLE [Messages] DROP COLUMN [OrderStep]");
        await db.Database.ExecuteSqlRawAsync("DROP TABLE [Conversations]");
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE [Messages] ALTER COLUMN [Content] nvarchar(2000) NOT NULL");

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        int? length = await db.Database.SqlQueryRaw<int?>("SELECT CAST(COL_LENGTH(N'Messages', N'DeletedAt') AS int) AS [Value]").SingleAsync();
        Assert.NotNull(length);
        int contentBytes = await db.Database.SqlQueryRaw<int>("SELECT CAST(COL_LENGTH(N'Messages', N'Content') AS int) AS [Value]").SingleAsync();
        Assert.Equal(8000, contentBytes);
        Assert.Equal(0, await db.Messages.CountAsync(m => m.OrderStep != null && m.Id == Guid.Empty));
        Assert.Equal(0, await db.Messages.CountAsync(m => m.DeletedAt != null && m.Id == Guid.Empty));

        // Écriture puis lecture par EF : la table créée à la main a bien les colonnes du modèle.
        Conversation conversation = new()
        {
            ArticleId = Guid.NewGuid(), BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(), ArticleTitle = "x", BuyerName = "x", ShopName = "x",
        };
        db.Conversations.Add(conversation);
        await db.SaveChangesAsync();
        Assert.Equal(1, await db.Conversations.AsNoTracking().CountAsync(c => c.Id == conversation.Id && c.LastMessageAt == null));
    }
}
