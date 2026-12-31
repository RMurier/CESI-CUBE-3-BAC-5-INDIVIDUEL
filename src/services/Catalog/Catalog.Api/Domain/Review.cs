namespace Catalog.Api.Domain;

/// <summary>
/// Note de 1 à 5 donnée à l'autre personne d'une commande reçue. Pas de texte libre : il faudrait le modérer, et il
/// permettrait d'échanger un email ou un téléphone, ce que la plateforme interdit.
/// </summary>
public sealed class Review
{
    public const int Min = 1;
    public const int Max = 5;

    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid OrderId { get; init; }
    public required Guid AuthorId { get; init; }

    /// <summary>Personne notée.</summary>
    public required Guid SubjectId { get; init; }
    public required int Rating { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
