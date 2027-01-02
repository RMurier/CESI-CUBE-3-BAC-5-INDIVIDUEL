using Collector.Testing;
using Chat.Api.Domain;
using Chat.Api.Infrastructure;
using Xunit;

namespace Chat.Api.Tests;

[Trait("Category", "Integration")]
public sealed class DatabaseBackupTests(ChatApiFactory factory) : DatabaseBackupTestsBase<Program, ChatDbContext>(factory), IClassFixture<ChatApiFactory>
{
    protected override object[] SampleRows()
    {
        Guid conversationId = Guid.NewGuid();
        Guid buyerId = Guid.NewGuid();
        return
        [
            new Conversation
            {
                Id = conversationId, ArticleId = Guid.NewGuid(), BuyerId = buyerId, SellerId = Guid.NewGuid(),
                ArticleTitle = "Épée", BuyerName = "Zoé", ShopName = "Boutique",
            },
            new ChatMessage { ConversationId = conversationId.ToString(), SenderId = buyerId, Content = "Bonjour 👋\nDisponible ?" },
            new ChatMessage { ConversationId = conversationId.ToString(), SenderId = buyerId, Content = "x", DeletedAt = DateTimeOffset.UtcNow },
        ];
    }
}
