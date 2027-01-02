using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Catalog.Api.Messaging;

/// <summary>
/// Consomme le verdict du service Moderation : article en ligne, refusé, ou laissé à un administrateur.
/// Une mise en ligne publie ArticlePublishedEvent, pour que Notification avertisse les acheteurs intéressés.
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
        CatalogDbContext db = scopedServices.GetRequiredService<CatalogDbContext>();
        IQueryable<Article> waiting = db.Articles.Where(a => a.Id == message.ArticleId && a.Status == ArticleStatus.PendingReview);
        if (message.Approved)
        {
            await scopedServices.GetRequiredService<ArticleReview>().ApproveAsync(message.ArticleId, waiting, cancellationToken);
        }
        else if (message.NeedsReview)
        {
            await waiting.ExecuteUpdateAsync(a => a.SetProperty(x => x.ReviewReason, message.RejectionReason), cancellationToken);
        }
        else
        {
            await ArticleReview.RejectAsync(waiting, message.RejectionReason, cancellationToken);
        }
    }
}
