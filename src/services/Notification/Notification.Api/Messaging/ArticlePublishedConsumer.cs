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
        var db = scopedServices.GetRequiredService<NotificationDbContext>();
        var emailSender = scopedServices.GetRequiredService<IEmailSender>();
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();
        string price = EmailContent.Euros(publishedEvent.Price);

        var matchingSubscriptions = await db.Subscriptions
            .Where(s => publishedEvent.Title.Contains(s.Keyword))
            .ToListAsync(cancellationToken);

        foreach (var subscription in matchingSubscriptions)
        {
            string message = $"Nouvel article correspondant à votre intérêt « {subscription.Keyword} » : {publishedEvent.Title} ({price})";

            db.Notifications.Add(new UserNotification { UserId = subscription.UserId, Message = message });
            EmailContent email = new(
                $"Nouvel article : {publishedEvent.Title}",
                publishedEvent.Title,
                $"Cet article vient d'être mis en vente et correspond à votre centre d'intérêt « {subscription.Keyword} ».",
                "Voir l'article",
                configuration.SiteUrl($"/articles/{publishedEvent.ArticleId}"))
            {
                Summary = [("Prix", price)],
            };
            await emailSender.SendAsync(subscription.UserId, email, cancellationToken);
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}
