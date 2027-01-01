using System.Globalization;
using System.Net;
using Catalog.Api.Domain;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

namespace Catalog.Api.Payments;

public sealed class StripeOptions
{
    public const string SectionName = "Stripe";

    /// <summary>Clé secrète (sk_test_... en dev/uat). Arrive via Infisical, jamais en dur.</summary>
    public string? SecretKey { get; set; }

    /// <summary>Clé publiable (pk_test_... en dev/uat) : envoyée au navigateur, elle ne permet aucune opération sensible.</summary>
    public string? PublishableKey { get; set; }

    /// <summary>Secret de signature du endpoint webhook (whsec_...).</summary>
    public string? WebhookSecret { get; set; }
}

/// <summary>
/// Tout se passe sur le site : les champs carte (Stripe Elements) sont affichés dans notre page et
/// l'identité du vendeur part en jetons depuis son navigateur. Aucune donnée de carte ni bancaire ne
/// transite ni n'est stockée chez Collector (périmètre PCI DSS minimal).
/// </summary>
public sealed class StripePaymentGateway : IPaymentGateway
{
    /// <summary>Valeur Stripe : Collector, et non le vendeur, porte cette responsabilité.</summary>
    private const string PlatformResponsible = "application";

    private const string Currency = "eur";
    private const string ManualPayouts = "manual";
    private const int MaxPayouts = 20;

    /// <summary>Virement minimal imposé par Stripe en France : 1 €.</summary>
    private const long MinimumPayoutCents = 100;

    // Stripe refuse une expiration à moins de 30 min de la réception : une minute de marge pour le trajet.
    private static readonly TimeSpan SessionLifetime = TimeSpan.FromMinutes(31);

    private readonly StripeOptions _options;
    private readonly string? _siteUrl;
    private readonly SessionService _sessionService;
    private readonly AccountService _accountService;
    private readonly BalanceService _balanceService;
    private readonly BalanceSettingsService _balanceSettingsService;
    private readonly PayoutService _payoutService;
    private readonly TransferService _transferService;
    private readonly PaymentIntentService _paymentIntentService;

    public StripePaymentGateway(IOptions<StripeOptions> options, IConfiguration config)
    {
        _options = options.Value;
        _siteUrl = config["Cors:FrontendOrigin"];
        StripeClient client = new(_options.SecretKey);
        _sessionService = new SessionService(client);
        _accountService = new AccountService(client);
        _balanceService = new BalanceService(client);
        _balanceSettingsService = new BalanceSettingsService(client);
        _payoutService = new PayoutService(client);
        _transferService = new TransferService(client);
        _paymentIntentService = new PaymentIntentService(client);
    }

    /// <summary>Seam de test : substitue les services Stripe (voir StripePaymentGatewayTests).</summary>
    internal StripePaymentGateway(
        IOptions<StripeOptions> options,
        SessionService sessionService,
        AccountService accountService,
        BalanceService balanceService,
        BalanceSettingsService balanceSettingsService,
        PayoutService payoutService,
        TransferService transferService,
        PaymentIntentService paymentIntentService)
    {
        _options = options.Value;
        _siteUrl = "https://collector.test";
        _sessionService = sessionService;
        _accountService = accountService;
        _balanceService = balanceService;
        _balanceSettingsService = balanceSettingsService;
        _payoutService = payoutService;
        _transferService = transferService;
        _paymentIntentService = paymentIntentService;
    }

    public string PublishableKey => string.IsNullOrWhiteSpace(_options.PublishableKey)
        ? throw new PaymentsNotConfiguredException()
        : _options.PublishableKey;

    public async Task<string> CreateCheckoutSessionAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        List<SessionLineItemOptions> lineItems = [LineItem(request.ArticleTitle, request.ItemPrice)];
        if (request.ShippingCost > 0) lineItems.Add(LineItem("Frais de port", request.ShippingCost));

