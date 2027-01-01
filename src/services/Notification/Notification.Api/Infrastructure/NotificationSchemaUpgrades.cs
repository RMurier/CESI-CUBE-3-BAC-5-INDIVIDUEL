using Microsoft.EntityFrameworkCore;

namespace Notification.Api.Infrastructure;

/// <summary>EnsureCreated ne fait rien sur une base existante : ce rattrapage idempotent y ajoute les nouveautés.</summary>
public static class NotificationSchemaUpgrades
{
    public static async Task EnsureCreatedAndUpToDateAsync(this NotificationDbContext db)
    {
        bool created = await db.Database.EnsureCreatedAsync();
        if (!created) await db.Database.ExecuteSqlRawAsync(Upgrades);
    }

    public const string Upgrades = """
        IF COL_LENGTH(N'Notifications', N'Link') IS NULL
        BEGIN
            ALTER TABLE [Notifications] ADD [Link] nvarchar(200) NULL;
        END

        IF OBJECT_ID(N'[Preferences]', N'U') IS NULL
        BEGIN
            CREATE TABLE [Preferences] (
                [UserId] uniqueidentifier NOT NULL CONSTRAINT [PK_Preferences] PRIMARY KEY,
                [InterestsOnSite] bit NOT NULL,
                [InterestsEmail] nvarchar(16) NOT NULL,
                [OffersOnSite] bit NOT NULL,
                [OffersEmail] nvarchar(16) NOT NULL
            );
        END

        IF OBJECT_ID(N'[PendingDigestItems]', N'U') IS NULL
        BEGIN
            CREATE TABLE [PendingDigestItems] (
                [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_PendingDigestItems] PRIMARY KEY,
                [UserId] uniqueidentifier NOT NULL,
                [Topic] nvarchar(16) NOT NULL,
                [Message] nvarchar(max) NOT NULL,
                [Link] nvarchar(200) NOT NULL,
                [CreatedAt] datetimeoffset NOT NULL,
                [AttemptedAt] datetimeoffset NULL
            );
            CREATE INDEX [IX_PendingDigestItems_UserId] ON [PendingDigestItems] ([UserId]);
        END
        """;
}
