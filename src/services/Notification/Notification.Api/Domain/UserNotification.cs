namespace Notification.Api.Domain;

public sealed class UserNotification
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid UserId { get; init; }
    public required string Message { get; init; }
    /// <summary>Chemin de la page concernée ; null pour les notifications d'avant ce champ.</summary>
    public string? Link { get; init; }
    public bool Read { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
}
