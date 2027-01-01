using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Efface toutes les données du service. Enregistré seulement si <c>DataReset:Enabled</c> est activé (dev).</summary>
public sealed class DataResetConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<DataResetConsumer> logger)
    : RabbitMqConsumer<DataResetRequestedEvent>(options, "notification.data-reset", scopeFactory, logger)
{
    protected override async Task HandleAsync(DataResetRequestedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        NotificationDbContext db = scopedServices.GetRequiredService<NotificationDbContext>();
        await db.Notifications.ExecuteDeleteAsync(cancellationToken);
        await db.PendingDigestItems.ExecuteDeleteAsync(cancellationToken);
        await db.Preferences.ExecuteDeleteAsync(cancellationToken);
        await db.Subscriptions.ExecuteDeleteAsync(cancellationToken);
    }
}
