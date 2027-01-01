namespace Notification.Api.Domain;

public enum NotificationTopic
{
    /// <summary>Nouvel article ou changement de prix lié à un centre d'intérêt.</summary>
    Interests,

    /// <summary>Offre de prix reçue, acceptée ou refusée.</summary>
    Offers,
}

public enum EmailFrequency
{
    Immediate,

    /// <summary>Un seul email par jour, envoyé par Airflow (voir <see cref="PendingDigestItem"/>).</summary>
    Daily,

    Never,
}

/// <summary>
/// Choix d'une personne. Sans ligne en base, les valeurs par défaut s'appliquent. Les commandes, la confirmation du compte et le
/// mot de passe n'y figurent pas : ces emails partent toujours.
/// </summary>
public sealed class NotificationPreference
{
    public required Guid UserId { get; init; }
    public bool InterestsOnSite { get; set; } = true;
    public EmailFrequency InterestsEmail { get; set; } = EmailFrequency.Immediate;
    public bool OffersOnSite { get; set; } = true;
    public EmailFrequency OffersEmail { get; set; } = EmailFrequency.Immediate;

    public bool OnSite(NotificationTopic topic) => topic == NotificationTopic.Interests ? InterestsOnSite : OffersOnSite;
    public EmailFrequency Email(NotificationTopic topic) => topic == NotificationTopic.Interests ? InterestsEmail : OffersEmail;
}

/// <summary>Nouveauté en attente du prochain résumé quotidien. Supprimée une fois envoyée.</summary>
public sealed class PendingDigestItem
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid UserId { get; init; }
    public required NotificationTopic Topic { get; init; }
    public required string Message { get; init; }
    public required string Link { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    /// <summary>Dernier essai d'envoi : réserve la ligne, pour qu'un deuxième appel n'envoie pas le même résumé.</summary>
    public DateTimeOffset? AttemptedAt { get; set; }
}
