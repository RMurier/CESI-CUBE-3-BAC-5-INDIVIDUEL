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
