using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Chat.Api.Infrastructure;

namespace Chat.Api.Messaging;

/// <summary>Efface toutes les données du service. Enregistré seulement si <c>DataReset:Enabled</c> est activé (dev).</summary>
public sealed class DataResetConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<DataResetConsumer> logger)
    : RabbitMqConsumer<DataResetRequestedEvent>(options, "chat.data-reset", scopeFactory, logger)
{
    protected override async Task HandleAsync(DataResetRequestedEvent message, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        ChatDbContext db = scopedServices.GetRequiredService<ChatDbContext>();
        await db.Messages.ExecuteDeleteAsync(cancellationToken);
        await db.Conversations.ExecuteDeleteAsync(cancellationToken);
    }
}
