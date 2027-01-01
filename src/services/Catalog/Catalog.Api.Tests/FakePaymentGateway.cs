using System.Collections.Concurrent;
using System.Text.Json;
using Catalog.Api.Payments;

namespace Catalog.Api.Tests;

/// <summary>
/// Double de test : pas de réseau vers Stripe. Le "webhook" est un JSON {kind, orderId, sessionId}
/// et la seule signature acceptée est <see cref="ValidSignature"/> (la vraie vérification HMAC est celle du SDK Stripe).
/// </summary>
public sealed class FakePaymentGateway : IPaymentGateway
{
    public const string ValidSignature = "valid-signature";

    public ConcurrentQueue<CheckoutRequest> Requests { get; } = [];

    /// <summary>Jetons reçus à la création puis aux mises à jour des comptes vendeurs, par identifiant de compte.</summary>
    public ConcurrentQueue<(string AccountId, SellerAccountTokens Tokens)> SellerTokens { get; } = [];

    /// <summary>État des comptes vendeurs côté Stripe (null : ancien compte Express).</summary>
    public SellerAccountStatus? SellerStatus { get; set; } = new(SellerAccountState.Ready, CanReceiveFunds: true);

    /// <summary>Simule une panne ou un refus de Stripe à l'ouverture d'un paiement ou à l'envoi des informations vendeur.</summary>
    public bool Failing { get; set; }

    /// <summary>Quand Failing : Stripe refuse les informations (true) ou ne répond pas (false).</summary>
    public bool Refusing { get; set; }

    /// <summary>Sessions dont la fermeture échoue faute de réponse de Stripe.</summary>
    public ConcurrentBag<string> UnreachableSessions { get; } = [];

    /// <summary>Sessions déjà réglées : elles ne peuvent plus être fermées.</summary>
    public ConcurrentBag<string> PaidSessions { get; } = [];

    public ConcurrentBag<string> ExpiredSessions { get; } = [];

    public string PublishableKey => "pk_test_fake";

    public Task<string> CreateCheckoutSessionAsync(CheckoutRequest request, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        Requests.Enqueue(request);
        return Task.FromResult($"cs_test_{request.OrderId:N}");
    }

    public Task<CheckoutSessionView> GetCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(PaidSessions.Contains(sessionId)
            ? new CheckoutSessionView(ClientSecret: null, Paid: true)
            : new CheckoutSessionView($"{sessionId}_secret", Paid: false));

    public Task<bool> CloseCheckoutSessionAsync(string sessionId, CancellationToken cancellationToken)
    {
        if (UnreachableSessions.Contains(sessionId)) throw new PaymentProviderException(new InvalidOperationException("panne simulée"));
        if (PaidSessions.Contains(sessionId)) return Task.FromResult(false);
        ExpiredSessions.Add(sessionId);
        return Task.FromResult(true);
    }

    public ConcurrentQueue<SellerTransferRequest> Transfers { get; } = [];

    public Task<string> TransferToSellerAsync(SellerTransferRequest request, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        Transfers.Enqueue(request);
        return Task.FromResult($"tr_test_{request.OrderId:N}");
    }

    public const decimal PaymentFee = 1.75m;

    public Task<decimal?> GetPaymentFeeAsync(string sessionId, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        return Task.FromResult<decimal?>(PaymentFee);
    }

    public Task<string> CreateSellerAccountAsync(Guid sellerId, SellerAccountTokens tokens, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        string accountId = $"acct_test_{sellerId:N}";
        SellerTokens.Enqueue((accountId, tokens));
        return Task.FromResult(accountId);
    }

    public ConcurrentBag<string> DeletedAccounts { get; } = [];

    public Task DeleteSellerAccountAsync(string accountId, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        DeletedAccounts.Add(accountId);
        return Task.CompletedTask;
    }

    public Task UpdateSellerAccountAsync(string accountId, SellerAccountTokens tokens, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        SellerTokens.Enqueue((accountId, tokens));
        return Task.CompletedTask;
    }

    public Task<SellerAccountStatus?> GetSellerAccountStatusAsync(string accountId, CancellationToken cancellationToken) =>
        Task.FromResult(SellerStatus);

    /// <summary>Solde disponible par compte vendeur ; un virement le vide.</summary>
    public ConcurrentDictionary<string, decimal> AvailableBalances { get; } = [];

    public ConcurrentQueue<(string AccountId, SellerPayout Payout)> Payouts { get; } = [];

    public Task<SellerWallet> GetSellerWalletAsync(string accountId, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        return Task.FromResult(new SellerWallet(
            AvailableBalances.GetValueOrDefault(accountId), Pending: 5m, [.. Payouts.Where(p => p.AccountId == accountId).Select(p => p.Payout)]));
    }

    public Task<decimal> PayOutAvailableBalanceAsync(string accountId, CancellationToken cancellationToken)
    {
        ThrowIfFailing();
        if (!AvailableBalances.TryRemove(accountId, out decimal amount)) return Task.FromResult(0m);
        DateTimeOffset now = DateTimeOffset.UtcNow;
        Payouts.Enqueue((accountId, new SellerPayout($"po_{Payouts.Count}", amount, SellerPayoutState.InProgress, now, now.AddDays(2))));
        return Task.FromResult(amount);
    }

    private void ThrowIfFailing()
    {
        if (Failing) throw new PaymentProviderException(new InvalidOperationException("panne simulée"), Refusing);
    }

    public PaymentWebhookEvent? ParseWebhook(string payload, string? signatureHeader)
    {
        if (signatureHeader != ValidSignature) return null;
        var json = JsonDocument.Parse(payload).RootElement;
        return new PaymentWebhookEvent(
            Enum.Parse<PaymentWebhookKind>(json.GetProperty("kind").GetString()!),
            json.GetProperty("orderId").GetGuid(),
            json.GetProperty("sessionId").GetString()!);
    }
}
