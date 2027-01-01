using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Endpoints;
using Notification.Api.Infrastructure;
using Notification.Api.Messaging;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Integration")]
public sealed class PreferenceAndDigestTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>, IAsyncLifetime
{
    private readonly Guid _userId = Guid.NewGuid();
    private readonly RecordingEmailSender _emails = new();

    // Le résumé parcourt toutes les personnes : chaque test part d'une file vide.
    public async Task InitializeAsync() => await WithDbAsync(async db => await db.PendingDigestItems.ExecuteDeleteAsync());
    public Task DisposeAsync() => Task.CompletedTask;

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer"));
        return client;
    }

    private async Task<T> WithDbAsync<T>(Func<NotificationDbContext, Task<T>> action)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<NotificationDbContext>());
    }

    private Task<HttpResponseMessage> ChooseAsync(string interests, string offers, bool onSite = true) =>
        ClientFor(_userId).PutAsJsonAsync("/preferences", new PreferencesView(new TopicPreference(onSite, interests), new TopicPreference(onSite, offers)));

    private Task<int> NotifyAsync(NotificationTopic topic, string message = "Nouveau") => WithDbAsync(async db =>
    {
        Notifier notifier = new(db, _emails, factory.Services.GetRequiredService<IConfiguration>());
        await notifier.NotifyAsync(topic, [new Notice(_userId, message, "/articles/1", new EmailContent("Objet", "Titre", "Texte", "Voir", "https://x"))], default);
        return await db.Notifications.CountAsync(n => n.UserId == _userId);
    });

    private Task<DigestResult> SendDigestsAsync() => WithDbAsync(db =>
        new DigestSender(db, _emails, factory.Services.GetRequiredService<IConfiguration>()).SendAsync(default));

    [Fact]
    public async Task Without_a_choice_everything_is_sent_at_once()
    {
        PreferencesView view = (await ClientFor(_userId).GetFromJsonAsync<PreferencesView>("/preferences"))!;
        Assert.Equal(new TopicPreference(true, "Immediate"), view.Interests);

        Assert.Equal(1, await NotifyAsync(NotificationTopic.Offers));
        Assert.Contains("/notifications", Assert.Single(_emails.Sent).Note);
    }

    [Fact]
    public async Task Each_topic_follows_its_own_choice()
    {
        Assert.Equal(HttpStatusCode.OK, (await ChooseAsync("Never", "Immediate", onSite: false)).StatusCode);

        Assert.Equal(0, await NotifyAsync(NotificationTopic.Interests));
        Assert.Empty(_emails.Sent);
        Assert.Equal(0, await NotifyAsync(NotificationTopic.Offers));
        Assert.Single(_emails.Sent);
        Assert.Contains("Never", await ClientFor(_userId).GetStringAsync("/me/data"));
        Assert.Equal(HttpStatusCode.BadRequest, (await ChooseAsync("1", "Immediate")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor(_userId).PutAsJsonAsync("/preferences", new { })).StatusCode);
    }

    [Fact]
    public async Task The_daily_digest_groups_everything_in_one_email_and_is_sent_once()
    {
        await ChooseAsync("Daily", "Daily");
        await NotifyAsync(NotificationTopic.Interests, "Un vinyle");
        await NotifyAsync(NotificationTopic.Offers, "Une offre");
        Assert.Empty(_emails.Sent);
        using (JsonDocument export = JsonDocument.Parse(await ClientFor(_userId).GetStringAsync("/me/data")))
        {
            Assert.Equal(2, export.RootElement.GetProperty("waitingForDigest").GetArrayLength());
        }

        Assert.Equal(new DigestResult(1, 0, 0), await SendDigestsAsync());
        Assert.Equal(new DigestResult(0, 0, 0), await SendDigestsAsync());

        EmailContent digest = Assert.Single(_emails.Sent);
        Assert.Contains("2 nouveautés", digest.Subject);
        Assert.Equal(["Une offre", "Un vinyle"], digest.Items.Select(i => i.Text));
        Assert.EndsWith("/articles/1", digest.Items[0].Url);
    }

    [Fact]
    public async Task A_failed_digest_is_kept_for_later_without_blocking_the_others()
    {
        await ChooseAsync("Daily", "Daily");
        await NotifyAsync(NotificationTopic.Interests);
        _emails.Failing = true;

        Assert.Equal(new DigestResult(0, 1, 0), await SendDigestsAsync());
        Assert.Equal(1, await WithDbAsync(db => db.PendingDigestItems.CountAsync()));

        _emails.Failing = false;
        await WithDbAsync(db => db.PendingDigestItems.ExecuteUpdateAsync(i => i.SetProperty(x => x.AttemptedAt, DateTimeOffset.UtcNow.AddHours(-2))));
        Assert.Equal(new DigestResult(1, 0, 0), await SendDigestsAsync());
    }

    [Fact]
    public async Task Choosing_never_drops_what_was_waiting()
    {
        await ChooseAsync("Daily", "Daily");
        await NotifyAsync(NotificationTopic.Interests);
        await NotifyAsync(NotificationTopic.Offers);

        await ChooseAsync("Never", "Daily");

        Assert.Equal([NotificationTopic.Offers], await WithDbAsync(db => db.PendingDigestItems.Select(i => i.Topic).ToListAsync()));
    }

    [Fact]
    public async Task Digests_are_sent_by_small_groups()
    {
        await WithDbAsync(async db =>
        {
            for (int i = 0; i < DigestSender.UsersPerCall + 1; i++)
            {
                db.PendingDigestItems.Add(new PendingDigestItem { UserId = Guid.NewGuid(), Topic = NotificationTopic.Offers, Message = "m", Link = "/messages" });
            }
            return await db.SaveChangesAsync();
        });

        Assert.Equal(new DigestResult(DigestSender.UsersPerCall, 0, 1), await SendDigestsAsync());
        Assert.Equal(new DigestResult(1, 0, 0), await SendDigestsAsync());
    }

    [Fact]
    public async Task Only_airflow_can_send_the_digests()
    {
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await factory.CreateClient().PostAsync("/internal/maintenance/send-digests", null)).StatusCode);

        string key = Guid.NewGuid().ToString("N");
        HttpClient client = factory.WithWebHostBuilder(b => b.ConfigureAppConfiguration((_, c) =>
            c.AddInMemoryCollection(new Dictionary<string, string?> { ["Maintenance:ApiKey"] = key }))).CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsync("/internal/maintenance/send-digests", null)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Maintenance-Key", key);
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsync("/internal/maintenance/send-digests", null)).StatusCode);
    }

    [Fact]
    public async Task An_offer_reaches_the_other_person()
    {
        OfferChangedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<OfferChangedConsumer>.Instance);
        Guid buyer = Guid.NewGuid();
        using IServiceScope scope = factory.Services.CreateScope();

        await ConsumerTestHelper.HandleAsync(
            consumer, new OfferChangedEvent(Guid.NewGuid(), Guid.NewGuid(), "Game Boy", buyer, _userId, buyer, 70m, "Pending"), scope.ServiceProvider);

        UserNotification received = await WithDbAsync(db => db.Notifications.SingleAsync(n => n.UserId == _userId));
        Assert.Contains("70,00 €", received.Message);
        Assert.Equal("/messages", received.Link);
        Assert.False(await WithDbAsync(db => db.Notifications.AnyAsync(n => n.UserId == buyer)));
    }

    [Fact]
    public async Task Two_matching_interests_give_one_notification()
    {
        foreach (string keyword in new[] { "Zelda", "Nintendo" }) await ClientFor(_userId).PostAsJsonAsync("/subscriptions", new { keyword });
        Assert.Equal(HttpStatusCode.BadRequest, (await ClientFor(_userId).PostAsJsonAsync("/subscriptions", new { keyword = " " })).StatusCode);
        ArticlePublishedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ArticlePublishedConsumer>.Instance);
        using IServiceScope scope = factory.Services.CreateScope();

        await ConsumerTestHelper.HandleAsync(
            consumer, new ArticlePublishedEvent(Guid.NewGuid(), Guid.NewGuid(), "Zelda Nintendo NES", 42m, DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal(1, await WithDbAsync(db => db.Notifications.CountAsync(n => n.UserId == _userId)));
    }
}

