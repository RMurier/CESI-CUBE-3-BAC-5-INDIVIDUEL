using Collector.Observability;
using Identity.Api.Contracts;

namespace Identity.Api.Infrastructure;

/// <summary>Erreurs du site et alertes Grafana, relayées vers Omnia.</summary>
public static class MonitoringEndpoints
{
    public static void MapMonitoringEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/logs/client-error", LogClientError).AllowAnonymous();
        app.MapGet("/debug/omnia-test", ThrowTestError).AllowAnonymous();
        app.MapPost("/alerts/grafana", RelayGrafanaAlert).AllowAnonymous();
    }

    // Pas de gateway dédié parmi les 5 services : le frontend remonte ses erreurs ici (Identity est
    // le service que toute session, connectée ou pas, touche déjà pour l'auth).
    private static async Task<IResult> LogClientError(ClientErrorRequest request, IOmniaClient omnia)
    {
        await omnia.SendLogAsync(
            category: "FrontendError",
            level: "error",
            message: request.Message,
            // category est préfixée par le nom du service qui relaie l'appel ("Identity.FrontendError"),
            // pas par l'origine réelle de l'erreur : on la précise explicitement pour ne pas laisser croire
            // que c'est Identity qui a planté alors que c'est le navigateur.
            payload: new { service = "Frontend", source = request.Source, stackTrace = request.StackTrace, url = request.Url });
        return Results.NoContent();
    }

    // Déclenche volontairement une exception non gérée, pour valider de bout en bout l'envoi vers Omnia
    // (UseExceptionHandler -> IOmniaClient -> dashboard) sans attendre un vrai bug. Conservé en
    // permanence (utile en démo) : le nom d'environnement (Development/Staging/Production, cf.
    // configmap.yaml) et un jeton aléatoire sont inclus dans le message pour distinguer dans le
    // dashboard Omnia les appels faits depuis dev/uat/prod.
    private static IResult ThrowTestError(IWebHostEnvironment env)
    {
        var token = Random.Shared.Next(1000, 9999);
        throw new InvalidOperationException($"Test manuel de l'intégration Omnia [{env.EnvironmentName}] #{token}.");
    }

    // Cible du contact point webhook de Grafana (voir infra/grafana) : relaie ses alertes vers Omnia,
    // qui n'a pas de mécanisme d'ingestion dédié aux alertes infra et exige de toute façon une requête
    // signée (HMAC) qu'un simple webhook Grafana ne sait pas produire. Appelé uniquement en DNS interne
    // au cluster (http://collector-identity.<namespace>/alerts/grafana) : jamais exposé par Traefik,
    // donc pas besoin d'authentification en plus de l'isolation réseau déjà en place (NetworkPolicy).
    private static async Task<IResult> RelayGrafanaAlert(System.Text.Json.JsonElement payload, IOmniaClient omnia)
    {
        var title = payload.TryGetProperty("title", out var t) ? t.GetString() : null;
        var status = payload.TryGetProperty("status", out var s) ? s.GetString() : "unknown";

        await omnia.SendLogAsync(
            category: "InfrastructureAlert",
            // "resolved" n'est pas une erreur : juste de l'information (l'alerte s'est résorbée).
            level: status == "resolved" ? "info" : "error",
            message: title ?? "Alerte Grafana",
            payload: new { service = "Grafana", status, raw = payload });
        return Results.NoContent();
    }
}