        _ = PublishableKey; // sans elle, l'acheteur ne pourrait pas payer : échouer avant d'ouvrir une session
        SessionCreateOptions options = new()
        {
            Mode = "payment",
            // "elements" : les champs carte sont affichés dans notre page, sans redirection.
            UiMode = "elements",
            // Carte seule : confirmation immédiate et aucun moyen de paiement qui sortirait du site.
            AllowedPaymentMethodTypes = ["card"],
            WalletOptions = new SessionWalletOptionsOptions { Link = new SessionWalletOptionsLinkOptions { Display = "never" } },
            LineItems = lineItems,
            CustomerEmail = request.BuyerEmail,
            ClientReferenceId = request.OrderId.ToString(),
            Metadata = new Dictionary<string, string> { ["order_id"] = request.OrderId.ToString() },
            ReturnUrl = request.ReturnUrl,
            ExpiresAt = DateTime.UtcNow.Add(SessionLifetime),
            // Tout reste chez Collector jusqu'à la réception. Le groupe relie le paiement et le versement au
            // vendeur dans le tableau de bord de Collector, les métadonnées y donnent le partage.
            PaymentIntentData = new SessionPaymentIntentDataOptions
            {
                Description = $"{request.ArticleTitle} (commande {request.OrderId})",
                TransferGroup = request.OrderId.ToString(),
                Metadata = new Dictionary<string, string>
                {
                    ["order_id"] = request.OrderId.ToString(),
                    ["montant_total"] = Euros(request.ItemPrice + request.ShippingCost),
                    ["frais_de_port"] = Euros(request.ShippingCost),
                    ["commission"] = Euros(request.CommissionAmount),
                    ["part_vendeur"] = Euros(request.SellerAmount),
                },
            },
        };

