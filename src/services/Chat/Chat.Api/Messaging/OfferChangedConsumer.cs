using Chat.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;

namespace Chat.Api.Messaging;

public sealed class OfferChangedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OfferChangedConsumer> logger)
    : RabbitMqConsumer<OfferChangedEvent>(options, "chat.offer-changed", scopeFactory, logger)
{
    protected override Task HandleAsync(OfferChangedEvent offer, IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<OrderTimeline>().ApplyOfferAsync(offer, cancellationToken);
}
