using System.Net;
using System.Text;

namespace Identity.Api.Infrastructure;

/// <summary>
/// Page ouverte depuis le lien reçu par email. Servie par Identity sans redirection (ADR 0029), elle
/// reprend donc en CSS autonome le style du frontend (couleurs, logo, bouton, thème sombre).
/// </summary>
public static class EmailConfirmationPage
{
    // Le charset est obligatoire : sans lui, le navigateur affiche « confirmÃ© ».
    private const string ContentType = "text/html; charset=utf-8";

    public static IResult Confirmed(string homeUrl) => Results.Content(
        Render(homeUrl, "✓", "#16a34a", "Adresse email confirmée",
            "Merci, votre compte Collector.shop est prêt. Vous pouvez retourner sur le site."),
        ContentType, Encoding.UTF8);

    public static IResult Invalid(string homeUrl) => Results.Content(
        Render(homeUrl, "!", "#dc2626", "Lien invalide ou expiré",
            "Ce lien de confirmation ne fonctionne plus : il est valable 48 heures. Vous pouvez quand même vous connecter et utiliser votre compte."),
        ContentType, Encoding.UTF8, StatusCodes.Status400BadRequest);

    private static string Render(string homeUrl, string icon, string iconColor, string title, string message) => $$"""
        <!doctype html>
        <html lang="fr">
        <head>
          <meta charset="utf-8">
          <meta name="viewport" content="width=device-width, initial-scale=1">
          <meta name="robots" content="noindex">
          <title>{{title}} | Collector.shop</title>
          <style>
            :root { color-scheme: light dark; --bg: #fff; --fg: #171717; --muted: #52525b; --line: rgba(0,0,0,.08); --hover: #383838; }
            @media (prefers-color-scheme: dark) {
              :root { --bg: #0a0a0a; --fg: #ededed; --muted: #a1a1aa; --line: rgba(255,255,255,.145); --hover: #ccc; }
            }
            * { box-sizing: border-box; }
            body { margin: 0; min-height: 100vh; display: flex; flex-direction: column; background: var(--bg); color: var(--fg); font-family: Arial, Helvetica, sans-serif; }
            header { border-bottom: 1px solid var(--line); }
            header a { display: block; max-width: 64rem; margin: 0 auto; padding: 1rem 1.5rem; color: inherit; font-size: 1.125rem; font-weight: 600; text-decoration: none; }
            header span { color: #a1a1aa; }
            main { flex: 1; display: flex; align-items: center; justify-content: center; padding: 2.5rem 1.5rem; }
            section { width: 100%; max-width: 28rem; padding: 2.5rem 2rem; border: 1px solid var(--line); border-radius: 1rem; text-align: center; }
            .icon { width: 3.5rem; height: 3.5rem; margin: 0 auto 1.5rem; border-radius: 50%; background: {{iconColor}}; color: #fff; font-size: 1.75rem; font-weight: 700; line-height: 3.5rem; }
            h1 { margin: 0 0 .75rem; font-size: 1.5rem; font-weight: 600; }
            p { margin: 0 0 2rem; color: var(--muted); line-height: 1.6; }
            .button { display: inline-block; padding: .625rem 1.5rem; border-radius: 999px; background: var(--fg); color: var(--bg); text-decoration: none; }
            .button:hover, .button:focus-visible { background: var(--hover); }
          </style>
        </head>
        <body>
          <header><a href="{{WebUtility.HtmlEncode(homeUrl)}}" rel="noreferrer">Collector<span>.shop</span></a></header>
          <main>
            <section>
              <div class="icon" aria-hidden="true">{{icon}}</div>
              <h1>{{title}}</h1>
              <p>{{message}}</p>
              <a class="button" href="{{WebUtility.HtmlEncode(homeUrl)}}" rel="noreferrer">Retour à l'accueil</a>
            </section>
          </main>
        </body>
        </html>
        """;
}
