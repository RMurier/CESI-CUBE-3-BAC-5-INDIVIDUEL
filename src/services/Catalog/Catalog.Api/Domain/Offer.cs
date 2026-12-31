namespace Catalog.Api.Domain;

public enum OfferStatus
{
    Pending,
    Accepted,
    Refused,

    /// <summary>Une offre plus récente, de l'acheteur ou du vendeur, l'a remplacée.</summary>
    Replaced,
}

/// <summary>
/// Prix proposé pour un article, par l'acheteur ou en retour par le vendeur ; c'est l'autre qui répond. Une offre acceptée
/// change le prix payé par cet acheteur seulement, et ne réserve pas l'article.
/// </summary>
public sealed class Offer
{
    public const decimal MinAmount = 1m;

    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ArticleId { get; init; }
    public required Guid BuyerId { get; init; }
    public required Guid SellerId { get; init; }

    /// <summary>Acheteur ou vendeur : celui qui propose le prix.</summary>
    public required Guid AuthorId { get; init; }
    public required decimal Amount { get; init; }
    public OfferStatus Status { get; set; } = OfferStatus.Pending;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
