using Collector.Testing;
using Identity.Api.Domain;
using Identity.Api.Infrastructure;
using Xunit;

namespace Identity.Api.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseBackupTests(IdentityApiFactory factory) : DatabaseBackupTestsBase<Program, IdentityDbContext>(factory), IClassFixture<IdentityApiFactory>
{
    protected override object[] SampleRows()
    {
        Guid userId = Guid.NewGuid();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        return
        [
            new User { Id = userId, Email = $"{userId:N}@test.local", PasswordHash = "x", DisplayName = "Zoé" },
            new User { Email = $"s{userId:N}@test.local", PasswordHash = "x", DisplayName = "Léo", IsSuspended = true, SuspendedAt = now },
            new RefreshToken { UserId = userId, TokenHash = $"{Guid.NewGuid():N}", ExpiresAt = now },
            new RefreshToken { UserId = userId, TokenHash = $"{Guid.NewGuid():N}", ExpiresAt = now, RevokedAt = now },
            new ConfirmationToken { UserId = userId, TokenHash = $"{Guid.NewGuid():N}", ExpiresAt = now },
            new PasswordResetToken { UserId = userId, TokenHash = $"{Guid.NewGuid():N}", ExpiresAt = now, UsedAt = now },
        ];
    }
}
