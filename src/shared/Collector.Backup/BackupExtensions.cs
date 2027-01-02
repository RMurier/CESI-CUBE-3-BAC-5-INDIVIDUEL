using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Collector.Backup;

public static class BackupExtensions
{
    public const string RestoreArgument = "--restore";

    /// <summary>
    /// Route appelée chaque nuit par Airflow (DAG collector_db_backup). Protégée par la clé X-Maintenance-Key et, sur le
    /// cluster, réservée à l'adresse du serveur Airflow (maintenance.allowedCidrs).
    /// </summary>
    public static void MapDatabaseBackup<TContext>(this IEndpointRouteBuilder app) where TContext : DbContext =>
        app.MapGet("/internal/backup", (HttpContext context) =>
            {
                // ZipArchive termine chaque fichier par une écriture synchrone, refusée par défaut : autorisée pour cette seule réponse.
                context.Features.GetRequiredFeature<IHttpBodyControlFeature>().AllowSynchronousIO = true;
                return Results.Stream(
                    output => DatabaseBackup.WriteAsync(context.RequestServices.GetRequiredService<TContext>(), output, context.RequestAborted),
                    "application/zip");
            })
            .AddEndpointFilter(RequireMaintenanceKey);

    /// <summary>
    /// Commande de restauration, à la place du démarrage du service :
    /// <c>kubectl exec -i deploy/collector-catalog -- dotnet Catalog.Api.dll --restore &lt; catalog.zip</c>.
    /// </summary>
    /// <returns>Vrai si la commande a été demandée : le service ne doit alors pas démarrer.</returns>
    public static async Task<bool> RestoreDatabaseIfAskedAsync<TContext>(this WebApplication app, string[] args) where TContext : DbContext
    {
        if (!args.Contains(RestoreArgument)) return false;

        // Lire un ZIP demande d'aller à la fin du fichier, impossible sur l'entrée standard.
        string path = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        await using FileStream file = new(path, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        await using (Stream input = Console.OpenStandardInput()) await input.CopyToAsync(file);
        file.Position = 0;

        await using AsyncServiceScope scope = app.Services.CreateAsyncScope();
        IReadOnlyDictionary<string, long> restored =
            await DatabaseRestore.RunAsync(scope.ServiceProvider.GetRequiredService<TContext>(), file, CancellationToken.None);
        foreach ((string table, long rows) in restored) Console.WriteLine($"{table} : {rows} lignes restaurées");
        return true;
    }

    private static async ValueTask<object?> RequireMaintenanceKey(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        string? expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Maintenance:ApiKey"];
        // 503 et non 404 : Airflow prend un 404 pour une version sans sauvegarde et n'alerterait pas.
        if (string.IsNullOrWhiteSpace(expected)) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

        string provided = context.HttpContext.Request.Headers["X-Maintenance-Key"].ToString();
        // Comparaison à temps constant : ne pas laisser fuiter la clé par le temps de réponse.
        bool valid = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
        return valid ? await next(context) : Results.Unauthorized();
    }
}
