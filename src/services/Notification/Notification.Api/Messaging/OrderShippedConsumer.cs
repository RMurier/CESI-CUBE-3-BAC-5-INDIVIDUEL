using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Prévient l'acheteur que son colis est parti, et lui demande de confirmer la réception.</summary>
public sealed class OrderShippedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderShippedConsumer> logger)
    : RabbitMqConsumer<OrderShippedEvent>(options, "notification.order-shipped", scopeFactory, logger)
{
    protected override async Task HandleAsync(OrderShippedEvent order, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        NotificationDbContext db = scopedServices.GetRequiredService<NotificationDbContext>();
        IEmailSender emailSender = scopedServices.GetRequiredService<IEmailSender>();
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();

        db.Notifications.Add(new UserNotification
        {
            UserId = order.BuyerId,
            Message = $"Votre colis « {order.ArticleTitle} » est parti. Confirmez la réception dès que vous l'avez.",
            Link = $"/commandes/{order.OrderId}",
        });
        await db.SaveChangesAsync(cancellationToken);

        EmailContent email = new(
            $"Votre colis est parti : {order.ArticleTitle}",
            "Votre colis est en route",
            $"Le vendeur a envoyé « {order.ArticleTitle} ». Quand vous l'aurez reçu et vérifié, confirmez la réception : le vendeur sera alors payé.",
            "Confirmer la réception",
            configuration.SiteUrl($"/commandes/{order.OrderId}"))
        {
            Summary = order.TrackingNumber is null ? [] : [("Numéro de suivi", order.TrackingNumber)],
            Note = "Ne confirmez pas avant d'avoir le colis entre les mains.",
        };
        await emailSender.SendAsync(order.BuyerId, email, cancellationToken);
    }
}
