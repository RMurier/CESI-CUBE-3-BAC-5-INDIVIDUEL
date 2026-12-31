namespace Collector.Contracts.Events;

/// <summary>Publié par Catalog quand le paiement d'une commande est confirmé (webhook Stripe signé).</summary>
public sealed record OrderPaidEvent(
    Guid OrderId,
    Guid ArticleId,
    string ArticleTitle,
    Guid BuyerId,
    Guid SellerId,
    decimal TotalAmount,
    decimal CommissionAmount,
    DateTimeOffset PaidAt,
    decimal ItemPrice,
    decimal ShippingCost,
    decimal SellerAmount);

/// <summary>Publié par Catalog quand le vendeur confirme l'envoi du colis.</summary>
public sealed record OrderShippedEvent(Guid OrderId, string ArticleTitle, Guid BuyerId, DateTimeOffset ShippedAt, Guid ArticleId, Guid SellerId, string? TrackingNumber = null);

/// <summary>Publié par Catalog quand l'acheteur confirme la réception : le vendeur est payé.</summary>
public sealed record OrderReceivedEvent(
    Guid OrderId, string ArticleTitle, Guid SellerId, decimal SellerAmount, DateTimeOffset ReceivedAt, Guid ArticleId, Guid BuyerId);
