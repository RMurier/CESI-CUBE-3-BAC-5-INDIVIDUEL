using Collector.Testing;
using Moderation.Api.Domain;
using Moderation.Api.Infrastructure;
using Xunit;

namespace Moderation.Api.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseBackupTests(ModerationApiFactory factory) : DatabaseBackupTestsBase<Program, ModerationDbContext>(factory), IClassFixture<ModerationApiFactory>
{
    protected override object[] SampleRows()
    {
        return
        [
            new ModerationDecision { ArticleId = Guid.NewGuid(), Approved = true },
            new ModerationDecision { ArticleId = Guid.NewGuid(), Approved = false, RejectionReason = "Coordonnées dans l'annonce" },
        ];
    }
}
