using System.Net.Http.Json;
using Xunit;

namespace Collector.Acceptance.Tests;

/// <summary>Statut d'article exposé par Catalog (même ordre que Catalog.Api.Domain.ArticleStatus).</summary>
public enum ArticleStatus
{
    PendingReview,
    Published,
    Rejected,
    Sold,
    Removed,
}

internal sealed record ArticleView(Guid Id, string Title, ArticleStatus Status, string? RejectionReason);
internal sealed record NotificationView(Guid Id, Guid UserId, string Message);

/// <summary>
/// Fil rouge de la soutenance, joué par HTTP contre les vrais services reliés par RabbitMQ :
/// Catalog (soumission) → Moderation (verdict) → Catalog (publication/rejet) → Notification (abonnés).
/// Chaque test crée ses propres comptes et un mot-clé unique : aucun ne dépend d'un autre.
/// </summary>
[Trait("Category", "Acceptance")]
public sealed class ArticleModerationNotificationTests(AdminBootstrap fixture) : IClassFixture<AdminBootstrap>
{
    private readonly AcceptanceEnvironment _env = fixture.Env;

    /// <summary>Vraie image de 8 x 8 pixels : Moderation l'analyse avec son modèle avant la mise en ligne.</summary>
    private static readonly byte[] PlainPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAgAAAAICAIAAABLbSncAAAAFElEQVR4nGOsaOphwAaYsIoOWgkANKcBll5cVZQAAAAASUVORK5CYII=");

    [Fact]
    public async Task Article_conforme_est_publie_et_notifie_l_acheteur_abonne()
    {
        string run = AcceptanceEnvironment.NewRunId();
        string keyword = $"Figurine-{run}";
        TestAccount buyer = await SubscribedBuyerAsync(run, keyword);
        string title = $"{keyword} Zelda";

        (Guid articleId, _) = await SubmitArticleAsync(run, title, price: 40m);

        using HttpClient catalog = _env.Client(AcceptanceService.Catalog);
        ArticleView published = await AcceptanceEnvironment.WaitUntilAsync("publication", async () =>
            (await catalog.GetFromJsonAsync<List<ArticleView>>(new Uri("/articles", UriKind.Relative), AcceptanceEnvironment.Json))!
                .SingleOrDefault(a => a.Id == articleId));
        Assert.Equal(title, published.Title);

        using HttpClient notifications = _env.Client(AcceptanceService.Notification, buyer.AccessToken);
        NotificationView notification = await AcceptanceEnvironment.WaitUntilAsync("notification", async () =>
            (await NotificationsOfAsync(notifications, buyer)).FirstOrDefault(n => n.Message.Contains(title, StringComparison.Ordinal)));
        Assert.Equal(buyer.UserId, notification.UserId);
    }

    [Fact]
    public async Task Article_suspect_est_rejete_sans_notifier_l_abonne()
    {
        string run = AcceptanceEnvironment.NewRunId();
        string keyword = $"Figurine-{run}";
        TestAccount buyer = await SubscribedBuyerAsync(run, keyword);
        string title = $"{keyword} rare";

        // Une adresse email dans l'annonce : tentative de vente hors du site.
        (Guid articleId, TestAccount seller) = await SubmitArticleAsync(run, title, price: 40m, "Très bel objet, écrivez à vendeur@exemple.fr");

        // Un article refusé n'est lisible que par son vendeur.
        using HttpClient catalog = _env.Client(AcceptanceService.Catalog, seller.AccessToken);
        ArticleView moderated = await AcceptanceEnvironment.WaitUntilAsync("modération", async () =>
        {
            ArticleView? article = await catalog.GetFromJsonAsync<ArticleView>(
                new Uri($"/articles/{articleId}", UriKind.Relative), AcceptanceEnvironment.Json);
            return article is { Status: not ArticleStatus.PendingReview } ? article : null;
        });
        Assert.Equal(ArticleStatus.Rejected, moderated.Status);
        Assert.False(string.IsNullOrWhiteSpace(moderated.RejectionReason));

        List<ArticleView> catalogue = (await catalog.GetFromJsonAsync<List<ArticleView>>(
            new Uri("/articles", UriKind.Relative), AcceptanceEnvironment.Json))!;
        Assert.DoesNotContain(catalogue, a => a.Id == articleId);

        // Le statut Rejected prouve que Catalog a traité le verdict sans publier ArticlePublishedEvent :
        // aucune notification ne peut plus arriver pour cet article.
        using HttpClient notifications = _env.Client(AcceptanceService.Notification, buyer.AccessToken);
        List<NotificationView> received = await NotificationsOfAsync(notifications, buyer);
        Assert.DoesNotContain(received, n => n.Message.Contains(title, StringComparison.Ordinal));
    }

    private async Task<TestAccount> SubscribedBuyerAsync(string run, string keyword)
    {
        TestAccount buyer = await _env.CreateAccountAsync($"acheteur-{run}");
        using HttpClient notification = _env.Client(AcceptanceService.Notification, buyer.AccessToken);
        using HttpResponseMessage subscribed = await notification.PostAsJsonAsync(
            new Uri("/subscriptions", UriKind.Relative), new { keyword }, AcceptanceEnvironment.Json);
        await AcceptanceEnvironment.EnsureSuccessAsync(subscribed, $"abonnement au mot-clé {keyword}");
        return buyer;
    }

    private async Task<(Guid ArticleId, TestAccount Seller)> SubmitArticleAsync(
        string run, string title, decimal price, string description = "Objet de collection en très bon état, boîte d'origine.")
    {
        TestAccount seller = await _env.CreateAccountAsync($"vendeur-{run}", becomeSeller: true);
        using HttpClient catalog = _env.Client(AcceptanceService.Catalog, seller.AccessToken);

        using HttpResponseMessage shop = await catalog.PostAsJsonAsync(
            new Uri("/shops", UriKind.Relative),
            new { name = $"Boutique {run}", description = "Boutique du test d'acceptation" },
            AcceptanceEnvironment.Json);
        await AcceptanceEnvironment.EnsureSuccessAsync(shop, "création de la boutique");
        Guid shopId = (await shop.Content.ReadFromJsonAsync<CreatedResource>(AcceptanceEnvironment.Json))!.Id;

        using HttpResponseMessage article = await catalog.PostAsJsonAsync(
            new Uri($"/shops/{shopId}/articles", UriKind.Relative),
            new
            {
                title,
                description,
                price,
                parcelSize = "medium",
                categoryId = fixture.CategoryId,
                photos = new[] { PlainPng },
            },
            AcceptanceEnvironment.Json);
        await AcceptanceEnvironment.EnsureSuccessAsync(article, $"soumission de l'article « {title} »");
        return ((await article.Content.ReadFromJsonAsync<CreatedResource>(AcceptanceEnvironment.Json))!.Id, seller);
    }

    private static async Task<List<NotificationView>> NotificationsOfAsync(HttpClient notification, TestAccount account) =>
        (await notification.GetFromJsonAsync<List<NotificationView>>(
            new Uri($"/notifications/{account.UserId}", UriKind.Relative), AcceptanceEnvironment.Json))!;
}
