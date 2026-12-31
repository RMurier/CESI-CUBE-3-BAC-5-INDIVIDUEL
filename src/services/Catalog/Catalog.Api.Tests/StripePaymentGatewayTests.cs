using System.Net;
using Catalog.Api.Domain;
using Catalog.Api.Payments;
using Microsoft.Extensions.Options;
using Moq;
using Stripe;
using Stripe.Checkout;
using Xunit;

namespace Catalog.Api.Tests;

/// <summary>
/// Vérifie le code qui appelle réellement le SDK Stripe (jamais exercé par les tests d'intégration,
/// qui remplacent IPaymentGateway par FakePaymentGateway) : construction des requêtes, arrondi des
/// montants en centimes, mapping des réponses. Les services Stripe (SessionService, AccountService)
/// sont mockables car leurs méthodes Create/GetAsync sont virtuelles.
/// </summary>
[Trait("Category", "Unit")]
public sealed class StripePaymentGatewayTests
{
    private readonly Mock<SessionService> _sessionService = new();
    private readonly Mock<AccountService> _accountService = new();
    private readonly Mock<BalanceService> _balanceService = new();
    private readonly Mock<BalanceSettingsService> _balanceSettingsService = new();
    private readonly Mock<PayoutService> _payoutService = new();
    private readonly Mock<TransferService> _transferService = new();
    private readonly Mock<PaymentIntentService> _paymentIntentService = new();
    private readonly StripePaymentGateway _gateway;

    public StripePaymentGatewayTests()
    {
        _gateway = new StripePaymentGateway(
            Options.Create(new StripeOptions { SecretKey = "sk_test_dummy", PublishableKey = "pk_test_dummy", WebhookSecret = "whsec_dummy" }),
            _sessionService.Object,
            _accountService.Object,
            _balanceService.Object,
            _balanceSettingsService.Object,
            _payoutService.Object,
            _transferService.Object,
            _paymentIntentService.Object);
    }

    private static CheckoutRequest SampleRequest(decimal itemPrice = 100m, decimal shippingCost = 0m, decimal commission = 5m) =>
        new(Guid.NewGuid(), "Vélo vintage", itemPrice, shippingCost, commission, itemPrice - commission, "buyer@test.fr", "https://shop/commandes/1");

