using System.Security.Cryptography;
using System.Text;
using Notification.Api.Infrastructure;

namespace Notification.Api.Endpoints;

/// <summary>Traitements pilotés par Airflow, protégés par la clé partagée X-Maintenance-Key .</summary>
public static class MaintenanceEndpoints
{
    public static void MapMaintenanceEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPost("/internal/maintenance/send-digests", (DigestSender sender, CancellationToken cancellationToken) => sender.SendAsync(cancellationToken))
            .AddEndpointFilter(RequireMaintenanceKey);

    private static async ValueTask<object?> RequireMaintenanceKey(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        string? expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["Maintenance:ApiKey"];
        // 503 et non 404 : Airflow prend un 404 pour une version sans résumé et n'alerterait pas.
        if (string.IsNullOrWhiteSpace(expected)) return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);

        string provided = context.HttpContext.Request.Headers["X-Maintenance-Key"].ToString();
        bool ok = CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(provided), Encoding.UTF8.GetBytes(expected));
        return ok ? await next(context) : Results.Unauthorized();
    }
}
