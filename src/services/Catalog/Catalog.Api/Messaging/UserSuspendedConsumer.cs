using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Catalog.Api.Messaging;

/// <summary>
/// Un vendeur suspendu par un admin (Identity) ne doit plus avoir d'article en vente : ses articles en
/// ligne ou en attente de modération passent à Removed. Les articles vendus restent tels quels
/// (commandes payées). Idempotent : rejouer l'évènement ne change plus rien.
/// </summary>
public sealed class UserSuspendedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<UserSuspendedConsumer> logger)
    : RabbitMqConsumer<UserSuspendedEvent>(options, "catalog.user-suspended", scopeFactory, logger)
{
    protected override async Task HandleAsync(
        UserSuspendedEvent message,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        CatalogDbContext db = scopedServices.GetRequiredService<CatalogDbContext>();

        List<Article> articles = await (
            from article in db.Articles
            join shop in db.Shops on article.ShopId equals shop.Id
            where shop.SellerId == message.UserId
                && (article.Status == ArticleStatus.Published || article.Status == ArticleStatus.PendingReview)
            select article).ToListAsync(cancellationToken);

        foreach (Article article in articles) article.Status = ArticleStatus.Removed;
        await scopedServices.GetRequiredService<PendingOrderCanceller>()
            .CancelForArticlesAsync(articles.Select(a => a.Id).ToList(), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
    }
}
