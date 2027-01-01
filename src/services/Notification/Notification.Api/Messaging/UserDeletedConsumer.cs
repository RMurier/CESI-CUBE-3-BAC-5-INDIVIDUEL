using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Compte supprimé (RGPD) : ses centres d'intérêt, ses choix et ses notifications sont effacés.</summary>
public sealed class UserDeletedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserDeletedConsumer> logger)
    : RabbitMqConsumer<UserDeletedEvent>(options, "notification.user-deleted", scopeFactory, logger)
{
    protected override async Task HandleAsync(UserDeletedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        NotificationDbContext db = scopedServices.GetRequiredService<NotificationDbContext>();
        await db.Subscriptions.Where(s => s.UserId == message.UserId).ExecuteDeleteAsync(cancellationToken);
        await db.Preferences.Where(p => p.UserId == message.UserId).ExecuteDeleteAsync(cancellationToken);
        await db.PendingDigestItems.Where(i => i.UserId == message.UserId).ExecuteDeleteAsync(cancellationToken);
        await db.Notifications.Where(n => n.UserId == message.UserId).ExecuteDeleteAsync(cancellationToken);
    }
}
