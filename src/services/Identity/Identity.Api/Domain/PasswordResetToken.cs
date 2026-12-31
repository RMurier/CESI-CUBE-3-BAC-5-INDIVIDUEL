namespace Identity.Api.Domain;

/// <summary>
/// Jeton du lien « mot de passe oublié » : seul son hash SHA-256 est gardé, il sert une fois et expire au bout de
/// 15 min (voir PasswordService). Les jetons expirés sont supprimés chaque jour par le DAG Airflow
/// `collector_purge_password_reset_tokens`.
/// </summary>
public sealed class PasswordResetToken
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required Guid UserId { get; init; }
    public required string TokenHash { get; init; }
    public required DateTimeOffset ExpiresAt { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UsedAt { get; set; }
}
