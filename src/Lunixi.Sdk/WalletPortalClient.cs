using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lunixi;

/// <summary>
/// The wallet portal for one customer: <c>/api/portal/v1/wallet/me/*</c> (and the wallet e-mail change,
/// <c>/api/portal/v1/wallet/auth/email-change*</c>) with the merchant-vouched session stored under
/// <see cref="CustomerKey"/> (<see cref="WalletClient.Portal"/>).
/// <para>
/// Every call sends <c>Authorization: Bearer &lt;accessToken&gt;</c> and the Ed25519 signature of this client's key; the
/// merchant access token is never sent. The access token is refreshed when it expires within
/// <see cref="RefreshSkewSeconds"/> or when the gateway answers 401 <c>AUTH_CUSTOMER_SESSION_INVALID</c> (the request is then
/// sent once more with the new token: it was refused before any work was done).
/// </para>
/// <para>
/// Errors: <see cref="WalletCustomerSessionExpiredException"/> / <see cref="WalletCustomerRefreshReusedException"/>
/// (<see cref="WalletCustomerSessionException.SessionEnded"/>: the stored tokens are deleted; start a new session),
/// <see cref="WalletCustomerSessionBindingException"/> (signed with another key than the one that opened the session),
/// otherwise the gateway's <see cref="LunixiApiException"/>.
/// </para>
/// <para>
/// Request bodies are taken as given and checked against <see cref="WalletPortalRoutes"/>: an unknown field (<c>channel</c>,
/// <c>otpChannel</c> …) or an <c>Idempotency-Key</c> on a route that takes none is refused before sending; nothing is dropped.
/// </para>
/// <para>
/// Money moves in two steps as on the merchant API: <see cref="InitiateW2WAsync"/> / <see cref="PayQrAsync"/> return
/// <c>{ operationId, integrityHash, nonce, otpRequired, stepUpRequired, … }</c>; when a step-up is required,
/// <see cref="StartOperationStepUpAsync"/> sends a code bound to the operation and <see cref="VerifyOperationStepUpAsync"/>
/// returns the single-use <c>trustedActionToken</c> for <see cref="CompleteW2WAsync"/> / <see cref="CompleteQrPayAsync"/>.
/// </para>
/// <para>
/// <see cref="EndUserIp"/> (optional, <see cref="WalletClient.Portal"/> or <see cref="WithEndUserIp"/>): the customer's IP as
/// your server saw it (IPv4 or IPv6), sent on every portal call as <c>X-Lunixi-End-User-Ip</c> — a signal for 3-D Secure and
/// fraud checks, never signed.
/// </para>
/// </summary>
public sealed class WalletPortalClient
{
    /// <summary>The default refresh margin before expiry, in seconds.</summary>
    public const int DefaultRefreshSkewSeconds = 30;
    private const int CustomerKeyMaxLength = 512;
    private readonly LunixiClient client;
    private readonly WalletCustomerTokens tokens;
    private readonly IWalletCustomerTokenStore store;

    internal WalletPortalClient(LunixiClient client, WalletCustomerTokens tokens, string customerKey, IWalletCustomerTokenStore tokenStore, int refreshSkewSeconds,
        string? endUserIp = null)
    {
        if (string.IsNullOrWhiteSpace(customerKey) || customerKey.Length > CustomerKeyMaxLength)
            throw new LunixiConfigurationException($"customerKey must be a non-empty string of at most {CustomerKeyMaxLength} characters.");
        if (tokenStore is null) throw new LunixiConfigurationException("tokenStore must implement IWalletCustomerTokenStore.");
        if (refreshSkewSeconds is < 0 or > 600) throw new LunixiConfigurationException("refreshSkewSeconds must be an integer 0-600.");
        this.client = client; this.tokens = tokens; store = tokenStore;
        CustomerKey = customerKey; RefreshSkewSeconds = refreshSkewSeconds;
        EndUserIp = endUserIp is null ? null : WalletFieldRules.EndUserIp(endUserIp);
    }

