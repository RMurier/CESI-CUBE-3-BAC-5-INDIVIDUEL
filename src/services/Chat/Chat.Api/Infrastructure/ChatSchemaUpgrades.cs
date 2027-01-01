using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure;

/// <summary>
/// EnsureCreated ne fait rien quand la base existe déjà : la colonne DeletedAt (modération du chat)
/// et la table Conversations, ajoutées après le premier déploiement, n'y seraient jamais créées. Rattrapage idempotent en attendant
/// de vraies migrations EF Core (dette assumée, cf. README section 11).
/// </summary>
public static class ChatSchemaUpgrades
{
    public static async Task EnsureCreatedAndUpToDateAsync(this ChatDbContext db)
    {
        bool created = await db.Database.EnsureCreatedAsync();
        if (created) return;

        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'Messages', N'DeletedAt') IS NULL
            BEGIN
                ALTER TABLE [Messages] ADD [DeletedAt] datetimeoffset NULL;
            END
            """);

        await db.Database.ExecuteSqlRawAsync("""
            SET XACT_ABORT ON;
            IF OBJECT_ID(N'Conversations') IS NULL
            BEGIN
                BEGIN TRANSACTION;
                CREATE TABLE [Conversations] (
                    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_Conversations] PRIMARY KEY,
                    [ArticleId] uniqueidentifier NOT NULL,
                    [BuyerId] uniqueidentifier NOT NULL,
                    [SellerId] uniqueidentifier NOT NULL,
                    [ArticleTitle] nvarchar(max) NOT NULL,
                    [BuyerName] nvarchar(max) NOT NULL,
                    [ShopName] nvarchar(max) NOT NULL,
                    [CreatedAt] datetimeoffset NOT NULL,
                    [LastMessageAt] datetimeoffset NULL,
                    [BuyerReadAt] datetimeoffset NOT NULL,
                    [SellerReadAt] datetimeoffset NOT NULL
                );
                CREATE UNIQUE INDEX [IX_Conversations_ArticleId_BuyerId] ON [Conversations] ([ArticleId], [BuyerId]);
                CREATE INDEX [IX_Conversations_BuyerId] ON [Conversations] ([BuyerId]);
                CREATE INDEX [IX_Conversations_SellerId] ON [Conversations] ([SellerId]);
                COMMIT;
            END
            """);

        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'Messages', N'OrderStep') IS NULL ALTER TABLE [Messages] ADD [OrderStep] nvarchar(16) NULL;
            IF COL_LENGTH(N'Conversations', N'OrderId') IS NULL ALTER TABLE [Conversations] ADD [OrderId] uniqueidentifier NULL;
            IF COL_LENGTH(N'Conversations', N'OrderStep') IS NULL ALTER TABLE [Conversations] ADD [OrderStep] nvarchar(16) NULL;
            """);

        // Le masquage peut allonger un message : 1000 caractères saisis en donnent jusqu'à environ 2300.
        // COL_LENGTH compte en octets, deux par caractère.
        await db.Database.ExecuteSqlRawAsync("""
            IF COL_LENGTH(N'Messages', N'Content') < 8000
            BEGIN
                ALTER TABLE [Messages] ALTER COLUMN [Content] nvarchar(4000) NOT NULL;
            END
            """);
    }
}
