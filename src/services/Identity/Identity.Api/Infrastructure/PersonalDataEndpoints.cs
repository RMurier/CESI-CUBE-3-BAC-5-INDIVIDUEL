using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Collector.Contracts.Events;
using Collector.Messaging;
using Identity.Api.Contracts;
using Identity.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Identity.Api.Infrastructure;

/// <summary>RGPD : copie des données du compte et suppression du compte, par la personne elle-même.</summary>
public static class PersonalDataEndpoints
{
    public static void MapPersonalDataEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/me/data", GetData).RequireAuthorization();
        app.MapPost("/me/delete", Delete).RequireAuthorization().RequireRateLimiting("auth");
    }

    private static async Task<IResult> GetData(ClaimsPrincipal principal, IdentityDbContext db, CancellationToken cancellationToken)
    {
        User? user = await db.Users.FindAsync([UserId(principal)], cancellationToken);
        return user is null
            ? Results.NotFound()
            : Results.Ok(new { user.Id, user.Email, user.DisplayName, Roles = user.Roles(), user.IsEmailConfirmed, user.CreatedAt });
    }

    /// <summary>Le mot de passe est redemandé : une session laissée ouverte ne suffit pas à supprimer un compte.</summary>
    private static async Task<IResult> Delete(
        DeleteAccountRequest request,
        HttpRequest http,
        ClaimsPrincipal principal,
        IdentityDbContext db,
        ICatalogAccountClient catalog,
        IEventBus eventBus,
        ILogger<User> logger,
        CancellationToken cancellationToken)
    {
        User? user = await db.Users.FindAsync([UserId(principal)], cancellationToken);
        if (user is null) return Results.NotFound();
        if (string.IsNullOrEmpty(request.Password) || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Results.BadRequest(new { message = "Mot de passe incorrect." });
        }
        if (user.IsAdmin) return Results.Conflict(new { message = "Un compte administrateur ne peut pas être supprimé ici." });
        if (user.IsSuspended) return SuspendedAccount.Response();

        IReadOnlyList<string> blockers;
        try
        {
            blockers = await catalog.GetDeletionBlockersAsync(http.Headers.Authorization.ToString(), cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Catalog injoignable : compte non supprimé");
            return Results.Json(
                new { message = "Impossible de vérifier vos commandes pour le moment. Réessayez dans un instant." },
                statusCode: StatusCodes.Status502BadGateway);
        }
        if (blockers.Count > 0)
        {
            return Results.Conflict(new { message = $"Vous ne pouvez pas encore supprimer votre compte : {string.Join(", ", blockers)}." });
        }

        // L'annonce part avant la validation : si elle échoue, le compte reste et la personne peut recommencer.
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync(CancellationToken.None);
        await db.RefreshTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(CancellationToken.None);
        await db.ConfirmationTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(CancellationToken.None);
        await db.PasswordResetTokens.Where(t => t.UserId == user.Id).ExecuteDeleteAsync(CancellationToken.None);
        await db.Users.Where(u => u.Id == user.Id).ExecuteDeleteAsync(CancellationToken.None);
        await eventBus.PublishAsync(new UserDeletedEvent(user.Id, DateTimeOffset.UtcNow), CancellationToken.None);
        await transaction.CommitAsync(CancellationToken.None);
        return Results.NoContent();
    }

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
