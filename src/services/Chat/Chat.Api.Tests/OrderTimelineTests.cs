using System.Net.Http.Headers;
using System.Net.Http.Json;
using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Chat.Api.Messaging;
using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace Chat.Api.Tests;

[Trait("Category", "Integration")]
public sealed class OrderTimelineTests(ChatApiFactory factory) : IClassFixture<ChatApiFactory>
{
    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly Guid _sellerId = Guid.NewGuid();
    private readonly Guid _articleId = Guid.NewGuid();
    private readonly Guid _orderId = Guid.NewGuid();
    private readonly IServiceScopeFactory _scopes = factory.Services.GetRequiredService<IServiceScopeFactory>();

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer"));
        return client;
    }

    private async Task HandleAsync<TEvent>(object consumer, TEvent message) where TEvent : class
    {
        using IServiceScope scope = _scopes.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, message, scope.ServiceProvider);
    }

    private Task PayAsync() => HandleAsync(
        new OrderPaidConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<OrderPaidConsumer>.Instance),
        new OrderPaidEvent(_orderId, _articleId, "Game Boy", _buyerId, _sellerId, 60m, 3m, DateTimeOffset.UtcNow, 50m, 10m, 47m));

    private Task ShipAsync() => HandleAsync(
        new OrderShippedConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<OrderShippedConsumer>.Instance),
        new OrderShippedEvent(_orderId, "Game Boy", _buyerId, DateTimeOffset.UtcNow, _articleId, _sellerId, "COL0000000001"));

    private Task ReceiveAsync() => HandleAsync(
        new OrderReceivedConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<OrderReceivedConsumer>.Instance),
        new OrderReceivedEvent(_orderId, "Game Boy", _sellerId, 47m, DateTimeOffset.UtcNow, _articleId, _buyerId));

    private static async Task<ConversationSummary> OnlyConversationAsync(HttpClient client) =>
        Assert.Single((await client.GetFromJsonAsync<List<ConversationSummary>>("/conversations"))!);

    [Fact]
    public async Task Each_step_appears_once_in_the_conversation_of_the_buyer_and_the_seller()
    {
        factory.Catalog.Articles[_articleId] = new ArticleSeller("Game Boy", _sellerId, "Camille");
        await PayAsync();
        await PayAsync();
        await ShipAsync();
        await ReceiveAsync();
        await ShipAsync();

        ConversationSummary summary = await OnlyConversationAsync(ClientFor(_buyerId));
        Assert.Equal(("Camille", OrderStep.Received, 1), (summary.OtherName, summary.OrderStep, summary.UnreadCount));
        Assert.Equal(2, (await OnlyConversationAsync(ClientFor(_sellerId))).UnreadCount);
        ConversationResponse thread = (await ClientFor(_buyerId).GetFromJsonAsync<ConversationResponse>($"/conversations/{summary.Id}"))!;
        Assert.Equal(_orderId, thread.OrderId);
        Assert.Equal([OrderStep.Paid, OrderStep.Shipped, OrderStep.Received], thread.Messages.Select(m => m.OrderStep));
        Assert.Contains("COL0000000001", thread.Messages[1].Content);

        await HandleAsync(
            new UserRenamedConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<UserRenamedConsumer>.Instance),
            new UserRenamedEvent(_sellerId, "Camille", "Sacha"));
        Assert.Equal("Sacha", (await OnlyConversationAsync(ClientFor(_buyerId))).OtherName);
    }

    private Task OfferAsync(Guid offerId, Guid actorId, string status) => HandleAsync(
        new OfferChangedConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<OfferChangedConsumer>.Instance),
        new OfferChangedEvent(offerId, _articleId, "Game Boy", _buyerId, _sellerId, actorId, 70m, status));

    [Fact]
    public async Task An_offer_and_its_answer_appear_once_and_do_not_look_like_a_delivery()
    {
        factory.Catalog.Articles[_articleId] = new ArticleSeller("Game Boy", _sellerId, "Camille");
        Guid offerId = Guid.NewGuid();
        await OfferAsync(offerId, _buyerId, "Pending");
        await OfferAsync(offerId, _buyerId, "Pending");
        await OfferAsync(offerId, _sellerId, "Accepted");

        ConversationSummary summary = await OnlyConversationAsync(ClientFor(_buyerId));
        Assert.Equal((null, 1), (summary.OrderStep, summary.UnreadCount));
        ConversationResponse thread = (await ClientFor(_buyerId).GetFromJsonAsync<ConversationResponse>($"/conversations/{summary.Id}"))!;
        Assert.Equal((_buyerId, _sellerId), (thread.BuyerId, thread.SellerId));
        Assert.Equal(["Nouvelle offre : 70,00 €.", "Offre de 70,00 € acceptée."], thread.Messages.Select(m => m.Content));
        Assert.All(thread.Messages, m => Assert.Equal(OrderStep.Offer, m.OrderStep));
    }

    [Fact]
    public async Task An_event_without_article_is_ignored()
    {
        await HandleAsync(
            new OrderShippedConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<OrderShippedConsumer>.Instance),
            new OrderShippedEvent(_orderId, "Game Boy", _buyerId, DateTimeOffset.UtcNow, Guid.Empty, Guid.Empty));

        Assert.Empty((await ClientFor(_buyerId).GetFromJsonAsync<List<ConversationSummary>>("/conversations"))!);
    }

    [Fact]
    public async Task Deleting_an_account_erases_its_name_and_messages_but_keeps_the_others_and_the_steps()
    {
        factory.Catalog.Articles[_articleId] = new ArticleSeller("Game Boy", _sellerId, "Camille");
        await PayAsync();
        HttpClient buyer = ClientFor(_buyerId);
        HttpClient seller = ClientFor(_sellerId);
        Guid id = (await OnlyConversationAsync(seller)).Id;
        await buyer.PostAsJsonAsync($"/conversations/{id}/messages", new { content = "Mon secret" });
        await seller.PostAsJsonAsync($"/conversations/{id}/messages", new { content = "Bien noté" });
        string exported = await buyer.GetStringAsync("/me/data");
        Assert.Contains("Mon secret", exported);
        Assert.DoesNotContain("Bien not", exported);

        await HandleAsync(
            new UserDeletedConsumer(Options.Create(new RabbitMqOptions()), _scopes, NullLogger<UserDeletedConsumer>.Instance),
            new UserDeletedEvent(_buyerId, DateTimeOffset.UtcNow));

        ConversationResponse thread = (await seller.GetFromJsonAsync<ConversationResponse>($"/conversations/{id}"))!;
        Assert.Equal("Compte supprimé", thread.OtherName);
        Assert.Equal([OrderStep.Describe(OrderStep.Paid), ChatMessage.ErasedPlaceholder, "Bien noté"], thread.Messages.Select(m => m.Content));
    }
}

/// <summary>Base dédiée : ce test efface tout.</summary>
[Trait("Category", "Integration")]
public sealed class DataResetTests(ChatApiFactory factory) : IClassFixture<ChatApiFactory>
{
    [Fact]
    public async Task Reset_empties_conversations_and_messages()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ChatDbContext db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
        Conversation conversation = new()
        {
            ArticleId = Guid.NewGuid(), BuyerId = Guid.NewGuid(), SellerId = Guid.NewGuid(), ArticleTitle = "t", BuyerName = "a", ShopName = "b",
        };
        db.Conversations.Add(conversation);
        db.Messages.Add(new ChatMessage { ConversationId = conversation.Id.ToString(), SenderId = conversation.BuyerId, Content = "Bonjour" });
        await db.SaveChangesAsync();
        DataResetConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DataResetConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(consumer, new DataResetRequestedEvent(Guid.NewGuid(), DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal(0, await db.Conversations.CountAsync() + await db.Messages.CountAsync());
    }
}