    [Fact]
    public async Task CreateCheckoutSessionAsync_keeps_all_the_money_and_records_how_it_will_be_shared()
    {
        SessionCreateOptions? captured = null;
        _sessionService
            .Setup(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), null, default))
            .Callback<SessionCreateOptions, RequestOptions?, CancellationToken>((o, _, _) => captured = o)
            .ReturnsAsync(new Session { Id = "cs_test_1" });

        var request = SampleRequest(itemPrice: 19.99m, shippingCost: 4.5m, commission: 1.22m);
        string sessionId = await _gateway.CreateCheckoutSessionAsync(request, default);

        Assert.Equal("cs_test_1", sessionId);
        Assert.NotNull(captured);
        Assert.Null(captured!.PaymentIntentData!.TransferData);
        Assert.Equal(request.OrderId.ToString(), captured.PaymentIntentData.TransferGroup);
        Assert.Equal(
            ("24,49 €", "4,50 €", "1,22 €", "18,77 €"),
            (captured.PaymentIntentData.Metadata["montant_total"], captured.PaymentIntentData.Metadata["frais_de_port"],
                captured.PaymentIntentData.Metadata["commission"], captured.PaymentIntentData.Metadata["part_vendeur"]));
        Assert.Equal(request.OrderId.ToString(), captured.ClientReferenceId);
        Assert.Contains(request.ArticleTitle, captured.PaymentIntentData.Description);
        Assert.Contains(request.OrderId.ToString(), captured.PaymentIntentData.Description);
        // Champs affichés dans notre page, carte seule : aucune redirection possible.
        Assert.Equal("elements", captured.UiMode);
        Assert.Equal(["card"], captured.AllowedPaymentMethodTypes);
        Assert.Equal(request.ReturnUrl, captured.ReturnUrl);
        Assert.Equal(request.BuyerEmail, captured.CustomerEmail);
    }

    [Fact]
    public async Task CreateCheckoutSessionAsync_rounds_item_and_shipping_amounts_to_the_nearest_cent()
    {
        SessionCreateOptions? captured = null;
        _sessionService
            .Setup(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), null, default))
            .Callback<SessionCreateOptions, RequestOptions?, CancellationToken>((o, _, _) => captured = o)
            .ReturnsAsync(new Session { Id = "cs_test_2" });

        // 19.995 -> 2000 centimes (arrondi au plus proche, demi tranche vers le haut).
        await _gateway.CreateCheckoutSessionAsync(SampleRequest(itemPrice: 19.995m, shippingCost: 2.005m), default);

        Assert.Equal(2, captured!.LineItems!.Count);
        Assert.Equal(2000, captured.LineItems[0].PriceData!.UnitAmount);
        Assert.Equal(201, captured.LineItems[1].PriceData!.UnitAmount);
    }

    [Fact]
    public async Task CreateCheckoutSessionAsync_omits_the_shipping_line_item_when_shipping_is_free()
    {
        _sessionService
            .Setup(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), null, default))
            .Callback<SessionCreateOptions, RequestOptions?, CancellationToken>((o, _, _) => Assert.Single(o.LineItems!))
            .ReturnsAsync(new Session { Id = "cs_test_3" });

        await _gateway.CreateCheckoutSessionAsync(SampleRequest(shippingCost: 0m), default);
    }

    private readonly SellerTransferRequest _transfer = new(Guid.NewGuid(), "Vélo vintage", "acct_seller_1", 18.77m, 1.22m, "cs_1");

    private void SetupExistingTransfers(params Transfer[] transfers) =>
        _transferService
            .Setup(s => s.ListAsync(It.Is<TransferListOptions>(o => o.TransferGroup == _transfer.OrderId.ToString()), null, default))
            .ReturnsAsync(new StripeList<Transfer> { Data = [.. transfers] });

    private void SetupPayment(PaymentIntent? payment = null) =>
        _sessionService
            .Setup(s => s.GetAsync("cs_1", It.Is<SessionGetOptions>(o => o.Expand.Contains("payment_intent.latest_charge.balance_transaction")), null, default))
            .ReturnsAsync(new Session
            {
                PaymentIntent = payment ?? new PaymentIntent
                {
                    Id = "pi_1",
                    LatestCharge = new Charge { Id = "ch_1", BalanceTransaction = new BalanceTransaction { Fee = 60 } },
                },
            });

    [Fact]
    public async Task TransferToSellerAsync_pays_the_seller_from_the_available_balance()
    {
        SetupExistingTransfers();
        SetupPayment();
        _transferService
            .Setup(s => s.CreateAsync(
                It.Is<TransferCreateOptions>(o => o.Amount == 1877 && o.Destination == "acct_seller_1" && o.SourceTransaction == null),
                It.Is<RequestOptions>(o => o.IdempotencyKey == $"transfer-{_transfer.OrderId}"),
                default))
            .ReturnsAsync(new Transfer { Id = "tr_1" });

        Assert.Equal("tr_1", await _gateway.TransferToSellerAsync(_transfer, default));
        // 1,22 de commission moins 0,60 de frais Stripe.
        _paymentIntentService.Verify(s => s.UpdateAsync(
            "pi_1",
            It.Is<PaymentIntentUpdateOptions>(o => o.Metadata["frais_stripe"] == "0,60 €" && o.Metadata["reste_collector"] == "0,62 €"),
            null, default));
    }

    [Fact]
    public async Task TransferToSellerAsync_waits_for_the_buyers_payment_when_the_balance_is_too_low()
    {
        SetupExistingTransfers();
        SetupPayment();
        _transferService
            .Setup(s => s.CreateAsync(It.Is<TransferCreateOptions>(o => o.SourceTransaction == null), It.IsAny<RequestOptions>(), default))
            .ThrowsAsync(new StripeException(HttpStatusCode.BadRequest, new StripeError { Code = "balance_insufficient" }, "solde insuffisant"));
        _transferService
            .Setup(s => s.CreateAsync(
                It.Is<TransferCreateOptions>(o => o.Amount == 1877 && o.SourceTransaction == "ch_1"),
                It.Is<RequestOptions>(o => o.IdempotencyKey == $"transfer-{_transfer.OrderId}-source"),
                default))
            .ReturnsAsync(new Transfer { Id = "tr_2" });

        Assert.Equal("tr_2", await _gateway.TransferToSellerAsync(_transfer, default));
    }

    [Fact]
    public async Task TransferToSellerAsync_recognises_a_payment_already_shared_with_the_seller()
    {
        SetupExistingTransfers();
        SetupPayment(new PaymentIntent { TransferData = new PaymentIntentTransferData() });

        Assert.Equal(Order.TransferredAtPayment, await _gateway.TransferToSellerAsync(_transfer, default));
        VerifyNoTransfer();
    }

    [Theory]
    [InlineData(500, false)]
    [InlineData(0, true)]
    public async Task TransferToSellerAsync_refuses_a_refunded_or_disputed_payment(long refunded, bool disputed)
    {
        SetupExistingTransfers();
        SetupPayment(new PaymentIntent { LatestCharge = new Charge { AmountRefunded = refunded, Disputed = disputed } });

        await Assert.ThrowsAsync<PaymentProviderException>(() => _gateway.TransferToSellerAsync(_transfer, default));
        VerifyNoTransfer();
    }

    [Fact]
    public async Task GetPaymentFeeAsync_reads_the_real_fee_and_accepts_that_it_is_not_known_yet()
    {
        SetupPayment(new PaymentIntent { LatestCharge = new Charge { BalanceTransaction = new BalanceTransaction { Fee = 352 } } });
        Assert.Equal(3.52m, await _gateway.GetPaymentFeeAsync(_transfer.CheckoutSessionId, default));

        SetupPayment(new PaymentIntent { LatestCharge = new Charge() });
        Assert.Null(await _gateway.GetPaymentFeeAsync(_transfer.CheckoutSessionId, default));
    }

    private void VerifyNoTransfer() =>
        _transferService.Verify(s => s.CreateAsync(It.IsAny<TransferCreateOptions>(), It.IsAny<RequestOptions>(), default), Times.Never);

    [Fact]
    public async Task TransferToSellerAsync_never_pays_the_same_order_twice()
    {
        SetupExistingTransfers(new Transfer { Id = "tr_done" });

        Assert.Equal("tr_done", await _gateway.TransferToSellerAsync(_transfer, default));
        VerifyNoTransfer();
    }

    private void SetupBalance(long available, long pending = 0) =>
        _balanceService
            .Setup(s => s.GetAsync(It.Is<RequestOptions>(o => o.StripeAccount == "acct_1"), default))
            .ReturnsAsync(new Balance
            {
                Available = [new BalanceAmount { Amount = available, Currency = "eur" }, new BalanceAmount { Amount = 999, Currency = "usd" }],
                Pending = [new BalanceAmount { Amount = pending, Currency = "eur" }],
            });

    [Theory]
    [InlineData("application", "daily", 1)]
    [InlineData("application", "manual", 0)]
    [InlineData("stripe", "daily", 0)]
    public async Task GetSellerWalletAsync_reads_the_balance_and_stops_automatic_payouts_of_our_accounts(string collection, string interval, int updates)
    {
        SetupBalance(available: 12345, pending: 950);
        _accountService
            .Setup(s => s.GetAsync("acct_1", It.IsAny<AccountGetOptions>(), null, default))
            .ReturnsAsync(new Account
            {
                Controller = new AccountController { RequirementCollection = collection },
                Settings = new AccountSettings
                {
                    Payouts = new AccountSettingsPayouts { Schedule = new AccountSettingsPayoutsSchedule { Interval = interval } },
                },
            });
        _payoutService
            .Setup(s => s.ListAsync(It.IsAny<PayoutListOptions>(), It.Is<RequestOptions>(o => o.StripeAccount == "acct_1"), default))
            .ReturnsAsync(new StripeList<Payout>
            {
                Data =
                [
                    new Payout { Id = "po_1", Amount = 100, Status = "pending" },
                    new Payout { Id = "po_2", Amount = 200, Status = "paid" },
                    new Payout { Id = "po_3", Amount = 300, Status = "failed" },
                ],
            });

        SellerWallet wallet = await _gateway.GetSellerWalletAsync("acct_1", default);

        Assert.Equal((123.45m, 9.50m), (wallet.Available, wallet.Pending));
        Assert.Equal(
            [(1m, SellerPayoutState.InProgress), (2m, SellerPayoutState.Paid), (3m, SellerPayoutState.Failed)],
            wallet.Payouts.Select(p => (p.Amount, p.State)));
        _balanceSettingsService.Verify(
            s => s.UpdateAsync(
                It.Is<BalanceSettingsUpdateOptions>(o => o.Payments.Payouts.Schedule.Interval == "manual"),
                It.Is<RequestOptions>(o => o.StripeAccount == "acct_1"),
                default),
            Times.Exactly(updates));
    }

    [Fact]
    public async Task PayOutAvailableBalanceAsync_pays_the_whole_euro_balance_of_the_seller()
    {
        SetupBalance(available: 12345);
        _payoutService
            .Setup(s => s.CreateAsync(
                It.Is<PayoutCreateOptions>(o => o.Amount == 12345 && o.Currency == "eur"),
                It.Is<RequestOptions>(o => o.StripeAccount == "acct_1"),
                default))
            .ReturnsAsync(new Payout())
            .Verifiable();

        Assert.Equal(123.45m, await _gateway.PayOutAvailableBalanceAsync("acct_1", default));
        _payoutService.Verify();
    }

    [Theory]
    [InlineData(99)]
    [InlineData(0)]
    [InlineData(-500)]
    public async Task PayOutAvailableBalanceAsync_does_nothing_below_the_one_euro_minimum(long available)
    {
        SetupBalance(available);

        Assert.Equal(0m, await _gateway.PayOutAvailableBalanceAsync("acct_1", default));
        _payoutService.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PayOutAvailableBalanceAsync_reports_nothing_when_a_simultaneous_request_took_the_balance()
    {
        SetupBalance(available: 5000);
        _payoutService
            .Setup(s => s.CreateAsync(It.IsAny<PayoutCreateOptions>(), It.IsAny<RequestOptions>(), default))
            .ThrowsAsync(new StripeException(HttpStatusCode.BadRequest, new StripeError { Code = "balance_insufficient" }, "solde insuffisant"));

        Assert.Equal(0m, await _gateway.PayOutAvailableBalanceAsync("acct_1", default));
    }

    public static TheoryData<Exception, bool> ProviderFailures => new()
    {
        { new StripeException("refus") { HttpStatusCode = HttpStatusCode.BadRequest }, true },
        { new StripeException("panne") { HttpStatusCode = HttpStatusCode.InternalServerError }, false },
        { new HttpRequestException("réseau"), false },
        { new TaskCanceledException("délai dépassé"), false },
    };

    [Theory]
    [MemberData(nameof(ProviderFailures))]
    public async Task Provider_failures_tell_a_refusal_from_an_outage(Exception failure, bool refused)
    {
        _sessionService.Setup(s => s.CreateAsync(It.IsAny<SessionCreateOptions>(), null, default)).ThrowsAsync(failure);

        PaymentProviderException error = await Assert.ThrowsAsync<PaymentProviderException>(
            () => _gateway.CreateCheckoutSessionAsync(SampleRequest(), default));

        Assert.Equal(refused, error.Refused);
    }

    [Fact]
    public async Task GetSellerAccountStatusAsync_returns_null_for_an_account_managed_by_Stripe()
    {
        _accountService
            .Setup(s => s.GetAsync("acct_1", It.IsAny<AccountGetOptions>(), null, default))
            .ReturnsAsync(new Account { Controller = new AccountController { RequirementCollection = "stripe" } });

        Assert.Null(await _gateway.GetSellerAccountStatusAsync("acct_1", default));
    }

    [Theory]
    [InlineData("open", "secret", false)]
    [InlineData("complete", null, true)]
    [InlineData("expired", null, false)]
    public async Task GetCheckoutSessionAsync_returns_the_secret_only_while_the_session_is_open(string status, string? secret, bool paid)
    {
        SetupSession(status);

        Assert.Equal(new CheckoutSessionView(secret, paid), await _gateway.GetCheckoutSessionAsync("cs_1", default));
    }

    [Fact]
    public async Task CloseCheckoutSessionAsync_expires_an_open_session()
    {
        _sessionService.Setup(s => s.ExpireAsync("cs_1", It.IsAny<SessionExpireOptions>(), null, default)).ReturnsAsync(new Session());

        Assert.True(await _gateway.CloseCheckoutSessionAsync("cs_1", default));
    }

    [Theory]
    [InlineData("expired", true)]
    [InlineData("complete", false)]
    public async Task CloseCheckoutSessionAsync_tells_a_paid_session_from_an_expired_one(string status, bool expected)
    {
        _sessionService.Setup(s => s.ExpireAsync("cs_1", It.IsAny<SessionExpireOptions>(), null, default)).ThrowsAsync(new StripeException("not open"));
        SetupSession(status);

        Assert.Equal(expected, await _gateway.CloseCheckoutSessionAsync("cs_1", default));
    }

    [Fact]
    public async Task CloseCheckoutSessionAsync_fails_when_the_session_stays_open()
    {
        _sessionService.Setup(s => s.ExpireAsync("cs_1", It.IsAny<SessionExpireOptions>(), null, default)).ThrowsAsync(new StripeException("panne"));
        SetupSession("open");

        await Assert.ThrowsAsync<PaymentProviderException>(() => _gateway.CloseCheckoutSessionAsync("cs_1", default));
    }

    private void SetupSession(string status) =>
        _sessionService
            .Setup(s => s.GetAsync("cs_1", It.IsAny<SessionGetOptions>(), null, default))
            .ReturnsAsync(new Session { Status = status, ClientSecret = "secret" });

    [Fact]
    public async Task CreateSellerAccountAsync_creates_an_account_without_any_Stripe_page_from_tokens_only()
    {
        Guid sellerId = Guid.NewGuid();
        AccountCreateOptions? captured = null;
        _accountService
            .Setup(s => s.CreateAsync(It.IsAny<AccountCreateOptions>(), null, default))
            .Callback<AccountCreateOptions, RequestOptions?, CancellationToken>((o, _, _) => captured = o)
            .ReturnsAsync(new Account { Id = "acct_new" });

        string accountId = await _gateway.CreateSellerAccountAsync(sellerId, new SellerAccountTokens("ct_1", "btok_1"), default);

        Assert.Equal("acct_new", accountId);
        Assert.Null(captured!.Type);
        Assert.Equal("none", captured.Controller!.StripeDashboard!.Type);
        Assert.Equal("application", captured.Controller.RequirementCollection);
        Assert.Equal("ct_1", captured.AccountToken);
        Assert.Null(captured.Individual);
        Assert.Equal("FR", captured.Country);
        Assert.Equal(sellerId.ToString(), captured.Metadata!["seller_id"]);
    }

    [Fact]
    public async Task UpdateSellerAccountAsync_leaves_the_identity_alone_when_only_the_bank_account_changes()
    {
        AccountUpdateOptions? captured = null;
        _accountService
            .Setup(s => s.UpdateAsync("acct_1", It.IsAny<AccountUpdateOptions>(), null, default))
            .Callback<string, AccountUpdateOptions, RequestOptions?, CancellationToken>((_, o, _, _) => captured = o)
            .ReturnsAsync(new Account());

        await _gateway.UpdateSellerAccountAsync("acct_1", new SellerAccountTokens(null, "btok_2"), default);

        Assert.Null(captured!.AccountToken);
        Assert.NotNull(captured.ExternalAccount);
    }

    [Theory]
    [InlineData("active", null, SellerAccountState.Ready, true)]
    [InlineData("inactive", null, SellerAccountState.Verifying, false)]
    [InlineData(null, "individual.phone", SellerAccountState.Incomplete, false)]
    [InlineData("inactive", "individual.verification.document", SellerAccountState.DocumentRequired, false)]
    [InlineData("active", "individual.verification.document", SellerAccountState.DocumentRequired, true)]
    [InlineData("active", "individual.verification.additional_document", SellerAccountState.AddressProofRequired, true)]
    [InlineData("active", "external_account", SellerAccountState.Incomplete, true)]
    public async Task GetSellerAccountStatusAsync_reflects_what_Stripe_still_expects(
        string? transfers, string? due, SellerAccountState expected, bool canReceiveFunds)
    {
        _accountService
            .Setup(s => s.GetAsync("acct_1", It.IsAny<AccountGetOptions>(), null, default))
            .ReturnsAsync(new Account
            {
                Controller = new AccountController { RequirementCollection = "application" },
                Capabilities = new AccountCapabilities { Transfers = transfers },
                Requirements = new AccountRequirements { CurrentlyDue = due is null ? [] : [due] },
            });

        Assert.Equal(new SellerAccountStatus(expected, canReceiveFunds), await _gateway.GetSellerAccountStatusAsync("acct_1", default));
    }
}

