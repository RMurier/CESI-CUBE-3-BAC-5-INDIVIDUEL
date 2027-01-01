using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Catalog.Api.Messaging;

/// <summary>
/// Consomme le verdict du service Moderation et fait passer l'article en ligne (ou rejeté).
/// Publie ensuite ArticlePublishedEvent pour que Notification avertisse les acheteurs intéressés.
/// </summary>
public sealed class ModerationResultConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<ModerationResultConsumer> logger)
    : RabbitMqConsumer<ArticleModerationResultEvent>(options, "catalog.article-moderation-result", scopeFactory, logger)
{
    protected override async Task HandleAsync(
        ArticleModerationResultEvent message,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        var db = scopedServices.GetRequiredService<CatalogDbContext>();
        var eventBus = scopedServices.GetRequiredService<IEventBus>();

        // Conditionnel : seul un article encore en attente prend le verdict. Un article retiré entre-temps par un admin, son
        // vendeur ou une suspension ne revient pas en ligne.
        DateTimeOffset now = DateTimeOffset.UtcNow;
        IQueryable<Article> waiting = db.Articles.Where(a => a.Id == message.ArticleId && a.Status == ArticleStatus.PendingReview);
        if (!message.Approved)
        {
            await waiting.ExecuteUpdateAsync(
                a => a.SetProperty(x => x.Status, ArticleStatus.Rejected).SetProperty(x => x.RejectionReason, message.RejectionReason), cancellationToken);
            return;
        }

        int published = await waiting.ExecuteUpdateAsync(
            a => a.SetProperty(x => x.Status, ArticleStatus.Published).SetProperty(x => x.PublishedAt, x => x.PublishedAt ?? now), cancellationToken);
        if (published == 0) return;

        Article article = await db.Articles.AsNoTracking().SingleAsync(a => a.Id == message.ArticleId, cancellationToken);
        // Une annonce modifiée puis contrôlée à nouveau n'est pas une nouveauté : on ne prévient personne une deuxième fois.
        if (article.PublishedAt != now) return;
        await eventBus.PublishAsync(new ArticlePublishedEvent(article.Id, article.ShopId, article.Title, article.Price, now), cancellationToken);
    }
}
