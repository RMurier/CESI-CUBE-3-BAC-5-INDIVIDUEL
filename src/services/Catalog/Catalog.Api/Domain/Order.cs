namespace Catalog.Api.Domain;

public enum OrderStatus
{
    Pending,
    Paid,
    Cancelled,
}

public sealed class Order
{
    /// <summary>Commission prélevée par Collector sur le prix de l'article, sans les frais de port (règle métier, README section 1).</summary>
    public const decimal CommissionRate = 0.05m;

    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ArticleId { get; init; }
    public required string ArticleTitle { get; init; }

    /// <summary>Ids utilisateur (service Identity), pas de clé étrangère cross-service.</summary>
    public required Guid BuyerId { get; init; }
    public required Guid SellerId { get; init; }

    // Prix figés à la commande : un changement de prix ultérieur ne modifie pas une commande en cours.
    public required decimal ItemPrice { get; init; }
    public required decimal ShippingCost { get; init; }

    /// <summary>
    /// Commission Collector, figée à la commande et persistée : un changement futur du taux ne doit pas
    /// réécrire l'historique. C'est aussi le montant exact transmis à Stripe (application_fee_amount).
    /// </summary>
    public required decimal CommissionAmount { get; init; }

    /// <summary>Compte Stripe Connect du vendeur, qui reçoit <see cref="SellerAmount"/> après la réception.</summary>
    public required string SellerAccountId { get; init; }

    public decimal TotalAmount => ItemPrice + ShippingCost;

    /// <summary>Le vendeur touche le prix de l'article moins la commission. Collector garde les frais de port, qui paient le colis.</summary>
    public decimal SellerAmount => Math.Max(0m, (TransferId == TransferredAtPayment ? TotalAmount : ItemPrice) - CommissionAmount);

    public static decimal ComputeCommission(decimal itemPrice) =>
        Math.Round(itemPrice * CommissionRate, 2, MidpointRounding.AwayFromZero);

    public OrderStatus Status { get; set; } = OrderStatus.Pending;
    public string? CheckoutSessionId { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PaidAt { get; set; }

    /// <summary>Envoi confirmé par le vendeur.</summary>
    public DateTimeOffset? ShippedAt { get; set; }

    /// <summary>
    /// Numéro de suivi simulé, sans transporteur derrière : calculé à partir de la commande, donc toujours le même.
    /// À remplacer par celui du transporteur le jour où il y en a un.
    /// </summary>
    public string? TrackingNumber => ShippedAt is null ? null : $"COL{BitConverter.ToUInt32(Id.ToByteArray()):D10}";

    /// <summary>Réception confirmée par l'acheteur : l'argent peut alors être versé au vendeur.</summary>
    public DateTimeOffset? ReceivedAt { get; set; }

    /// <summary>Versement au vendeur chez le prestataire de paiement. Null : Collector garde encore l'argent.</summary>
    public string? TransferId { get; set; }

    /// <summary>Frais pris par le prestataire de paiement, à la charge de Collector. Null tant qu'ils sont inconnus.</summary>
    public decimal? PaymentFee { get; set; }

    /// <summary>Commandes d'avant la confirmation de réception : versées au vendeur dès le paiement, port compris.</summary>
    public const string TransferredAtPayment = "at_payment";

    /// <summary>La commission dépasse le prix de l'article : rien à verser.</summary>
    public const string NothingToTransfer = "none";
}
