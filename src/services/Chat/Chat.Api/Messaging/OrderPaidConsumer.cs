using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;

namespace Chat.Api.Messaging;

public sealed class OrderPaidConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderPaidConsumer> logger)
    : RabbitMqConsumer<OrderPaidEvent>(options, "chat.order-paid", scopeFactory, logger)
{
    protected override Task HandleAsync(OrderPaidEvent order, IServiceProvider scopedServices, CancellationToken cancellationToken) =>
        scopedServices.GetRequiredService<OrderTimeline>().ApplyAsync(
            new OrderStepChange(order.OrderId, order.ArticleId, order.ArticleTitle, order.BuyerId, order.SellerId, OrderStep.Paid, ActorId: order.BuyerId),
            cancellationToken);
}
