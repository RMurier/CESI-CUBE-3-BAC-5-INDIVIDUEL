using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Notification.Api.Contracts;
using Notification.Api.Domain;
using Notification.Api.Infrastructure;

namespace Notification.Api.Endpoints;

/// <summary>Centres d'intérêt et notifications de la personne connectée.</summary>
public static class NotificationEndpoints
{
    public static void MapNotificationEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/subscriptions", Subscribe).RequireAuthorization();
        app.MapGet("/subscriptions", GetSubscriptions).RequireAuthorization();
        app.MapDelete("/subscriptions/{id:guid}", Unsubscribe).RequireAuthorization();
        app.MapGet("/me/data", ExportData).RequireAuthorization();
        app.MapGet("/notifications/{userId:guid}", GetNotifications).RequireAuthorization();
        app.MapPost("/notifications/{id:guid}/read", MarkAsRead).RequireAuthorization();
    }

    // L'utilisateur vient toujours du jeton (revendication "sub"), jamais du corps ni de l'URL.
    private static async Task<IResult> Subscribe(CreateSubscriptionRequest request, ClaimsPrincipal principal, NotificationDbContext db)
    {
        string keyword = request.Keyword?.Trim() ?? "";
        // Un mot vide correspondrait à tous les articles.
        if (keyword.Length is < 2 or > 100) return Results.BadRequest(new { message = "Choisissez un mot de 2 à 100 caractères." });
        InterestSubscription subscription = new InterestSubscription { UserId = CurrentUserId(principal), Keyword = keyword };
        db.Subscriptions.Add(subscription);
        await db.SaveChangesAsync();
        return Results.Created($"/subscriptions/{subscription.Id}", subscription);
    }

    private static async Task<List<InterestSubscription>> GetSubscriptions(ClaimsPrincipal principal, NotificationDbContext db)
    {
        Guid userId = CurrentUserId(principal);
        return await db.Subscriptions.AsNoTracking().Where(s => s.UserId == userId).OrderBy(s => s.Keyword).ToListAsync();
    }

    private static async Task<IResult> Unsubscribe(Guid id, ClaimsPrincipal principal, NotificationDbContext db)
    {
        Guid userId = CurrentUserId(principal);
        int deleted = await db.Subscriptions.Where(s => s.Id == id && s.UserId == userId).ExecuteDeleteAsync();
        return deleted == 1 ? Results.NoContent() : Results.NotFound();
    }

    // RGPD : copie des données de la personne connectée.
    private static async Task<IResult> ExportData(ClaimsPrincipal principal, NotificationDbContext db)
    {
        Guid userId = CurrentUserId(principal);
        return Results.Ok(new
        {
            subscriptions = await db.Subscriptions.Where(s => s.UserId == userId).Select(s => s.Keyword).ToListAsync(),
            notifications = await db.Notifications.Where(n => n.UserId == userId).OrderBy(n => n.CreatedAt)
                .Select(n => new { n.Message, n.Read, n.CreatedAt }).ToListAsync(),
            waitingForDigest = await db.PendingDigestItems.Where(i => i.UserId == userId).OrderBy(i => i.CreatedAt)
                .Select(i => new { i.Message, i.CreatedAt }).ToListAsync(),
            preferences = PreferencesView.From(await db.Preferences.FindAsync(userId) ?? new NotificationPreference { UserId = userId }),
        });
    }

    // Route conservée pour le frontend, mais limitée aux notifications de l'appelant.
    private static async Task<IResult> GetNotifications(Guid userId, ClaimsPrincipal principal, NotificationDbContext db)
    {
        if (userId != CurrentUserId(principal)) return Results.Forbid();

        List<UserNotification> notifications = await db.Notifications
            .Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt)
            .ToListAsync();
        return Results.Ok(notifications);
    }

    private static async Task<IResult> MarkAsRead(Guid id, ClaimsPrincipal principal, NotificationDbContext db)
    {
        UserNotification? notification = await db.Notifications.FindAsync(id);
        // 404 (et non 403) pour la notification d'un autre : ne pas révéler son existence.
        if (notification is null || notification.UserId != CurrentUserId(principal)) return Results.NotFound();

        notification.Read = true;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static Guid CurrentUserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}
