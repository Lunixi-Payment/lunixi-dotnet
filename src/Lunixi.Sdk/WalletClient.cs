using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// Wallet (<c>/api/v1/wallet/*</c>), the merchant server-to-server surface of the closed-loop wallet. Every call is signed,
/// reads included; the merchant, its programs and its end users come from the signing key. The key needs the
/// <c>WALLET_SERVICE</c> product (403 <c>PRODUCT_NOT_ENABLED</c>) and the wallet permission behind the route (403
/// <c>WALLET_INSUFFICIENT_SCOPE</c>).
/// <para>
/// Calls are checked against <see cref="WalletRoutes"/> before anything is sent: an unknown body field or filter, a missing
/// required field, an amount that is not a minor-unit digit string, or a missing <c>Idempotency-Key</c> on a route that
/// requires one is a <see cref="LunixiConfigurationException"/>. Amounts are minor units as strings (<c>"12550"</c> is 125.50
/// TRY). A call that moves money for an end user names that end user (<c>endUserId</c>, <c>buyerEndUserId</c>). Methods
/// return the envelope's <c>data</c>; lists return <see cref="LunixiPage"/>.
/// </para>
/// <para>
/// Customer sessions: <see cref="CustomerSessions"/> opens a merchant-vouched session for an end user created with
/// <c>customerContact</c> (permission <c>wallet:customer-session:create</c>); <see cref="Portal"/> then calls the customer's
/// own portal routes with that session.
/// </para>
/// </summary>
public sealed class WalletClient
{
    private readonly LunixiClient client;
    private readonly WalletInvoker invoker;
    private readonly WalletCustomerTokens tokens;
    internal WalletClient(LunixiClient client)
    {
        this.client = client;
        invoker = new WalletInvoker(client);
        CustomerSessions = new WalletCustomerSessionsClient(invoker);
        // One refresher per client: the single-flight lock is per customer across every portal client this client hands out.
        tokens = new WalletCustomerTokens(CustomerSessions, client.Clock);
        Programs = new WalletProgramsClient(invoker); EndUsers = new WalletEndUsersClient(invoker);
        Wallets = new WalletAccountsClient(invoker); Deposits = new WalletDepositsClient(invoker);
        Corporate = new WalletCorporateClient(invoker); Fees = new WalletFeesClient(invoker);
        Transfers = new WalletTransfersClient(invoker); Withdrawals = new WalletWithdrawalsClient(invoker);
        Operations = new WalletOperationsClient(invoker); Topups = new WalletTopupsClient(invoker);
        Payments = new WalletPaymentsClient(invoker); Qr = new WalletQrClient(invoker); BulkPayouts = new WalletBulkPayoutsClient(invoker);
        Rewards = new WalletRewardsClient(invoker); PromoCredits = new WalletPromoCreditsClient(invoker);
        Segments = new WalletSegmentsClient(invoker); Loyalty = new WalletLoyaltyClient(invoker);
        Referrals = new WalletReferralsClient(invoker); Coupons = new WalletCouponsClient(invoker);
        Quests = new WalletQuestsClient(invoker); Leaderboards = new WalletLeaderboardsClient(invoker);
        Campaigns = new WalletCampaignsClient(invoker);
    }

    /// <summary>Wallet programs of the signing merchant.</summary>
    public WalletProgramsClient Programs { get; }
    /// <summary>End users, their balances, limits, KYC level and wallets.</summary>
    public WalletEndUsersClient EndUsers { get; }
    /// <summary>Wallet accounts and wallet lookup.</summary>
    public WalletAccountsClient Wallets { get; }
    /// <summary>Top-up by bank transfer.</summary>
    public WalletDepositsClient Deposits { get; }
    /// <summary>Corporate accounts and their employees.</summary>
    public WalletCorporateClient Corporate { get; }
    /// <summary>Fee quotes.</summary>
    public WalletFeesClient Fees { get; }
    /// <summary>Wallet-to-wallet and wallet-to-IBAN transfers.</summary>
    public WalletTransfersClient Transfers { get; }
    /// <summary>Withdrawals to the end user's own bank account.</summary>
    public WalletWithdrawalsClient Withdrawals { get; }
    /// <summary>Operation history and receipts.</summary>
    public WalletOperationsClient Operations { get; }
    /// <summary>Card and agent top-ups.</summary>
    public WalletTopupsClient Topups { get; }
    /// <summary>Payments to the merchant.</summary>
    public WalletPaymentsClient Payments { get; }
    /// <summary>QR codes.</summary>
    public WalletQrClient Qr { get; }
    /// <summary>Bulk payouts (maker-checker).</summary>
    public WalletBulkPayoutsClient BulkPayouts { get; }
    /// <summary>Event rewards.</summary>
    public WalletRewardsClient Rewards { get; }
    /// <summary>Promo credit.</summary>
    public WalletPromoCreditsClient PromoCredits { get; }
    /// <summary>Customer groups (segments).</summary>
    public WalletSegmentsClient Segments { get; }
    /// <summary>Loyalty of an end user (summary, points ledger, redeem).</summary>
    public WalletLoyaltyClient Loyalty { get; }
    /// <summary>Referrals (invite and earn).</summary>
    public WalletReferralsClient Referrals { get; }
    /// <summary>Coupons.</summary>
    public WalletCouponsClient Coupons { get; }
    /// <summary>Quests.</summary>
    public WalletQuestsClient Quests { get; }
    /// <summary>Leaderboards.</summary>
    public WalletLeaderboardsClient Leaderboards { get; }
    /// <summary>Campaigns (wallet.</summary>
    public WalletCampaignsClient Campaigns { get; }
    /// <summary>Merchant-vouched customer sessions: start, resend, complete, refresh and revoke.</summary>
    public WalletCustomerSessionsClient CustomerSessions { get; }

    /// <summary>
    /// The customer's own portal routes (<c>/api/portal/v1/wallet/me/*</c>) with a merchant-vouched session. Every call carries
    /// <c>Authorization: Bearer &lt;accessToken&gt;</c> and the Ed25519 signature of this client's key (the key that opened the
    /// session). <paramref name="customerKey"/> names the customer in <paramref name="tokenStore"/> (for example
    /// <c>programId + ":" + externalCustomerId</c>, at most 512 characters); the access token is refreshed when it expires within
    /// <paramref name="refreshSkewSeconds"/> (0-600) or the gateway reports it expired, one refresh at a time per customer.
    /// <paramref name="endUserIp"/> (the customer's IP as your server saw it, IPv4 or IPv6) is sent on every portal call as
    /// <c>X-Lunixi-End-User-Ip</c>, a signal only (3-D Secure, fraud).
    /// </summary>
    public WalletPortalClient Portal(string customerKey, IWalletCustomerTokenStore tokenStore, int refreshSkewSeconds = WalletPortalClient.DefaultRefreshSkewSeconds,
        string? endUserIp = null)
        => new(client, tokens, customerKey, tokenStore, refreshSkewSeconds, endUserIp);

    /// <summary>Checks the key reaches the wallet (signature, product and a wallet management permission).</summary>
    public async Task<JsonElement> PingAsync(CancellationToken cancellationToken = default)
        => (await invoker.SendAsync("ping", null, null, null, null, cancellationToken).ConfigureAwait(false)).Data;
}

/// <summary>Wallet programs (<c>/programs</c>).</summary>
public sealed class WalletProgramsClient
{
    private readonly WalletInvoker invoker;
    internal WalletProgramsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>The wallet programs of the signing merchant.</summary>
    public Task<LunixiPage> ListMineAsync(CancellationToken cancellationToken = default)
        => invoker.PageAsync("listMyPrograms", null, null, cancellationToken);

    /// <summary>
    /// Sets the end user whose wallet collects the program's merchant payments: <c>{ collectionEndUserId?, reason?,
    /// expectedVersion? }</c>. Leaving <c>collectionEndUserId</c> out clears the anchor.
    /// </summary>
    public Task<JsonElement> SetCollectionAnchorAsync(string programId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("setCollectionAnchor", WalletInvoker.Ids(("programId", programId)), request, null, null, cancellationToken);
}

/// <summary>Wallet end users (<c>/end-users</c>).</summary>
public sealed class WalletEndUsersClient
{
    private readonly WalletInvoker invoker;
    internal WalletEndUsersClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Creates an end user and their default wallet: <c>{ programId, accountType, phone, externalCustomerId?, kycRef?,
    /// kycLevelCache?, displayName?, corporateAccountId?, defaultCurrency?, customerContact? }</c>. <c>phone</c> is required for
    /// PERSONAL; a BUSINESS end user may be opened without it, then <c>externalCustomerId</c> is required, <c>phoneMasked</c> is
    /// null and the wallet cannot be found by phone. <c>customerContact: { email }</c>
    /// pins the address the customer session code goes to (it cannot be changed through the API later; another address is 409
    /// <c>WALLET_CUSTOMER_CONTACT_PINNED</c>); it requires <c>externalCustomerId</c> and <c>accountType</c> PERSONAL, and the
    /// answer then adds <c>customerContact</c> and <c>enrollment</c> (<see cref="WalletCustomerEnrollmentStatuses"/>).
    /// </summary>
    public Task<JsonElement> CreateAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createEndUser", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>End users; filters <c>programId</c>, <c>accountType</c>, <c>status</c>, <c>corporateAccountId</c>, <c>merchantCategoryState</c>, <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listEndUsers", null, filters, cancellationToken);

    /// <summary>Every end user of <see cref="ListAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAsync, filters, cancellationToken);

