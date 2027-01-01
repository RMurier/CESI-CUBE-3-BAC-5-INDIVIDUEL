using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Messaging;

/// <summary>Prévient l'autre personne qu'une offre de prix est faite, acceptée ou refusée.</summary>
public sealed class OfferChangedConsumer(
    IOptions<RabbitMqOptions> options,
    IServiceScopeFactory scopeFactory,
    ILogger<OfferChangedConsumer> logger)
    : RabbitMqConsumer<OfferChangedEvent>(options, "notification.offer-changed", scopeFactory, logger)
{
    protected override async Task HandleAsync(OfferChangedEvent offer, IServiceProvider scopedServices, CancellationToken cancellationToken)
    {
        IConfiguration configuration = scopedServices.GetRequiredService<IConfiguration>();
        if (Describe(offer, configuration) is { } notice)
        {
            await scopedServices.GetRequiredService<Notifier>().NotifyAsync(NotificationTopic.Offers, [notice], cancellationToken);
        }
    }

    public static Notice? Describe(OfferChangedEvent offer, IConfiguration configuration)
    {
        bool toBuyer = offer.ActorId == offer.SellerId;
        Guid recipient = toBuyer ? offer.BuyerId : offer.SellerId;
        string author = toBuyer ? "Le vendeur" : "Un acheteur";
        string amount = EmailContent.Euros(offer.Amount);
        const string messages = "/messages";
        string article = $"/articles/{offer.ArticleId}";

        return offer.Status switch
        {
            "Pending" => Build($"{author} vous propose {amount}", $"{author} propose {amount} pour « {offer.ArticleTitle} ».",
                "Vous pouvez accepter, refuser ou proposer un autre prix.", "Répondre à l'offre", messages),
            "Accepted" when toBuyer => Build($"Votre offre de {amount} est acceptée", $"Votre offre de {amount} pour « {offer.ArticleTitle} » est acceptée.",
                "L'article n'est pas réservé : achetez-le avant que quelqu'un d'autre le prenne.", "Acheter l'article", article),
            "Accepted" => Build($"Votre prix de {amount} est accepté", $"L'acheteur accepte {amount} pour « {offer.ArticleTitle} ».",
                "Vous serez prévenu dès que l'article est payé.", "Voir la conversation", messages),
            "Refused" => Build("Votre offre n'est pas acceptée", $"{(toBuyer ? "Le vendeur" : "L'acheteur")} refuse {amount} pour « {offer.ArticleTitle} ».",
                "Vous pouvez proposer un autre prix.", "Voir la conversation", messages),
            _ => null,
        };

        Notice Build(string title, string message, string next, string button, string link) =>
            new(recipient, message, link, new EmailContent($"{title} : {offer.ArticleTitle}", title, $"{message}\n\n{next}", button, configuration.SiteUrl(link)));
    }
}
