using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moderation.Api.Infrastructure;

namespace Moderation.Api.Messaging;

/// <summary>Efface toutes les données du service. Enregistré seulement si <c>DataReset:Enabled</c> est activé (dev).</summary>
public sealed class DataResetConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<DataResetConsumer> logger)
    : RabbitMqConsumer<DataResetRequestedEvent>(options, "moderation.data-reset", scopeFactory, logger)
{
    protected override async Task HandleAsync(DataResetRequestedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        ModerationDbContext db = scopedServices.GetRequiredService<ModerationDbContext>();
        await db.Decisions.ExecuteDeleteAsync(cancellationToken);
    }
}
