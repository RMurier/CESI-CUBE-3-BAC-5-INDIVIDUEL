using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Chat.Api.Domain;
using Chat.Api.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Chat.Api.Infrastructure;

/// <summary>Messages entre acheteur et vendeur. Une conversation d'autrui répond 404 : ne pas révéler son existence.</summary>
public static class ConversationEndpoints
{
    private const int MaxConversations = 100;
    private const int MaxMessages = 200;
    private const int MaxContentLength = 1000;

    public static void MapConversationEndpoints(this IEndpointRouteBuilder app)
    {
        RouteGroupBuilder group = app.MapGroup("/conversations").RequireAuthorization();

        group.MapPost("/", Open);
        group.MapGet("/", async (ClaimsPrincipal principal, ChatDbContext db, CancellationToken cancellationToken) =>
            await ListQuery(db, UserId(principal)).ToListAsync(cancellationToken));
        group.MapGet("/unread-count", async (ClaimsPrincipal principal, ChatDbContext db, CancellationToken cancellationToken) =>
            new UnreadCountResponse(await UnreadQuery(db, UserId(principal)).CountAsync(cancellationToken)));
        group.MapGet("/{id:guid}", Get);
        group.MapPost("/{id:guid}/messages", Send);
        group.MapPost("/{id:guid}/read", MarkRead);

        // RGPD : copie des messages écrits par la personne connectée.
        app.MapGet("/me/data", async (ClaimsPrincipal principal, ChatDbContext db, CancellationToken cancellationToken) =>
        {
            Guid userId = UserId(principal);
            return Results.Ok(new
            {
                messages = await db.Conversations.Where(c => c.BuyerId == userId || c.SellerId == userId)
                    .SelectMany(
                        c => db.Messages.Where(m => m.ConversationId == c.Id.ToString() && m.SenderId == userId && m.OrderStep == null),
                        (c, m) => new { c.ArticleTitle, m.Content, m.SentAt })
                    .OrderBy(m => m.SentAt)
                    .ToListAsync(cancellationToken),
            });
        }).RequireAuthorization();
    }

    /// <summary>Retrouve ou crée la conversation de l'acheteur connecté avec le vendeur de l'article.</summary>
    private static async Task<IResult> Open(
        OpenConversationRequest request,
        ClaimsPrincipal principal,
        ChatDbContext db,
        ICatalogClient catalog,
        ILogger<Conversation> logger,
        CancellationToken cancellationToken)
    {
        Guid buyerId = UserId(principal);
        if (await FindAsync(db, request.ArticleId, buyerId, cancellationToken) is { } existing)
        {
            return Results.Ok(new ConversationOpenedResponse(existing.Id));
        }

        ArticleSeller? seller;
        try
        {
            seller = await catalog.GetArticleSellerAsync(request.ArticleId, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Catalog injoignable : conversation non ouverte pour l'article {ArticleId}", request.ArticleId);
            return Results.Json(
                new { message = "Impossible de contacter le vendeur pour le moment. Réessayez dans un instant." },
                statusCode: StatusCodes.Status502BadGateway);
        }

        if (seller is null) return Results.NotFound(new { message = "Cet article n'est plus disponible." });
        if (seller.SellerId == buyerId) return Results.BadRequest(new { message = "C'est votre propre article." });

        Conversation conversation = new()
        {
            ArticleId = request.ArticleId,
            BuyerId = buyerId,
            SellerId = seller.SellerId,
            ArticleTitle = seller.Title,
            BuyerName = principal.FindFirstValue("display_name") ?? "Acheteur",
            ShopName = seller.ShopName,
        };
        db.Conversations.Add(conversation);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Double clic : l'index unique a refusé la seconde création, on renvoie la première.
            db.ChangeTracker.Clear();
            Conversation? concurrent = await FindAsync(db, request.ArticleId, buyerId, cancellationToken);
            if (concurrent is null) throw;
            return Results.Ok(new ConversationOpenedResponse(concurrent.Id));
        }

        return Results.Ok(new ConversationOpenedResponse(conversation.Id));
    }

    private static async Task<IResult> Get(Guid id, ClaimsPrincipal principal, ChatDbContext db, CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Conversation? conversation = await db.Conversations.FindAsync([id], cancellationToken);
        if (conversation is null || !conversation.IsParticipant(userId)) return Results.NotFound();

        string key = id.ToString();
        List<ChatMessage> messages = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == key)
            .OrderByDescending(m => m.SentAt)
            .Take(MaxMessages)
            .ToListAsync(cancellationToken);
        messages.Reverse();