/// <summary>Base dédiée : ce test retire puis recrée des tables.</summary>
[Trait("Category", "Integration")]
public sealed class NotificationSchemaUpgradesTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>
{
    [Fact]
    public async Task An_older_database_gets_the_new_tables_and_running_twice_is_harmless()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE [Preferences]; DROP TABLE [PendingDigestItems]; ALTER TABLE [Notifications] DROP COLUMN [Link];");

        await db.EnsureCreatedAndUpToDateAsync();
        await db.EnsureCreatedAndUpToDateAsync();

        Guid userId = Guid.NewGuid();
        db.Preferences.Add(new NotificationPreference { UserId = userId, OffersEmail = EmailFrequency.Daily });
        db.PendingDigestItems.Add(new PendingDigestItem { UserId = userId, Topic = NotificationTopic.Offers, Message = "m", Link = "/messages" });
        db.Notifications.Add(new UserNotification { UserId = userId, Message = "m", Link = "/messages" });
        Assert.Equal(3, await db.SaveChangesAsync());
    }
}

[Trait("Category", "Unit")]
public sealed class OfferNoticeTests
{
    private static readonly Guid Buyer = Guid.NewGuid();
    private static readonly Guid Seller = Guid.NewGuid();
    private static readonly IConfiguration Configuration = new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["Cors:FrontendOrigin"] = "https://collector.test/" }).Build();

    private static Notice? Describe(string status, Guid actor) => OfferChangedConsumer.Describe(
        new OfferChangedEvent(Guid.NewGuid(), Guid.Empty, "Game Boy", Buyer, Seller, actor, 70m, status), Configuration);

    [Theory]
    [InlineData("Pending", true, "Un acheteur propose 70,00 €")]
    [InlineData("Pending", false, "Le vendeur propose 70,00 €")]
    [InlineData("Accepted", true, "L'acheteur accepte 70,00 €")]
    [InlineData("Accepted", false, "Votre offre de 70,00 €")]
    [InlineData("Refused", true, "L'acheteur refuse 70,00 €")]
    [InlineData("Refused", false, "Le vendeur refuse 70,00 €")]
    public void The_message_says_who_did_what(string status, bool byBuyer, string expected)
    {
        Notice notice = Describe(status, byBuyer ? Buyer : Seller)!;

        Assert.Equal(byBuyer ? Seller : Buyer, notice.UserId);
        Assert.StartsWith(expected, notice.Message);
        Assert.Contains("Game Boy", notice.Email.Subject);
    }

    [Fact]
    public void An_accepted_offer_leads_the_buyer_to_the_article_and_an_unknown_status_is_ignored()
    {
        Assert.Equal($"https://collector.test/articles/{Guid.Empty}", Describe("Accepted", Seller)!.Email.ButtonUrl);
        Assert.Null(Describe("Replaced", Seller));
    }

    [Fact]
    public void The_digest_lists_links_and_encodes_titles()
    {
        EmailContent email = new("o", "t", "x", "b", "https://b") { Items = [("<b>Vinyle</b>", "https://collector.test/articles/1?a=1&b=2")] };

        Assert.Contains("&lt;b&gt;Vinyle", email.ToHtml());
        Assert.Contains("href=\"https://collector.test/articles/1?a=1&amp;b=2\"", email.ToHtml());
        Assert.Contains("- <b>Vinyle</b>", email.ToPlainText());
    }
}
