using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Contracts;
using Catalog.Api.Domain;
using Catalog.Api.Infrastructure;
using Catalog.Api.Payments;
using Collector.Contracts.Events;
using Collector.Messaging;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

public static class OrderEndpoints
{
    // Durée pendant laquelle l'article est réservé à l'acheteur qui a lancé le paiement.
    private static readonly TimeSpan CheckoutLifetime = TimeSpan.FromMinutes(30);

    private const string AlreadyInProgress = "Un paiement est déjà en cours pour cet article.";

    public static void MapOrderEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/orders", CreateOrder).RequireAuthorization().AddEndpointFilter<ActiveAccountFilter>();
        app.MapGet("/orders/mine", async (ClaimsPrincipal principal, CatalogDbContext db) =>
        {
            var buyerId = UserId(principal);
            var orders = await db.Orders.Where(o => o.BuyerId == buyerId).OrderByDescending(o => o.CreatedAt).ToListAsync();
            return Results.Ok(orders.Select(OrderResponse.From));
        }).RequireAuthorization();
        app.MapGet("/orders/sales", async (ClaimsPrincipal principal, CatalogDbContext db) =>
        {
            Guid sellerId = UserId(principal);
            List<Order> sales = await db.Orders
                .Where(o => o.SellerId == sellerId && o.Status == OrderStatus.Paid).OrderByDescending(o => o.PaidAt).ToListAsync();
            return Results.Ok(sales.Select(OrderResponse.From));
        }).RequireAuthorization();
        app.MapPost("/orders/{id:guid}/shipped", ConfirmShipping).RequireAuthorization();
        app.MapPost("/orders/{id:guid}/received", ConfirmReception).RequireAuthorization();
        app.MapGet("/orders/{id:guid}", async (Guid id, ClaimsPrincipal principal, CatalogDbContext db) =>
        {
            var userId = UserId(principal);
            var order = await db.Orders.FindAsync(id);
            // 404 (et non 403) pour un tiers : ne pas révéler l'existence de la commande.
            return order is not null && (order.BuyerId == userId || order.SellerId == userId)
                ? Results.Ok(OrderResponse.From(order))
                : Results.NotFound();
        }).RequireAuthorization();

        app.MapGet("/orders/{id:guid}/payment", GetPayment).RequireAuthorization();