    /// <summary>One end user.</summary>
    public Task<JsonElement> GetAsync(string endUserId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getEndUser", WalletInvoker.Ids(("endUserId", endUserId)), null, null, null, cancellationToken);

    /// <summary>Finds an end user by your own customer id, optionally within one program.</summary>
    public Task<JsonElement> GetByExternalIdAsync(string externalCustomerId, string? programId = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getEndUserByExternalId", WalletInvoker.Ids(("externalCustomerId", externalCustomerId)), null,
            WalletInvoker.Filters(("programId", programId)), null, cancellationToken);

    /// <summary>Freezes an end user.</summary>
    public Task<JsonElement> FreezeAsync(string endUserId, string idempotencyKey, string? reason = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("freezeEndUser", WalletInvoker.Ids(("endUserId", endUserId)), WalletInvoker.Body(("reason", reason)), null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Closes an end user (<c>POST /end-users/:endUserId/close</c>). Every balance must be zero (409 <c>WALLET_BALANCE_NOT_ZERO</c>) and
    /// nothing may be pending (409 <c>WALLET_ENDUSER_PENDING_OPERATIONS</c>); pending rewards are taken back. The key is required.
    /// </summary>
    public Task<JsonElement> CloseAsync(string endUserId, string idempotencyKey, string? reason = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("closeEndUser", WalletInvoker.Ids(("endUserId", endUserId)), WalletInvoker.Body(("reason", reason)), null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Reopens a CLOSED end user, a returning customer (<c>POST /end-users/:endUserId/reopen</c>). <c>externalCustomerId</c> links the
    /// customer's new number at your business (kept when omitted); when another end user has it the gateway answers 409
    /// <c>WALLET_ENDUSER_EXISTS</c> with <c>details</c> <c>{ endUserId, status, matchedBy }</c> (in <see cref="LunixiApiException.Response"/>).
    /// The key is required.
    /// </summary>
    public Task<JsonElement> ReopenAsync(string endUserId, string idempotencyKey, string? reason = null, string? externalCustomerId = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("reopenEndUser", WalletInvoker.Ids(("endUserId", endUserId)),
            WalletInvoker.Body(("reason", reason), ("externalCustomerId", externalCustomerId)), null, idempotencyKey, cancellationToken);

    /// <summary>The end user's balances.</summary>
    public Task<JsonElement> GetBalancesAsync(string endUserId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getBalances", WalletInvoker.Ids(("endUserId", endUserId)), null, null, null, cancellationToken);

    /// <summary>The end user's KYC level.</summary>
    public Task<JsonElement> GetKycLevelAsync(string endUserId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getKycLevel", WalletInvoker.Ids(("endUserId", endUserId)), null, null, null, cancellationToken);

    /// <summary>
    /// Records the KYC level from your own verification: <c>{ kycLevel, sourceRef, externalCustomerId?, programId?, reason?,
    /// effectiveAt?, expectedCurrentLevel? }</c> (<c>sourceRef</c> is your KYC session id).
    /// </summary>
    public Task<JsonElement> UpdateKycLevelAsync(string endUserId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("updateKycLevel", WalletInvoker.Ids(("endUserId", endUserId)), request, null, idempotencyKey, cancellationToken);

    /// <summary>Limit usage per operation type; <paramref name="operationType"/> and <paramref name="currency"/> narrow the answer.</summary>
    public Task<JsonElement> GetLimitsAsync(string endUserId, string? operationType = null, string? currency = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getLimits", WalletInvoker.Ids(("endUserId", endUserId)), null,
            WalletInvoker.Filters(("operationType", operationType), ("currency", currency)), null, cancellationToken);

    /// <summary>Creates another wallet for the end user, optionally named and with its currencies.</summary>
    public Task<JsonElement> CreateWalletAsync(string endUserId, string idempotencyKey, string? name = null, IReadOnlyList<string>? currencies = null,
        CancellationToken cancellationToken = default)
        => invoker.DataAsync("createWallet", WalletInvoker.Ids(("endUserId", endUserId)), WalletInvoker.Body(("name", name), ("currencies", currencies)), null,
            idempotencyKey, cancellationToken);
}

/// <summary>Wallets and their currency accounts (<c>/wallets</c>).</summary>
public sealed class WalletAccountsClient
{
    private readonly WalletInvoker invoker;
    internal WalletAccountsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Adds a currency account to a wallet.</summary>
    public Task<JsonElement> CreateAccountAsync(string walletId, string currency, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createWalletAccount", WalletInvoker.Ids(("walletId", walletId)), WalletInvoker.Body(("currency", currency)), null, idempotencyKey, cancellationToken);

    /// <summary>Resolves a wallet number or phone to <c>{ exists, walletNo, maskedName }</c> before a transfer: <c>{ programId?, phone?, walletNo? }</c>.</summary>
    public Task<JsonElement> LookupAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("lookupWallet", null, request, null, null, cancellationToken);
}

/// <summary>Top-up by bank transfer (<c>/deposit-instructions</c>).</summary>
public sealed class WalletDepositsClient
{
    private readonly WalletInvoker invoker;
    internal WalletDepositsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>The bank transfer details the end user pays into to top up.</summary>
    public Task<JsonElement> ListInstructionsAsync(string endUserId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("listDepositInstructions", WalletInvoker.Ids(("endUserId", endUserId)), null, null, null, cancellationToken);

    /// <summary>Creates a deposit instruction for one of the end user's accounts.</summary>
    public Task<JsonElement> CreateInstructionAsync(string endUserId, string walletAccountId, string? currency = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createDepositInstruction", WalletInvoker.Ids(("endUserId", endUserId)),
            WalletInvoker.Body(("walletAccountId", walletAccountId), ("currency", currency)), null, null, cancellationToken);

    /// <summary>
    /// Test environment only: books an incoming bank transfer as the bank rail would: <c>{ programId, railId, amount, currency,
    /// rawReference, senderName?, senderIban?, creditedIban?, receiptNumber? }</c>.
    /// </summary>
    public Task<JsonElement> SimulateInboundCreditAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("simulateInboundCredit", null, request, null, null, cancellationToken);
}

/// <summary>Corporate accounts (<c>/corporate-accounts</c>).</summary>
public sealed class WalletCorporateClient
{
    private readonly WalletInvoker invoker;
    internal WalletCorporateClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Creates a corporate account: <c>{ programId, code, name, ownerEndUserId, fundingCurrency? }</c>.</summary>
    public Task<JsonElement> CreateAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createCorporateAccount", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>Corporate accounts; filters <c>programId</c>, <c>status</c>, <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listCorporateAccounts", null, filters, cancellationToken);

    /// <summary>Every corporate account of <see cref="ListAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAsync, filters, cancellationToken);

    /// <summary>Imports up to 1000 employees at once (<c>{ phone, displayName?, externalCustomerId?, kycRef? }</c> rows); all or nothing.</summary>
    public Task<JsonElement> ImportEmployeesAsync(string corporateAccountId, IReadOnlyList<object> rows, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("importCorporateEmployees", WalletInvoker.Ids(("corporateAccountId", corporateAccountId)), WalletInvoker.Body(("rows", rows)), null,
            idempotencyKey, cancellationToken);

    /// <summary>Offboards employees (<c>{ endUserId?, externalCustomerId? }</c> rows).</summary>
    public Task<JsonElement> OffboardEmployeesAsync(string corporateAccountId, IReadOnlyList<object> rows, string idempotencyKey, string? reason = null,
        CancellationToken cancellationToken = default)
        => invoker.DataAsync("offboardCorporateEmployees", WalletInvoker.Ids(("corporateAccountId", corporateAccountId)),
            WalletInvoker.Body(("rows", rows), ("reason", reason)), null, idempotencyKey, cancellationToken);
}

/// <summary>Fee quotes (<c>/fees</c>).</summary>
public sealed class WalletFeesClient
{
    private readonly WalletInvoker invoker;
    internal WalletFeesClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// The fee, tax and total charge an operation would cost: <c>{ programId, operationType, currency, amount, at?, endUserId?,
    /// rail?, recipientType?, merchantEndUserId? }</c> (<see cref="WalletFeeOperationTypes"/>, <see cref="WalletFeeRails"/>), and
    /// why: <c>appliedRuleKey</c>, <c>appliedRuleName</c>, <c>resultKind</c> (<see cref="WalletFeeResultKinds"/>),
    /// <c>tariffFee</c>, <c>clamp</c>, <c>allowance</c>. With <c>endUserId</c> the answer carries a signed
    /// <c>feeQuoteToken</c> to send back when starting the operation.
    /// Card spending (<c>operationType</c> <c>CARD_AUTH</c>): the optional <c>merchantCode</c> (4 digits),
    /// <c>spendRegion</c> (<see cref="WalletFeeSpendRegions"/>) and <c>cardEntryMode</c>
    /// (<see cref="WalletFeeCardEntryModes"/>) give the fee a real card spend would be charged; a field left out
    /// counts as not provided with the spend. With another <c>operationType</c> the gateway refuses them (400
    /// <c>WALLET_VALIDATION</c>).
    /// Card top-up (<c>TOPUP_CARD</c>): <c>amountTooLow</c> is <c>true</c> when fee + tax is not less than the amount;
    /// starting that top-up is refused (422 <see cref="WalletFeeErrorCodes.TopupAmountTooLow"/>, the card is not
    /// charged).
    /// </summary>
    public Task<JsonElement> QuoteAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("quoteFees", null, request, null, null, cancellationToken);
}

/// <summary>
/// Wallet-to-wallet and wallet-to-IBAN transfers (<c>/transfers</c>). Money moves in two steps: <c>Initiate…</c> reserves the
/// limit and returns <c>{ operationId, integrityHash, nonce, otpRequired, … }</c>; <c>Complete…</c> with the same
/// <c>integrityHash</c> and <c>nonce</c> (and the OTP when <c>otpRequired</c>) commits it. Quote first to show the fee and
/// send its <c>feeQuoteToken</c> back to <c>Initiate…</c> to hold that fee (<c>scheduleVersionId</c> keeps working). If the
/// fee changed before the customer confirmed, <c>Initiate…</c> is refused (<see cref="WalletFeeErrorCodes.IsRequoteRequired(LunixiApiException)"/>):
/// quote again, show the new fee and ask again. The complete calls put <c>operationId</c> into the body themselves.
/// </summary>
public sealed class WalletTransfersClient
{
    private readonly WalletInvoker invoker;
    internal WalletTransfersClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Quotes a wallet-to-wallet transfer: <c>{ endUserId, sourceWalletAccountId, amount, currency, destinationWalletNo?, destinationPhone?, paymentPurpose? }</c>.</summary>
    public Task<JsonElement> QuoteW2WAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("quoteW2W", null, request, null, null, cancellationToken);

    /// <summary>Starts a wallet-to-wallet transfer (the quote fields plus <c>feeQuoteToken?</c>, <c>scheduleVersionId?</c>, <c>otpDestination?</c>, <c>otpChannel?</c>, <c>locale?</c>).</summary>
    public Task<JsonElement> InitiateW2WAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("initiateW2W", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>Completes a wallet-to-wallet transfer: <c>{ endUserId, integrityHash, nonce, otpCode?, trustedActionToken? }</c>.</summary>
    public Task<JsonElement> CompleteW2WAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.CompleteAsync("completeW2W", operationId, request, idempotencyKey, cancellationToken);

    /// <summary>
    /// Sends the code of a wallet-to-wallet transfer again: <c>{ endUserId, otpDestination?, locale? }</c> (no Idempotency-Key).
    /// Only for a transfer started with the merchant API that is still waiting for the code; the channel and the destination stay
    /// as on the first send. Refused before <c>resendAvailableAt</c> and after the most sends; the previous code stops working.
    /// Returns <c>operationId</c>, <c>otpChannel</c>, <c>destinationMasked</c>, <c>expiresAt</c>, <c>resendAvailableAt</c>.
    /// </summary>
    public Task<JsonElement> ResendW2WOtpAsync(string operationId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("resendW2WOtp", WalletInvoker.Ids(("operationId", operationId)), request, null, null, cancellationToken);

    /// <summary>
    /// Cancels a wallet-to-wallet transfer: <c>{ endUserId }</c> (no Idempotency-Key). Only for a transfer started with the merchant
    /// API that is not completed (<c>INITIALIZED</c>, <c>CHALLENGED</c>); a completed or held one is refused
    /// (<c>WALLET_OPERATION_STATE_INVALID</c>). The transfer becomes <c>FAILED</c> (<c>failureCode</c>
    /// <c>WALLET_TRANSFER_CANCELLED</c>), the reserved limit is released and <c>wallet.transfer.failed</c> is sent; no money moves.
    /// A repeat returns the same answer: <c>operationId</c>, <c>status</c>, <c>failureCode</c>.
    /// </summary>
    public Task<JsonElement> CancelW2WAsync(string operationId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("cancelW2W", WalletInvoker.Ids(("operationId", operationId)), request, null, null, cancellationToken);

    /// <summary>Quotes a transfer to an IBAN: <c>{ endUserId, sourceWalletAccountId, beneficiaryName, iban, amount, currency, bankCode?, paymentPurpose? }</c>.</summary>
    public Task<JsonElement> QuoteW2IbanAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("quoteW2Iban", null, request, null, null, cancellationToken);

    /// <summary>Starts a transfer to an IBAN (the quote fields plus <c>feeQuoteToken?</c>, <c>scheduleVersionId?</c>, <c>otpDestination?</c>, <c>otpChannel?</c>, <c>locale?</c>).</summary>
    public Task<JsonElement> InitiateW2IbanAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("initiateW2Iban", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>Completes a transfer to an IBAN: <c>{ endUserId, integrityHash, nonce, otpCode?, trustedActionToken? }</c>.</summary>
    public Task<JsonElement> CompleteW2IbanAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.CompleteAsync("completeW2Iban", operationId, request, idempotencyKey, cancellationToken);
}

/// <summary>Withdrawals to the end user's own bank account (<c>/withdrawals</c>), in the same two steps as transfers.</summary>
public sealed class WalletWithdrawalsClient
{
    private readonly WalletInvoker invoker;
    internal WalletWithdrawalsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Quotes a withdrawal: <c>{ endUserId, sourceWalletAccountId, beneficiaryName, iban, amount, currency, bankCode?, paymentPurpose? }</c>.</summary>
    public Task<JsonElement> QuoteAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("quoteBankWithdrawal", null, request, null, null, cancellationToken);

    /// <summary>Starts a withdrawal (the quote fields plus <c>feeQuoteToken?</c>, <c>scheduleVersionId?</c>, <c>otpDestination?</c>, <c>otpChannel?</c>, <c>locale?</c>).</summary>
    public Task<JsonElement> InitiateAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("initiateBankWithdrawal", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>Completes a withdrawal: <c>{ endUserId, integrityHash, nonce, otpCode?, trustedActionToken? }</c>.</summary>
    public Task<JsonElement> CompleteAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.CompleteAsync("completeBankWithdrawal", operationId, request, idempotencyKey, cancellationToken);

    /// <summary><c>{ operation, history }</c> of a withdrawal.</summary>
    public Task<JsonElement> GetAsync(string operationId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getWithdrawal", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);
}

/// <summary>Wallet operations (<c>/operations</c>).</summary>
public sealed class WalletOperationsClient
{
    private readonly WalletInvoker invoker;
    internal WalletOperationsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Operations; filters <c>endUserId</c>, <c>walletAccountId</c>, <c>status</c>, <c>operationType</c>, <c>destinationWalletAccountId</c>, <c>participantWalletAccountId</c> (source OR destination account, one cursor), <c>createdFrom</c> (inclusive) / <c>createdTo</c> (exclusive) ISO 8601, <c>orderRefPrefix</c> (case-sensitive, at most 128), <c>idempotencyKey</c> (the exact key of the request that opened the operation; an empty list: none yet, the request may still be running), <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listOperations", null, filters, cancellationToken);

    /// <summary>Every operation of <see cref="ListAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAsync, filters, cancellationToken);

    /// <summary><c>{ operation, history }</c> of one operation.</summary>
    public Task<JsonElement> GetAsync(string operationId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getOperation", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);

    /// <summary>The receipt of one operation.</summary>
    public Task<JsonElement> GetReceiptAsync(string operationId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getOperationReceipt", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);
}

/// <summary>Top-ups (<c>/topups</c>, <c>/agent-topups</c>).</summary>
public sealed class WalletTopupsClient
{
    private readonly WalletInvoker invoker;
    internal WalletTopupsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Starts a card top-up: <c>{ creditWalletAccountId, amount, currency, buyer, billingAddress, shippingAddress?,
    /// fundingMerchantId?, savedCardUserKey?, savedCardToken?, savedConsumerToken?, savedPublicCardStorageToken?, returnUrl? }</c>.
    /// The buyer (<c>ip</c>: the user's browser IP) and the billing address are required and checked before sending
    /// (<see cref="OrderDetails"/>, no basket). Render <c>checkoutFormContent</c> (or follow <c>redirectUrl</c> /
    /// <c>threeDsHtml</c>); the wallet is credited when the payment completes.
    /// </summary>
    public Task<JsonElement> StartCardAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        var body = RouteRequest.ObjectOf(request, "startCardTopup body");
        OrderDetails.Require(body, "A wallet card top-up", basket: false);
        return invoker.DataAsync("startCardTopup", null, body, null, idempotencyKey, cancellationToken);
    }

    /// <summary><c>{ operation, history }</c> of a top-up.</summary>
    public Task<JsonElement> GetAsync(string operationId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getTopup", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);

    /// <summary>
    /// Refunds a card top-up to the card: <c>{ reason, requesterPrincipal, approverPrincipal }</c>. Four eyes: the approver must
    /// differ from the requester; binding them to two real people is your approval flow's job.
    /// </summary>
    public Task<JsonElement> RefundAsync(string operationId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("refundTopup", WalletInvoker.Ids(("operationId", operationId)), request, null, null, cancellationToken);

    /// <summary>Cash top-up through an agent of the program: <c>{ agentId, creditWalletAccountId, amount, currency }</c>.</summary>
    public Task<JsonElement> AgentAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("agentTopup", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Starts a top-up by open banking, request-to-pay or shopping loan (method) (<c>POST /topups/method</c>). Body: <c>method</c>,
    /// <c>creditWalletAccountId</c>, <c>amount</c>, <c>currency</c>; optional <c>returnUrl</c>, <c>bankCode</c>, <c>iban</c>,
    /// <c>accountHolderName</c>, <c>buyer</c>, <c>billingAddress</c>, <c>shippingAddress</c>. The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> StartMethodAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("startMethodTopup", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Shopping-loan top-up: starts the customer's verification (a code is sent) (<c>POST /topups/:operationId/loan/verification</c>). Body:
    /// <c>identityNumber</c>, <c>birthDate</c>, <c>phone</c>.
    /// </summary>
    public Task<JsonElement> StartLoanVerificationAsync(string operationId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("startLoanTopupVerification", WalletInvoker.Ids(("operationId", operationId)), request, null, null, cancellationToken);

    /// <summary>
    /// Shopping-loan top-up: the loan offers after the code (<c>POST /topups/:operationId/loan/offers</c>). Body: <c>verificationId</c>,
    /// <c>code</c>.
    /// </summary>
    public Task<JsonElement> GetLoanOffersAsync(string operationId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getLoanTopupOffers", WalletInvoker.Ids(("operationId", operationId)), request, null, null, cancellationToken);

    /// <summary>
    /// Shopping-loan top-up: starts the chosen offer (<c>POST /topups/:operationId/loan/start</c>). Body: <c>offerId</c>. The Idempotency-Key
    /// is required.
    /// </summary>
    public Task<JsonElement> StartLoanAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("startLoanTopupOffer", WalletInvoker.Ids(("operationId", operationId)), request, null, idempotencyKey, cancellationToken);
}

/// <summary>
/// Payments to the merchant (<c>/payments</c>, <c>/collect</c>). The creditor is the wallet terminal bound to the signing key;
/// a <c>businessAccountId</c> in the body is refused.
/// </summary>
public sealed class WalletPaymentsClient
{
    private readonly WalletInvoker invoker;
    internal WalletPaymentsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Asks the buyer (by wallet number or phone) to pay: <c>{ amount, currency, paymentPurpose, basketItems, buyerWalletNo?,
    /// buyerPhone?, orderRef?, cashierRef?, otpDestination?, otpChannel?, locale?, orderDescription?, couponCode?, pointsToUse? }</c>;
    /// approve with <see cref="ApproveAsync"/>. <c>basketItems</c> (1-200 items, <see cref="WalletBasketItemFields"/>) is what the
    /// buyer pays for; the item prices add up to <c>amount</c>. <c>couponCode</c> and <c>pointsToUse</c> (positive integer string)
    /// apply a coupon and loyalty points at payment; the answer adds <c>discountTotal</c>, <c>customerCharge</c> (taken from the
    /// buyer's balance) and <c>discounts</c>. The business receives the full <c>amount</c>.
    /// </summary>
    public Task<JsonElement> RequestAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("requestPayment", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Platform payment (<c>POST /payments/platform/buy</c>, key permission <c>wallet:payment:platform</c>): asks the buyer to pay
    /// any business wallet of the program, named by the business's own customer id: <c>{ amount, currency, paymentPurpose,
    /// basketItems, businessExternalCustomerId, buyerExternalCustomerId?, buyerWalletNo?, buyerPhone?, orderRef?, otpDestination?,
    /// otpChannel?, locale?, orderDescription?, couponCode?, pointsToUse? }</c> (no <c>cashierRef</c>). Same answer as
    /// <see cref="RequestAsync"/>; approve with <see cref="ApproveAsync"/>. With this permission <see cref="RefundAsync"/> works only
    /// on payments started here.
    /// </summary>
    public Task<JsonElement> PlatformBuyAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("requestPlatformPayment", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Coupon / points preview at payment (<c>POST /payments/quote</c>): <c>{ amount, currency, buyerWalletNo?, buyerPhone?,
    /// couponCode?, pointsToUse? }</c> (omit <c>pointsToUse</c> to read only <c>maxUsablePoints</c>). Returns the coupon discount,
    /// points used and their value, remaining amount and the most points usable. Reserves nothing; fees and tax are not part of it.
    /// </summary>
    public Task<JsonElement> QuoteAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("quotePaymentDiscount", null, request, null, null, cancellationToken);

    /// <summary>Approves a payment request: <c>{ buyerEndUserId, integrityHash, nonce, otpCode?, trustedActionToken? }</c>.</summary>
    public Task<JsonElement> ApproveAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("approvePayment", WalletInvoker.Ids(("operationId", operationId)), request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Collects with the payment code the buyer shows: <c>{ code, amount, currency, basketItems, orderRef?, paymentPurpose?,
    /// locale?, orderDescription?, couponCode? }</c>. Points are chosen by the customer when creating the code (<c>pointsToUse</c>
    /// here is refused, 400 <c>WALLET_POINTS_NOT_ACCEPTED</c>); the answer carries <c>discountTotal</c>, <c>customerCharge</c>
    /// and <c>discounts</c>.
    /// </summary>
    public Task<JsonElement> CollectAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("collectByCode", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// <c>{ operation, history }</c> of a payment; <c>operation</c> carries the basket (<see cref="WalletBasketItemFields.DetailFields"/>)
    /// and the coupon / points discount (<c>discountAmount</c>, <c>discounts</c>).
    /// </summary>
    public Task<JsonElement> GetAsync(string operationId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getPayment", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);

    /// <summary>
    /// Refunds a completed payment in full or in part. Without <c>amount</c> and <c>items</c> the remaining amount is
    /// refunded; <c>items</c> (<c>lineNo</c>, <c>amount?</c>, <c>quantity?</c>) names the returned basket lines. The
    /// payment becomes <c>REVERSED</c> with the last refund. <c>currency</c> and <c>orderRef</c> are optional checks.
    /// The key is the refund's identity: retry a timeout or 5xx with the same key; a new key is a new refund.
    /// </summary>
    public Task<JsonElement> RefundAsync(string operationId, object? request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("refundPayment", WalletInvoker.Ids(("operationId", operationId)), request ?? new Dictionary<string, object?>(), null, idempotencyKey, cancellationToken);

    /// <summary>The commission of a business account.</summary>
    public Task<JsonElement> GetCommissionAsync(string businessAccountId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getBusinessCommission", WalletInvoker.Ids(("businessAccountId", businessAccountId)), null, null, null, cancellationToken);
}

/// <summary>Wallet QR codes (<c>/qr</c>).</summary>
public sealed class WalletQrClient
{
    private const string ImageAccept = "image/svg+xml, image/png, application/json";
    private readonly WalletInvoker invoker;
    internal WalletQrClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Creates a QR code: <c>{ qrType, currency, targetEndUserId?, targetExternalCustomerId?, programId?, amount?,
    /// expiresInSeconds?, metadata?, basketItems?, orderDescription? }</c>. Static codes carry no amount; dynamic ones require
    /// it. A <c>MERCHANT_DYNAMIC</c> code requires <c>basketItems</c>; the other types refuse a basket.
    /// </summary>
    public Task<JsonElement> CreateAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createQr", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>QR codes; filters <c>programId</c>, <c>qrType</c>, <c>status</c>, <c>targetEndUserId</c>, <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listQr", null, filters, cancellationToken);

    /// <summary>Every QR code of <see cref="ListAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAsync, filters, cancellationToken);

    /// <summary>One QR code.</summary>
    public Task<JsonElement> GetAsync(string qrId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getQr", WalletInvoker.Ids(("qrId", qrId)), null, null, null, cancellationToken);

    /// <summary>
    /// The QR code as an image: <paramref name="format"/> is <see cref="WalletQrImageFormats.Svg"/> (the gateway default) or
    /// <see cref="WalletQrImageFormats.Png"/>, <paramref name="scale"/> 1–20. Errors are still read as the JSON envelope.
    /// </summary>
    public Task<LunixiBinaryResponse> ImageAsync(string qrId, string? format = null, int? scale = null, CancellationToken cancellationToken = default)
    {
        if (format is not null && !WalletQrImageFormats.All.Contains(format))
            throw new LunixiConfigurationException($"QR image format must be one of {string.Join(", ", WalletQrImageFormats.All)}.");
        if (scale is < 1 or > 20) throw new LunixiConfigurationException("QR image scale must be an integer 1-20.");
        return invoker.BinaryAsync("getQrImage", WalletInvoker.Ids(("qrId", qrId)), WalletInvoker.Filters(("format", format), ("scale", scale)), ImageAccept, cancellationToken);
    }

    /// <summary>Revokes a QR code.</summary>
    public Task<JsonElement> RevokeAsync(string qrId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("revokeQr", WalletInvoker.Ids(("qrId", qrId)), null, null, null, cancellationToken);

    /// <summary>Decodes a scanned QR payload.</summary>
    public Task<JsonElement> ParseAsync(string payload, CancellationToken cancellationToken = default)
        => invoker.DataAsync("parseQr", null, WalletInvoker.Body(("payload", payload)), null, null, cancellationToken);
}

/// <summary>
/// Bulk payouts (<c>/bulk-payouts</c>), maker-checker: the approving key must differ from the creating key (the principal is
/// the signing key id). Creating needs <c>wallet:bulk:create</c>; submit, approve, process and retry-failed need
/// <c>wallet:bulk:approve</c>.
/// </summary>
public sealed class WalletBulkPayoutsClient
{
    private readonly WalletInvoker invoker;
    internal WalletBulkPayoutsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Creates a batch: <c>{ programId, sourceWalletAccountId, currency, items, reason? }</c>; each item is <c>{ targetType,
    /// targetRef, amount, beneficiaryName? }</c>.
    /// </summary>
    public Task<JsonElement> CreateAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createBulkPayout", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>Batches; filters <c>programId</c>, <c>status</c>, <c>limit</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listBulkPayouts", null, filters, cancellationToken);

    /// <summary>One batch.</summary>
    public Task<JsonElement> GetAsync(string batchId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getBulkPayout", WalletInvoker.Ids(("batchId", batchId)), null, null, null, cancellationToken);

    /// <summary>The items of a batch; filters <c>status</c>, <c>limit</c>.</summary>
    public Task<LunixiPage> ListItemsAsync(string batchId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listBulkPayoutItems", WalletInvoker.Ids(("batchId", batchId)), filters, cancellationToken);

    /// <summary>Submits a batch for approval.</summary>
    public Task<JsonElement> SubmitAsync(string batchId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("submitBulkPayout", WalletInvoker.Ids(("batchId", batchId)), null, null, null, cancellationToken);

    /// <summary>Approves a batch; <paramref name="approve"/> false declines it with <paramref name="reason"/>.</summary>
    public Task<JsonElement> ApproveAsync(string batchId, bool approve = true, string? reason = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("approveBulkPayout", WalletInvoker.Ids(("batchId", batchId)), WalletInvoker.Body(("approve", approve), ("reason", reason)), null, null,
            cancellationToken);

    /// <summary>Rejects a batch.</summary>
    public Task<JsonElement> RejectAsync(string batchId, string? reason = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("rejectBulkPayout", WalletInvoker.Ids(("batchId", batchId)), WalletInvoker.Body(("reason", reason)), null, null, cancellationToken);

    /// <summary>Starts paying out an approved batch.</summary>
    public Task<JsonElement> ProcessAsync(string batchId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("processBulkPayout", WalletInvoker.Ids(("batchId", batchId)), null, null, null, cancellationToken);

    /// <summary>Retries the failed items of a batch.</summary>
    public Task<JsonElement> RetryFailedAsync(string batchId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("retryFailedBulkPayout", WalletInvoker.Ids(("batchId", batchId)), null, null, null, cancellationToken);
}

/// <summary>Event rewards: report customer events, read the rewards they earned, export grants. Reached as <c>client.Wallet.Rewards</c>.</summary>
public sealed class WalletRewardsClient
{
    private readonly WalletInvoker invoker;
    internal WalletRewardsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Reward event types defined for your program (<c>GET /reward-event-types</c>). Filters: <c>programId</c>, <c>status</c>
    /// (<c>ACTIVE</c>, <c>DISABLED</c>, <c>ARCHIVED</c>; all, archived included, when omitted).
    /// </summary>
    public Task<LunixiPage> ListEventTypesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listRewardEventTypes", null, filters, cancellationToken);

    /// <summary>
    /// Reports a customer event that may earn a reward. The same eventId again earns nothing new (replayed: true) (<c>POST /reward-events</c>).
    /// Body: <c>programId</c>, <c>eventTypeCode</c>, <c>eventId</c>, <c>endUserId</c>, <c>occurredAt</c>; optional <c>attributes</c>,
    /// <c>triggeringOperationId</c>, <c>deviceRef</c>, <c>attestation</c>.
    /// </summary>
    public Task<JsonElement> SubmitEventAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("submitRewardEvent", null, request, null, null, cancellationToken);

    /// <summary>
    /// Previews which rewards an event would earn; nothing is written (<c>POST /reward-events/dry-run</c>). Body: <c>programId</c>,
    /// <c>eventTypeCode</c>, <c>eventId</c>, <c>endUserId</c>, <c>occurredAt</c>; optional <c>attributes</c>, <c>triggeringOperationId</c>,
    /// <c>deviceRef</c>, <c>attestation</c>.
    /// </summary>
    public Task<JsonElement> DryRunEventAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("dryRunRewardEvent", null, request, null, null, cancellationToken);

    /// <summary>
    /// Sends the verifier attestation of an event whose type is verified by a signed attestation (written once) (<c>POST
    /// /reward-events/:rewardEventId/attestation</c>). Body: <c>attestation</c>.
    /// </summary>
    public Task<JsonElement> AttestEventAsync(string rewardEventId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("attestRewardEvent", WalletInvoker.Ids(("rewardEventId", rewardEventId)), request, null, null, cancellationToken);

    /// <summary>
    /// Reported reward events (<c>GET /reward-events</c>). Filters: <c>programId</c>, <c>endUserId</c>, <c>status</c>, <c>eventTypeCode</c>,
    /// <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListEventsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listRewardEvents", null, filters, cancellationToken);

    /// <summary>One reward event (<c>GET /reward-events/:rewardEventId</c>).</summary>
    public Task<JsonElement> GetEventAsync(string rewardEventId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getRewardEvent", WalletInvoker.Ids(("rewardEventId", rewardEventId)), null, null, null, cancellationToken);

    /// <summary>
    /// Cancels a reward event (its pending rewards are not paid) (<c>POST /reward-events/:rewardEventId/cancel</c>). Optional: <c>reason</c>.
    /// </summary>
    public Task<JsonElement> CancelEventAsync(string rewardEventId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("cancelRewardEvent", WalletInvoker.Ids(("rewardEventId", rewardEventId)), request, null, null, cancellationToken);

    /// <summary>
    /// Rewards earned from events (<c>GET /reward-awards</c>). Filters: <c>campaignId</c>, <c>status</c>, <c>endUserId</c>,
    /// <c>beneficiaryRole</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListAwardsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listRewardAwards", null, filters, cancellationToken);

    /// <summary>
    /// Rewards granted to end users (every source) (<c>GET /reward-grants</c>). Filters: <c>campaignId</c>, <c>endUserId</c>, <c>status</c>,
    /// <c>sourceKind</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListGrantsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listRewardGrants", null, filters, cancellationToken);

    /// <summary>
    /// Granted rewards as export rows (rows, nextCursor) (<c>GET /reward-grants/export</c>). Filters: <c>from</c>, <c>to</c>,
    /// <c>campaignId</c>, <c>limit</c>, <c>cursor</c>.
    /// </summary>
    public Task<JsonElement> ExportGrantsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("exportRewardGrants", null, null, filters, null, cancellationToken);

    /// <summary>
    /// The unified reward ledger: every reward type (cashback, event, referral, promo credit, coupon, quest, leaderboard, badge) in one
    /// stream, oldest first, as rows and nextCursor; amounts are minor-unit strings (<c>GET /reward-ledger/export</c>). Filters: <c>from</c>,
    /// <c>to</c> (window at most 366 days), <c>campaignId</c>, <c>endUserId</c>, <c>types</c> (comma-separated, e.g. <c>CASHBACK,BADGE</c>),
    /// <c>limit</c> (1-1000), <c>cursor</c>. Permission <c>wallet:report:read</c>.
    /// </summary>
    public Task<JsonElement> ExportLedgerAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("exportRewardLedger", null, null, filters, null, cancellationToken);

    /// <summary>
    /// What the end user can earn now (campaigns open to them) (<c>GET /end-users/:endUserId/earn-opportunities</c>). Filters:
    /// <c>programId</c>, <c>language</c>, <c>merchantId</c> (only campaigns at this business) (<c>programId</c> required).
    /// </summary>
    public Task<JsonElement> GetEarnOpportunitiesAsync(string endUserId, IReadOnlyDictionary<string, object?> filters, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getEarnOpportunities", WalletInvoker.Ids(("endUserId", endUserId)), null, filters, null, cancellationToken);

    /// <summary>
    /// The end user's reward movements (cashback, event reward, referral, promo credit, coupon, quest, leaderboard), newest first
    /// (<c>GET /end-users/:endUserId/reward-history</c>). Filters: <c>language</c>, <c>limit</c> (1-100), <c>cursor</c>, <c>kinds</c>
    /// (comma-separated, e.g. <c>CASHBACK,EVENT,REFERRAL</c>; at most 10). Items carry <c>rewardKind</c>, <c>amountMinor</c>, <c>asset</c>,
    /// <c>status</c>, <c>campaignId</c>, <c>campaignName</c>, <c>title</c>, <c>description</c>. Permission <c>wallet:enduser:read</c>.
    /// </summary>
    public Task<LunixiPage> ListHistoryAsync(string endUserId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listEndUserRewardHistory", WalletInvoker.Ids(("endUserId", endUserId)), filters, cancellationToken);
}

/// <summary>Promo credit: grant a campaign credit to an end user, list and reverse it. Reached as <c>client.Wallet.PromoCredits</c>.</summary>
public sealed class WalletPromoCreditsClient
{
    private readonly WalletInvoker invoker;
    internal WalletPromoCreditsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Grants promo credit to an end user from a campaign budget. The same externalRef never grants twice (<c>POST /promo-credits</c>). Body:
    /// <c>programId</c>, <c>campaignId</c>, <c>endUserId</c>, <c>amountMinor</c>, <c>reasonCode</c>, <c>externalRef</c>; optional
    /// <c>reasonText</c>. The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> GrantAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("grantPromoCredit", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>Promo credits (<c>GET /promo-credits</c>). Filters: <c>campaignId</c>, <c>endUserId</c>, <c>status</c>, <c>limit</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listPromoCredits", null, filters, cancellationToken);

    /// <summary>Reverses a promo credit (<c>POST /promo-credits/:promoCreditId/reverse</c>). Optional: <c>reason</c>.</summary>
    public Task<JsonElement> ReverseAsync(string promoCreditId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("reversePromoCredit", WalletInvoker.Ids(("promoCreditId", promoCreditId)), request, null, null, cancellationToken);
}

/// <summary>
/// Customer groups (segments): list groups and members, add or remove up to 1000 customers per request on a manually managed group.
/// Permissions <c>wallet:segment:read</c> / <c>wallet:segment:write</c>. Reached as <c>client.Wallet.Segments</c>.
/// </summary>
public sealed class WalletSegmentsClient
{
    private readonly WalletInvoker invoker;
    internal WalletSegmentsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Customer groups (<c>GET /segments</c>). Filter: <c>programId</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listSegments", null, filters, cancellationToken);

    /// <summary>Members of a group, cursor paged (<c>GET /segments/:segmentId/members</c>). Filters: <c>limit</c> (1-200), <c>cursor</c>.</summary>
    public Task<LunixiPage> ListMembersAsync(string segmentId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listSegmentMembers", WalletInvoker.Ids(("segmentId", segmentId)), filters, cancellationToken);

    /// <summary>
    /// Adds customers to a manually managed group (<c>POST /segments/:segmentId/members</c>). Body: <c>endUserIds</c> (1-1000), <c>reason</c>
    /// (3-400 characters). Row results <c>ADDED</c>, <c>ALREADY_MEMBER</c>, <c>NOT_FOUND</c>. The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> AddMembersAsync(string segmentId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("addSegmentMembers", WalletInvoker.Ids(("segmentId", segmentId)), request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// Removes customers from a manually managed group (<c>POST /segments/:segmentId/members/remove</c>). Body: <c>endUserIds</c> (1-1000),
    /// <c>reason</c>. Row results <c>REMOVED</c>, <c>NOT_MEMBER</c>. The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> RemoveMembersAsync(string segmentId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("removeSegmentMembers", WalletInvoker.Ids(("segmentId", segmentId)), request, null, idempotencyKey, cancellationToken);
}

/// <summary>
/// Loyalty of an end user: points, points about to expire, tier and distance to the next tier, badges, the points ledger, and converting
/// points into balance on the customer's own wallet account. Permissions <c>wallet:loyalty:read</c> / <c>wallet:loyalty:redeem</c>. Reached
/// as <c>client.Wallet.Loyalty</c>.
/// </summary>
public sealed class WalletLoyaltyClient
{
    private readonly WalletInvoker invoker;
    internal WalletLoyaltyClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Points balance per loyalty program with the points expiring soon, tier with <c>nextTier</c>, and badges
    /// (<c>GET /end-users/:endUserId/loyalty</c>). Filters: <c>loyaltyProgramId</c>, <c>expiringWithinDays</c> (1-366, default 30).
    /// </summary>
    public Task<JsonElement> GetSummaryAsync(string endUserId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getLoyaltySummary", WalletInvoker.Ids(("endUserId", endUserId)), null, filters, null, cancellationToken);

    /// <summary>
    /// Points movements, newest first (<c>GET /end-users/:endUserId/loyalty/ledger</c>). Filters: <c>loyaltyProgramId</c> (required when
    /// there are several loyalty programs), <c>limit</c> (1-200), <c>cursor</c>.
    /// </summary>
    public Task<LunixiPage> ListLedgerAsync(string endUserId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listLoyaltyLedger", WalletInvoker.Ids(("endUserId", endUserId)), filters, cancellationToken);

    /// <summary>
    /// Converts points into balance on the customer's own wallet account, at the program's rate
    /// (<c>POST /end-users/:endUserId/loyalty/redeem</c>). Body: <c>loyaltyProgramId</c>, <c>walletAccountId</c>, <c>points</c> (positive
    /// integer string). The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> RedeemAsync(string endUserId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("redeemLoyaltyPoints", WalletInvoker.Ids(("endUserId", endUserId)), request, null, idempotencyKey, cancellationToken);
}

/// <summary>
/// Referrals (invite and earn): referral codes, invites, attaching a referee, funnel and lists. Reached as <c>client.Wallet.Referrals</c>.
/// </summary>
public sealed class WalletReferralsClient
{
    private readonly WalletInvoker invoker;
    internal WalletReferralsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>The end user's referral code; created on first call (<c>POST /end-users/:endUserId/referral-code</c>).</summary>
    public Task<JsonElement> GetOrCreateCodeAsync(string endUserId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getOrCreateReferralCode", WalletInvoker.Ids(("endUserId", endUserId)), null, null, null, cancellationToken);

    /// <summary>
    /// Sets a custom referral code for the end user (<c>PUT /end-users/:endUserId/referral-code</c>). Body: <c>referralCode</c>; optional
    /// <c>campaignId</c>.
    /// </summary>
    public Task<JsonElement> SetCustomCodeAsync(string endUserId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("setCustomReferralCode", WalletInvoker.Ids(("endUserId", endUserId)), request, null, null, cancellationToken);

    /// <summary>
    /// The end user's referral summary (code, invites, rewards) (<c>GET /end-users/:endUserId/referral</c>). <c>rewardAvailable</c>: the
    /// referral campaign is live and its budget is not used up. Filters: <c>language</c>.
    /// </summary>
    public Task<JsonElement> GetSummaryAsync(string endUserId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getEndUserReferral", WalletInvoker.Ids(("endUserId", endUserId)), null, filters, null, cancellationToken);

    /// <summary>
    /// Invites a phone number on behalf of the end user (<c>POST /end-users/:endUserId/referral-invites</c>). Body: <c>phone</c>; optional
    /// <c>sendSms</c> (<c>true</c>: Lunixi sends the invite SMS with the SMS provider your business set up in the panel; without one, 422
    /// and no invite is recorded) and <c>language</c> (of the SMS text). The answer carries <c>invite</c> and <c>smsStatus</c> (null without
    /// <c>sendSms</c>, else <c>QUEUED</c>; the outcome arrives as <c>wallet.referral.invite_sms_sent</c> /
    /// <c>wallet.referral.invite_sms_failed</c>).
    /// </summary>
    public Task<JsonElement> CreateInviteAsync(string endUserId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createReferralInvite", WalletInvoker.Ids(("endUserId", endUserId)), request, null, null, cancellationToken);

    /// <summary>The end user's invites (<c>GET /end-users/:endUserId/referral-invites</c>). Filters: <c>limit</c>.</summary>
    public Task<LunixiPage> ListInvitesAsync(string endUserId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listReferralInvites", WalletInvoker.Ids(("endUserId", endUserId)), filters, cancellationToken);

    /// <summary>
    /// Checks a referral code before sign-up (an invalid code says only valid: false) (<c>GET /referral-codes/:code</c>). Filters:
    /// <c>programId</c>, <c>language</c> (<c>programId</c> required).
    /// </summary>
    public Task<JsonElement> ValidateCodeAsync(string code, IReadOnlyDictionary<string, object?> filters, CancellationToken cancellationToken = default)
        => invoker.DataAsync("validateReferralCode", WalletInvoker.Ids(("code", code)), null, filters, null, cancellationToken);

    /// <summary>
    /// Attaches a new end user (referee) to the referrer, by code or by referrer id (<c>POST /referrals/attach</c>). Body:
    /// <c>refereeEndUserId</c>; optional <c>referralCode</c>, <c>referrerEndUserId</c>, <c>deviceRef</c>.
    /// </summary>
    public Task<JsonElement> AttachAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("attachReferral", null, request, null, null, cancellationToken);

    /// <summary>
    /// Referral funnel counts (<c>GET /referrals/funnel</c>). Filters: <c>programId</c>, <c>campaignId</c>, <c>from</c>, <c>to</c>.
    /// </summary>
    public Task<JsonElement> GetFunnelAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getReferralFunnel", null, null, filters, null, cancellationToken);

    /// <summary>
    /// Referrers ranked by referral count (<c>GET /referrals/top-referrers</c>). Filters: <c>programId</c>, <c>campaignId</c>, <c>from</c>,
    /// <c>to</c>, <c>limit</c> (<c>programId</c> required).
    /// </summary>
    public Task<LunixiPage> ListTopReferrersAsync(IReadOnlyDictionary<string, object?> filters, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listTopReferrers", null, filters, cancellationToken);

    /// <summary>
    /// Referrals (<c>GET /referrals</c>). Filters: <c>programId</c>, <c>campaignId</c>, <c>status</c>, <c>reason</c>, <c>referrerEndUserId</c>,
    /// <c>refereeEndUserId</c>, <c>from</c>, <c>to</c>, <c>cursor</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listReferrals", null, filters, cancellationToken);

    /// <summary>One referral (<c>GET /referrals/:referralId</c>).</summary>
    public Task<JsonElement> GetAsync(string referralId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getReferral", WalletInvoker.Ids(("referralId", referralId)), null, null, null, cancellationToken);
}

/// <summary>Coupons: redeem, the end user's coupons, campaign coupon codes and redemptions. Reached as <c>client.Wallet.Coupons</c>.</summary>
public sealed class WalletCouponsClient
{
    private readonly WalletInvoker invoker;
    internal WalletCouponsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Redeems a coupon code (or coupon QR) for an end user (<c>POST /coupons/redeem</c>). Body: <c>programId</c>, <c>endUserId</c>; optional
    /// <c>couponCode</c>, <c>qrPayload</c>, <c>channel</c>, <c>requestRef</c>. The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> RedeemAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("redeemCoupon", null, request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// The end user's coupons (<c>GET /end-users/:endUserId/coupons</c>). Filters: <c>programId</c>, <c>language</c> (<c>programId</c>
    /// required).
    /// </summary>
    public Task<LunixiPage> ListForEndUserAsync(string endUserId, IReadOnlyDictionary<string, object?> filters, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listEndUserCoupons", WalletInvoker.Ids(("endUserId", endUserId)), filters, cancellationToken);

    /// <summary>
    /// Adds a coupon code to a coupon campaign (<c>POST /campaigns/:campaignId/coupon-codes</c>). Body: <c>code</c>; optional
    /// <c>maxRedemptions</c>, <c>validFrom</c>, <c>validUntil</c>.
    /// </summary>
    public Task<JsonElement> CreateCodeAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createCouponCode", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Generates a batch of coupon codes. The same key never generates a second batch (<c>POST
    /// /campaigns/:campaignId/coupon-codes/generate</c>). Body: <c>count</c>; optional <c>length</c>, <c>prefix</c>, <c>validFrom</c>,
    /// <c>validUntil</c>. The Idempotency-Key is required.
    /// </summary>
    public Task<JsonElement> GenerateCodesAsync(string campaignId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => invoker.DataAsync("generateCouponCodes", WalletInvoker.Ids(("campaignId", campaignId)), request, null, idempotencyKey, cancellationToken);

    /// <summary>
    /// The coupon codes of a campaign (<c>GET /campaigns/:campaignId/coupon-codes</c>). Filters: <c>status</c>, <c>batchId</c>,
    /// <c>beforeId</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListCodesAsync(string campaignId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listCouponCodes", WalletInvoker.Ids(("campaignId", campaignId)), filters, cancellationToken);

    /// <summary>Activates or deactivates a coupon code (<c>POST /coupon-codes/:couponCodeId/status</c>). Body: <c>status</c>.</summary>
    public Task<JsonElement> SetCodeStatusAsync(string couponCodeId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("setCouponCodeStatus", WalletInvoker.Ids(("couponCodeId", couponCodeId)), request, null, null, cancellationToken);

    /// <summary>The QR payload of a coupon code (<c>GET /coupon-codes/:couponCodeId/qr</c>).</summary>
    public Task<JsonElement> GetCodeQrAsync(string couponCodeId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getCouponCodeQr", WalletInvoker.Ids(("couponCodeId", couponCodeId)), null, null, null, cancellationToken);

    /// <summary>
    /// Coupon redemptions (<c>GET /coupon-redemptions</c>). Filters: <c>campaignId</c>, <c>endUserId</c>, <c>status</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListRedemptionsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listCouponRedemptions", null, filters, cancellationToken);
}

/// <summary>Quests: an end user's quests and quest progress. Reached as <c>client.Wallet.Quests</c>.</summary>
public sealed class WalletQuestsClient
{
    private readonly WalletInvoker invoker;
    internal WalletQuestsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// The end user's quests and their progress (<c>GET /end-users/:endUserId/quests</c>). Filters: <c>programId</c>, <c>language</c>
    /// (<c>programId</c> required).
    /// </summary>
    public Task<LunixiPage> ListForEndUserAsync(string endUserId, IReadOnlyDictionary<string, object?> filters, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listEndUserQuests", WalletInvoker.Ids(("endUserId", endUserId)), filters, cancellationToken);

    /// <summary>
    /// Quest progress across end users (<c>GET /quest-progress</c>). Filters: <c>campaignId</c>, <c>endUserId</c>, <c>status</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListProgressAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listQuestProgress", null, filters, cancellationToken);
}

/// <summary>Leaderboards: standings, periods and period standings of a campaign. Reached as <c>client.Wallet.Leaderboards</c>.</summary>
public sealed class WalletLeaderboardsClient
{
    private readonly WalletInvoker invoker;
    internal WalletLeaderboardsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// The leaderboard of a campaign (current period unless periodId) (<c>GET /leaderboards/:campaignId</c>). Filters: <c>periodId</c>,
    /// <c>endUserId</c>.
    /// </summary>
    public Task<JsonElement> GetAsync(string campaignId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getLeaderboard", WalletInvoker.Ids(("campaignId", campaignId)), null, filters, null, cancellationToken);

    /// <summary>The leaderboard periods of a campaign (<c>GET /campaigns/:campaignId/leaderboard-periods</c>). Filters: <c>limit</c>.</summary>
    public Task<LunixiPage> ListPeriodsAsync(string campaignId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listLeaderboardPeriods", WalletInvoker.Ids(("campaignId", campaignId)), filters, cancellationToken);

    /// <summary>
    /// The standings of a leaderboard period (afterRank pages) (<c>GET /leaderboard-periods/:periodId/standings</c>). Filters:
    /// <c>afterRank</c>, <c>limit</c>.
    /// </summary>
    public Task<LunixiPage> ListStandingsAsync(string periodId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listLeaderboardStandings", WalletInvoker.Ids(("periodId", periodId)), filters, cancellationToken);
}

/// <summary>
/// Campaigns (<c>wallet:campaign:api</c>): templates, versions, status, display, business-funded budget and reports. Reached as
/// <c>client.Wallet.Campaigns</c>.
/// </summary>
public sealed class WalletCampaignsClient
{
    private readonly WalletInvoker invoker;
    internal WalletCampaignsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>Ready campaign templates (<c>GET /campaign-templates</c>).</summary>
    public Task<LunixiPage> ListTemplatesAsync(CancellationToken cancellationToken = default)
        => invoker.PageAsync("listCampaignTemplates", null, null, cancellationToken);

    /// <summary>
    /// Creates a campaign (and its first DRAFT version) from a template (<c>POST /campaign-templates/campaigns</c>). Body: <c>templateKey</c>,
    /// <c>programId</c>, <c>name</c>, <c>asset</c>, <c>rewardQuantity</c>; optional <c>eventTypeCode</c>, <c>minAmountMinor</c>,
    /// <c>rewardType</c>, <c>rewardOptions</c>, <c>payerType</c>, <c>payerAccountRef</c>, <c>totalBudgetMinor</c>, <c>startsAt</c>,
    /// <c>endsAt</c>, <c>displayMetadata</c>, <c>refereeRewardQuantity</c>, <c>bonusQuantity</c>, <c>tierEveryN</c>.
    /// </summary>
    public Task<JsonElement> CreateFromTemplateAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createCampaignFromTemplate", null, request, null, null, cancellationToken);

    /// <summary>Campaigns (<c>GET /campaigns</c>). Filters: <c>programId</c>, <c>kind</c>.</summary>
    public Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listCampaigns", null, filters, cancellationToken);

    /// <summary>
    /// Creates a campaign with its first DRAFT version (<c>POST /campaigns</c>). Body: <c>programId</c>, <c>name</c>, <c>asset</c>; optional
    /// <c>payerType</c>, <c>payerAccountRef</c>, <c>accrualTiming</c>, <c>accrualDelayDays</c>, <c>startsAt</c>, <c>endsAt</c>,
    /// <c>stackable</c>, <c>priority</c>, <c>exclusiveGroup</c>, <c>perOperationCapMinor</c>, <c>minTransactionAmountMinor</c>,
    /// <c>totalBudgetMinor</c>, <c>perUserCapMinor</c>, <c>displayMetadata</c>, <c>ruleSet</c>, <c>calculatorType</c>, <c>calculatorParams</c>,
    /// <c>kind</c>, <c>rewardForm</c>, <c>rewardTransferable</c>, <c>rewardExpiryDays</c>, <c>rewardConfig</c>, <c>rewardLimits</c>,
    /// <c>reviewTimeoutHours</c>, <c>reviewTimeoutAction</c>, <c>budgetAlertPercent</c>, <c>paidRewardOnReversal</c>, <c>rewardType</c>,
    /// <c>rewardOptions</c>, <c>variants</c>.
    /// </summary>
    public Task<JsonElement> CreateAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createCampaign", null, request, null, null, cancellationToken);

    /// <summary>One campaign with its versions (<c>GET /campaigns/:campaignId</c>).</summary>
    public Task<JsonElement> GetAsync(string campaignId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getCampaign", WalletInvoker.Ids(("campaignId", campaignId)), null, null, null, cancellationToken);

    /// <summary>
    /// Copies a campaign as a new DRAFT (<c>POST /campaigns/:campaignId/copy</c>). Optional: <c>name</c>, <c>startsAt</c>, <c>endsAt</c>.
    /// </summary>
    public Task<JsonElement> CopyAsync(string campaignId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("copyCampaign", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Adds a DRAFT version to a campaign (<c>POST /campaigns/:campaignId/versions</c>). Optional: <c>ruleSet</c>, <c>calculatorType</c>,
    /// <c>calculatorParams</c>, <c>rewardConfig</c>.
    /// </summary>
    public Task<JsonElement> CreateVersionAsync(string campaignId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("createCampaignVersion", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Changes a DRAFT version (<c>PATCH /campaign-versions/:versionId</c>). Optional: <c>ruleSet</c>, <c>calculatorType</c>,
    /// <c>calculatorParams</c>, <c>rewardConfig</c>.
    /// </summary>
    public Task<JsonElement> UpdateVersionAsync(string versionId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("updateCampaignVersion", WalletInvoker.Ids(("versionId", versionId)), request, null, null, cancellationToken);

    /// <summary>
    /// Submits a DRAFT version for approval (a different person approves it in the panel) (<c>POST /campaign-versions/:versionId/submit</c>).
    /// </summary>
    public Task<JsonElement> SubmitVersionAsync(string versionId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("submitCampaignVersion", WalletInvoker.Ids(("versionId", versionId)), null, null, null, cancellationToken);

    /// <summary>
    /// Pauses or ends a campaign (targetStatus PAUSED or ENDED) (<c>POST /campaigns/:campaignId/status</c>). Body: <c>targetStatus</c>.
    /// </summary>
    public Task<JsonElement> SetStatusAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("setCampaignStatus", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Resumes a paused campaign on its approved version, PAUSED to ACTIVE (<c>POST /campaigns/:campaignId/resume</c>); not a new go-live,
    /// which stays four-eyes. Refused when the end date has passed (409 <c>WALLET_CAMPAIGN_ENDS_AT_PASSED</c>) or the budget is used up
    /// (409 <c>WALLET_CAMPAIGN_BUDGET_EXHAUSTED</c>).
    /// </summary>
    public Task<JsonElement> ResumeAsync(string campaignId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("resumeCampaign", WalletInvoker.Ids(("campaignId", campaignId)), null, null, null, cancellationToken);

    /// <summary>
    /// Replaces what the customer sees (displayMetadata) (<c>PUT /campaigns/:campaignId/display</c>). Body: <c>displayMetadata</c>.
    /// </summary>
    public Task<JsonElement> UpdateDisplayAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("updateCampaignDisplay", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Changes the reward type, reward options and variants (<c>PUT /campaigns/:campaignId/engagement-settings</c>). Optional:
    /// <c>rewardType</c>, <c>rewardOptions</c>, <c>variants</c>.
    /// </summary>
    public Task<JsonElement> UpdateEngagementSettingsAsync(string campaignId, object? request = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("updateCampaignEngagementSettings", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Turns payment-time use of a coupon campaign's coupons on or off, also on a live campaign (<c>PUT /campaigns/:campaignId/coupon-payment</c>).
    /// Body: <c>usableAtPayment</c> (bool); optional <c>minPaymentAmountMinor</c> (positive integer string, only when on; omitted = no
    /// minimum). Turning it on needs a cash reward and a named payer account. The answer carries <c>campaign</c> and <c>couponPayment</c>.
    /// </summary>
    public Task<JsonElement> UpdateCouponPaymentSettingsAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("updateCampaignCouponPaymentSettings", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Asks the funding business to approve a business-funded campaign with a one-time code (answer: masked target) (<c>POST
    /// /campaign-versions/:versionId/sponsor-activation</c>).
    /// </summary>
    public Task<JsonElement> RequestSponsorActivationAsync(string versionId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("requestSponsorActivation", WalletInvoker.Ids(("versionId", versionId)), null, null, null, cancellationToken);

    /// <summary>Resends the business approval code (<c>POST /sponsor-requests/:requestId/resend</c>).</summary>
    public Task<JsonElement> ResendSponsorCodeAsync(string requestId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("resendSponsorCode", WalletInvoker.Ids(("requestId", requestId)), null, null, null, cancellationToken);

    /// <summary>
    /// Confirms with the code the business received; the budget is held and the campaign goes live (<c>POST
    /// /sponsor-requests/:requestId/confirm</c>). Body: <c>code</c>.
    /// </summary>
    public Task<JsonElement> ConfirmSponsorCodeAsync(string requestId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("confirmSponsorCode", WalletInvoker.Ids(("requestId", requestId)), request, null, null, cancellationToken);

    /// <summary>Cancels a pending business approval (<c>POST /sponsor-requests/:requestId/cancel</c>).</summary>
    public Task<JsonElement> CancelSponsorRequestAsync(string requestId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("cancelSponsorRequest", WalletInvoker.Ids(("requestId", requestId)), null, null, null, cancellationToken);

    /// <summary>The budget held from the business wallet and its usage (<c>GET /campaigns/:campaignId/sponsor-budget</c>).</summary>
    public Task<JsonElement> GetSponsorBudgetAsync(string campaignId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getSponsorBudget", WalletInvoker.Ids(("campaignId", campaignId)), null, null, null, cancellationToken);

    /// <summary>
    /// Raises the business-funded budget to newTotalBudgetMinor (<c>POST /campaigns/:campaignId/sponsor-budget/increase</c>). Body:
    /// <c>newTotalBudgetMinor</c>.
    /// </summary>
    public Task<JsonElement> IncreaseSponsorBudgetAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("increaseSponsorBudget", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Lowers the business-funded budget to newTotalBudgetMinor (<c>POST /campaigns/:campaignId/sponsor-budget/decrease</c>). Body:
    /// <c>newTotalBudgetMinor</c>.
    /// </summary>
    public Task<JsonElement> DecreaseSponsorBudgetAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("decreaseSponsorBudget", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>Engagement report of a campaign (<c>GET /campaigns/:campaignId/engagement-report</c>). Filters: <c>from</c>, <c>to</c>.</summary>
    public Task<JsonElement> GetEngagementReportAsync(string campaignId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getCampaignEngagementReport", WalletInvoker.Ids(("campaignId", campaignId)), null, filters, null, cancellationToken);

    /// <summary>
    /// Requests a new total budget for a live campaign you fund yourself (not business-funded); another authorised person approves
    /// it in the panel (<c>POST /campaigns/:campaignId/budget-changes</c>). Body: <c>newBudgetMinor</c> (positive integer string, not
    /// below spent + reserved), <c>reason</c> (3-400 characters). Returns <c>change</c>.
    /// </summary>
    public Task<JsonElement> RequestBudgetChangeAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("requestCampaignBudgetChange", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>
    /// Budget change requests of a campaign and their decisions, newest first, as <c>changes</c>
    /// (<c>GET /campaigns/:campaignId/budget-changes</c>). Filters: <c>status</c> (PENDING, APPLIED, REJECTED, CANCELLED),
    /// <c>limit</c> (1-100, default 20).
    /// </summary>
    public Task<JsonElement> ListBudgetChangesAsync(string campaignId, IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("listCampaignBudgetChanges", WalletInvoker.Ids(("campaignId", campaignId)), null, filters, null, cancellationToken);

    /// <summary>
    /// The campaign announcement: <c>announcement</c> (null without one) and <c>editable</c> (<c>GET /campaigns/:campaignId/announcement</c>).
    /// </summary>
    public Task<JsonElement> GetAnnouncementAsync(string campaignId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getCampaignAnnouncement", WalletInvoker.Ids(("campaignId", campaignId)), null, null, null, cancellationToken);

    /// <summary>
    /// Saves the announcement sent once when the campaign first goes live; only before that (<c>PUT /campaigns/:campaignId/announcement</c>).
    /// Body: <c>channels</c> (1-3 of IN_APP, EMAIL, SMS), <c>audience</c> (CAMPAIGN_ELIGIBLE or SEGMENT), <c>segmentId</c> (required with
    /// SEGMENT), <c>title</c> (1-160, one line), <c>body</c> (1-4000; at most 320 with SMS), optional <c>sendAt</c>
    /// (ISO 8601 with a time zone; sent at the later of first go-live and <c>sendAt</c>).
    /// </summary>
    public Task<JsonElement> SetAnnouncementAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("setCampaignAnnouncement", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);

    /// <summary>Removes the announcement; only before the campaign first goes live (<c>DELETE /campaigns/:campaignId/announcement</c>).</summary>
    public Task<JsonElement> RemoveAnnouncementAsync(string campaignId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("removeCampaignAnnouncement", WalletInvoker.Ids(("campaignId", campaignId)), null, null, null, cancellationToken);

    /// <summary>
    /// How many consenting customers the announcement would reach now: <c>recipients</c>, <c>byChannel</c>, <c>scanned</c>,
    /// <c>capped</c>. Same body as <see cref="SetAnnouncementAsync"/>; saves nothing (<c>POST /campaigns/:campaignId/announcement/preview</c>).
    /// </summary>
    public Task<JsonElement> PreviewAnnouncementAsync(string campaignId, object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("previewCampaignAnnouncement", WalletInvoker.Ids(("campaignId", campaignId)), request, null, null, cancellationToken);
}

/// <summary>
/// Sends one route of <see cref="WalletRoutes"/>, signed. The body and query are checked against the route before anything
/// leaves the process.
/// </summary>
internal sealed class WalletInvoker
{
    private static readonly Regex Amount = new(WalletRoutes.AmountPattern, RegexOptions.CultureInvariant);
    private readonly LunixiClient client;
    internal WalletInvoker(LunixiClient client) => this.client = client;

    internal static IReadOnlyDictionary<string, string?> Ids(params (string Name, string? Value)[] values)
        => values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);

    internal static IReadOnlyDictionary<string, object?> Filters(params (string Name, object? Value)[] values)
        => values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);

    internal static Dictionary<string, object?> Body(params (string Name, object? Value)[] values)
        => values.Where(value => value.Value is not null).ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);

    internal async Task<JsonElement> DataAsync(string routeName, IReadOnlyDictionary<string, string?>? ids, object? body,
        IReadOnlyDictionary<string, object?>? query, string? idempotencyKey, CancellationToken cancellationToken)
        => (await SendAsync(routeName, ids, body, query, idempotencyKey, cancellationToken).ConfigureAwait(false)).Data;

    internal async Task<LunixiPage> PageAsync(string routeName, IReadOnlyDictionary<string, string?>? ids, IReadOnlyDictionary<string, object?>? filters,
        CancellationToken cancellationToken)
        => new(await SendAsync(routeName, ids, null, filters, null, cancellationToken).ConfigureAwait(false));

    /// <summary>The complete DTOs require <c>operationId</c> in the body as well; it must match the path.</summary>
    internal Task<JsonElement> CompleteAsync(string routeName, string operationId, object request, string idempotencyKey, CancellationToken cancellationToken)
    {
        var id = RouteRequest.Id(operationId, "operationId");
        var body = RouteRequest.ObjectOf(request, routeName + " body");
        if (body["operationId"] is { } given && RouteRequest.Text(given) != id)
            throw new LunixiConfigurationException("operationId in the body must match the operation being completed.");
        body["operationId"] = id;
        return DataAsync(routeName, Ids(("operationId", id)), body, null, idempotencyKey, cancellationToken);
    }

    /// <summary>
    /// <paramref name="call"/> and <paramref name="retry"/> are the transport switches of the customer session routes (no 401
    /// re-authentication, single send, <c>X-Lunixi-End-User-Ip</c>).
    /// </summary>
    internal Task<LunixiResponse> SendAsync(string routeName, IReadOnlyDictionary<string, string?>? ids, object? body,
        IReadOnlyDictionary<string, object?>? query, string? idempotencyKey, CancellationToken cancellationToken, LunixiCallOptions? call = null,
        bool retry = true)
    {
        var route = WalletRoutes.All[routeName];
        WalletRoutes.FieldRules.TryGetValue(routeName, out var rules);
        IReadOnlyDictionary<string, object?>? filters = query is not null && (rules is not null || route.RequiredQuery.Count > 0)
            ? WalletFieldRules.Query(routeName, route, rules, query)
            : query;
        var path = RouteRequest.FillPath(route, ids) + RouteRequest.Query(filters, route.Query, routeName);
        var payload = Payload(routeName, route, body, rules);
        var key = RouteRequest.Key(route, idempotencyKey, routeName);
        return client.SendCoreAsync(route.HttpMethod, path, payload, key, true, WalletRoutes.IdempotencyKeyMaxLength, cancellationToken, retry, null, call);
    }

    internal Task<LunixiBinaryResponse> BinaryAsync(string routeName, IReadOnlyDictionary<string, string?> ids, IReadOnlyDictionary<string, object?> query,
        string accept, CancellationToken cancellationToken)
    {
        var route = WalletRoutes.All[routeName];
        var path = RouteRequest.FillPath(route, ids) + RouteRequest.Query(query, route.Query, routeName);
        return client.SendBinaryAsync(path, accept, cancellationToken);
    }

    /// <summary>The checked body of a route with body fields; a body for any other route is an error.</summary>
    private static JsonObject? Payload(string routeName, LunixiRoute route, object? body, IReadOnlyDictionary<string, WalletFieldRule>? rules)
    {
        if (route.Method is "GET" or "DELETE" || !route.HasBody)
        {
            if (body is not null) throw new LunixiConfigurationException($"{routeName} takes no body.");
            return null;
        }
        var plain = RouteRequest.Fields(RouteRequest.ObjectOf(body, routeName + " body"), route.Required, route.Optional, route.AnyOf, routeName);
        WalletFieldRules.Body(routeName, rules, plain);
        foreach (var field in WalletRoutes.AmountFields)
            if (plain.ContainsKey(field)) CheckAmount(plain[field], $"{routeName}.{field}");
        if (WalletRoutes.NestedFields.TryGetValue(routeName, out var nested))
            plain[nested.Field] = Rows(plain[nested.Field], nested, $"{routeName}.{nested.Field}");
        if (plain.ContainsKey("customerContact")) plain["customerContact"] = CustomerContact(routeName, plain);
        if (routeName == "createEndUser") EndUserPhone(routeName, plain);
        return plain;
    }

    /// <summary>
    /// <c>phone</c> is required for PERSONAL. A BUSINESS end user may be opened without it; then <c>externalCustomerId</c> is
    /// required (the wallet cannot be found by phone).
    /// </summary>
    private static void EndUserPhone(string routeName, JsonObject plain)
    {
        if (!string.IsNullOrWhiteSpace(RouteRequest.Text(plain["phone"]))) return;
        var accountType = RouteRequest.Text(plain["accountType"]);
        if (accountType != WalletAccountTypes.Business)
            throw new LunixiConfigurationException($"{routeName} requires phone for accountType {accountType}.");
        if (string.IsNullOrWhiteSpace(RouteRequest.Text(plain["externalCustomerId"])))
            throw new LunixiConfigurationException($"{routeName} requires externalCustomerId for a BUSINESS end user without phone.");
    }

    /// <summary>
    /// <c>customerContact: { email }</c> pins the address the customer session code goes to. Only <c>email</c> (trimmed, at most
    /// 160 characters, an e-mail address), with <c>externalCustomerId</c> and <c>accountType</c> PERSONAL (the gateway answers
    /// 400 <c>WALLET_VALIDATION</c> otherwise).
    /// </summary>
    private static JsonObject CustomerContact(string routeName, JsonObject plain)
    {
        if (plain["customerContact"] is not JsonObject contact) throw new LunixiConfigurationException($"{routeName}.customerContact must be an object.");
        var fields = RouteRequest.Compact((JsonObject)contact.DeepClone());
        var unknown = fields.Select(property => property.Key).Where(name => !WalletCustomerSessionFormats.CustomerContactFields.Contains(name)).ToArray();
        if (unknown.Length > 0)
            throw new LunixiConfigurationException($"{routeName}.customerContact does not accept {string.Join(", ", unknown)} (only email).");
        var email = RouteRequest.Text(fields["email"])?.Trim() ?? "";
        if (email.Length == 0 || email.Length > WalletCustomerSessionFormats.CustomerContactEmailMaxLength || !WalletCustomerSessionFormats.Email.IsMatch(email))
            throw new LunixiConfigurationException($"{routeName}.customerContact.email must be an e-mail address of at most {WalletCustomerSessionFormats.CustomerContactEmailMaxLength} characters.");
        if (string.IsNullOrWhiteSpace(RouteRequest.Text(plain["externalCustomerId"])))
            throw new LunixiConfigurationException($"{routeName} requires externalCustomerId with customerContact.");
        if (RouteRequest.Text(plain["accountType"]) != WalletAccountTypes.Personal)
            throw new LunixiConfigurationException($"{routeName} takes customerContact only with accountType PERSONAL.");
        return new JsonObject { ["email"] = email };
    }

    private static JsonArray Rows(JsonNode? value, LunixiNestedFields spec, string label)
    {
        if (value is not JsonArray rows || rows.Count == 0) throw new LunixiConfigurationException($"{label} must be a non-empty array.");
        var checkedRows = new JsonArray();
        for (var index = 0; index < rows.Count; index++)
        {
            var rowLabel = $"{label}[{index}]";
            if (rows[index] is not JsonObject row) throw new LunixiConfigurationException($"{rowLabel} must be an object.");
            var plain = RouteRequest.Fields(RouteRequest.Compact((JsonObject)row.DeepClone()), spec.Required, spec.Optional, [], rowLabel);
            if (plain.ContainsKey("amount")) CheckAmount(plain["amount"], rowLabel + ".amount");
            checkedRows.Add(plain);
        }
        return checkedRows;
    }

    /// <summary>Minor units only: a digit string of at most 18 digits, positive and canonical. A number or decimal is refused, never rounded.</summary>
    internal static void CheckAmount(JsonNode? value, string label)
    {
        var text = RouteRequest.Text(value);
        var valid = text is not null && Amount.IsMatch(text);
        if (valid)
        {
            try { Money.Parse(text!, positive: true); }
            catch (LunixiConfigurationException) { valid = false; }
        }
        if (!valid)
            throw new LunixiConfigurationException($"{label} must be minor units as a digit string (for example \"12550\" for 125.50), not a JSON number or a decimal.");
    }
}