    /// <summary>The <c>X-Lunixi-End-User-Ip</c> sent on every call, or null.</summary>
    public string? EndUserIp { get; }

    /// <summary>
    /// The same portal client (same customer, store and refresh margin) that sends <c>X-Lunixi-End-User-Ip</c> on every call;
    /// null sends none. The address is checked here (IPv4 or IPv6).
    /// </summary>
    public WalletPortalClient WithEndUserIp(string? endUserIp) => new(client, tokens, CustomerKey, store, RefreshSkewSeconds, endUserIp);

    /// <summary>The key the session is stored under.</summary>
    public string CustomerKey { get; }
    /// <summary>How long before expiry the access token is refreshed, in seconds.</summary>
    public int RefreshSkewSeconds { get; }

    // ── Session record ─────────────────────────────────────────────────────

    /// <summary>
    /// Stores the answer of <see cref="WalletCustomerSessionsClient.CompleteAsync"/> (or of a refresh you made yourself) for
    /// this customer. Returns the stored record (<see cref="WalletCustomerTokenRecord.ExpiresAt"/> and
    /// <see cref="WalletCustomerTokenRecord.RefreshExpiresAt"/> in epoch seconds).
    /// </summary>
    public Task<WalletCustomerTokenRecord> SaveSessionAsync(JsonElement issued, CancellationToken cancellationToken = default)
        => tokens.SaveAsync(CustomerKey, store, issued, cancellationToken);

    /// <summary>True when a session is stored whose refresh token has not expired.</summary>
    public async Task<bool> HasSessionAsync(CancellationToken cancellationToken = default)
    {
        var record = await store.GetAsync(CustomerKey, cancellationToken).ConfigureAwait(false);
        return record is not null && record.RefreshExpiresAt > tokens.Now;
    }

    /// <summary>
    /// Deletes the stored tokens (your logout). It does not revoke anything at the gateway; revoke this installation's access
    /// with <see cref="WalletCustomerSessionsClient.RevokeAsync"/>.
    /// </summary>
    public async Task ForgetSessionAsync(CancellationToken cancellationToken = default)
        => await store.DeleteAsync(CustomerKey, cancellationToken).ConfigureAwait(false);

    // ── Account ────────────────────────────────────────────────────────────

    /// <summary>Identity, program and wallet provisioning state.</summary>
    public Task<JsonElement> GetMeAsync(CancellationToken cancellationToken = default) => DataAsync("getMe", null, null, null, null, cancellationToken);

    /// <summary>The balances of the customer's accounts.</summary>
    public Task<JsonElement> GetBalancesAsync(CancellationToken cancellationToken = default) => DataAsync("getBalances", null, null, null, null, cancellationToken);

    /// <summary>The customer's wallets.</summary>
    public Task<JsonElement> ListWalletsAsync(CancellationToken cancellationToken = default) => DataAsync("listWallets", null, null, null, null, cancellationToken);

    /// <summary>Limit usage; <paramref name="operationType"/> and <paramref name="currency"/> narrow the answer.</summary>
    public Task<JsonElement> GetLimitsAsync(string? operationType = null, string? currency = null, CancellationToken cancellationToken = default)
        => DataAsync("getLimits", null, WalletInvoker.Filters(("operationType", operationType), ("currency", currency)), null, null, cancellationToken);

    /// <summary>Current and effective KYC level and what each level unlocks.</summary>
    public Task<JsonElement> GetKycLevelAsync(CancellationToken cancellationToken = default) => DataAsync("getKycLevel", null, null, null, null, cancellationToken);

    // ── Operations ─────────────────────────────────────────────────────────

    /// <summary>
    /// The customer's operations; filters <c>operationType</c>, <c>createdFrom</c>, <c>createdTo</c>, <c>search</c>,
    /// <c>statuses</c> (a list or comma-separated text, at most 12), <c>walletAccountId</c>, <c>status</c>, <c>limit</c> (1-100),
    /// <c>cursor</c>.
    /// </summary>
    public async Task<LunixiPage> ListOperationsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => new(await SendAsync("listOperations", null, filters ?? new Dictionary<string, object?>(), null, null, cancellationToken).ConfigureAwait(false));

