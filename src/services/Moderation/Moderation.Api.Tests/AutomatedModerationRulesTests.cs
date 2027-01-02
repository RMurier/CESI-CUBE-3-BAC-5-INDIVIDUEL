using Collector.Contracts.Events;
using Moderation.Api.Domain;
using Xunit;

namespace Moderation.Api.Tests;

[Trait("Category", "Unit")]
public sealed class AutomatedModerationRulesTests
{
    private static ArticleSubmittedEvent ValidArticle(
        decimal price = 49.90m, string description = "Figurine Hasbro vintage en excellent état.", string title = "Figurine Star Wars") =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), title, description, price, 4.90m, DateTimeOffset.UtcNow);

    [Theory]
    [InlineData("Figurine Hasbro vintage en excellent état.")]
    [InlineData("Console de 1989, modèle 0045496710019, testée avec 12 jeux. Boîte de 20 x 15 x 8 cm.")]
    [InlineData("Magazine paru le 01-02-1985 12 pages, très bon état.")]
    public void A_well_formed_article_is_approved(string description)
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(description: description));

        Assert.Equal(ModerationVerdict.Approved, verdict);
    }

    [Fact]
    public void An_article_with_a_zero_price_is_rejected()
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(price: 0m));

        Assert.Equal(ModerationOutcome.Rejected, verdict.Outcome);
        Assert.Contains("Prix invalide", verdict.Reason);
    }

    [Fact]
    public void An_article_with_a_too_short_description_is_rejected()
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(description: "Top"));

        Assert.Equal(ModerationOutcome.Rejected, verdict.Outcome);
        Assert.Contains("Description trop courte", verdict.Reason);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_article_without_a_title_is_rejected(string title)
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(title: title));

        Assert.Equal(ModerationVerdict.Rejected("Titre manquant."), verdict);
    }

    [Theory]
    [InlineData("Très bel objet, écrivez-moi à Jean.Dupont@exemple.fr")]
    [InlineData("Très bel objet, appelez le 06 12 34 56 78")]
    [InlineData("Très bel objet, appelez le +33612345678.")]
    [InlineData("Très bel objet, appelez le 06/12/34/56/78")]
    [InlineData("Très bel objet, appelez le 0033612345678")]
    [InlineData("Très bel objet, appelez le +33 (0)6 12 34 56 78")]
    [InlineData("Plus de photos sur https://exemple.fr/objet")]
    [InlineData("Plus de photos sur exemple.fr/objet")]
    public void Contact_details_or_a_link_are_rejected(string description)
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(description: description));

        Assert.Equal(ModerationOutcome.Rejected, verdict.Outcome);
        Assert.Contains("coordonnées", verdict.Reason);
    }

    [Theory]
    [InlineData("Réplique d'un casque de 1977, très détaillée")]
    [InlineData("C'est une copie du casque de 1977")]
    [InlineData("Affiche du film Cannabis, encadrée")]
    [InlineData("Livre, ISBN 0747532699, première édition")]
    public void A_doubtful_text_is_left_to_an_administrator(string description)
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(description: description));

        Assert.Equal(ModerationOutcome.NeedsReview, verdict.Outcome);
    }

    [Fact]
    public void A_suspiciously_high_price_is_left_to_an_administrator()
    {
        ModerationVerdict verdict = AutomatedModerationRules.Evaluate(ValidArticle(price: 100_000m));

        Assert.Equal(ModerationVerdict.NeedsReview("Prix très élevé."), verdict);
    }
}