/// <summary>DisabledPaymentGateway (une clé Stripe absente) : toute opération échoue plutôt que de planter le démarrage.</summary>
[Trait("Category", "Unit")]
public sealed class DisabledPaymentGatewayTests
{
    private readonly DisabledPaymentGateway _gateway = new();

    [Fact]
    public async Task Every_payment_operation_throws_PaymentsNotConfigured()
    {
        SellerAccountTokens tokens = new("ct", "btok");
        Assert.Throws<PaymentsNotConfiguredException>(() => _gateway.PublishableKey);
        await Assert.ThrowsAsync<PaymentsNotConfiguredException>(() =>
            _gateway.CreateCheckoutSessionAsync(new CheckoutRequest(Guid.NewGuid(), "x", 1m, 0m, 0m, 1m, null, "ok"), default));
        await Assert.ThrowsAsync<PaymentsNotConfiguredException>(() =>
            _gateway.TransferToSellerAsync(new SellerTransferRequest(Guid.NewGuid(), "x", "acct", 1m, 0m, "cs"), default));
        await Assert.ThrowsAsync<PaymentsNotConfiguredException>(() => _gateway.GetCheckoutSessionAsync("cs", default));
        await Assert.ThrowsAsync<PaymentsNotConfiguredException>(() => _gateway.CreateSellerAccountAsync(Guid.NewGuid(), tokens, default));
        await Assert.ThrowsAsync<PaymentsNotConfiguredException>(() => _gateway.UpdateSellerAccountAsync("acct", tokens, default));
        await Assert.ThrowsAsync<PaymentsNotConfiguredException>(() => _gateway.GetSellerAccountStatusAsync("acct", default));
    }

    [Fact]
    public async Task There_is_nothing_to_close_nor_to_receive()
    {
        Assert.True(await _gateway.CloseCheckoutSessionAsync("cs", default));
        Assert.Null(_gateway.ParseWebhook("{}", "sig"));
    }
}
