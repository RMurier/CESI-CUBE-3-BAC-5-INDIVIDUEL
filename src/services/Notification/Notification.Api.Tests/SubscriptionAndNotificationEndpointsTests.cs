using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;
using Xunit;

namespace Notification.Api.Tests;

[Trait("Category", "Integration")]
public sealed class SubscriptionAndNotificationEndpointsTests(NotificationApiFactory factory) : IClassFixture<NotificationApiFactory>
{
    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer"));
        return client;
    }

    private async Task<Guid> SeedNotificationAsync(Guid userId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        UserNotification notification = new UserNotification { UserId = userId, Message = "Nouvel article : figurine Star Wars" };
        db.Notifications.Add(notification);
        await db.SaveChangesAsync();
        return notification.Id;
    }

    private async Task<UserNotification> LoadNotificationAsync(Guid id)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        return await db.Notifications.AsNoTracking().SingleAsync(n => n.Id == id);
    }

    private async Task<int> CountSubscriptionsAsync(string keyword)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        return await db.Subscriptions.CountAsync(s => s.Keyword == keyword);
    }

    [Fact]
    public async Task An_authenticated_user_subscribes_in_their_own_name()
    {
        Guid userId = Guid.NewGuid();

        HttpResponseMessage response = await ClientFor(userId).PostAsJsonAsync("/subscriptions", new { Keyword = "figurine" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        InterestSubscription? subscription = await response.Content.ReadFromJsonAsync<InterestSubscription>();
        Assert.Equal("figurine", subscription!.Keyword);
        Assert.Equal(userId, subscription.UserId);
    }

    [Fact]
    public async Task An_anonymous_subscription_is_rejected_and_nothing_is_created()
    {
        string keyword = $"anonyme-{Guid.NewGuid():N}";

        HttpResponseMessage response = await factory.CreateClient().PostAsJsonAsync("/subscriptions", new { UserId = Guid.NewGuid(), Keyword = keyword });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal(0, await CountSubscriptionsAsync(keyword));
    }

    [Fact]
    public async Task A_user_id_in_the_body_is_ignored_in_favour_of_the_token()
    {
        Guid userA = Guid.NewGuid();
        Guid userB = Guid.NewGuid();

        HttpResponseMessage response = await ClientFor(userA).PostAsJsonAsync("/subscriptions", new { UserId = userB, Keyword = "usurpation" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        InterestSubscription? subscription = await response.Content.ReadFromJsonAsync<InterestSubscription>();
        Assert.Equal(userA, subscription!.UserId);
        using IServiceScope scope = factory.Services.CreateScope();
        NotificationDbContext db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        Assert.False(await db.Subscriptions.AnyAsync(s => s.UserId == userB));
    }

    [Fact]
    public async Task A_user_can_list_their_notifications_and_mark_one_as_read()
    {
        Guid userId = Guid.NewGuid();
        await SeedNotificationAsync(userId);
        HttpClient client = ClientFor(userId);

        List<UserNotification>? list = await client.GetFromJsonAsync<List<UserNotification>>($"/notifications/{userId}");
        Assert.Single(list!);
        Assert.False(list![0].Read);

        HttpResponseMessage readResponse = await client.PostAsync($"/notifications/{list[0].Id}/read", content: null);
        Assert.Equal(HttpStatusCode.NoContent, readResponse.StatusCode);

        UserNotification updated = await LoadNotificationAsync(list[0].Id);
        Assert.True(updated.Read);
    }

    [Fact]
    public async Task Reading_another_users_notifications_is_forbidden()
    {
        Guid userB = Guid.NewGuid();
        await SeedNotificationAsync(userB);

        HttpResponseMessage response = await ClientFor(Guid.NewGuid()).GetAsync($"/notifications/{userB}");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Anonymous_reading_of_notifications_is_rejected()
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync($"/notifications/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Marking_another_users_notification_as_read_returns_not_found_and_leaves_it_unchanged()
    {
        Guid notificationId = await SeedNotificationAsync(Guid.NewGuid());

        HttpResponseMessage response = await ClientFor(Guid.NewGuid()).PostAsync($"/notifications/{notificationId}/read", content: null);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        UserNotification unchanged = await LoadNotificationAsync(notificationId);
        Assert.False(unchanged.Read);
    }

    [Fact]
    public async Task Anonymous_marking_as_read_is_rejected()
    {
        Guid notificationId = await SeedNotificationAsync(Guid.NewGuid());

        HttpResponseMessage response = await factory.CreateClient().PostAsync($"/notifications/{notificationId}/read", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        UserNotification unchanged = await LoadNotificationAsync(notificationId);
        Assert.False(unchanged.Read);
    }
}