    /// <summary>Every operation of <see cref="ListOperationsAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateOperationsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListOperationsAsync, filters, cancellationToken);

    /// <summary>One operation.</summary>
    public Task<JsonElement> GetOperationAsync(string operationId, CancellationToken cancellationToken = default)
        => DataAsync("getOperation", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);

    /// <summary>The receipt of one operation.</summary>
    public Task<JsonElement> GetOperationReceiptAsync(string operationId, CancellationToken cancellationToken = default)
        => DataAsync("getOperationReceipt", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);

    // ── Top-up ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Card top-up into one of the customer's accounts: <c>{ creditWalletAccountId, amount, currency, fundingCardId?, returnUrl?,
    /// buyer?, billingAddress?, shippingAddress? }</c>. Render the answer's form or follow its 3-D Secure redirect; the wallet is
    /// credited when the card payment completes. The key is required.
    /// </summary>
    public Task<JsonElement> StartCardTopupAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("startCardTopup", null, null, request, idempotencyKey, cancellationToken);

    /// <summary>One top-up.</summary>
    public Task<JsonElement> GetTopupAsync(string operationId, CancellationToken cancellationToken = default)
        => DataAsync("getTopup", WalletInvoker.Ids(("operationId", operationId)), null, null, null, cancellationToken);

    // ── Wallet-to-wallet transfer ──────────────────────────────────────────

    /// <summary>Quotes a transfer: <c>{ sourceWalletAccountId, amount, currency, easyAddressResolutionId?, destinationWalletNo?, destinationPhone?, paymentPurpose? }</c>.</summary>
    public Task<JsonElement> QuoteW2WAsync(object request, CancellationToken cancellationToken = default)
        => DataAsync("quoteW2W", null, null, request, null, cancellationToken);

    /// <summary>Starts a transfer (the quote fields plus <c>feeQuoteToken?</c> from the quote, <c>scheduleVersionId?</c>, <c>locale?</c>). The key is required.</summary>
    public Task<JsonElement> InitiateW2WAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("initiateW2W", null, null, request, idempotencyKey, cancellationToken);

    /// <summary>Commits a transfer: <c>{ integrityHash, nonce, otpCode?, trustedActionToken? }</c> from <see cref="InitiateW2WAsync"/>. The key is required.</summary>
    public Task<JsonElement> CompleteW2WAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("completeW2W", WalletInvoker.Ids(("operationId", operationId)), null, request, idempotencyKey, cancellationToken);

    // ── Step-up (wallet password + operation code) ─────────────────────────