        Session session = await CallAsync(() => _sessionService.CreateAsync(options, cancellationToken: cancellationToken), cancellationToken);
        return session.Id;
    }

    public async Task<CheckoutSessionView> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        Session session = await CallAsync(() => _sessionService.GetAsync(sessionId, cancellationToken: cancellationToken), cancellationToken);
        return new CheckoutSessionView(session.Status == "open" ? session.ClientSecret : null, Paid: session.Status == "complete");
    }

    public async Task<bool> CloseCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        try
        {
            await CallAsync(() => _sessionService.ExpireAsync(sessionId, cancellationToken: cancellationToken), cancellationToken);
            return true;
        }
        catch (PaymentProviderException)
        {
            // Refus attendu quand la session n'est plus ouverte : reste à savoir si elle a expiré ou été réglée.
            Session session = await CallAsync(() => _sessionService.GetAsync(sessionId, cancellationToken: cancellationToken), cancellationToken);
            return session.Status switch
            {
                "expired" => true,
                "complete" => false,
                _ => throw new PaymentProviderException(new InvalidOperationException("Session de paiement encore ouverte.")),
            };
        }
    }

    public async Task<string> TransferToSellerAsync(SellerTransferRequest request, CancellationToken cancellationToken)
    {
        string group = request.OrderId.ToString();
        StripeList<Transfer> existing = await CallAsync(
            () => _transferService.ListAsync(new TransferListOptions { TransferGroup = group, Limit = 1 }, cancellationToken: cancellationToken), cancellationToken);
        if (existing.Data.Count > 0) return existing.Data[0].Id;

        PaymentIntent payment = (await GetSessionWithFeesAsync(request.CheckoutSessionId, cancellationToken)).PaymentIntent;

        // Session ouverte par l'ancienne version pendant un déploiement : le vendeur a été payé avec l'achat.
        if (payment.TransferData is not null) return Order.TransferredAtPayment;
        if (payment.LatestCharge is { AmountRefunded: > 0 } or { Disputed: true })
        {
            throw new PaymentProviderException(new InvalidOperationException("Paiement remboursé ou contesté : le vendeur n'est pas payé."), refused: true);
        }

        TransferCreateOptions options = new()
        {
            Amount = ToCents(request.Amount),
            Currency = Currency,
            Destination = request.SellerAccountId,
            Description = $"{request.ArticleTitle} (commande {request.OrderId})",
            TransferGroup = group,
            Metadata = new Dictionary<string, string> { ["order_id"] = group },
        };
        Transfer transfer;
        try
        {
            // Pris sur le solde disponible de Collector : le vendeur peut virer cet argent tout de suite.
            transfer = await CreateTransferAsync(options, $"transfer-{group}", cancellationToken);
        }
        catch (PaymentProviderException ex) when (ex.InnerException is StripeException { StripeError.Code: "balance_insufficient" })
        {
            // L'argent de l'acheteur n'est pas encore disponible chez Stripe : rattacher le versement à son
            // paiement. Le vendeur le voit en attente, puis disponible en même temps que lui.
            options.SourceTransaction = payment.LatestChargeId;
            options.TransferGroup = null; // celui du paiement, identique
            transfer = await CreateTransferAsync(options, $"transfer-{group}-source", cancellationToken);
        }

        await RecordCollectorShareAsync(payment, request, cancellationToken);
        return transfer.Id;
    }

    public async Task<decimal?> GetPaymentFeeAsync(string sessionId, CancellationToken cancellationToken)
    {
        Session session = await GetSessionWithFeesAsync(sessionId, cancellationToken);
        return session.PaymentIntent?.LatestCharge?.BalanceTransaction is { } transaction ? ToEuros(transaction.Fee) : null;
    }

    private Task<Session> GetSessionWithFeesAsync(string sessionId, CancellationToken cancellationToken)
    {
        SessionGetOptions withFees = new() { Expand = ["payment_intent.latest_charge.balance_transaction"] };
        return CallAsync(() => _sessionService.GetAsync(sessionId, withFees, cancellationToken: cancellationToken), cancellationToken);
    }

    /// <summary>Complète le détail du paiement dans le tableau de bord : frais Stripe et ce qui reste vraiment à Collector.</summary>
    private async Task RecordCollectorShareAsync(PaymentIntent payment, SellerTransferRequest request, CancellationToken cancellationToken)
    {
        if (payment.LatestCharge?.BalanceTransaction is not { } transaction) return;

        decimal stripeFee = ToEuros(transaction.Fee);
        PaymentIntentUpdateOptions options = new()
        {
            Metadata = new Dictionary<string, string>
            {
                ["frais_stripe"] = Euros(stripeFee),
                ["reste_collector"] = Euros(request.CommissionAmount - stripeFee),
            },
        };
        try
        {
            await CallAsync(() => _paymentIntentService.UpdateAsync(payment.Id, options, cancellationToken: cancellationToken), cancellationToken);
        }
        catch (PaymentProviderException)
        {
            // Information d'affichage seulement : le vendeur est payé, ne pas signaler d'échec.
        }
    }

    private static string Euros(decimal amount) => $"{amount.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} €";

    /// <summary>La clé d'idempotence évite un double versement si deux demandes arrivent en même temps.</summary>
    private Task<Transfer> CreateTransferAsync(TransferCreateOptions options, string idempotencyKey, CancellationToken cancellationToken) =>
        CallAsync(() => _transferService.CreateAsync(options, new RequestOptions { IdempotencyKey = idempotencyKey }, cancellationToken), cancellationToken);

    public async Task<string> CreateSellerAccountAsync(Guid sellerId, SellerAccountTokens tokens, CancellationToken cancellationToken)
    {
        AccountCreateOptions options = new()
        {
            Country = "FR",
            // Compte sans tableau de bord ni page Stripe : c'est Collector qui recueille les informations
            // demandées, et qui assume les frais et les éventuels soldes négatifs.
            Controller = new AccountControllerOptions
            {
                StripeDashboard = new AccountControllerStripeDashboardOptions { Type = "none" },
                RequirementCollection = PlatformResponsible,
                Fees = new AccountControllerFeesOptions { Payer = PlatformResponsible },
                Losses = new AccountControllerLossesOptions { Payments = PlatformResponsible },
            },
            Capabilities = new AccountCapabilitiesOptions
            {
                // Recevoir des transferts suffit : c'est Collector qui encaisse les cartes.
                Transfers = new AccountCapabilitiesTransfersOptions { Requested = true },
            },
            BusinessProfile = new AccountBusinessProfileOptions
            {
                Mcc = "5931", // objets d'occasion
                Url = _siteUrl,
                ProductDescription = "Vente d'objets de collection entre particuliers sur Collector.shop",
            },
            // Pas de virement automatique : l'argent attend dans le portefeuille que le vendeur le demande.
            Settings = new AccountSettingsOptions
            {
                Payouts = new AccountSettingsPayoutsOptions
                {
                    Schedule = new AccountSettingsPayoutsScheduleOptions { Interval = ManualPayouts },
                },
            },
            AccountToken = tokens.AccountToken,
            ExternalAccount = tokens.BankAccountToken,
            Metadata = new Dictionary<string, string> { ["seller_id"] = sellerId.ToString() },
        };

        Account account = await CallAsync(() => _accountService.CreateAsync(options, cancellationToken: cancellationToken), cancellationToken);
        return account.Id;
    }

    public async Task UpdateSellerAccountAsync(string accountId, SellerAccountTokens tokens, CancellationToken cancellationToken)
    {
        AccountUpdateOptions options = new();
        if (tokens.AccountToken is not null) options.AccountToken = tokens.AccountToken;
        if (tokens.BankAccountToken is not null) options.ExternalAccount = tokens.BankAccountToken;
        await CallAsync(() => _accountService.UpdateAsync(accountId, options, cancellationToken: cancellationToken), cancellationToken);
    }

    public async Task DeleteSellerAccountAsync(string accountId, CancellationToken cancellationToken)
    {
        try
        {
            await CallAsync(() => _accountService.DeleteAsync(accountId, cancellationToken: cancellationToken), cancellationToken);
        }
        catch (PaymentProviderException ex) when (ex.InnerException is StripeException stripe
            && (stripe.HttpStatusCode == HttpStatusCode.NotFound || stripe.StripeError?.Code == "account_invalid"))
        {
            // Déjà fermé par un essai précédent.
        }
    }

    public async Task<SellerAccountStatus?> GetSellerAccountStatusAsync(string accountId, CancellationToken cancellationToken)
    {
        Account account = await CallAsync(() => _accountService.GetAsync(accountId, cancellationToken: cancellationToken), cancellationToken);
        // Compte Express d'avant le paiement sur le site : Stripe y gère lui-même les informations, on ne peut pas le compléter.
        if (account.Controller?.RequirementCollection != PlatformResponsible) return null;

        List<string> due = [.. account.Requirements?.CurrentlyDue ?? [], .. account.Requirements?.PastDue ?? []];
        bool canReceiveFunds = account.Capabilities?.Transfers == "active";

        // Toute demande prime sur "prêt" (pièce, RIB refusé) : sans réponse, les versements seraient suspendus.
        SellerAccountState state = due.Any(field => field.Contains("verification.document", StringComparison.Ordinal)) ? SellerAccountState.DocumentRequired
            : due.Any(field => field.Contains("verification.additional_document", StringComparison.Ordinal)) ? SellerAccountState.AddressProofRequired
            : due.Count > 0 ? SellerAccountState.Incomplete
            : canReceiveFunds ? SellerAccountState.Ready
            : SellerAccountState.Verifying;
        return new SellerAccountStatus(state, canReceiveFunds);
    }

    public async Task<SellerWallet> GetSellerWalletAsync(string accountId, CancellationToken cancellationToken)
    {
        await StopAutomaticPayoutsAsync(accountId, cancellationToken);
        Task<Balance> balanceTask = CallAsync(() => _balanceService.GetAsync(OnAccount(accountId), cancellationToken), cancellationToken);
        Task<StripeList<Payout>> payoutsTask = CallAsync(
            () => _payoutService.ListAsync(new PayoutListOptions { Limit = MaxPayouts }, OnAccount(accountId), cancellationToken), cancellationToken);
        await Task.WhenAll(balanceTask, payoutsTask);

        Balance balance = await balanceTask;
        StripeList<Payout> payouts = await payoutsTask;
        return new SellerWallet(
            ToEuros(AvailableCents(balance)),
            ToEuros(balance.Pending?.Where(p => p.Currency == Currency).Sum(p => p.Amount) ?? 0),
            [.. payouts.Data.Select(p => new SellerPayout(p.Id, ToEuros(p.Amount), StateOf(p), p.Created, p.ArrivalDate))]);
    }

    public async Task<decimal> PayOutAvailableBalanceAsync(string accountId, CancellationToken cancellationToken)
    {
        Balance balance = await CallAsync(() => _balanceService.GetAsync(OnAccount(accountId), cancellationToken), cancellationToken);
        long amount = AvailableCents(balance);
        if (amount < MinimumPayoutCents) return 0m;

        PayoutCreateOptions options = new() { Amount = amount, Currency = Currency };
        try
        {
            await CallAsync(() => _payoutService.CreateAsync(options, OnAccount(accountId), cancellationToken), cancellationToken);
            return ToEuros(amount);
        }
        catch (PaymentProviderException ex) when (ex.InnerException is StripeException { StripeError.Code: "balance_insufficient" })
        {
            return 0m; // une demande simultanée vient de virer ce solde
        }
    }

    /// <summary>Les comptes créés avant le portefeuille étaient virés automatiquement : on les bascule à la première ouverture.</summary>
    private async Task StopAutomaticPayoutsAsync(string accountId, CancellationToken cancellationToken)
    {
        Account account = await CallAsync(() => _accountService.GetAsync(accountId, cancellationToken: cancellationToken), cancellationToken);
        // Un ancien compte Express va être oublié par Collector : bloquer ses virements y laisserait l'argent coincé.
        if (account.Controller?.RequirementCollection != PlatformResponsible) return;
        if (account.Settings?.Payouts?.Schedule?.Interval == ManualPayouts) return;

        BalanceSettingsUpdateOptions options = new()
        {
            Payments = new BalanceSettingsPaymentsOptions
            {
                Payouts = new BalanceSettingsPaymentsPayoutsOptions
                {
                    Schedule = new BalanceSettingsPaymentsPayoutsScheduleOptions { Interval = ManualPayouts },
                },
            },
        };
        await CallAsync(() => _balanceSettingsService.UpdateAsync(options, OnAccount(accountId), cancellationToken), cancellationToken);
    }

    private static SellerPayoutState StateOf(Payout payout) => payout.Status switch
    {
        "paid" => SellerPayoutState.Paid,
        "failed" or "canceled" => SellerPayoutState.Failed,
        _ => SellerPayoutState.InProgress,
    };

    private static long AvailableCents(Balance balance) =>
        balance.Available?.Where(a => a.Currency == Currency).Sum(a => a.Amount) ?? 0;

    private static RequestOptions OnAccount(string accountId) => new() { StripeAccount = accountId };

    private static async Task<T> CallAsync<T>(Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call();
        }
        catch (StripeException ex)
        {
            throw new PaymentProviderException(ex, refused: ex.HttpStatusCode is HttpStatusCode.BadRequest or HttpStatusCode.PaymentRequired);
        }
        catch (Exception ex) when (ex is HttpRequestException
            || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)) // délai dépassé
        {
            throw new PaymentProviderException(ex);
        }
    }

    public PaymentWebhookEvent? ParseWebhook(string payload, string? signatureHeader)
    {
        if (string.IsNullOrEmpty(signatureHeader) || string.IsNullOrEmpty(_options.WebhookSecret)) return null;

        Event stripeEvent;
        try
        {
            // throwOnApiVersionMismatch: false : la version d'API du compte Stripe peut être plus récente que le SDK.
            stripeEvent = EventUtility.ConstructEvent(payload, signatureHeader, _options.WebhookSecret, throwOnApiVersionMismatch: false);
        }
        catch (StripeException)
        {
            return null;
        }

        if (stripeEvent.Data.Object is not Session session) return null;
        if (!Guid.TryParse(session.ClientReferenceId, out var orderId)) return null;

        return stripeEvent.Type switch
        {
            EventTypes.CheckoutSessionCompleted or EventTypes.CheckoutSessionAsyncPaymentSucceeded
                when session.PaymentStatus == "paid" => new PaymentWebhookEvent(PaymentWebhookKind.Completed, orderId, session.Id),
            EventTypes.CheckoutSessionExpired => new PaymentWebhookEvent(PaymentWebhookKind.Expired, orderId, session.Id),
            _ => null,
        };
    }

    private static decimal ToEuros(long cents) => cents / 100m;

    private static long ToCents(decimal amount) => (long)Math.Round(amount * 100m, 0, MidpointRounding.AwayFromZero);

    private static SessionLineItemOptions LineItem(string name, decimal amount) => new()
    {
        Quantity = 1,
        PriceData = new SessionLineItemPriceDataOptions
        {
            Currency = Currency,
            UnitAmount = ToCents(amount),
            ProductData = new SessionLineItemPriceDataProductDataOptions { Name = name },
        },
    };
}