        return Results.Ok(new ConversationResponse(
            id,
            conversation.ArticleId,
            conversation.ArticleTitle,
            userId == conversation.BuyerId ? conversation.ShopName : conversation.BuyerName,
            conversation.OrderId,
            conversation.OrderStep,
            [.. messages.Select(MessageResponse.From)],
            conversation.BuyerId,
            conversation.SellerId));
    }

    private static async Task<IResult> Send(
        Guid id,
        SendMessageRequest request,
        ClaimsPrincipal principal,
        ChatDbContext db,
        IHubContext<ChatHub> hub,
        ILogger<Conversation> logger,
        CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Conversation? conversation = await db.Conversations.FindAsync([id], cancellationToken);
        if (conversation is null || !conversation.IsParticipant(userId)) return Results.NotFound();

        string content = request.Content?.Trim() ?? "";
        if (content.Length == 0) return Results.BadRequest(new { message = "Écrivez un message." });
        if (content.Length > MaxContentLength)
        {
            return Results.BadRequest(new { message = $"Votre message dépasse {MaxContentLength} caractères." });
        }

        ChatMessage message = new() { ConversationId = id.ToString(), SenderId = userId, Content = PersonalDataFilter.Sanitize(content) };
        db.Messages.Add(message);
        conversation.LastMessageAt = message.SentAt;
        await db.SaveChangesAsync(cancellationToken);

        MessageResponse response = MessageResponse.From(message);
        await PushAsync(hub, Participants(conversation), "MessageReceived", response, logger);
        return Results.Ok(response);
    }

    /// <summary>Tout est déjà enregistré : une diffusion ratée ne doit pas faire croire à un échec (et à un renvoi en double).</summary>
    internal static async Task PushAsync(IHubContext<ChatHub> hub, IReadOnlyList<string> userIds, string name, object payload, ILogger logger)
    {
        try
        {
            await hub.Clients.Users(userIds).SendAsync(name, payload, CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Diffusion en direct de {EventName} échouée", name);
        }
    }

    /// <summary>Marque comme lu jusqu'au dernier message affiché : un message arrivé entre-temps reste non lu.</summary>
    private static async Task<IResult> MarkRead(
        Guid id,
        MarkReadRequest request,
        ClaimsPrincipal principal,
        ChatDbContext db,
        IHubContext<ChatHub> hub,
        ILogger<Conversation> logger,
        CancellationToken cancellationToken)
    {
        Guid userId = UserId(principal);
        Conversation? conversation = await db.Conversations.FindAsync([id], cancellationToken);
        if (conversation is null || !conversation.IsParticipant(userId)) return Results.NotFound();

        ChatMessage? last = await db.Messages.FindAsync([request.LastMessageId], cancellationToken);
        if (last is null || last.ConversationId != id.ToString()) return Results.NotFound();
        if (!conversation.MarkRead(userId, last.SentAt)) return Results.NoContent();

        await db.SaveChangesAsync(cancellationToken);
        // Met à jour le compteur du menu, dans tous les onglets du lecteur.
        await PushAsync(hub, [userId.ToString()], "ConversationRead", new { Id = id }, logger);
        return Results.NoContent();
    }

    public static IReadOnlyList<string> Participants(Conversation conversation) =>
        [conversation.BuyerId.ToString(), conversation.SellerId.ToString()];

    private static IQueryable<ConversationSummary> ListQuery(ChatDbContext db, Guid userId) =>
        db.Conversations.AsNoTracking()
            .Where(c => (c.BuyerId == userId || c.SellerId == userId) && c.LastMessageAt != null)
            .OrderByDescending(c => c.LastMessageAt)
            .Take(MaxConversations)
            .Select(c => new ConversationSummary(
                c.Id,
                c.ArticleTitle,
                c.BuyerId == userId ? c.ShopName : c.BuyerName,
                db.Messages.Where(m => m.ConversationId == c.Id.ToString())
                    .OrderByDescending(m => m.SentAt)
                    .Select(m => m.DeletedAt == null ? m.Content : ChatMessage.DeletedPlaceholder)
                    .FirstOrDefault() ?? "",
                c.LastMessageAt!.Value,
                db.Messages.Count(m => m.ConversationId == c.Id.ToString()
                    && m.SenderId != userId
                    && m.SentAt > (c.BuyerId == userId ? c.BuyerReadAt : c.SellerReadAt)),
                c.OrderStep));

    private static IQueryable<ChatMessage> UnreadQuery(ChatDbContext db, Guid userId) =>
        db.Conversations
            .Where(c => c.BuyerId == userId || c.SellerId == userId)
            .SelectMany(c => db.Messages.Where(m => m.ConversationId == c.Id.ToString()
                && m.SenderId != userId
                && m.SentAt > (c.BuyerId == userId ? c.BuyerReadAt : c.SellerReadAt)));

    private static Task<Conversation?> FindAsync(ChatDbContext db, Guid articleId, Guid buyerId, CancellationToken cancellationToken) =>
        db.Conversations.AsNoTracking().SingleOrDefaultAsync(c => c.ArticleId == articleId && c.BuyerId == buyerId, cancellationToken);

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

public sealed record OpenConversationRequest(Guid ArticleId);
public sealed record ConversationOpenedResponse(Guid Id);
public sealed record SendMessageRequest(string? Content);
public sealed record MarkReadRequest(Guid LastMessageId);
public sealed record UnreadCountResponse(int Count);

/// <param name="OrderStep">Paid, Shipped ou Received ; null sans achat.</param>
/// <param name="OtherName">Vendeur vu par l'acheteur, nom de l'acheteur vu par le vendeur.</param>
public sealed record ConversationSummary(Guid Id, string ArticleTitle, string OtherName, string LastMessage, DateTimeOffset LastMessageAt, int UnreadCount, string? OrderStep);

public sealed record ConversationResponse(
    Guid Id, Guid ArticleId, string ArticleTitle, string OtherName, Guid? OrderId, string? OrderStep, IReadOnlyList<MessageResponse> Messages,
    Guid BuyerId, Guid SellerId);

public sealed record MessageResponse(Guid Id, string ConversationId, Guid SenderId, string Content, DateTimeOffset SentAt, bool IsDeleted, string? OrderStep)
{
    public static MessageResponse From(ChatMessage m) => new(
        m.Id, m.ConversationId, m.SenderId, m.DeletedAt is null ? m.Content : ChatMessage.DeletedPlaceholder, m.SentAt, m.DeletedAt is not null, m.OrderStep);
}
