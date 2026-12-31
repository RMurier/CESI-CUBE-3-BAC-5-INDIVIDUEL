using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Chat.Api.Infrastructure;
using Collector.Testing;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Xunit;

namespace Chat.Api.Tests;

[Trait("Category", "Integration")]
public sealed class ConversationEndpointsTests(ChatApiFactory factory) : IClassFixture<ChatApiFactory>
{
    private readonly Guid _buyerId = Guid.NewGuid();
    private readonly Guid _sellerId = Guid.NewGuid();

    private HttpClient ClientFor(Guid userId)
    {
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenFactory.IssueToken(userId, "Buyer"));
        return client;
    }

    private Guid AddArticle()
    {
        Guid articleId = Guid.NewGuid();
        factory.Catalog.Articles[articleId] = new ArticleSeller("Game Boy", _sellerId, "Pixel");
        return articleId;
    }

    private async Task<Guid> OpenAsync(Guid articleId)
    {
        HttpResponseMessage response = await ClientFor(_buyerId).PostAsJsonAsync("/conversations", new { articleId });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<ConversationOpenedResponse>())!.Id;
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, Guid conversationId, string content) =>
        client.PostAsJsonAsync($"/conversations/{conversationId}/messages", new { content });

    private static Task<HttpResponseMessage> ReadAsync(HttpClient client, Guid conversationId, Guid lastMessageId) =>
        client.PostAsJsonAsync($"/conversations/{conversationId}/read", new { lastMessageId });

    private static async Task<int> UnreadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync<UnreadCountResponse>("/conversations/unread-count"))!.Count;

    [Fact]
    public async Task Buyer_and_seller_exchange_messages_about_an_article()
    {
        Guid articleId = AddArticle();
        Guid id = await OpenAsync(articleId);
        HttpClient buyer = ClientFor(_buyerId);
        HttpClient seller = ClientFor(_sellerId);
        Assert.Empty((await seller.GetFromJsonAsync<List<ConversationSummary>>("/conversations"))!);

        await SendAsync(buyer, id, "Toujours disponible ?");
        Assert.Equal(1, await UnreadAsync(seller));
        Assert.Equal(0, await UnreadAsync(buyer));
        await SendAsync(seller, id, "Oui !");

        ConversationResponse thread = (await buyer.GetFromJsonAsync<ConversationResponse>($"/conversations/{id}"))!;
        Assert.Equal((articleId, "Game Boy", "Pixel"), (thread.ArticleId, thread.ArticleTitle, thread.OtherName));
        Assert.Equal(
            [(_buyerId, "Toujours disponible ?"), (_sellerId, "Oui !")],
            thread.Messages.Select(m => (m.SenderId, m.Content)));

        ConversationSummary summary = Assert.Single((await buyer.GetFromJsonAsync<List<ConversationSummary>>("/conversations"))!);
        Assert.Equal(("Oui !", 1), (summary.LastMessage, summary.UnreadCount));
        Assert.Equal(HttpStatusCode.NoContent, (await ReadAsync(buyer, id, thread.Messages[^1].Id)).StatusCode);
        Assert.Equal(0, await UnreadAsync(buyer));
    }

    [Fact]
    public async Task A_message_which_was_not_displayed_yet_stays_unread()
    {
        Guid id = await OpenAsync(AddArticle());
        HttpClient buyer = ClientFor(_buyerId);
        HttpClient seller = ClientFor(_sellerId);
        MessageResponse displayed = (await (await SendAsync(seller, id, "Un")).Content.ReadFromJsonAsync<MessageResponse>())!;
        await SendAsync(seller, id, "Deux");

        await ReadAsync(buyer, id, displayed.Id);
        await SendAsync(buyer, id, "Ma réponse");

        Assert.Equal(1, await UnreadAsync(buyer));
    }

    [Fact]
    public async Task Contacting_the_seller_again_reopens_the_same_conversation()
    {
        Guid articleId = AddArticle();

        Assert.Equal(await OpenAsync(articleId), await OpenAsync(articleId));
    }

    [Fact]
    public async Task A_third_party_can_neither_read_nor_write_in_a_conversation()
    {
        Guid id = await OpenAsync(AddArticle());
        await SendAsync(ClientFor(_buyerId), id, "Message privé");
        HttpClient stranger = ClientFor(Guid.NewGuid());

        Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync($"/conversations/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await SendAsync(stranger, id, "Coucou")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ReadAsync(stranger, id, Guid.NewGuid())).StatusCode);
        Assert.Empty((await stranger.GetFromJsonAsync<List<ConversationSummary>>("/conversations"))!);
    }

    [Fact]
    public async Task Email_addresses_and_phone_numbers_are_masked()
    {
        Guid id = await OpenAsync(AddArticle());

        HttpResponseMessage response = await SendAsync(ClientFor(_buyerId), id, "Écris à bob@test.fr ou au 06 12 34 56 78");

        Assert.Equal("Écris à [email masqué] ou au [téléphone masqué]", (await response.Content.ReadFromJsonAsync<MessageResponse>())!.Content);
    }

    [Fact]
    public async Task Empty_and_oversized_messages_are_refused_but_a_long_one_full_of_masked_data_fits()
    {
        Guid id = await OpenAsync(AddArticle());
        HttpClient buyer = ClientFor(_buyerId);

        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(buyer, id, "   ")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await SendAsync(buyer, id, new string('a', 1001))).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await SendAsync(buyer, id, string.Concat(Enumerable.Repeat("a@b.cc ", 142)))).StatusCode);
    }

    [Fact]
    public async Task A_seller_cannot_contact_themselves_and_an_unknown_article_is_refused()
    {
        HttpResponseMessage own = await ClientFor(_sellerId).PostAsJsonAsync("/conversations", new { articleId = AddArticle() });
        HttpResponseMessage unknown = await ClientFor(_buyerId).PostAsJsonAsync("/conversations", new { articleId = Guid.NewGuid() });

        Assert.Equal(HttpStatusCode.BadRequest, own.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
    }

    [Fact]
    public async Task A_Catalog_outage_is_reported()
    {
        factory.Catalog.Unreachable = true;
        try
        {
            HttpResponseMessage response = await ClientFor(_buyerId).PostAsJsonAsync("/conversations", new { articleId = AddArticle() });
            Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
        }
        finally
        {
            factory.Catalog.Unreachable = false;
        }
    }

    [Fact]
    public async Task Messages_reach_the_other_participant_live_and_nobody_else()
    {
        Guid id = await OpenAsync(AddArticle());
        TaskCompletionSource<MessageResponse> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        bool leaked = false;
        await using HubConnection seller = await ConnectAsync(_sellerId, message => received.TrySetResult(message));
        await using HubConnection stranger = await ConnectAsync(Guid.NewGuid(), _ => leaked = true);

        await SendAsync(ClientFor(_buyerId), id, "En direct");

        Assert.Equal("En direct", (await received.Task.WaitAsync(TimeSpan.FromSeconds(10))).Content);
        Assert.False(leaked);
    }

    [Fact]
    public async Task Without_a_token_everything_is_rejected()
    {
        HttpResponseMessage response = await factory.CreateClient().GetAsync("/conversations");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private async Task<HubConnection> ConnectAsync(Guid userId, Action<MessageResponse> onMessage)
    {
        HubConnection connection = new HubConnectionBuilder()
            .WithUrl(new Uri(factory.Server.BaseAddress, "hubs/chat"), options =>
            {
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.Transports = HttpTransportType.LongPolling;
                options.AccessTokenProvider = () => Task.FromResult<string?>(TestJwtTokenFactory.IssueToken(userId, "Buyer"));
            })
            .Build();
        connection.On("MessageReceived", onMessage);
        await connection.StartAsync();
        return connection;
    }
}