/// <summary>Utilisé quand Stripe:SecretKey manque : les paiements répondent 503 au lieu de planter au démarrage.</summary>
public sealed class DisabledPaymentGateway : IPaymentGateway
{
    public string PublishableKey => throw new PaymentsNotConfiguredException();

    public Task<string> CreateCheckoutSessionAsync(CheckoutRequest request, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task<CheckoutSessionView> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    // Sans Stripe configuré, aucune session n'a pu être ouverte : rien à fermer.
    public Task<bool> CloseCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken) => Task.FromResult(true);

    public Task<string> TransferToSellerAsync(SellerTransferRequest request, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task<decimal?> GetPaymentFeeAsync(string sessionId, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task<string> CreateSellerAccountAsync(Guid sellerId, SellerAccountTokens tokens, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task UpdateSellerAccountAsync(string accountId, SellerAccountTokens tokens, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task DeleteSellerAccountAsync(string accountId, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task<SellerAccountStatus?> GetSellerAccountStatusAsync(string accountId, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task<SellerWallet> GetSellerWalletAsync(string accountId, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public Task<decimal> PayOutAvailableBalanceAsync(string accountId, CancellationToken cancellationToken) =>
        throw new PaymentsNotConfiguredException();

    public PaymentWebhookEvent? ParseWebhook(string payload, string? signatureHeader) => null;
}
