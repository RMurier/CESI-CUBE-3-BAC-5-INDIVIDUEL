using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>
/// Exigence contexte : "Les acheteurs ayant de l'intérêt pour cet article doivent en être informés"
/// d'un changement de prix. Même mécanisme de matching que ArticlePublishedConsumer (mot-clé de
/// Subscription contenu dans le titre), pas de "liste d'articles suivis" dédiée dans le modèle actuel.
/// </summary>
public sealed class PriceChangedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<PriceChangedConsumer> logger)
    : RabbitMqConsumer<PriceChangedEvent>(options, "notification.price-changed", scopeFactory, logger)
{
    protected override async Task HandleAsync(
        PriceChangedEvent priceChange,
        IServiceProvider scopedServices,
        CancellationToken cancellationToken)
    {
        NotificationDbContext db = scopedServices.GetRequiredService<NotificationDbContext>();
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();
        string previousPrice = EmailContent.Euros(priceChange.PreviousPrice);
        string newPrice = EmailContent.Euros(priceChange.NewPrice);
        string direction = priceChange.NewPrice < priceChange.PreviousPrice ? "baissé" : "augmenté";
        string link = $"/articles/{priceChange.ArticleId}";

        List<InterestSubscription> matching = await db.Subscriptions.AsNoTracking()
            .Where(s => priceChange.Title.Contains(s.Keyword)).OrderBy(s => s.Keyword)
            .ToListAsync(cancellationToken);

        List<Notice> notices = matching.DistinctBy(s => s.UserId).Select(subscription => new Notice(
            subscription.UserId,
            $"Le prix de « {priceChange.Title} » a {direction} : {previousPrice} → {newPrice}",
            link,
            new EmailContent(
                $"Le prix de « {priceChange.Title} » a {direction}",
                $"Le prix a {direction}",
                $"Le prix de « {priceChange.Title} », qui correspond à votre centre d'intérêt « {subscription.Keyword} », a changé.",
                "Voir l'article",
                configuration.SiteUrl(link))
            {
                Summary = [("Ancien prix", previousPrice), ("Nouveau prix", newPrice)],
            })).ToList();
        await scopedServices.GetRequiredService<Notifier>().NotifyAsync(NotificationTopic.Interests, notices, cancellationToken);
    }
}
