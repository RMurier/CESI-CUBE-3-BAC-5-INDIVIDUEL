namespace Catalog.Api.Domain;

public enum ArticleStatus
{
    PendingReview,
    Published,
    Rejected,
    Sold,

    /// <summary>Retiré par son vendeur, par un admin (back-office) ou suite à la suspension du vendeur. Ajouté en fin
    /// d'énumération : le statut est stocké en entier, les valeurs existantes ne bougent pas.</summary>
    Removed,
}

public sealed class Article
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid ShopId { get; init; }
    public required string Title { get; set; }
    public required string Description { get; set; }
    public required decimal Price { get; set; }
    public required decimal ShippingCost { get; set; }

    /// <summary>Nullable : les articles créés avant l'introduction des catégories n'en ont pas. Les
    /// nouveaux articles en exigent une (validée à la création, voir POST /shops/{shopId}/articles).</summary>
    public Guid? CategoryId { get; set; }

    public ArticleStatus Status { get; set; } = ArticleStatus.PendingReview;
    public string? RejectionReason { get; set; }

    /// <summary>Rempli quand le contrôle automatique doute : l'article reste en attente jusqu'à la décision d'un administrateur.</summary>
    public string? ReviewReason { get; set; }
    public DateTimeOffset SubmittedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>Vide pour les articles soumis avant l'introduction des photos.</summary>
    public List<ArticlePhoto> Photos { get; init; } = [];
}
