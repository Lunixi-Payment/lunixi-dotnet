using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lunixi;

/// <summary>
/// Merchant-vouched customer session (<c>/api/v1/wallet/customer-sessions</c>). The end user must have been created with
/// <c>customerContact</c> (otherwise 409 <c>WALLET_CUSTOMER_NOT_ENROLLED</c>). The code goes to that pinned contact over the
/// channel the platform picks (there is no channel parameter); your signature replaces the password on first activation,
/// never the code. The key needs <c>wallet:customer-session:create</c> and <c>wallet:enduser:read</c>; a missing one is always
/// 403 <c>auth.permission.forbidden</c> (body <c>required</c>, <c>missing</c>).
/// <list type="number">
/// <item><see cref="StartAsync"/> sends the code and returns <c>{ challengeId, destinationMasked, deliveryChannel, expiresAt,
/// codeLength, resendAvailableAt, passwordSetupRequired, otpPurpose }</c>. An ACTIVE customer sends <c>password</c> (the wallet
/// password): signing in again, or an end user whose enrollment answered <c>LINKED_EXISTING</c>.</item>
/// <item><see cref="CompleteAsync"/> with the code (and <c>newPassword</c> when <c>passwordSetupRequired</c>) returns the
/// tokens; store them with <see cref="WalletPortalClient.SaveSessionAsync"/>.</item>
/// <item><see cref="RefreshAsync"/> rotates them; a <see cref="WalletPortalClient"/> does it for you, one at a time per
/// customer (a reused refresh token revokes the session).</item>
/// <item><see cref="RevokeAsync"/> ends this installation's access (user deleted, wallet detached, credentials changed) — not
/// on logout.</item>
/// </list>
/// Requests are checked before sending: unknown fields (<c>otpChannel</c>, <c>endUserId</c>, <c>storeDisplayName</c> …) are
/// refused, <c>programId</c> / <c>challengeId</c> are UUIDs, and <c>clientInstanceId</c>, <c>clientLabel</c>, <c>locale</c>,
/// <c>password</c>, <c>newPassword</c>, <c>code</c> and <c>refreshToken</c> follow <see cref="WalletCustomerSessionFormats"/>.
/// <c>endUserIp</c> is sent as <c>X-Lunixi-End-User-Ip</c> (a signal only). All five calls are sent once: no automatic retry
/// after a transport error or a 5xx (a code e-mail must not go out twice, a code or a refresh token must not be burnt), and a
/// 401 is a verdict on the request (wrong password, binding), never answered by sending again. 502 <c>AUTH_UPSTREAM_ERROR</c>
/// is <see cref="WalletCustomerUpstreamException"/>.
/// </summary>
public sealed class WalletCustomerSessionsClient
{
    private readonly WalletInvoker invoker;
    internal WalletCustomerSessionsClient(WalletInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Sends the code to the pinned contact: <c>{ programId, externalCustomerId, clientInstanceId, clientLabel, locale,
    /// password? }</c>. The <c>Idempotency-Key</c> is required.
    /// </summary>
    public Task<JsonElement> StartAsync(object request, string idempotencyKey, string? endUserIp = null, CancellationToken cancellationToken = default)
        => SendAsync("startCustomerSession", request, null, idempotencyKey, endUserIp, cancellationToken);

    /// <summary>
    /// Sends the same challenge's code again: <c>{ programId, externalCustomerId, clientInstanceId, challengeId, locale? }</c>
    /// (<c>resendAvailableAt</c> of the start answer tells when). The key is optional.
    /// </summary>
    public Task<JsonElement> ResendAsync(object request, string? idempotencyKey = null, string? endUserIp = null, CancellationToken cancellationToken = default)
        => SendAsync("resendCustomerSession", request, null, idempotencyKey, endUserIp, cancellationToken);

    /// <summary>
    /// Consumes the code: <c>{ programId, externalCustomerId, clientInstanceId, challengeId, code, newPassword?, locale? }</c>;
    /// answers <c>{ accessToken, refreshToken, sessionId, expiresIn, refreshExpiresAt, … }</c>. The code is consumed on the
    /// first answer. <see cref="WalletCustomerSessionNotIssuedException"/> (503) means no
    /// session was opened; start again. The key is optional.
    /// </summary>
    public Task<JsonElement> CompleteAsync(object request, string? idempotencyKey = null, string? endUserIp = null, CancellationToken cancellationToken = default)
        => SendAsync("completeCustomerSession", request, null, idempotencyKey, endUserIp, cancellationToken);

    /// <summary>
    /// Rotates the tokens; signed with the key that opened the session. Sending a refresh token the gateway already rotated
    /// again revokes the session (<see cref="WalletCustomerRefreshReusedException"/>). Prefer a
    /// <see cref="WalletPortalClient"/>, which serialises refreshes per customer.
    /// </summary>
    public Task<JsonElement> RefreshAsync(string refreshToken, string? endUserIp = null, CancellationToken cancellationToken = default)
        => SendAsync("refreshCustomerSession", new JsonObject { ["refreshToken"] = refreshToken }, null, null, endUserIp, cancellationToken);

    /// <summary>
    /// <c>{ revoked: true }</c>: ends this installation's access with a signed <c>DELETE</c> whose target is the query.
    /// <paramref name="reason"/> is a <see cref="WalletCustomerSessionRevokeReasons"/> value (gateway default
    /// <c>WALLET_DETACHED</c>). Only this installation's device and its sessions are revoked; the wallet link stays.
    /// Idempotent: <see cref="WalletCustomerRevokeIncompleteException"/> (503) means send the same call again.
    /// </summary>
    public Task<JsonElement> RevokeAsync(string programId, string externalCustomerId, string clientInstanceId, string? reason = null,
        string? endUserIp = null, CancellationToken cancellationToken = default)
        => SendAsync("revokeCustomerSession", null,
            WalletInvoker.Filters(("programId", programId), ("externalCustomerId", externalCustomerId), ("clientInstanceId", clientInstanceId), ("reason", reason)),
            null, endUserIp, cancellationToken);

    /// <summary>
    /// A customer session route, sent once (no retry after a transport error or a 5xx: a code e-mail must not go out twice, a
    /// code or a refresh token must not be burnt), without 401 re-authentication, with typed session errors.
    /// </summary>
    private async Task<JsonElement> SendAsync(string routeName, object? body, IReadOnlyDictionary<string, object?>? query, string? idempotencyKey,
        string? endUserIp, CancellationToken cancellationToken)
    {
        var call = new LunixiCallOptions(Reauth: false, EndUserIp: endUserIp is null ? null : WalletFieldRules.EndUserIp(endUserIp));
        try
        {
            return (await invoker.SendAsync(routeName, null, body, query, idempotencyKey, cancellationToken, call, retry: false).ConfigureAwait(false)).Data;
        }
        catch (LunixiApiException error)
        {
            var mapped = WalletCustomerSessionErrors.Map(error);
            if (ReferenceEquals(mapped, error)) throw;
            throw mapped;
        }
    }
}
