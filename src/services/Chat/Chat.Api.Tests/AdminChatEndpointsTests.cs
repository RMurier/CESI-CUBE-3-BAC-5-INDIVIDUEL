using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Collector.Testing;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Chat.Api.Tests;

[Trait("Category", "Integration")]
public sealed class AdminChatEndpointsTests(ChatApiFactory factory) : IClassFixture<ChatApiFactory>
{
    private HttpClient ClientWithRoles(params string[] roles)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(Guid.NewGuid(), roles));
        return client;
    }

    private readonly Guid _buyerId = Guid.NewGuid();

    private async Task<ChatMessage> SeedMessageAsync(string content)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ChatDbContext db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        Conversation conversation = new()
        {
            ArticleId = Guid.NewGuid(), BuyerId = _buyerId, SellerId = Guid.NewGuid(), ArticleTitle = "x", BuyerName = "x", ShopName = "x",
        };
        db.Conversations.Add(conversation);
        ChatMessage message = new() { ConversationId = conversation.Id.ToString(), SenderId = _buyerId, Content = content };
        db.Messages.Add(message);
        await db.SaveChangesAsync();
        return message;
    }

    [Fact]
    public async Task Admin_deletes_a_message_which_participants_then_see_as_moderated()
    {
        ChatMessage message = await SeedMessageAsync("Message insultant");
        HttpClient admin = ClientWithRoles("Admin");

        List<ChatMessage>? recent = await admin.GetFromJsonAsync<List<ChatMessage>>($"/admin/messages?conversationId={message.ConversationId}");
        Assert.Contains(recent!, m => m.Id == message.Id);

        HttpResponseMessage delete = await admin.DeleteAsync($"/admin/messages/{message.Id}");
        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);

        HttpClient buyer = factory.CreateClient();
        buyer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(_buyerId, "Buyer"));
        ConversationResponse? thread = await buyer.GetFromJsonAsync<ConversationResponse>($"/conversations/{message.ConversationId}");
        MessageResponse moderated = Assert.Single(thread!.Messages);
        Assert.True(moderated.IsDeleted);
        Assert.Equal(ChatMessage.DeletedPlaceholder, moderated.Content);
    }

    [Fact]
    public async Task A_non_admin_cannot_delete_a_message()
    {
        ChatMessage message = await SeedMessageAsync("Bonjour");

        HttpResponseMessage delete = await ClientWithRoles("Buyer", "Seller").DeleteAsync($"/admin/messages/{message.Id}");

        Assert.Equal(HttpStatusCode.Forbidden, delete.StatusCode);
    }

    [Fact]
    public async Task A_non_admin_cannot_read_the_moderation_feed()
    {
        HttpResponseMessage response = await ClientWithRoles("Buyer", "Seller").GetAsync("/admin/messages");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_message_twice_is_idempotent()
    {
        ChatMessage message = await SeedMessageAsync("Doublon");
        HttpClient admin = ClientWithRoles("Admin");

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/admin/messages/{message.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync($"/admin/messages/{message.Id}")).StatusCode);
    }

    [Fact]
    public async Task Connected_participants_receive_the_deletion_live()
    {
        ChatMessage message = await SeedMessageAsync("À modérer");
        TaskCompletionSource<JsonElement> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        string participantToken = TestJwtTokenFactory.IssueToken(_buyerId, "Buyer");
        await using HubConnection connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/chat"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(participantToken);
            })
            .Build();
        connection.On<JsonElement>("MessageDeleted", payload => received.TrySetResult(payload));
        await connection.StartAsync();

        await ClientWithRoles("Admin").DeleteAsync($"/admin/messages/{message.Id}");

        JsonElement payload = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(message.Id, payload.GetProperty("id").GetGuid());
        Assert.Equal(ChatMessage.DeletedPlaceholder, payload.GetProperty("content").GetString());
    }
}
