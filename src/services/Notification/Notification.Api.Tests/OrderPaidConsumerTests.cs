using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Notification.Api.Infrastructure;
using Notification.Api.Messaging;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Integration")]
public sealed class OrderPaidConsumerTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>
{
    [Fact]
    public async Task A_paid_order_notifies_both_the_buyer_and_the_seller()
    {
        var buyerId = Guid.NewGuid();
        var sellerId = Guid.NewGuid();
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();

        var consumer = new OrderPaidConsumer(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<OrderPaidConsumer>.Instance);
        var paid = new OrderPaidEvent(
            Guid.NewGuid(), Guid.NewGuid(), "Poster dédicacé", buyerId, sellerId, 110m, 5.50m, DateTimeOffset.UtcNow, 100m, 10m, 94.50m);

        await ConsumerTestHelper.HandleAsync(consumer, paid, scope.ServiceProvider);

        Assert.Contains("Paiement confirmé", (await db.Notifications.SingleAsync(n => n.UserId == buyerId)).Message);
        Assert.Contains("vous recevrez 94,50 €", (await db.Notifications.SingleAsync(n => n.UserId == sellerId)).Message);
    }

    [Fact]
    public async Task Shipping_notifies_the_buyer_and_reception_notifies_the_seller()
    {
        Guid buyerId = Guid.NewGuid();
        Guid sellerId = Guid.NewGuid();
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        IServiceScopeFactory scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();
        OrderShippedConsumer shipped = new(Options.Create(new RabbitMqOptions()), scopes, NullLogger<OrderShippedConsumer>.Instance);
        OrderReceivedConsumer received = new(Options.Create(new RabbitMqOptions()), scopes, NullLogger<OrderReceivedConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(shipped, new OrderShippedEvent(Guid.NewGuid(), "Poster", buyerId, DateTimeOffset.UtcNow, Guid.NewGuid(), sellerId), scope.ServiceProvider);
        await ConsumerTestHelper.HandleAsync(received, new OrderReceivedEvent(Guid.NewGuid(), "Poster", sellerId, 94.50m, DateTimeOffset.UtcNow, Guid.NewGuid(), buyerId), scope.ServiceProvider);

        Assert.Contains("est parti", (await db.Notifications.SingleAsync(n => n.UserId == buyerId)).Message);
        Assert.Contains("94,50 €", (await db.Notifications.SingleAsync(n => n.UserId == sellerId)).Message);
    }
}
