using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Collector.Contracts.Events;
using Collector.Messaging;
using Identity.Api.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Identity.Api.Infrastructure;

/// <summary>
/// Back-office : efface toutes les données d'un environnement de test, sauf les comptes admin (sinon plus personne ne
/// pourrait se connecter au back-office). 404 tant que <c>DataReset:Enabled</c> n'est pas activé.
/// </summary>
public static class DataResetEndpoints
{
    public const string Confirmation = "SUPPRIMER";

    public static void MapDataResetEndpoints(this IEndpointRouteBuilder app) =>
        app.MapPost("/admin/reset", Reset).RequireAuthorization(policy => policy.RequireRole("Admin"));

    private static async Task<IResult> Reset(
        DataResetRequest request,
        ClaimsPrincipal principal,
        IConfiguration config,
        IdentityDbContext db,
        IEventBus eventBus,
        ILogger<User> logger)
    {
        if (!config.GetValue<bool>("DataReset:Enabled")) return Results.NotFound();
        if (request.Confirmation != Confirmation) return Results.BadRequest(new { message = $"Tapez {Confirmation} pour confirmer." });

        Guid adminId = Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        IQueryable<Guid> removed = db.Users.Where(u => !u.IsAdmin && u.Id != adminId).Select(u => u.Id);

        // L'annonce part avant la validation : si elle échoue, rien n'est effacé et l'admin peut recommencer.
        await using IDbContextTransaction transaction = await db.Database.BeginTransactionAsync();
        await db.RefreshTokens.Where(t => removed.Contains(t.UserId)).ExecuteDeleteAsync();
        await db.ConfirmationTokens.Where(t => removed.Contains(t.UserId)).ExecuteDeleteAsync();
        await db.PasswordResetTokens.Where(t => removed.Contains(t.UserId)).ExecuteDeleteAsync();
        int users = await db.Users.Where(u => !u.IsAdmin && u.Id != adminId).ExecuteDeleteAsync();
        await eventBus.PublishAsync(new DataResetRequestedEvent(adminId, DateTimeOffset.UtcNow));
        await transaction.CommitAsync();

        logger.LogWarning("Toutes les données effacées par l'admin {AdminId} ({Users} comptes)", adminId, users);
        return Results.Ok(new { deletedUsers = users });
    }
}

public sealed record DataResetRequest(string? Confirmation);
