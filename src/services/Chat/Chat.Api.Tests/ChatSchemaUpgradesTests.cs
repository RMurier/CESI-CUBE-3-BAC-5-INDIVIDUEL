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
    public async Task Upgrade_adds_the_DeletedAt_column_to_an_existing_database_and_is_idempotent()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ChatDbContext db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE [Messages] DROP COLUMN [DeletedAt]");

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        int? length = await db.Database.SqlQueryRaw<int?>("SELECT CAST(COL_LENGTH(N'Messages', N'DeletedAt') AS int) AS [Value]").SingleAsync();
        Assert.NotNull(length);
        Assert.Equal(0, await db.Messages.CountAsync(m => m.DeletedAt != null && m.Id == Guid.Empty));
    }
}
