using Catalog.Api.Domain;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Infrastructure;

/// <summary>
/// Applique un verdict, du contrôle automatique ou d'un administrateur. Conditionnel : seul un article encore en attente
/// le prend. Un article retiré entre-temps par un admin, son vendeur ou une suspension ne revient pas en ligne.
/// </summary>
public sealed class ArticleReview(CatalogDbContext db, IEventBus eventBus)
{
    /// <param name="id">À part : lire l'identifiant dans <paramref name="waiting"/> manquerait une modification pas encore validée.</param>
    public async Task<bool> ApproveAsync(Guid id, IQueryable<Article> waiting, CancellationToken cancellationToken)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        int published = await waiting.ExecuteUpdateAsync(
            a => a.SetProperty(x => x.Status, ArticleStatus.Published)
                .SetProperty(x => x.ReviewReason, (string?)null)
                .SetProperty(x => x.PublishedAt, x => x.PublishedAt ?? now),
            cancellationToken);
        if (published == 0) return false;

        Article article = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == id, cancellationToken);
        // Une annonce modifiée puis contrôlée à nouveau n'est pas une nouveauté : on ne prévient personne une deuxième fois.
        if (article.PublishedAt == now)
        {
            await eventBus.PublishAsync(new ArticlePublishedEvent(article.Id, article.ShopId, article.Title, article.Price, now), cancellationToken);
        }
        return true;
    }

    public static async Task<bool> RejectAsync(IQueryable<Article> waiting, string? reason, CancellationToken cancellationToken) =>
        await waiting.ExecuteUpdateAsync(
            a => a.SetProperty(x => x.Status, ArticleStatus.Rejected)
                .SetProperty(x => x.RejectionReason, x => reason ?? x.ReviewReason)
                .SetProperty(x => x.ReviewReason, (string?)null),
            cancellationToken) > 0;
}
