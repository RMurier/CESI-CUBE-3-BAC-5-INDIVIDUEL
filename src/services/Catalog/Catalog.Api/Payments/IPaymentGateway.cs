namespace Catalog.Api.Payments;

public sealed record CheckoutRequest(
    Guid OrderId,
    string ArticleTitle,
    decimal ItemPrice,
    decimal ShippingCost,
    decimal CommissionAmount,
    decimal SellerAmount,
    string? BuyerEmail,
    string ReturnUrl);

/// <param name="CheckoutSessionId">Paiement de l'acheteur d'où vient l'argent.</param>
public sealed record SellerTransferRequest(Guid OrderId, string ArticleTitle, string SellerAccountId, decimal Amount, decimal CommissionAmount, string CheckoutSessionId);

/// <summary>
/// Jetons créés par Stripe.js dans le navigateur du vendeur : ils remplacent son identité et son IBAN,
/// que nos serveurs ne voient donc jamais.
/// </summary>
public sealed record SellerAccountTokens(string? AccountToken, string? BankAccountToken);

public enum SellerAccountState
{
    /// <summary>Il manque une information (ou elle a été refusée).</summary>
    Incomplete,

    /// <summary>Une pièce d'identité est demandée.</summary>
    DocumentRequired,

    /// <summary>Un justificatif de domicile est demandé.</summary>
    AddressProofRequired,

    /// <summary>Tout est fourni, la vérification est en cours.</summary>
    Verifying,

    /// <summary>Le compte peut recevoir l'argent des ventes.</summary>
    Ready,
}

/// <param name="CanReceiveFunds">Vrai si l'argent d'une vente peut lui être transféré : condition pour vendre.</param>
public sealed record SellerAccountStatus(SellerAccountState State, bool CanReceiveFunds);

public enum SellerPayoutState
{
    InProgress,
    Paid,

    /// <summary>Refusé par la banque ou annulé : l'argent est revenu dans le solde.</summary>
    Failed,
}

public sealed record SellerPayout(string Id, decimal Amount, SellerPayoutState State, DateTimeOffset CreatedAt, DateTimeOffset ExpectedAt);

/// <param name="Available">Montant virable maintenant.</param>
/// <param name="Pending">Ventes récentes dont l'argent n'est pas encore disponible.</param>
/// <param name="Payouts">Derniers virements vers le RIB, du plus récent au plus ancien.</param>
public sealed record SellerWallet(decimal Available, decimal Pending, IReadOnlyList<SellerPayout> Payouts);

/// <param name="ClientSecret">Permet au navigateur de l'acheteur de régler, tant que la session est ouverte.</param>
/// <param name="Paid">Vrai si la session a été réglée.</param>
public sealed record CheckoutSessionView(string? ClientSecret, bool Paid);

public enum PaymentWebhookKind
{
    Completed,
    Expired,
}

public sealed record PaymentWebhookEvent(PaymentWebhookKind Kind, Guid OrderId, string SessionId);

/// <summary>
/// Frontière avec le prestataire de paiement : le reste du service ne connaît pas Stripe, ce qui
/// permet de tester le flux de commande sans réseau et de changer de PSP sans toucher au domaine.
/// </summary>
public interface IPaymentGateway
{
    /// <summary>Clé publique donnée au navigateur pour créer les jetons et afficher les champs carte.</summary>
    string PublishableKey { get; }

    /// <summary>
    /// Ouvre une session de paiement et renvoie son identifiant. Collector encaisse tout ; le vendeur est
    /// payé plus tard, par <see cref="TransferToSellerAsync"/>.
    /// </summary>
    Task<string> CreateCheckoutSessionAsync(CheckoutRequest request, CancellationToken cancellationToken);

    Task<CheckoutSessionView> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>
    /// Ferme une session de paiement encore ouverte (l'acheteur ne peut plus payer). Renvoie false si
    /// elle a déjà été réglée : la commande ne doit alors pas être annulée.
    /// </summary>
    Task<bool> CloseCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Verse au vendeur sa part d'une commande et renvoie l'identifiant du versement. Sans risque si on l'appelle deux fois.</summary>
    Task<string> TransferToSellerAsync(SellerTransferRequest request, CancellationToken cancellationToken);

    /// <summary>Frais pris par le prestataire sur un paiement réglé, ou null s'il ne les connaît pas encore.</summary>
    Task<decimal?> GetPaymentFeeAsync(string sessionId, CancellationToken cancellationToken);

    /// <summary>Crée le compte Connect du vendeur (sans accès à Stripe) et renvoie son identifiant.</summary>
    Task<string> CreateSellerAccountAsync(Guid sellerId, SellerAccountTokens tokens, CancellationToken cancellationToken);

    /// <summary>Complète ou remplace les informations du vendeur ; un jeton absent laisse la valeur actuelle.</summary>
    Task UpdateSellerAccountAsync(string accountId, SellerAccountTokens tokens, CancellationToken cancellationToken);

    /// <summary>Ferme le compte du vendeur chez le prestataire. Sans effet s'il est déjà fermé.</summary>
    Task DeleteSellerAccountAsync(string accountId, CancellationToken cancellationToken);

    /// <summary>État du compte, ou null si ce n'est pas un compte géré par Collector (ancien format Express).</summary>
    Task<SellerAccountStatus?> GetSellerAccountStatusAsync(string accountId, CancellationToken cancellationToken);

    /// <summary>Solde et derniers virements du vendeur. Son argent ne part vers son RIB que s'il le demande.</summary>
    Task<SellerWallet> GetSellerWalletAsync(string accountId, CancellationToken cancellationToken);

    /// <summary>Vire tout le solde disponible vers le RIB du vendeur et renvoie le montant (0 : moins de 1 €, le minimum).</summary>
    Task<decimal> PayOutAvailableBalanceAsync(string accountId, CancellationToken cancellationToken);

    /// <summary>
    /// Vérifie la signature du webhook puis le traduit. Renvoie null si la signature est invalide
    /// (requête non émise par le PSP) ou si l'évènement ne concerne pas une commande Collector.
    /// </summary>
    PaymentWebhookEvent? ParseWebhook(string payload, string? signatureHeader);
}

public sealed class PaymentsNotConfiguredException() : InvalidOperationException("Paiement non configuré (Stripe:SecretKey ou Stripe:PublishableKey manquante).");

/// <summary>Le prestataire a refusé l'opération ou n'a pas répondu. Le détail est dans l'exception interne.</summary>
/// <param name="refused">Vrai si les informations envoyées sont en cause, faux pour une panne.</param>
public sealed class PaymentProviderException(Exception inner, bool refused = false)
    : Exception($"Échec chez le prestataire de paiement : {inner.Message}", inner)
{
    public bool Refused { get; } = refused;
}
