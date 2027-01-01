using System.Text.Json;
using System.Threading.RateLimiting;
using Identity.Api.Contracts;
using Microsoft.AspNetCore.RateLimiting;

namespace Identity.Api.Infrastructure;

/// <summary>Anti brute-force / credential stuffing : fenêtre fixe par IP sur les endpoints d'authentification.</summary>
public static class AuthRateLimiting
{
    public static IServiceCollection AddAuthRateLimiting(this IServiceCollection services, JwtOptions jwtOptions) => services.AddRateLimiter(options =>
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
        options.OnRejected = (context, cancellationToken) => LogRejectionAsync(context.HttpContext, jwtOptions.SigningKey, cancellationToken);
        // Config lue à la requête (et non au démarrage) pour pouvoir être surchargée par les tests.
        options.AddPolicy("auth", httpContext =>
        {
            var config = httpContext.RequestServices.GetRequiredService<IConfiguration>();
            return RateLimitPartition.GetFixedWindowLimiter(
                httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = config.GetValue("RateLimiting:AuthPermitLimit", 10),
                    Window = TimeSpan.FromSeconds(config.GetValue("RateLimiting:AuthWindowSeconds", 60)),
                    QueueLimit = 0,
                });
        });
    });

    /// <summary>
    /// Trace chaque rejet dans Omnia (via ILogger, cf. LoginFailureLog) pour repérer une rafale de
    /// force brute ; le code 429 est déjà posé avant cet appel.
    /// </summary>
    private static async ValueTask LogRejectionAsync(HttpContext httpContext, string signingKey, CancellationToken cancellationToken)
    {
        ILogger logger = httpContext.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(LoginFailureLog.Category);
        string route = httpContext.Request.Path.Value ?? string.Empty;
        string? email = await ReadLoginEmailAsync(httpContext.Request, route, cancellationToken);
        if (string.IsNullOrWhiteSpace(email))
        {
            LoginFailureLog.RateLimitedWithoutEmail(logger, route);
        }
        else
        {
            LoginFailureLog.RateLimited(logger, LoginFailureLog.EmailHash(email, signingKey));
        }
    }

    private static async Task<string?> ReadLoginEmailAsync(HttpRequest request, string route, CancellationToken cancellationToken)
    {
        // Corps lu seulement s'il est petit et de taille annoncée : un rejet ne doit pas coûter la lecture
        // d'un corps arbitrairement gros envoyé par l'attaquant.
        if (!string.Equals(route.TrimEnd('/'), "/auth/login", StringComparison.OrdinalIgnoreCase) || request.ContentLength is not (> 0 and <= 4096))
        {
            return null;
        }

        try
        {
            return (await request.ReadFromJsonAsync<LoginRequest>(cancellationToken))?.Email;
        }
        catch (Exception ex) when (ex is JsonException or BadHttpRequestException or InvalidOperationException or IOException or OperationCanceledException)
        {
            return null; // corps illisible : on journalise quand même, sans hash
        }
    }
}
