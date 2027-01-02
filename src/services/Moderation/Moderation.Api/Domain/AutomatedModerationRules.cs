using System.Text.RegularExpressions;
using Collector.Contracts.Events;

namespace Moderation.Api.Domain;

/// <summary>
/// Contrôle automatique du texte et du prix (exigence du contexte : « automatisé le plus possible pour éviter
/// l'intervention humaine »). Une règle sûre refuse ; un simple doute envoie l'article à un administrateur.
/// </summary>
public static partial class AutomatedModerationRules
{
    private const decimal MaxReasonablePrice = 50_000m;
    private const int MinDescriptionLength = 10;

    public static ModerationVerdict Evaluate(ArticleSubmittedEvent article)
    {
        string text = $"{article.Title}\n{article.Description}";
        if (FindRejection(article, text) is { } rejection) return ModerationVerdict.Rejected(rejection);
        if (article.Price > MaxReasonablePrice) return ModerationVerdict.NeedsReview("Prix très élevé.");
        // Un doute, pas un refus : une affiche de film ou un jouet peut contenir ces mots.
        if (TenDigitsPattern().IsMatch(text)) return ModerationVerdict.NeedsReview("Le texte contient peut-être un numéro de téléphone.");
        if (SensitivePattern().IsMatch(text)) return ModerationVerdict.NeedsReview("Le texte évoque un objet interdit à la vente.");
        if (CopyPattern().IsMatch(text)) return ModerationVerdict.NeedsReview("Le texte évoque une copie ou une contrefaçon.");
        return ModerationVerdict.Approved;
    }

    private static string? FindRejection(ArticleSubmittedEvent article, string text)
    {
        if (string.IsNullOrWhiteSpace(article.Title)) return "Titre manquant.";
        if (article.Description.Length < MinDescriptionLength) return $"Description trop courte (minimum {MinDescriptionLength} caractères).";
        if (article.Price <= 0) return "Prix invalide (doit être strictement positif).";
        if (ContactPattern().IsMatch(text)) return "Retirez les coordonnées et les liens : les échanges passent par la messagerie du site.";
        return null;
    }

    /// <summary>Email, téléphone français écrit comme tel, ou adresse web.</summary>
    [GeneratedRegex(
        @"[a-z0-9._%+-]{1,64}@[a-z0-9.-]{1,255}\.[a-z]{2,}"
        + @"|(?<!\d)0[1-9]([ ./-])\d{2}\1\d{2}\1\d{2}\1\d{2}(?!\d)"
        + @"|(\+|(?<!\d)00)33[ ./-]?(\(0\))?[ ./-]?[1-9]([ ./-]?\d{2}){4}(?!\d)"
        + @"|https?://|\bwww\.|\b[a-z0-9-]{2,63}\.(?-i:fr|com|net|org|eu)\b",
        RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex ContactPattern();

    /// <summary>Dix chiffres collés : un téléphone, mais aussi un ISBN ou une référence. Un doute, pas un refus.</summary>
    [GeneratedRegex(@"(?<!\d)0[1-9]\d{8}(?!\d)", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex TenDigitsPattern();

    [GeneratedRegex(@"\b(armes? à feu|munitions? (réelles?|actives?)|explosifs?|drogues?|cannabis|cocaïne|ivoire|passeports?|cartes? d'identité)\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SensitivePattern();

    [GeneratedRegex(@"\b(contrefa[çc]ons?|contrefaits?|r[ée]pliques?|reproductions?|imitations?|copies?)\b", RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex CopyPattern();
}
