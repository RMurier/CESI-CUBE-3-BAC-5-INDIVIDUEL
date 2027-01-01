using System.Globalization;
using System.Net;
using System.Text;

namespace Notification.Api.Infrastructure;

/// <param name="Subject">Objet de l'email.</param>
/// <param name="Title">Titre affiché en grand.</param>
/// <param name="Text">Un ou deux paragraphes, séparés par une ligne vide.</param>
/// <param name="ButtonLabel">Action attendue du destinataire.</param>
/// <param name="ButtonUrl">Lien absolu du bouton, aussi donné en clair sous le bouton.</param>
public sealed record EmailContent(string Subject, string Title, string Text, string ButtonLabel, string ButtonUrl)
{
    /// <summary>Lignes d'un récapitulatif (libellé, valeur) ; la dernière est mise en avant.</summary>
    public IReadOnlyList<(string Label, string Value)> Summary { get; init; } = [];

    /// <summary>Liste de liens (résumé quotidien), avant le bouton.</summary>
    public IReadOnlyList<(string Text, string Url)> Items { get; init; } = [];

    /// <summary>Précision en petits caractères.</summary>
    public string? Note { get; init; }

    /// <summary>Prix à la française, quelle que soit la langue du serveur.</summary>
    public static string Euros(decimal amount) => $"{amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} €";

    /// <summary>Version texte, pour les messageries qui n'affichent pas le HTML et pour les filtres antispam.</summary>
    public string ToPlainText()
    {
        StringBuilder text = new();
        text.Append(Title).Append("\n\n").Append(Text).Append("\n\n");
        foreach ((string label, string value) in Summary) text.Append(label).Append(" : ").Append(value).Append('\n');
        if (Summary.Count > 0) text.Append('\n');
        foreach ((string item, string itemUrl) in Items) text.Append("- ").Append(item).Append("\n  ").Append(itemUrl).Append('\n');
        if (Items.Count > 0) text.Append('\n');
        text.Append(ButtonLabel).Append(" : ").Append(ButtonUrl).Append('\n');
        if (Note is not null) text.Append('\n').Append(Note).Append('\n');
        return text.Append("\nCollector.shop, la vente d'objets de collection entre particuliers.\n").ToString();
    }

    /// <summary>
    /// Mise en page en tableaux et styles en ligne : les messageries (Outlook, Gmail) ignorent le CSS moderne.
    /// Tout texte variable est encodé : un titre d'article vient d'un vendeur.
    /// </summary>
    public string ToHtml()
    {
        string paragraphs = string.Concat(Text.Split("\n\n").Select(p =>
            $"""<p style="margin:0 0 16px;font-size:16px;line-height:1.6;color:#3f3f46;">{Encode(p)}</p>"""));
        string url = Encode(ButtonUrl);
        string note = Note is null ? "" : $"""<p style="margin:24px 0 0;font-size:13px;line-height:1.6;color:#52525b;">{Encode(Note)}</p>""";

        return $"""
            <!doctype html>
            <html lang="fr">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <meta name="color-scheme" content="light">
              <title>{Encode(Subject)}</title>
            </head>
            <body style="margin:0;padding:0;background:#f4f4f5;font-family:Arial,Helvetica,sans-serif;">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f4f4f5;">
                <tr><td align="center" style="padding:32px 16px;">
                  <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:560px;background:#ffffff;border:1px solid #e4e4e7;border-radius:16px;">
                    <tr><td style="padding:24px 32px;border-bottom:1px solid #e4e4e7;font-size:20px;font-weight:bold;color:#17161c;">Collector.shop</td></tr>
                    <tr><td style="padding:32px;">
                      <h1 style="margin:0 0 16px;font-size:24px;line-height:1.3;color:#171717;">{Encode(Title)}</h1>
                      {paragraphs}
                      {SummaryHtml()}
                      {ItemsHtml()}
                      <table role="presentation" cellpadding="0" cellspacing="0" style="margin:8px 0 0;">
                        <tr><td style="background:#1f3fd6;border-radius:8px;"><a href="{url}" style="display:inline-block;padding:14px 28px;font-size:16px;font-weight:bold;color:#ffffff;text-decoration:none;">{Encode(ButtonLabel)}</a></td></tr>
                      </table>
                      {note}
                    </td></tr>
                    <tr><td style="padding:20px 32px;border-top:1px solid #e4e4e7;font-size:12px;line-height:1.6;color:#52525b;">
                      Le bouton ne marche pas ? Copiez ce lien :<br>
                      <a href="{url}" style="color:#52525b;word-break:break-all;">{url}</a>
                    </td></tr>
                  </table>
                  <p style="margin:20px 0 0;font-size:12px;color:#52525b;">Collector.shop, la vente d'objets de collection entre particuliers.</p>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }

    private string ItemsHtml() => string.Concat(Items.Select(i =>
        $"""<p style="margin:0;padding:12px 0;border-top:1px solid #e4e4e7;font-size:15px;line-height:1.5;"><a href="{Encode(i.Url)}" style="color:#1f3fd6;">{Encode(i.Text)}</a></p>"""));

    private string SummaryHtml()
    {
        if (Summary.Count == 0) return "";

        StringBuilder rows = new();
        for (int i = 0; i < Summary.Count; i++)
        {
            string style = i == Summary.Count - 1 ? "font-weight:bold;color:#171717;" : "color:#3f3f46;";
            rows.Append(CultureInfo.InvariantCulture, $"""<tr><td style="padding:8px 0;font-size:15px;{style}">{Encode(Summary[i].Label)}</td><td align="right" style="padding:8px 0;font-size:15px;{style}">{Encode(Summary[i].Value)}</td></tr>""");
        }

        return $"""<table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="margin:8px 0 24px;border-top:1px solid #e4e4e7;border-bottom:1px solid #e4e4e7;">{rows}</table>""";
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);
}

/// <summary>Adresse publique du site, pour les liens des emails (la même que celle autorisée en CORS).</summary>
public static class SiteLinks
{
    public static string SiteUrl(this IConfiguration configuration, string path) =>
        $"{configuration["Cors:FrontendOrigin"]!.TrimEnd('/')}{path}";
}
