using Identity.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Identity.Api.Tests;

/// <summary>Exerce la branche ALTER de mise à niveau, jamais atteinte sur une base de test neuve.</summary>
[Trait("Category", "Integration")]
public sealed class IdentitySchemaUpgradesTests(IdentityApiFactory factory) : IClassFixture<IdentityApiFactory>
{
    [Fact]
    public async Task Upgrade_adds_the_suspension_columns_to_an_existing_database_and_is_idempotent()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        IdentityDbContext db = scope.ServiceProvider.GetRequiredService<IdentityDbContext>();
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE [Users] DROP COLUMN [IsSuspended], [SuspendedAt]; DROP TABLE [PasswordResetTokens];");

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        int? isSuspended = await db.Database.SqlQueryRaw<int?>("SELECT CAST(COL_LENGTH(N'Users', N'IsSuspended') AS int) AS [Value]").SingleAsync();
        int? suspendedAt = await db.Database.SqlQueryRaw<int?>("SELECT CAST(COL_LENGTH(N'Users', N'SuspendedAt') AS int) AS [Value]").SingleAsync();
        Assert.NotNull(isSuspended);
        Assert.NotNull(suspendedAt);
        Assert.Equal(0, await db.PasswordResetTokens.CountAsync(t => t.UserId == Guid.Empty && t.UsedAt != null));
        Assert.Equal(0, await db.Users.CountAsync(u => u.IsSuspended && u.Id == Guid.Empty));
    }
}
