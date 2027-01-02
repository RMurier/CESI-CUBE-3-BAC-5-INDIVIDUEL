using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moderation.Api.Infrastructure;
using Moderation.Api.Messaging;
using Xunit;

namespace Moderation.Api.Tests;

[Trait("Category", "Integration")]
public sealed class ConsumerTests(ModerationApiFactory factory) : IClassFixture<ModerationApiFactory>
{
    private static ArticleSubmittedEvent Submitted(Guid articleId, decimal price, string description) =>
        new(articleId, Guid.NewGuid(), Guid.NewGuid(), "Figurine", description, price, 5m, DateTimeOffset.UtcNow, [Guid.NewGuid()]);

    [Fact]
    public async Task Submitted_article_is_approved_persisted_and_result_published()
    {
        var consumer = new ArticleSubmittedConsumer(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ArticleSubmittedConsumer>.Instance);
        var articleId = Guid.NewGuid();

        using var scope = factory.Services.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, Submitted(articleId, 20m, "Une belle description"), scope.ServiceProvider);

        var db = scope.ServiceProvider.GetRequiredService<ModerationDbContext>();
        var decision = await db.Decisions.SingleAsync(d => d.ArticleId == articleId);
        Assert.True(decision.Approved);
        Assert.Contains(factory.EventBus.PublishedOf<ArticleModerationResultEvent>(), e => e.ArticleId == articleId && e.Approved);
    }

    [Fact]
    public async Task Submitted_article_with_invalid_price_is_rejected()
    {
        var consumer = new ArticleSubmittedConsumer(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ArticleSubmittedConsumer>.Instance);
        var articleId = Guid.NewGuid();

        using var scope = factory.Services.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, Submitted(articleId, 0m, "Une belle description"), scope.ServiceProvider);

        var db = scope.ServiceProvider.GetRequiredService<ModerationDbContext>();
        var decision = await db.Decisions.SingleAsync(d => d.ArticleId == articleId);
        Assert.False(decision.Approved);
        Assert.NotNull(decision.RejectionReason);
    }

    [Fact]
    public async Task A_doubtful_article_is_sent_to_an_administrator()
    {
        ArticleSubmittedConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<ArticleSubmittedConsumer>.Instance);
        Guid articleId = Guid.NewGuid();

        using IServiceScope scope = factory.Services.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, Submitted(articleId, 60_000m, "Une belle description"), scope.ServiceProvider);

        ArticleModerationResultEvent result = factory.EventBus.PublishedOf<ArticleModerationResultEvent>().Single(e => e.ArticleId == articleId);
        Assert.False(result.Approved);
        Assert.True(result.NeedsReview);
    }

    [Theory]
    [InlineData(100, 110, true)]
    [InlineData(100, 300, false)]
    [InlineData(0, 10, false)]
    public async Task Price_change_is_flagged_when_variation_exceeds_50_percent(decimal previous, decimal current, bool approved)
    {
        var consumer = new PriceChangedConsumer(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<PriceChangedConsumer>.Instance);
        var articleId = Guid.NewGuid();

        using var scope = factory.Services.CreateScope();
        await ConsumerTestHelper.HandleAsync(consumer, new PriceChangedEvent(articleId, "Article de test", previous, current, DateTimeOffset.UtcNow), scope.ServiceProvider);

        var db = scope.ServiceProvider.GetRequiredService<ModerationDbContext>();
        var decision = await db.Decisions.SingleAsync(d => d.ArticleId == articleId);
        Assert.Equal(approved, decision.Approved);
        Assert.Equal(approved, decision.RejectionReason is null);
    }
}

/// <summary>Base dédiée : ce test efface tout.</summary>
[Trait("Category", "Integration")]
public sealed class DataResetTests(ModerationApiFactory factory) : IClassFixture<ModerationApiFactory>
{
    [Fact]
    public async Task Reset_empties_every_table()
    {
        using IServiceScope scope = factory.Services.CreateScope();
        ModerationDbContext db = scope.ServiceProvider.GetRequiredService<ModerationDbContext>();
        db.Decisions.Add(new Domain.ModerationDecision { ArticleId = Guid.NewGuid(), Approved = true });
        await db.SaveChangesAsync();
        DataResetConsumer consumer = new(
            Options.Create(new RabbitMqOptions()), factory.Services.GetRequiredService<IServiceScopeFactory>(), NullLogger<DataResetConsumer>.Instance);

        await ConsumerTestHelper.HandleAsync(consumer, new DataResetRequestedEvent(Guid.NewGuid(), DateTimeOffset.UtcNow), scope.ServiceProvider);

        Assert.Equal(0, await db.Decisions.CountAsync());
    }
}
