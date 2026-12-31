namespace Collector.Contracts.Events;

/// <summary>Publié par Identity juste après l'inscription, consommé par Notification pour envoyer l'email de confirmation.</summary>
public sealed record EmailConfirmationRequestedEvent(
    Guid UserId,
    string Email,
    string ConfirmationToken,
    DateTimeOffset ExpiresAt);

/// <summary>Publié par Identity quand un admin suspend un compte ; Catalog retire alors les articles en vente de ses boutiques.</summary>
public sealed record UserSuspendedEvent(
    Guid UserId,
    DateTimeOffset SuspendedAt);

/// <summary>Publié par Identity quand une personne supprime son compte : chaque service efface ce qu'il sait d'elle.</summary>
public sealed record UserDeletedEvent(
    Guid UserId,
    DateTimeOffset DeletedAt);
