using Chat.Api.Domain;
using Chat.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure;

/// <summary>Back-office : modération du chat (lecture des derniers messages, suppression d'un message).</summary>
public static class AdminChatEndpoints
{
    public static void MapAdminChatEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/admin/messages").RequireAuthorization(policy => policy.RequireRole("Admin"));

        group.MapGet("/", async (string? conversationId, int? take, ChatDbContext db, CancellationToken cancellationToken) =>
            await db.Messages.AsNoTracking()
                .Where(m => conversationId == null || m.ConversationId == conversationId)
                .OrderByDescending(m => m.SentAt)
                .Take(Math.Clamp(take ?? 100, 1, 500))
                .ToListAsync(cancellationToken));

        group.MapDelete("/{id:guid}", async (Guid id, ChatDbContext db, IHubContext<ChatHub> hub, CancellationToken cancellationToken) =>
        {
            ChatMessage? message = await db.Messages.FindAsync([id], cancellationToken);
            if (message is null) return Results.NotFound();
            if (message.DeletedAt is null)
            {
                message.DeletedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(cancellationToken);
            }
            // Diffusé à chaque appel (idempotent côté client) : un nouvel essai rattrape une diffusion
            // échouée après l'enregistrement. Le message est remplacé en direct chez les deux participants.
            if (Guid.TryParse(message.ConversationId, out Guid conversationId)
                && await db.Conversations.FindAsync([conversationId], cancellationToken) is { } conversation)
            {
                await hub.Clients.Users(ConversationEndpoints.Participants(conversation))
                    .SendAsync("MessageDeleted", new { message.Id, message.ConversationId, Content = ChatMessage.DeletedPlaceholder }, cancellationToken);
            }

            return Results.NoContent();
        });
    }
}
