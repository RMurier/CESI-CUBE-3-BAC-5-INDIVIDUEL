using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Notifie (in-app + email) les acheteurs dont un centre d'intérêt correspond au titre de l'article.</summary>
public sealed class ArticlePublishedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<ArticlePublishedConsumer> logger)
    : RabbitMqConsumer<ArticlePublishedEvent>(options, "notification.article-published", scopeFactory, logger)
{
    protected override async Task HandleAsync(
        ArticlePublishedEvent publishedEvent,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        NotificationDbContext db = scopedServices.GetRequiredService<NotificationDbContext>();
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();
        string price = EmailContent.Euros(publishedEvent.Price);
        string link = $"/articles/{publishedEvent.ArticleId}";

        List<InterestSubscription> matching = await db.Subscriptions.AsNoTracking()
            .Where(s => publishedEvent.Title.Contains(s.Keyword)).OrderBy(s => s.Keyword)
            .ToListAsync(cancellationToken);

        // Une seule fois par personne, même si plusieurs de ses mots-clés correspondent.
        List<Notice> notices = matching.DistinctBy(s => s.UserId).Select(subscription => new Notice(
            subscription.UserId,
            $"Nouvel article correspondant à votre intérêt « {subscription.Keyword} » : {publishedEvent.Title} ({price})",
            link,
            new EmailContent(
                $"Nouvel article : {publishedEvent.Title}",
                publishedEvent.Title,
                $"Cet article vient d'être mis en vente et correspond à votre centre d'intérêt « {subscription.Keyword} ».",
                "Voir l'article",
                configuration.SiteUrl(link))
            {
                Summary = [("Prix", price)],
            })).ToList();
        await scopedServices.GetRequiredService<Notifier>().NotifyAsync(NotificationTopic.Interests, notices, cancellationToken);
    }
}
