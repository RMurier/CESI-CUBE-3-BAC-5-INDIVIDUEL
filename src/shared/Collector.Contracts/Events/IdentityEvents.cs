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

/// <summary>Publié par Identity quand une personne demande un nouveau mot de passe, consommé par Notification pour envoyer le lien.</summary>
public sealed record PasswordResetRequestedEvent(
    Guid UserId,
    string ResetToken,
    DateTimeOffset ExpiresAt);

/// <summary>Publié par Identity quand une personne change son nom affiché : Catalog et Chat en gardent une copie.</summary>
public sealed record UserRenamedEvent(
    Guid UserId,
    string PreviousName,
    string NewName);

/// <summary>
/// Publié par Identity quand un admin efface toutes les données d'un environnement de test. Écouté seulement là où
/// <c>DataReset:Enabled</c> est activé (dev).
/// </summary>
public sealed record DataResetRequestedEvent(
    Guid RequestedBy,
    DateTimeOffset RequestedAt);
