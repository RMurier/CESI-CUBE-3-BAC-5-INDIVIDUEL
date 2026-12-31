using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;

namespace Chat.Api.Messaging;

public sealed class OrderShippedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderShippedConsumer> logger)
    : RabbitMqConsumer<OrderShippedEvent>(options, "chat.order-shipped", scopeFactory, logger)
{
    protected override Task HandleAsync(OrderShippedEvent order, IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<OrderTimeline>().ApplyAsync(
            new OrderStepChange(order.OrderId, order.ArticleId, order.ArticleTitle, order.BuyerId, order.SellerId, OrderStep.Shipped, ActorId: order.SellerId, order.TrackingNumber),
            cancellationToken);
}
