using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Collector.Contracts.Events;
using Collector.Messaging;
using Identity.Api.Contracts;
using Identity.Api.Domain;
using Microsoft.EntityFrameworkCore.Storage;

namespace Identity.Api.Infrastructure;

/// <summary>Mot de passe oublié, changement de mot de passe et de nom affiché.</summary>
public static class ProfileEndpoints
{
    private const int MaxNameLength = 128;

    public static void MapProfileEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/auth/forgot-password", async (
            ForgotPasswordRequest request, PasswordService passwords, ILogger<PasswordService> logger, CancellationToken cancellationToken) =>
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(request.Email)) await passwords.RequestResetAsync(request.Email.Trim(), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Une erreur ne survient que si le compte existe : la montrer le révélerait.
                logger.LogError(ex, "Lien de mot de passe oublié non envoyé");
            }
            // Même réponse que le compte existe ou non : sinon on pourrait deviner qui est inscrit.
            return Results.Accepted();
        }).RequireRateLimiting("auth");

        app.MapPost("/auth/reset-password", async (ResetPasswordRequest request, PasswordService passwords, CancellationToken cancellationToken) =>
        {
            if (!PasswordService.IsAcceptable(request.Password)) return Results.BadRequest(new { message = PasswordService.TooShort });
            return !string.IsNullOrEmpty(request.Token) && await passwords.ResetAsync(request.Token, request.Password!, cancellationToken)
                ? Results.NoContent()
                : Results.BadRequest(new { message = "Ce lien n'est plus valable. Demandez-en un nouveau." });
        }).RequireRateLimiting("auth");

        app.MapPut("/me/password", ChangePassword).RequireAuthorization().RequireRateLimiting("auth");
        app.MapPut("/me/profile", UpdateProfile).RequireAuthorization();
    }

    private static async Task<IResult> ChangePassword(
        ChangePasswordRequest request,
        ClaimsPrincipal principal,
        IdentityDbContext db,
        PasswordService passwords,
        JwtTokenService tokens,
        RefreshTokenService refreshTokens)
    {
        User? user = await db.Users.FindAsync(UserId(principal));
        if (user is null) return Results.NotFound();
        if (user.IsSuspended) return SuspendedAccount.Response();
        if (string.IsNullOrEmpty(request.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
        {
            return Results.BadRequest(new { message = "Mot de passe actuel incorrect." });
        }
        if (!PasswordService.IsAcceptable(request.NewPassword)) return Results.BadRequest(new { message = PasswordService.TooShort });

        await passwords.ChangeAsync(user, request.NewPassword!);
        // Les autres appareils sont déconnectés, celui-ci reçoit une nouvelle session.
        return Results.Ok(new { accessToken = tokens.IssueToken(user), refreshToken = await refreshTokens.IssueAsync(user) });
    }

    private static async Task<IResult> UpdateProfile(
        UpdateProfileRequest request, ClaimsPrincipal principal, IdentityDbContext db, IEventBus eventBus)
    {
        string name = request.DisplayName?.Trim() ?? string.Empty;
        if (name.Length is 0 or > MaxNameLength) return Results.BadRequest(new { message = "Indiquez un nom de 128 caractères au maximum." });

        User? user = await db.Users.FindAsync(UserId(principal));
        if (user is null) return Results.NotFound();
        if (user.IsSuspended) return SuspendedAccount.Response();

        string previous = user.DisplayName;
        if (previous != name)
        {
            user.DisplayName = name;
            // Annoncé avant la validation : sans annonce, Catalog et Chat garderaient l'ancien nom pour toujours.
            await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();
            await db.SaveChangesAsync();
            await eventBus.PublishAsync(new UserRenamedEvent(user.Id, previous, name), CancellationToken.None);
            await transaction.CommitAsync();
        }
        return Results.Ok(new { displayName = name });
    }

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
