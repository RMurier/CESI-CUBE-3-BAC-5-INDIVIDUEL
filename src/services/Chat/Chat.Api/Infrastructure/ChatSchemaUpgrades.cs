using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure;

/// <summary>
/// EnsureCreated ne fait rien quand la base existe déjà : la colonne DeletedAt (modération du chat),
/// ajoutée après le premier déploiement, n'y serait jamais créée. Rattrapage idempotent en attendant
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
    }
}
