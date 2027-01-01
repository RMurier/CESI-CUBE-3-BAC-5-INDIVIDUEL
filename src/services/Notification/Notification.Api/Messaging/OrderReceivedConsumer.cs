using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Prévient le vendeur que l'acheteur a reçu le colis et que l'argent de la vente est versé.</summary>
public sealed class OrderReceivedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderReceivedConsumer> logger)
    : RabbitMqConsumer<OrderReceivedEvent>(options, "notification.order-received", scopeFactory, logger)
{
    protected override async Task HandleAsync(OrderReceivedEvent order, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        NotificationDbContext db = scopedServices.GetRequiredService<NotificationDbContext>();
        IEmailSender emailSender = scopedServices.GetRequiredService<IEmailSender>();
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();
        string amount = EmailContent.Euros(order.SellerAmount);

        db.Notifications.Add(new UserNotification
        {
            UserId = order.SellerId,
            Message = $"« {order.ArticleTitle} » a été reçu : {amount} arrivent dans votre portefeuille.",
            Link = "/portefeuille",
        });
        await db.SaveChangesAsync(cancellationToken);

        EmailContent email = new(
            $"Colis reçu : {amount} pour vous",
            "L'acheteur a reçu votre colis",
            $"La vente de « {order.ArticleTitle} » est terminée. L'argent arrive dans votre portefeuille, d'où vous pourrez le virer vers votre RIB.",
            "Voir mon portefeuille",
            configuration.SiteUrl("/portefeuille"))
        {
            Summary = [("Pour vous", amount)],
            Note = "Selon la carte de l'acheteur, l'argent peut rester « en attente » quelques jours avant d'être virable.",
        };
        await emailSender.SendAsync(order.SellerId, email, cancellationToken);
    }
}
