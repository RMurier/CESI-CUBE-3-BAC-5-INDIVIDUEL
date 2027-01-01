using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Prévient l'acheteur (confirmation) et le vendeur (article vendu) une fois le paiement confirmé.</summary>
public sealed class OrderPaidConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OrderPaidConsumer> logger)
    : RabbitMqConsumer<OrderPaidEvent>(options, "notification.order-paid", scopeFactory, logger)
{
    protected override async Task HandleAsync(
        OrderPaidEvent order,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        var db = scopedServices.GetRequiredService<NotificationDbContext>();
        var emailSender = scopedServices.GetRequiredService<IEmailSender>();

        string orderUrl = scopedServices.GetRequiredService<IConfiguration>().SiteUrl($"/commandes/{order.OrderId}");
        string total = EmailContent.Euros(order.TotalAmount);
        string sellerAmount = EmailContent.Euros(order.SellerAmount);

        db.Notifications.Add(new UserNotification
        {
            UserId = order.BuyerId,
            Message = $"Paiement confirmé : {order.ArticleTitle} ({total}). Le vendeur va préparer l'envoi.",
            Link = $"/commandes/{order.OrderId}",
        });
        db.Notifications.Add(new UserNotification
        {
            UserId = order.SellerId,
            Message = $"Votre article « {order.ArticleTitle} » est vendu. Envoyez le colis puis confirmez l'envoi : vous recevrez {sellerAmount}.",
            Link = $"/commandes/{order.OrderId}",
        });
        await db.SaveChangesAsync(cancellationToken);

        EmailContent buyerEmail = new(
            $"Commande confirmée : {order.ArticleTitle}",
            "Merci pour votre achat !",
            $"Votre paiement pour « {order.ArticleTitle} » est confirmé. Le vendeur prépare l'envoi et vous serez prévenu dès que le colis part.",
            "Suivre ma commande",
            orderUrl)
        {
            Summary = [("Article", EmailContent.Euros(order.ItemPrice)), ("Frais de port", EmailContent.Euros(order.ShippingCost)), ("Total payé", total)],
            Note = "Votre argent est gardé par Collector.shop et n'est versé au vendeur que lorsque vous confirmez la réception.",
        };
        await emailSender.SendAsync(order.BuyerId, buyerEmail, cancellationToken);

        EmailContent sellerEmail = new(
            $"Vendu : {order.ArticleTitle}",
            "Votre article est vendu !",
            $"« {order.ArticleTitle} » a trouvé preneur. Envoyez le colis, puis confirmez l'envoi sur le site.",
            "Confirmer l'envoi",
            orderUrl)
        {
            Summary =
            [
                ("Prix de l'article", EmailContent.Euros(order.ItemPrice)),
                ("Commission Collector", $"-{EmailContent.Euros(order.CommissionAmount)}"),
                ("Vous recevrez", sellerAmount),
            ],
            Note = "L'argent arrive dans votre portefeuille quand l'acheteur confirme la réception du colis.",
        };
        await emailSender.SendAsync(order.SellerId, sellerEmail, cancellationToken);
    }
}
