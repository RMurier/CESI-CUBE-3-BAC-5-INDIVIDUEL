using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;
using Notification.Api.Messaging;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Integration")]
public sealed class PersonalDataTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>
{
    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer"));
        return client;
    }

    [Fact]
    public async Task A_subscription_can_be_listed_exported_and_removed_by_its_owner_only()
    {
        HttpClient owner = ClientFor(Guid.NewGuid());
        await owner.PostAsJsonAsync("/subscriptions", new { keyword = "vinyle" });
        InterestSubscription subscription = Assert.Single((await owner.GetFromJsonAsync<List<InterestSubscription>>("/subscriptions"))!);
        Assert.Contains("vinyle", await owner.GetStringAsync("/me/data"));

        Assert.Equal(HttpStatusCode.NotFound, (await ClientFor(Guid.NewGuid()).DeleteAsync($"/subscriptions/{subscription.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await owner.DeleteAsync($"/subscriptions/{subscription.Id}")).StatusCode);

        Assert.Empty((await owner.GetFromJsonAsync<List<InterestSubscription>>("/subscriptions"))!);
    }

    [Fact]
    public async Task Deleting_an_account_erases_its_data_and_nobody_elses()
    {
        Guid deleted = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        foreach (Guid userId in new[] { deleted, other })
        {
            db.Subscriptions.Add(new InterestSubscription { UserId = userId, Keyword = "nes" });
            db.Notifications.Add(new UserNotification { UserId = userId, Message = "Bonjour" });
            db.Preferences.Add(new NotificationPreference { UserId = userId });
            db.PendingDigestItems.Add(new PendingDigestItem { UserId = userId, Topic = NotificationTopic.Offers, Message = "m", Link = "/messages" });
        }
        await db.SaveChangesAsync();
        UserDeletedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<UserDeletedConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(consumer, new UserDeletedEvent(deleted, DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal([other], await db.Preferences.Select(p => p.UserId).Where(id => id == deleted || id == other).ToListAsync());
        Assert.Equal([other], await db.PendingDigestItems.Select(i => i.UserId).Where(id => id == deleted || id == other).ToListAsync());
        Assert.False(await db.Subscriptions.AnyAsync(s => s.UserId == deleted) || await db.Notifications.AnyAsync(n => n.UserId == deleted));
        Assert.True(await db.Subscriptions.AnyAsync(s => s.UserId == other) && await db.Notifications.AnyAsync(n => n.UserId == other));
    }
}

/// <summary>Base dédiée : ce test efface tout.</summary>
[Trait("Category", "Integration")]
public sealed class DataResetTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>
{
    [Fact]
    public async Task Reset_empties_every_table()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        db.Subscriptions.Add(new InterestSubscription { UserId = Guid.NewGuid(), Keyword = "vinyle" });
        db.Notifications.Add(new UserNotification { UserId = Guid.NewGuid(), Message = "Bonjour" });
        db.Preferences.Add(new NotificationPreference { UserId = Guid.NewGuid() });
        db.PendingDigestItems.Add(new PendingDigestItem { UserId = Guid.NewGuid(), Topic = NotificationTopic.Offers, Message = "m", Link = "/messages" });
        await db.SaveChangesAsync();
        DataResetConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DataResetConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(consumer, new DataResetRequestedEvent(Guid.NewGuid(), DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal(0, await db.Subscriptions.CountAsync() + await db.Notifications.CountAsync()
            + await db.Preferences.CountAsync() + await db.PendingDigestItems.CountAsync());
    }
}
