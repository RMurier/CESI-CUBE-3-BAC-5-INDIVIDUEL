using System.Text.RegularExpressions;
using Collector.Contracts.Events;

namespace Moderation.Api.Domain;

/// <summary>Lit les photos d'un article soumis, qui ne sont pas encore publiques.</summary>
public interface IArticlePhotoSource
{
    Task<byte[]> ReadAsync(Guid articleId, Guid photoId, CancellationToken cancellationToken);
}

/// <summary>Point d'extension : un autre modèle ou un service externe se branche ici.</summary>
public interface IPhotoAnalyzer
{
    /// <summary>Probabilité, de 0 à 1, que l'image soit choquante. Lève une exception si l'image est illisible.</summary>
    double ScoreShockingContent(byte[] photo);
}

/// <summary>Décide seul du sort d'un article ; ne demande un administrateur que dans le doute.</summary>
public sealed class ArticleModerator(IArticlePhotoSource photos, IPhotoAnalyzer analyzer, ILogger<ArticleModerator> logger)
{
    public const double RejectAbove = 0.9;
    public const double ReviewAbove = 0.4;

    public async Task<ModerationVerdict> EvaluateAsync(ArticleSubmittedEvent article, CancellationToken cancellationToken)
    {
        ModerationVerdict text;
        try
        {
            text = AutomatedModerationRules.Evaluate(article);
        }
        catch (RegexMatchTimeoutException ex)
        {
            logger.LogWarning(ex, "Texte de l'article {ArticleId} trop long à analyser", article.ArticleId);
            return ModerationVerdict.NeedsReview("Le texte n'a pas pu être contrôlé.");
        }
        if (text.Outcome == ModerationOutcome.Rejected) return text;

        ModerationVerdict photo = await EvaluatePhotosAsync(article, cancellationToken);
        return photo.Outcome == ModerationOutcome.Approved ? text : photo;
    }

    private async Task<ModerationVerdict> EvaluatePhotosAsync(ArticleSubmittedEvent article, CancellationToken cancellationToken)
    {
        if (article.PhotoIds is null) return Unchecked;
        double worst = 0;
        try
        {
            foreach (Guid photoId in article.PhotoIds)
            {
                worst = Math.Max(worst, analyzer.ScoreShockingContent(await photos.ReadAsync(article.ArticleId, photoId, cancellationToken)));
            }
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Jamais en ligne par défaut : une panne ou une image piégée passe par un administrateur.
            logger.LogWarning(ex, "Photos de l'article {ArticleId} non analysées", article.ArticleId);
            return Unchecked;
        }

        return worst switch
        {
            >= RejectAbove => ModerationVerdict.Rejected("Une photo montre un contenu interdit."),
            >= ReviewAbove => ModerationVerdict.NeedsReview("Une photo est peut-être choquante."),
            _ => ModerationVerdict.Approved,
        };
    }

    private static ModerationVerdict Unchecked => ModerationVerdict.NeedsReview("Les photos n'ont pas pu être contrôlées.");
}