    /// <summary>
    /// Checks the wallet password and sends a code bound to this operation (its amount and beneficiary): <c>{ password, locale? }</c>.
    /// The key (8-100 of <c>[A-Za-z0-9_-]</c>) is required. Answer: <c>{ requiresOtp, otpPurpose, otpChallengeId, otpExpiresAt,
    /// otpCodeLength, otpResendAvailableAt, destinationMasked }</c>.
    /// </summary>
    public Task<JsonElement> StartOperationStepUpAsync(string operationId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("startOperationStepUp", WalletInvoker.Ids(("operationId", operationId)), null, request, idempotencyKey, cancellationToken);

    /// <summary>
    /// Checks the code: <c>{ challengeId, code }</c> (6-10 digits); answers <c>{ operationId, trustedActionToken, expiresAt }</c>
    /// (the token is single-use and short-lived). The route takes no <c>Idempotency-Key</c>: a key given is refused before sending.
    /// </summary>
    public Task<JsonElement> VerifyOperationStepUpAsync(string operationId, object request, string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => DataAsync("verifyOperationStepUp", WalletInvoker.Ids(("operationId", operationId)), null, request, idempotencyKey, cancellationToken);

    // ── QR payment ─────────────────────────────────────────────────────────

    /// <summary>Pays a scanned QR: <c>{ payload, sourceWalletAccountId, amount?, locale? }</c> (<c>amount</c> only for a static QR). The key is required.</summary>
    public Task<JsonElement> PayQrAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("payQr", null, null, request, idempotencyKey, cancellationToken);

    /// <summary>Commits a QR payment: <c>{ operationId, integrityHash, nonce, otpCode?, trustedActionToken? }</c> from <see cref="PayQrAsync"/>. The key is required.</summary>
    public Task<JsonElement> CompleteQrPayAsync(string qrId, object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("completeQrPay", WalletInvoker.Ids(("qrId", qrId)), null, request, idempotencyKey, cancellationToken);

    // ── Payment code (shown at the till) ───────────────────────────────────

    /// <summary>A new payment code: the plain code is only in this answer; a new code revokes the previous one.</summary>
    public Task<JsonElement> MintPaymentCodeAsync(string currency, CancellationToken cancellationToken = default)
        => DataAsync("mintPaymentCode", null, null, WalletInvoker.Body(("currency", currency)), null, cancellationToken);

    /// <summary>Revokes the current payment code.</summary>
    public Task<JsonElement> RevokePaymentCodeAsync(CancellationToken cancellationToken = default)
        => DataAsync("revokePaymentCode", null, null, null, null, cancellationToken);

    // ── Loyalty, cashback, tier ────────────────────────────────────────────

    /// <summary>The loyalty programs.</summary>
    public Task<JsonElement> ListLoyaltyProgramsAsync(CancellationToken cancellationToken = default)
        => DataAsync("listLoyaltyPrograms", null, null, null, null, cancellationToken);

    /// <summary>The points balance of a program; <paramref name="lotLimit"/> (1-500) limits the lots listed.</summary>
    public Task<JsonElement> GetLoyaltyBalanceAsync(string loyaltyProgramId, int? lotLimit = null, CancellationToken cancellationToken = default)
        => DataAsync("getLoyaltyBalance", null, WalletInvoker.Filters(("loyaltyProgramId", loyaltyProgramId), ("lotLimit", lotLimit)), null, null, cancellationToken);

    /// <summary>The points history of a program; <paramref name="limit"/> 1-200.</summary>
    public Task<JsonElement> GetLoyaltyHistoryAsync(string loyaltyProgramId, int? limit = null, CancellationToken cancellationToken = default)
        => DataAsync("getLoyaltyHistory", null, WalletInvoker.Filters(("loyaltyProgramId", loyaltyProgramId), ("limit", limit)), null, null, cancellationToken);

    /// <summary>Redeems points (digit text) into a wallet account; the key (8-128 characters) is sent in the body as <c>idempotencyKey</c>.</summary>
    public Task<JsonElement> RedeemLoyaltyPointsAsync(string loyaltyProgramId, string walletAccountId, string points, string idempotencyKey,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey))
            throw new LunixiConfigurationException("A stable Idempotency-Key is required for redeemLoyaltyPoints. Reuse the same key when retrying the same operation.");
        return DataAsync("redeemLoyaltyPoints", null, null, WalletInvoker.Body(("loyaltyProgramId", loyaltyProgramId), ("walletAccountId", walletAccountId),
            ("points", points), ("idempotencyKey", idempotencyKey.Trim())), null, cancellationToken);
    }

    /// <summary>The cashback history; <paramref name="limit"/> at least 1.</summary>
    public Task<JsonElement> GetCashbackAsync(int? limit = null, CancellationToken cancellationToken = default)
        => DataAsync("getCashback", null, WalletInvoker.Filters(("limit", limit)), null, null, cancellationToken);

    /// <summary>The customer's tier.</summary>
    public Task<JsonElement> GetTierAsync(CancellationToken cancellationToken = default) => DataAsync("getTier", null, null, null, null, cancellationToken);

    // ── Phone verification (SMS) ───────────────────────────────────────────

    /// <summary>
    /// Sends a code by SMS to the identity's phone: <c>{ locale? }</c> (null sends <c>{}</c>, signed). Answer:
    /// <c>{ phoneVerified: false, challengeId, destinationMasked, deliveryChannel: "SMS", expiresAt, codeLength,
    /// resendAvailableAt }</c>, or <c>{ phoneVerified: true, phoneVerifiedAt }</c> when it is already verified (no code is sent).
    /// 503 <c>AUTH_OTP_CHANNEL_UNAVAILABLE</c> while the SMS channel is off. The optional key is 16-64 of <c>[A-Za-z0-9_-]</c>.
    /// </summary>
    public Task<JsonElement> StartPhoneVerificationAsync(object? request = null, string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => DataAsync("startPhoneVerification", null, null, request ?? new JsonObject(), idempotencyKey, cancellationToken);

    /// <summary>
    /// Checks the code: <c>{ challengeId, code }</c> (4-10 digits); answers <c>{ phoneVerified: true, phoneVerifiedAt }</c>. Only the
    /// session that started it can complete it. The route takes no <c>Idempotency-Key</c>: a key given is refused before sending.
    /// </summary>
    public Task<JsonElement> CompletePhoneVerificationAsync(object request, string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => DataAsync("completePhoneVerification", null, null, request, idempotencyKey, cancellationToken);

    // ── Wallet e-mail change ───────────────────────────────────────────────

    /// <summary>
    /// Starts changing the wallet's e-mail address (the address codes go to): <c>{ newEmail, password, locale? }</c> — the wallet
    /// password is checked and a code goes to the CURRENT address. The key (16-64 of <c>[A-Za-z0-9_-]</c>) is required: a repeated
    /// start with the same key is the same request. Answer: <c>{ changeId, phase: "CURRENT", targetMasked, destinationMasked,
    /// otpChallengeId, otpExpiresAt, otpCodeLength, otpResendAvailableAt, expiresAt, reauthRequired }</c>.
    /// </summary>
    public Task<JsonElement> StartEmailChangeAsync(object request, string idempotencyKey, CancellationToken cancellationToken = default)
        => DataAsync("startEmailChange", null, null, request, idempotencyKey, cancellationToken);

    /// <summary>The change request: <c>changeId</c>, <c>phase</c> (CURRENT, NEW, COMPLETED, CANCELLED, EXPIRED) and the masked addresses.</summary>
    public Task<JsonElement> GetEmailChangeAsync(string changeId, CancellationToken cancellationToken = default)
        => DataAsync("getEmailChange", WalletInvoker.Ids(("changeId", changeId)), null, null, null, cancellationToken);

    /// <summary>Sends the code of the current phase again: <c>{ locale? }</c> (null sends <c>{}</c>, signed).</summary>
    public Task<JsonElement> ResendEmailChangeAsync(string changeId, object? request = null, CancellationToken cancellationToken = default)
        => DataAsync("resendEmailChange", WalletInvoker.Ids(("changeId", changeId)), null, request ?? new JsonObject(), null, cancellationToken);

    /// <summary>The code sent to the current address: <c>{ code, locale? }</c> (6-10 digits); then a code goes to the new address (<c>phase: NEW</c>).</summary>
    public Task<JsonElement> VerifyCurrentEmailChangeAsync(string changeId, object request, CancellationToken cancellationToken = default)
        => DataAsync("verifyCurrentEmailChange", WalletInvoker.Ids(("changeId", changeId)), null, request, null, cancellationToken);

    /// <summary>
    /// The code sent to the new address: <c>{ code, locale? }</c>. On success the answer carries <c>reauthRequired: true</c>: the
    /// platform ends the customer's sessions, so the stored tokens are deleted here and the customer signs in again (codes now go
    /// to the new address).
    /// </summary>
    public async Task<JsonElement> CompleteEmailChangeAsync(string changeId, object request, CancellationToken cancellationToken = default)
    {
        var answer = await DataAsync("completeEmailChange", WalletInvoker.Ids(("changeId", changeId)), null, request, null, cancellationToken)
            .ConfigureAwait(false);
        if (answer.ValueKind == JsonValueKind.Object && answer.TryGetProperty("reauthRequired", out var reauth) && reauth.ValueKind == JsonValueKind.True)
            await store.DeleteAsync(CustomerKey, cancellationToken).ConfigureAwait(false);
        return answer;
    }

    // ── Route invoker ──────────────────────────────────────────────────────

    private async Task<JsonElement> DataAsync(string routeName, IReadOnlyDictionary<string, string?>? ids, IReadOnlyDictionary<string, object?>? query,
        object? body, string? idempotencyKey, CancellationToken cancellationToken)
        => (await SendAsync(routeName, ids, query, body, idempotencyKey, cancellationToken).ConfigureAwait(false)).Data;

    /// <summary>
    /// Sends one route of <see cref="WalletPortalRoutes"/> with the customer's bearer token and the client's signature, checked
    /// before sending. A 401 <c>AUTH_CUSTOMER_SESSION_INVALID</c> (access token expired or rotated elsewhere) refreshes once and
    /// sends again; if the fresh token is refused too, the session was revoked: the record is deleted.
    /// </summary>
    private async Task<LunixiResponse> SendAsync(string routeName, IReadOnlyDictionary<string, string?>? ids, IReadOnlyDictionary<string, object?>? query,
        object? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var route = WalletPortalRoutes.All[routeName];
        WalletPortalRoutes.FieldRules.TryGetValue(routeName, out var rules);
        var filters = query is null ? null : WalletFieldRules.Query(routeName, route, rules, query);
        var path = RouteRequest.FillPath(route, ids) + RouteRequest.Query(filters, route.Query, routeName);
        var payload = Payload(routeName, route, body, rules);
        var key = RouteRequest.Key(route, idempotencyKey, routeName);
        if (key is not null && WalletPortalRoutes.KeyPatterns.TryGetValue(routeName, out var pattern)) WalletFieldRules.Key(routeName, key, pattern);

        var token = await tokens.AccessTokenAsync(CustomerKey, store, RefreshSkewSeconds, cancellationToken).ConfigureAwait(false);
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await client.SendCoreAsync(route.HttpMethod, path, payload, key, true, WalletRoutes.IdempotencyKeyMaxLength, cancellationToken,
                    call: new LunixiCallOptions(Bearer: token, EndUserIp: EndUserIp)).ConfigureAwait(false);
            }
            catch (LunixiApiException error)
            {
                var expired = error.StatusCode == 401 && error.Code == WalletCustomerSessionErrorCodes.CustomerSessionInvalid;
                if (expired && attempt == 0)
                {
                    token = (await tokens.RefreshAsync(CustomerKey, store, token, cancellationToken).ConfigureAwait(false)).AccessToken;
                    continue;
                }
                var mapped = WalletCustomerSessionErrors.Map(error, CustomerKey, expired);
                if (mapped is WalletCustomerSessionException { SessionEnded: true })
                    await store.DeleteAsync(CustomerKey, cancellationToken).ConfigureAwait(false);
                if (ReferenceEquals(mapped, error)) throw;
                throw mapped;
            }
        }
    }

    /// <summary>The checked body of a POST route with body fields (<c>{}</c> when nothing is set); a body for any other route is an error.</summary>
    private static JsonObject? Payload(string routeName, LunixiRoute route, object? body, IReadOnlyDictionary<string, WalletFieldRule>? rules)
    {
        if (route.Method != "POST" || !route.HasBody)
        {
            if (body is not null) throw new LunixiConfigurationException($"{routeName} takes no body.");
            return null;
        }
        var plain = RouteRequest.Fields(RouteRequest.ObjectOf(body, routeName + " body"), route.Required, route.Optional, [], routeName);
        WalletFieldRules.Body(routeName, rules, plain);
        if (WalletPortalRoutes.PassThrough.TryGetValue(routeName, out var objects))
            foreach (var field in objects)
                if (plain[field] is { } value && value is not JsonObject)
                    throw new LunixiConfigurationException($"{routeName}.{field} must be an object.");
        foreach (var field in WalletRoutes.AmountFields)
            if (plain.ContainsKey(field)) WalletInvoker.CheckAmount(plain[field], $"{routeName}.{field}");
        return plain;
    }
}
