using Collector.Contracts.Events;
using Moderation.Api.Domain;
using Xunit;

namespace Moderation.Api.Tests;

[Trait("Category", "Unit")]
public sealed class AutomatedModerationRulesTests
{
    private static ArticleSubmittedEvent ValidArticle(decimal price = 49.90m, string description = "Figurine Hasbro vintage en excellent état.", string title = "Figurine Star Wars") =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), title, description, price, 4.90m, DateTimeOffset.UtcNow);

    [Fact]
    public void A_well_formed_article_is_approved()
    {
        var (approved, reason) = AutomatedModerationRules.Evaluate(ValidArticle());

        Assert.True(approved);
        Assert.Null(reason);
    }

    [Fact]
    public void An_article_with_a_zero_price_is_rejected()
    {
        var (approved, reason) = AutomatedModerationRules.Evaluate(ValidArticle(price: 0m));

        Assert.False(approved);
        Assert.Contains("Prix invalide", reason);
    }

    [Fact]
    public void An_article_with_a_suspiciously_high_price_is_rejected()
    {
        var (approved, reason) = AutomatedModerationRules.Evaluate(ValidArticle(price: 100_000m));

        Assert.False(approved);
        Assert.Contains("Prix suspect", reason);
    }

    [Fact]
    public void An_article_with_a_too_short_description_is_rejected()
    {
        var (approved, reason) = AutomatedModerationRules.Evaluate(ValidArticle(description: "Top"));

        Assert.False(approved);
        Assert.Contains("Description trop courte", reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_article_without_a_title_is_rejected(string title)
    {
        (bool approved, string? reason) = AutomatedModerationRules.Evaluate(ValidArticle(title: title));

        Assert.False(approved);
        Assert.Equal("Titre manquant.", reason);
    }
}