        app.MapPost("/webhooks/stripe", HandleStripeWebhook).AllowAnonymous();
    }

    private static async Task<IResult> CreateOrder(
        CreateOrderRequest request,
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        PendingOrderCanceller canceller,
        IConfiguration config,
        ILogger<Order> logger,
        CancellationToken cancellationToken)
    {
        Guid buyerId = UserId(principal);

        var article = await db.Articles.FindAsync([request.ArticleId], cancellationToken);
        if (article is null) return Results.NotFound();
        if (article.Status != ArticleStatus.Published)
        {
            return Results.Conflict(new { message = "Cet article n'est plus disponible." });
        }

        var shop = await db.Shops.FindAsync([article.ShopId], cancellationToken);
        if (shop is null) return Results.NotFound();
        if (shop.SellerId == buyerId)
        {
            return Results.BadRequest(new { message = "Vous ne pouvez pas acheter votre propre article." });
        }

        try
        {
            // Sans compte Connect actif, on ne pourrait pas reverser le net au vendeur : on refuse AVANT d'encaisser.
            SellerPayoutAccount? payoutAccount = await PayoutEndpoints.GetReadyAccountAsync(db, payments, shop.SellerId, cancellationToken);
            if (payoutAccount is null)
            {
                return Results.Conflict(new { message = "Le vendeur n'a pas encore configuré ses paiements." });
            }

            decimal itemPrice = await OfferEndpoints.PriceForAsync(db, article, buyerId, cancellationToken);
            if (await ReleasePreviousOrderAsync(article.Id, buyerId, itemPrice, db, canceller, cancellationToken) is { } refusal) return refusal;

            Order order = new()
            {
                ArticleId = article.Id,
                ArticleTitle = article.Title,
                BuyerId = buyerId,
                SellerId = shop.SellerId,
                ItemPrice = itemPrice,
                ShippingCost = article.ShippingCost,
                CommissionAmount = Order.ComputeCommission(itemPrice),
                SellerAccountId = payoutAccount.StripeAccountId,
            };

            if (await ReserveAsync(order, article, db, cancellationToken) is { } conflict) return conflict;

            string siteUrl = config["Cors:FrontendOrigin"]!.TrimEnd('/');
            try
            {
                order.CheckoutSessionId = await payments.CreateCheckoutSessionAsync(new CheckoutRequest(
                    order.Id, order.ArticleTitle, order.ItemPrice, order.ShippingCost, order.CommissionAmount, order.SellerAmount,
                    BuyerEmail: principal.FindFirstValue(JwtRegisteredClaimNames.Email),
                    ReturnUrl: $"{siteUrl}/commandes/{order.Id}"), cancellationToken);
            }
            catch
            {
                // Pas de session, donc pas de paiement possible : l'article redevient libre tout de suite.
                order.Status = OrderStatus.Cancelled;
                await db.SaveChangesAsync(CancellationToken.None);
                throw;
            }

            await db.SaveChangesAsync(CancellationToken.None);
            return Results.Created($"/orders/{order.Id}", new { orderId = order.Id });
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PayoutEndpoints.PaymentFailure(ex, logger);
        }
    }

    /// <summary>Libère l'article d'une commande abandonnée. Renvoie la réponse à donner si l'achat ne peut pas continuer.</summary>
    private static async Task<IResult?> ReleasePreviousOrderAsync(
        Guid articleId, Guid buyerId, decimal itemPrice, CatalogDbContext db, PendingOrderCanceller canceller, CancellationToken cancellationToken)
    {
        Order? pending = await db.Orders
            .Where(o => o.ArticleId == articleId && o.Status == OrderStatus.Pending)
            .OrderByDescending(o => o.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);
        if (pending is null) return null;

        // Une offre acceptée depuis a baissé son prix : l'ancien paiement est annulé et refait au bon prix.
        bool priceChanged = pending.BuyerId == buyerId && pending.CheckoutSessionId is not null && pending.ItemPrice > itemPrice;
        if (!priceChanged && pending.CreatedAt > DateTimeOffset.UtcNow - CheckoutLifetime)
        {
            // L'acheteur revient sur l'article : il retrouve sa commande au lieu d'être bloqué par elle.
            return pending.BuyerId == buyerId && pending.CheckoutSessionId is not null
                ? Results.Ok(new { orderId = pending.Id })
                : Results.Conflict(new { message = AlreadyInProgress });
        }

        if (!await canceller.TryCancelAsync(pending, cancellationToken))
        {
            return Results.Conflict(new { message = "Cet article vient d'être acheté." });
        }
        await db.SaveChangesAsync(cancellationToken);
        return null;
    }

    /// <summary>Réserve l'article pour cette commande. Renvoie la réponse à donner s'il n'est plus disponible.</summary>
    private static async Task<IResult?> ReserveAsync(Order order, Article article, CatalogDbContext db, CancellationToken cancellationToken)
    {
        // Réserver AVANT d'appeler Stripe : l'index unique départage deux acheteurs simultanés.
        db.Orders.Add(order);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            return Results.Conflict(new { message = AlreadyInProgress });
        }

        // Le vendeur a pu retirer ou modifier l'article pendant ces vérifications : rien n'est encore payé, on libère.
        bool unchanged = await db.Articles.AnyAsync(a => a.Id == article.Id && a.Status == ArticleStatus.Published && a.Title == article.Title
            && a.Price == article.Price && a.ShippingCost == article.ShippingCost, cancellationToken);
        if (unchanged) return null;

        order.Status = OrderStatus.Cancelled;
        await db.SaveChangesAsync(CancellationToken.None);
        return Results.Conflict(new { message = "Cet article vient de changer. Rechargez la page." });
    }

    /// <summary>Ce dont la page de commande a besoin pour afficher les champs carte. Réservé à l'acheteur.</summary>
    private static async Task<IResult> GetPayment(
        Guid id,
        ClaimsPrincipal principal,
        CatalogDbContext db,
        IPaymentGateway payments,
        ILogger<Order> logger,
        CancellationToken cancellationToken)
    {
        Order? order = await db.Orders.FindAsync([id], cancellationToken);
        if (order is null || order.BuyerId != UserId(principal)) return Results.NotFound();

        try
        {
            CheckoutSessionView session = order is { Status: OrderStatus.Pending, CheckoutSessionId: not null }
                ? await payments.GetCheckoutSessionAsync(order.CheckoutSessionId, cancellationToken)
                : new CheckoutSessionView(ClientSecret: null, Paid: order.Status == OrderStatus.Paid);
            return Results.Ok(new { publishableKey = payments.PublishableKey, session.ClientSecret, session.Paid });
        }
        catch (Exception ex) when (ex is PaymentsNotConfiguredException or PaymentProviderException)
        {
            return PayoutEndpoints.PaymentFailure(ex, logger);
        }
    }

    /// <summary>Le vendeur confirme avoir envoyé le colis. Sans effet s'il l'a déjà fait.</summary>
    private static async Task<IResult> ConfirmShipping(
        Guid id, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus, CancellationToken cancellationToken)
    {
        Guid sellerId = UserId(principal);
        Order? order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.SellerId == sellerId, cancellationToken);
        if (order is null) return Results.NotFound();
        if (order.Status != OrderStatus.Paid) return Results.Conflict(new { message = "Cette commande n'est pas payée." });

        DateTimeOffset now = DateTimeOffset.UtcNow;
        // Mise à jour conditionnelle : un double clic n'envoie pas deux emails.
        int updated = await db.Orders.Where(o => o.Id == id && o.ShippedAt == null)
            .ExecuteUpdateAsync(o => o.SetProperty(x => x.ShippedAt, now), cancellationToken);
        Order shipped = await db.Orders.AsNoTracking().SingleAsync(o => o.Id == id, CancellationToken.None);
        if (updated == 1)
        {
            await eventBus.PublishAsync(new OrderShippedEvent(id, order.ArticleTitle, order.BuyerId, now, order.ArticleId, order.SellerId, shipped.TrackingNumber), CancellationToken.None);
        }

        return Results.Ok(OrderResponse.From(shipped));
    }

    /// <summary>L'acheteur confirme avoir reçu le colis : l'argent est versé au vendeur.</summary>
    private static async Task<IResult> ConfirmReception(
        Guid id, ClaimsPrincipal principal, CatalogDbContext db, IEventBus eventBus, SellerPaymentReleaser releaser, PaymentFeeRecorder fees, CancellationToken cancellationToken)
    {
        Guid buyerId = UserId(principal);
        Order? order = await db.Orders.AsNoTracking().SingleOrDefaultAsync(o => o.Id == id && o.BuyerId == buyerId, cancellationToken);
        if (order is null) return Results.NotFound();
        if (order.ShippedAt is null) return Results.Conflict(new { message = "Le vendeur n'a pas encore confirmé l'envoi." });

        DateTimeOffset now = DateTimeOffset.UtcNow;
        int updated = await db.Orders.Where(o => o.Id == id && o.ReceivedAt == null)
            .ExecuteUpdateAsync(o => o.SetProperty(x => x.ReceivedAt, now), cancellationToken);

        Order received = await db.Orders.SingleAsync(o => o.Id == id, cancellationToken);
        // Sans le jeton de la requête : un onglet fermé ne doit pas empêcher de prévenir le vendeur.
        await releaser.TryReleaseAsync(received, CancellationToken.None);
        if (updated == 1)
        {
            await eventBus.PublishAsync(
                new OrderReceivedEvent(id, received.ArticleTitle, received.SellerId, received.SellerAmount, now, received.ArticleId, received.BuyerId), CancellationToken.None);
        }
        await fees.RecordAsync(id);

        return Results.Ok(OrderResponse.From(received));
    }

    private static async Task<IResult> HandleStripeWebhook(
        HttpRequest httpRequest,
        IPaymentGateway payments,
        CatalogDbContext db,
        IEventBus eventBus,
        PaymentFeeRecorder fees,
        ILogger<Order> logger,
        CancellationToken cancellationToken)
    {
        // Corps brut requis tel quel : la signature est calculée sur les octets exacts reçus.
        using var reader = new StreamReader(httpRequest.Body);
        var payload = await reader.ReadToEndAsync(cancellationToken);

        var webhook = payments.ParseWebhook(payload, httpRequest.Headers["Stripe-Signature"]);
        if (webhook is null)
        {
            // Signature invalide OU évènement qui ne nous concerne pas : indistinguable côté appelant à dessein.
            return Results.BadRequest();
        }

        var order = await db.Orders.FindAsync([webhook.OrderId], cancellationToken);
        if (order is null)
        {
            logger.LogWarning("Webhook de paiement pour une commande inconnue {OrderId}", webhook.OrderId);
            return Results.Ok(); // 200 : inutile que le PSP rejoue un évènement que l'on ne peut jamais traiter.
        }

        switch (webhook.Kind)
        {
            case PaymentWebhookKind.Completed when order.Status == OrderStatus.Pending:
                order.Status = OrderStatus.Paid;
                order.PaidAt = DateTimeOffset.UtcNow;
                var article = await db.Articles.FindAsync([order.ArticleId], cancellationToken);
                if (article is { Status: ArticleStatus.Removed })
                {
                    // Course rare : paiement abouti juste après le retrait (la fermeture de la session
                    // Stripe a échoué ou est arrivée trop tard). L'article reste retiré ; le
                    // remboursement se fait à la main depuis le dashboard Stripe (warning -> Omnia).
                    logger.LogWarning("Paiement reçu pour l'article retiré {ArticleId} (commande {OrderId}) : remboursement manuel requis", order.ArticleId, order.Id);
                }
                else if (article is not null)
                {
                    article.Status = ArticleStatus.Sold;
                }
                await db.SaveChangesAsync(cancellationToken);

                await eventBus.PublishAsync(new OrderPaidEvent(
                    order.Id, order.ArticleId, order.ArticleTitle, order.BuyerId, order.SellerId,
                    order.TotalAmount, order.CommissionAmount, order.PaidAt.Value, order.ItemPrice, order.ShippingCost, order.SellerAmount), CancellationToken.None);
                await fees.RecordAsync(order.Id);
                break;

            case PaymentWebhookKind.Expired when order.Status == OrderStatus.Pending:
                order.Status = OrderStatus.Cancelled;
                await db.SaveChangesAsync(cancellationToken);
                break;

            case PaymentWebhookKind.Completed when order.Status == OrderStatus.Cancelled:
                logger.LogWarning("Paiement reçu pour la commande annulée {OrderId} : remboursement manuel requis", order.Id);
                break;

            // Évènement rejoué (le PSP retente tant qu'il n'a pas eu de 2xx) : sans effet, c'est l'idempotence.
        }

        return Results.Ok();
    }

    private static Guid UserId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
}

public sealed record OrderResponse(
    Guid Id, Guid ArticleId, string ArticleTitle, decimal ItemPrice, decimal ShippingCost,
    decimal TotalAmount, decimal CommissionAmount, string Status, DateTimeOffset CreatedAt, DateTimeOffset? PaidAt,
    Guid SellerId, decimal SellerAmount, DateTimeOffset? ShippedAt, DateTimeOffset? ReceivedAt, string? TrackingNumber)
{
    /// <summary>Pending, Paid, Shipped, Received ou Cancelled.</summary>
    public static string StatusOf(Order o) => o switch
    {
        { Status: OrderStatus.Paid, ReceivedAt: not null } => "Received",
        { Status: OrderStatus.Paid, ShippedAt: not null } => "Shipped",
        _ => o.Status.ToString(),
    };

    public static OrderResponse From(Order o) => new(
        o.Id, o.ArticleId, o.ArticleTitle, o.ItemPrice, o.ShippingCost,
        o.TotalAmount, o.CommissionAmount, StatusOf(o), o.CreatedAt, o.PaidAt,
        o.SellerId, o.SellerAmount, o.ShippedAt, o.ReceivedAt, o.TrackingNumber);
}
