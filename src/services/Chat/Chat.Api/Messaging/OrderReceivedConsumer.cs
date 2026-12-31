using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;

namespace Chat.Api.Messaging;

public sealed class OrderReceivedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderReceivedConsumer> logger)
    : RabbitMqConsumer<OrderReceivedEvent>(options, "chat.order-received", scopeFactory, logger)
{
    protected override Task HandleAsync(OrderReceivedEvent order, IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<OrderTimeline>().ApplyAsync(
            new OrderStepChange(order.OrderId, order.ArticleId, order.ArticleTitle, order.BuyerId, order.SellerId, OrderStep.Received, ActorId: order.BuyerId),
            cancellationToken);
}
