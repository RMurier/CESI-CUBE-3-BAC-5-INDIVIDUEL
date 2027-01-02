using Collector.Testing;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseBackupTests(NotificationApiFactory factory) : DatabaseBackupTestsBase<Program, NotificationDbContext>(factory), IClassFixture<NotificationApiFactory>
{
    protected override object[] SampleRows()
    {
        Guid userId = Guid.NewGuid();
        return
        [
            new InterestSubscription { UserId = userId, Keyword = "figurine" },
            new UserNotification { UserId = userId, Message = "Nouvel article" },
            new UserNotification { UserId = userId, Message = "Offre acceptée", Link = "/messages", Read = true },
            new NotificationPreference { UserId = userId, InterestsEmail = EmailFrequency.Daily },
            new PendingDigestItem { UserId = userId, Topic = NotificationTopic.Interests, Message = "Nouvel article", Link = "/" },
        ];
    }
}
