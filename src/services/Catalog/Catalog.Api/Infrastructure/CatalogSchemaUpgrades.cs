using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Infrastructure;

/// <summary>
/// EnsureCreated ne fait rien quand la base existe déjà : une table ajoutée après le premier
/// déploiement (ici Orders et SellerPayoutAccounts) n'y serait jamais créée. Ce rattrapage idempotent comble le trou en
/// attendant de vraies migrations EF Core (dette assumée, cf. README section 11).
/// </summary>
public static class CatalogSchemaUpgrades
{
    public static async Task EnsureCreatedAndUpToDateAsync(this CatalogDbContext db)
    {
        var created = await db.Database.EnsureCreatedAsync();
        if (created) return;

        await db.Database.ExecuteSqlRawAsync("""
            IF OBJECT_ID(N'[Orders]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Orders] (
                    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_Orders] PRIMARY KEY,
                    [ArticleId] uniqueidentifier NOT NULL,
                    [ArticleTitle] nvarchar(200) NOT NULL,
                    [BuyerId] uniqueidentifier NOT NULL,
                    [SellerId] uniqueidentifier NOT NULL,
                    [ItemPrice] decimal(10,2) NOT NULL,
                    [ShippingCost] decimal(10,2) NOT NULL,
                    [CommissionAmount] decimal(10,2) NOT NULL,
                    [SellerAccountId] nvarchar(64) NOT NULL,
                    [Status] nvarchar(16) NOT NULL,
                    [CheckoutSessionId] nvarchar(255) NULL,
                    [CreatedAt] datetimeoffset NOT NULL,
                    [PaidAt] datetimeoffset NULL
                );
                CREATE INDEX [IX_Orders_BuyerId] ON [Orders] ([BuyerId]);
                CREATE INDEX [IX_Orders_ArticleId] ON [Orders] ([ArticleId]);
                CREATE INDEX [IX_Orders_CheckoutSessionId] ON [Orders] ([CheckoutSessionId]);
            END

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UX_Orders_ArticleId_Active' AND [object_id] = OBJECT_ID(N'[Orders]'))
            BEGIN
                -- Doublons d'avant l'index : on garde la commande payée, sinon la plus récente.
                UPDATE o SET [Status] = N'Cancelled'
                FROM [Orders] o
                WHERE o.[Status] = N'Pending' AND EXISTS (
                    SELECT 1 FROM [Orders] a
                    WHERE a.[ArticleId] = o.[ArticleId] AND a.[Id] <> o.[Id]
                        AND (a.[Status] = N'Paid' OR (a.[Status] = N'Pending'
                            AND (a.[CreatedAt] > o.[CreatedAt] OR (a.[CreatedAt] = o.[CreatedAt] AND a.[Id] > o.[Id])))));

                -- Deux ventes déjà payées du même article : cas à traiter à la main, ne pas bloquer le démarrage.
                IF NOT EXISTS (SELECT 1 FROM [Orders] WHERE [Status] <> N'Cancelled' GROUP BY [ArticleId] HAVING COUNT(*) > 1)
                    CREATE UNIQUE INDEX [UX_Orders_ArticleId_Active] ON [Orders] ([ArticleId]) WHERE [Status] <> N'Cancelled';
            END

            IF COL_LENGTH(N'Orders', N'TransferId') IS NULL
            BEGIN
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;
                ALTER TABLE [Orders] ADD [ShippedAt] datetimeoffset NULL, [ReceivedAt] datetimeoffset NULL, [TransferId] nvarchar(64) NULL;
                -- Ces commandes sont versées au vendeur dès le paiement : ne pas les verser une seconde fois à la réception.
                -- EXEC : la colonne n'existe pas encore quand SQL Server compile ce lot.
                EXEC(N'UPDATE [Orders] SET [TransferId] = N''at_payment'' WHERE [Status] <> N''Cancelled''');
                COMMIT;
            END

            IF COL_LENGTH(N'Orders', N'PaymentFee') IS NULL
            BEGIN
                ALTER TABLE [Orders] ADD [PaymentFee] decimal(10,2) NULL;
            END

            IF OBJECT_ID(N'[SellerPayoutAccounts]', N'U') IS NULL
            BEGIN
                CREATE TABLE [SellerPayoutAccounts] (
                    [SellerId] uniqueidentifier NOT NULL CONSTRAINT [PK_SellerPayoutAccounts] PRIMARY KEY,
                    [StripeAccountId] nvarchar(64) NOT NULL,
                    [Ready] bit NOT NULL,
                    [CreatedAt] datetimeoffset NOT NULL
                );
            END

            IF OBJECT_ID(N'[DeletedUsers]', N'U') IS NULL
            BEGIN
                CREATE TABLE [DeletedUsers] (
                    [UserId] uniqueidentifier NOT NULL CONSTRAINT [PK_DeletedUsers] PRIMARY KEY,
                    [DeletedAt] datetimeoffset NOT NULL
                );
            END

            IF OBJECT_ID(N'[Reviews]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Reviews] (
                    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_Reviews] PRIMARY KEY,
                    [OrderId] uniqueidentifier NOT NULL,
                    [AuthorId] uniqueidentifier NOT NULL,
                    [SubjectId] uniqueidentifier NOT NULL,
                    [Rating] int NOT NULL,
                    [CreatedAt] datetimeoffset NOT NULL
                );
                CREATE UNIQUE INDEX [IX_Reviews_OrderId_AuthorId] ON [Reviews] ([OrderId], [AuthorId]);
                CREATE INDEX [IX_Reviews_SubjectId] ON [Reviews] ([SubjectId]);
            END

            IF OBJECT_ID(N'[Categories]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Categories] (
                    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_Categories] PRIMARY KEY,
                    [Name] nvarchar(64) NOT NULL,
                    [CreatedAt] datetimeoffset NOT NULL
                );
                CREATE UNIQUE INDEX [IX_Categories_Name] ON [Categories] ([Name]);
            END

            IF COL_LENGTH(N'Articles', N'CategoryId') IS NULL
            BEGIN
                ALTER TABLE [Articles] ADD [CategoryId] uniqueidentifier NULL;
            END

            IF COL_LENGTH(N'Articles', N'ReviewReason') IS NULL
            BEGIN
                ALTER TABLE [Articles] ADD [ReviewReason] nvarchar(max) NULL;
            END

            IF OBJECT_ID(N'[ArticlePhotos]', N'U') IS NULL
            BEGIN
                CREATE TABLE [ArticlePhotos] (
                    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_ArticlePhotos] PRIMARY KEY,
                    [ArticleId] uniqueidentifier NOT NULL
                        CONSTRAINT [FK_ArticlePhotos_Articles_ArticleId] REFERENCES [Articles] ([Id]) ON DELETE CASCADE,
                    [Position] int NOT NULL,
                    [ContentType] nvarchar(32) NOT NULL
                );
                CREATE INDEX [IX_ArticlePhotos_ArticleId] ON [ArticlePhotos] ([ArticleId]);
            END

            IF OBJECT_ID(N'[ArticlePhotoContents]', N'U') IS NULL
            BEGIN
                CREATE TABLE [ArticlePhotoContents] (
                    [PhotoId] uniqueidentifier NOT NULL CONSTRAINT [PK_ArticlePhotoContents] PRIMARY KEY
                        CONSTRAINT [FK_ArticlePhotoContents_ArticlePhotos_PhotoId] REFERENCES [ArticlePhotos] ([Id]) ON DELETE CASCADE,
                    [Data] varbinary(max) NOT NULL
                );
            END

            IF OBJECT_ID(N'[Offers]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Offers] (
                    [Id] uniqueidentifier NOT NULL CONSTRAINT [PK_Offers] PRIMARY KEY,
                    [ArticleId] uniqueidentifier NOT NULL,
                    [BuyerId] uniqueidentifier NOT NULL,
                    [SellerId] uniqueidentifier NOT NULL,
                    [AuthorId] uniqueidentifier NOT NULL,
                    [Amount] decimal(10,2) NOT NULL,
                    [Status] nvarchar(16) NOT NULL,
                    [CreatedAt] datetimeoffset NOT NULL
                );
                CREATE UNIQUE INDEX [UX_Offers_ArticleId_BuyerId_Active] ON [Offers] ([ArticleId], [BuyerId])
                    WHERE [Status] IN (N'Pending', N'Accepted');
            END
            """);
    }
}
