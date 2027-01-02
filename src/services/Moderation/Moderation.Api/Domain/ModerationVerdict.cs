namespace Moderation.Api.Domain;

public enum ModerationOutcome
{
    Approved,
    Rejected,

    /// <summary>Cas douteux : l'article attend la décision d'un administrateur.</summary>
    NeedsReview,
}

public sealed record ModerationVerdict(ModerationOutcome Outcome, string? Reason)
{
    public static readonly ModerationVerdict Approved = new(ModerationOutcome.Approved, null);

    public static ModerationVerdict Rejected(string reason) => new(ModerationOutcome.Rejected, reason);

    public static ModerationVerdict NeedsReview(string reason) => new(ModerationOutcome.NeedsReview, reason);
}
