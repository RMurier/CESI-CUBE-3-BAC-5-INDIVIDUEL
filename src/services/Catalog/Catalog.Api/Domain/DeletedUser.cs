namespace Catalog.Api.Domain;

/// <summary>
/// Compte supprimé chez Identity. Son jeton reste valable jusqu'à 15 min : sans cette trace, il pourrait encore
/// vendre ou acheter. Un identifiant seul, sans nom ni email.
/// </summary>
public sealed class DeletedUser
{
    public required Guid UserId { get; init; }
    public DateTimeOffset DeletedAt { get; init; } = DateTimeOffset.UtcNow;
}
