using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Collector.Contracts.Events;
using Collector.Messaging;
using Collector.Observability;
using Identity.Api.Contracts;
using Identity.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Identity.Api.Infrastructure;

/// <summary>Inscription, connexion et sessions.</summary>
public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/register", Register).RequireRateLimiting("auth");
        app.MapGet("/auth/confirm-email", ConfirmEmail).AllowAnonymous();
        app.MapPost("/auth/login", Login).RequireRateLimiting("auth");
        app.MapPost("/auth/refresh", Refresh).RequireRateLimiting("auth");
        app.MapPost("/auth/session", CheckSession);
        app.MapPost("/auth/logout", Logout);
        app.MapPost("/auth/become-seller", BecomeSeller).RequireAuthorization();
    }

    private static async Task<IResult> Register(RegisterRequest request, IdentityDbContext db, EmailConfirmationService confirmations, IEventBus eventBus)
    {
        if (await db.Users.AnyAsync(u => u.Email == request.Email))
        {
            return Results.Conflict(new { message = "Un compte existe déjà avec cet email." });
        }

        var user = new User
        {
            Email = request.Email,
            DisplayName = request.DisplayName,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        (string confirmationToken, DateTimeOffset expiresAt) = await confirmations.IssueAsync(user);
        await eventBus.PublishAsync(new EmailConfirmationRequestedEvent(user.Id, user.Email, confirmationToken, expiresAt));

        return Results.Created($"/users/{user.Id}", new { user.Id, user.Email, user.DisplayName });
    }

    // Lien cliqué depuis l'email de confirmation (voir EmailConfirmationRequestedConsumer, Notification.Api) :
    // doit rester un GET simple (pas d'appel JS), donc réponse HTML directe plutôt qu'un redirect vers le frontend.
    private static async Task<IResult> ConfirmEmail(string? token, EmailConfirmationService confirmations, IConfiguration config)
    {
        // Lien tronqué par un client mail : même page qu'un jeton inconnu, pas le 400 nu du framework.
        bool confirmed = !string.IsNullOrEmpty(token) && await confirmations.ConfirmAsync(token);
        string frontendOrigin = config["Cors:FrontendOrigin"]!;
        return confirmed ? EmailConfirmationPage.Confirmed(frontendOrigin) : EmailConfirmationPage.Invalid(frontendOrigin);
    }

    private static async Task<IResult> Login(
        LoginRequest request, IdentityDbContext db, JwtTokenService tokenService, RefreshTokenService refreshTokens, IOmniaClient omnia, IOptions<AdminOptions> admins, IOptions<JwtOptions> jwt, ILoggerFactory loggerFactory)
    {
        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == request.Email);
        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            LoginFailureLog.InvalidCredentials(loggerFactory.CreateLogger(LoginFailureLog.Category), LoginFailureLog.EmailHash(request.Email, jwt.Value.SigningKey));
            return Results.Unauthorized();
        }
        if (user.IsSuspended)
        {
            LoginFailureLog.Suspended(loggerFactory.CreateLogger(LoginFailureLog.Category), LoginFailureLog.EmailHash(request.Email, jwt.Value.SigningKey));
            return SuspendedAccount.Response();
        }
        if (admins.Value.SyncAdminRole(user)) await db.SaveChangesAsync();

        var token = tokenService.IssueToken(user);
        var refreshToken = await refreshTokens.IssueAsync(user);
        await omnia.TrackLoginAsync(user.Id.ToString());
        return Results.Ok(new { accessToken = token, refreshToken, roles = user.Roles() });
    }

    private static async Task<IResult> Refresh(
        RefreshRequest request, IdentityDbContext db, JwtTokenService tokenService, RefreshTokenService refreshTokens, IOptions<AdminOptions> admins, CancellationToken cancellationToken)
    {
        if (await refreshTokens.BelongsToSuspendedAccountAsync(request.RefreshToken, cancellationToken)) return SuspendedAccount.Response();
        User? user = await refreshTokens.ConsumeAsync(request.RefreshToken);
        if (user is null) return Results.Unauthorized();
        if (admins.Value.SyncAdminRole(user)) await db.SaveChangesAsync(cancellationToken);

        var token = tokenService.IssueToken(user);
        var refreshToken = await refreshTokens.IssueAsync(user);
        return Results.Ok(new { accessToken = token, refreshToken, roles = user.Roles() });
    }

    // Interrogé par le site pendant une session ouverte : c'est ce qui déconnecte un compte suspendu.
    // Par jeton de rafraîchissement et non par JWT, qui expire au bout de 15 min sans activité.
    private static async Task<IResult> CheckSession(RefreshRequest request, RefreshTokenService refreshTokens, CancellationToken cancellationToken) =>
        await refreshTokens.BelongsToSuspendedAccountAsync(request.RefreshToken, cancellationToken)
            ? SuspendedAccount.Response()
            : Results.NoContent();

    private static async Task<IResult> Logout(RefreshRequest request, RefreshTokenService refreshTokens)
    {
        await refreshTokens.RevokeAsync(request.RefreshToken);
        return Results.NoContent();
    }

    private static async Task<IResult> BecomeSeller(ClaimsPrincipal principal, IdentityDbContext db)
    {
        var userId = Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        var user = await db.Users.FindAsync(userId);
        if (user is null) return Results.NotFound();

        user.IsSeller = true;
        await db.SaveChangesAsync();
        return Results.Ok(new { user.Id, roles = user.Roles() });
    }
}
