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

/// <summary>Publié par Catalog quand une offre de prix est faite, acceptée ou refusée : Chat l'écrit dans la conversation.</summary>
/// <param name="ActorId">Personne qui vient d'agir.</param>
/// <param name="Status">Pending, Accepted ou Refused.</param>
public sealed record OfferChangedEvent(
    Guid OfferId, Guid ArticleId, string ArticleTitle, Guid BuyerId, Guid SellerId, Guid ActorId, decimal Amount, string Status);
