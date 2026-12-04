using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Collector.Contracts.Events;
using Collector.Messaging;
using Identity.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Identity.Api.Infrastructure;

/// <summary>
/// Comptes administrateurs déclarés par configuration (<c>Admin:Emails</c>, liste séparée par des
/// virgules ou points-virgules, renseignée dans Infisical) : aucun endpoint ne permet de se déclarer
/// admin. La liste fait foi : le rôle est recalculé à chaque connexion et renouvellement de jeton
/// (retirer un email retire le rôle), et n'est accordé qu'à un email confirmé — sinon le premier
/// venu qui s'inscrit avec l'adresse de l'admin deviendrait admin.
/// </summary>
public sealed class AdminOptions
{
    public const string SectionName = "Admin";

    public string? Emails { get; set; }

    public bool IsAdminEmail(string email) =>
        (Emails ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Contains(email, StringComparer.OrdinalIgnoreCase);

    /// <summary>Aligne IsAdmin sur la liste (email confirmé requis). Renvoie true si l'utilisateur a changé.</summary>
    public bool SyncAdminRole(User user)
    {
        bool shouldBeAdmin = user.IsEmailConfirmed && IsAdminEmail(user.Email);
        if (user.IsAdmin == shouldBeAdmin) return false;
        user.IsAdmin = shouldBeAdmin;
        return true;
    }
}

public sealed record AdminUserView(
    Guid Id,
    string Email,
    string DisplayName,
    IEnumerable<string> Roles,
    bool IsEmailConfirmed,
    bool IsSuspended,
    DateTimeOffset? SuspendedAt,
    DateTimeOffset CreatedAt);

public static class AdminEndpoints
{
    public static void MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/admin/users").RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapGet("/", async (IdentityDbContext db, CancellationToken cancellationToken) =>
        {
            List<User> users = await db.Users.AsNoTracking().OrderByDescending(u => u.CreatedAt).ToListAsync(cancellationToken);
            return users.Select(ToView);
        });

        group.MapPost("/{id:guid}/suspend", async (
            Guid id,
            ClaimsPrincipal principal,
            IdentityDbContext db,
            RefreshTokenService refreshTokens,
            IEventBus eventBus,
            CancellationToken cancellationToken) =>
        {
            User? user = await db.Users.FindAsync([id], cancellationToken);
            if (user is null) return Results.NotFound();
            if (user.Id == CurrentUserId(principal)) return Results.Conflict(new { message = "Un admin ne peut pas suspendre son propre compte." });
            if (user.IsAdmin) return Results.Conflict(new { message = "Un compte admin ne peut pas être suspendu depuis le back-office." });
            // Déjà suspendu : on rejoue révocation et évènement (idempotents) plutôt que de sortir tout de
            // suite, pour qu'un nouvel essai répare une suspension dont la publication avait échoué.
            if (!user.IsSuspended)
            {
                user.IsSuspended = true;
                user.SuspendedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            // Le jeton d'accès en cours reste valide jusqu'à son expiration (15 min, limite connue) ;
            // les jetons de renouvellement sont révoqués tout de suite.
            await refreshTokens.RevokeAllAsync(user.Id);
            await eventBus.PublishAsync(new UserSuspendedEvent(user.Id, user.SuspendedAt!.Value), cancellationToken);
            return Results.Ok(ToView(user));
        });

        group.MapPost("/{id:guid}/reactivate", async (Guid id, IdentityDbContext db, CancellationToken cancellationToken) =>
        {
            User? user = await db.Users.FindAsync([id], cancellationToken);
            if (user is null) return Results.NotFound();

            user.IsSuspended = false;
            user.SuspendedAt = null;
            await db.SaveChangesAsync(cancellationToken);
            return Results.Ok(ToView(user));
        });
    }

    private static AdminUserView ToView(User user) =>
        new(user.Id, user.Email, user.DisplayName, user.Roles().ToList(), user.IsEmailConfirmed, user.IsSuspended, user.SuspendedAt, user.CreatedAt);

    private static Guid CurrentUserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
