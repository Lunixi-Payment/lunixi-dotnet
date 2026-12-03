namespace Lunixi;

/// <summary>
/// An error of the merchant-vouched wallet customer session (<c>/api/v1/wallet/customer-sessions</c> and the portal calls
/// made with its tokens). <see cref="SessionEnded"/> is true when the session can no longer be used and the customer has to
/// start a new one (<see cref="WalletCustomerSessionsClient.StartAsync"/>); through a <see cref="WalletPortalClient"/> the
/// stored tokens of <see cref="CustomerKey"/> are already deleted then. Raised as is for a 409
/// <c>AUTH_REFRESH_IN_PROGRESS</c> that another process did not finish in time (<see cref="SessionEnded"/> false: retry
/// shortly).
/// </summary>
public class WalletCustomerSessionException : LunixiApiException
{
    /// <summary>True when the session can no longer be used; start a new one.</summary>
    public bool SessionEnded { get; }
    /// <summary>The customer key of the portal client, or null for a direct customer session call.</summary>
    public string? CustomerKey { get; internal set; }

    internal WalletCustomerSessionException(string message, LunixiApiException? error, bool sessionEnded, string? customerKey, int status = 0, string? code = null)
        : base(message, error?.StatusCode ?? status, error?.Code ?? code, error?.RequestId, error?.Response, error?.RetryAfterSeconds, error)
    {
        SessionEnded = sessionEnded;
        CustomerKey = customerKey;
    }
}

/// <summary>
/// 401 <c>AUTH_SESSION_BINDING_MISMATCH</c> (the request was signed by another key or tenant than the one that opened the
/// session) or <c>AUTH_SESSION_BINDING_REQUIRED</c>. The session is not burned (<see cref="WalletCustomerSessionException.SessionEnded"/>
/// false; the stored tokens are kept); the request was made with the wrong key.
/// </summary>
public sealed class WalletCustomerSessionBindingException : WalletCustomerSessionException
{
    internal WalletCustomerSessionBindingException(LunixiApiException error, string? customerKey)
        : base("The wallet customer session is bound to another key; sign with the key that opened it.", error, false, customerKey) { }
}

/// <summary>
/// 401 <c>AUTH_REFRESH_REUSED</c>: a refresh token that was already rotated was sent again. The gateway has revoked the
/// whole session; start a new one.
/// </summary>
public sealed class WalletCustomerRefreshReusedException : WalletCustomerSessionException
{
    internal WalletCustomerRefreshReusedException(LunixiApiException error, string? customerKey)
        : base("The wallet customer refresh token was reused; the session is revoked. Start a new session.", error, true, customerKey) { }
}

/// <summary>
/// The session can no longer be used: expired, revoked, refresh token invalid, re-authentication required, or no session is
/// stored for the customer (<see cref="LunixiApiException.StatusCode"/> 0). Start a new session.
/// </summary>
public sealed class WalletCustomerSessionExpiredException : WalletCustomerSessionException
{
    internal WalletCustomerSessionExpiredException(LunixiApiException? error, string? customerKey, string message = "The wallet customer session has ended; start a new session.")
        : base(message, error, true, customerKey) { }
}

/// <summary>
/// 503 <c>WALLET_CUSTOMER_SESSION_NOT_ISSUED</c>: the code was accepted and consumed but no session was opened. Do not retry
/// the completion; start a new session.
/// </summary>
public sealed class WalletCustomerSessionNotIssuedException : LunixiApiException
{
    /// <summary>The gateway error code.</summary>
    public const string ErrorCode = WalletCustomerSessionErrorCodes.SessionNotIssued;
    internal WalletCustomerSessionNotIssuedException(LunixiApiException error)
        : base("The wallet customer session was not issued; the code is consumed. Start a new session.", error.StatusCode, error.Code, error.RequestId,
            error.Response, error.RetryAfterSeconds, error)
    { }
}

/// <summary>
/// 503 <c>WALLET_CUSTOMER_REVOKE_INCOMPLETE</c>: the revocation was recorded but closing the access did not finish. Send the
/// same <see cref="WalletCustomerSessionsClient.RevokeAsync"/> again (it is idempotent: an already revoked installation
/// answers 200).
/// </summary>
public sealed class WalletCustomerRevokeIncompleteException : LunixiApiException
{
    /// <summary>The gateway error code.</summary>
    public const string ErrorCode = WalletCustomerSessionErrorCodes.RevokeIncomplete;
    internal WalletCustomerRevokeIncompleteException(LunixiApiException error)
        : base("The wallet customer session revoke did not finish; send the same revoke again.", error.StatusCode, error.Code, error.RequestId,
            error.Response, error.RetryAfterSeconds, error)
    { }
}

/// <summary>
/// 502 <c>AUTH_UPSTREAM_ERROR</c> on a customer session route: the auth service answered a code outside the contract (no
/// details are returned). A service error, not a verdict on the request and not an ended session. The SDK never sends the
/// request again by itself (the customer session calls are sent once); do not change it, and send the same call again later
/// if you want to (it may be temporary).
/// </summary>
public sealed class WalletCustomerUpstreamException : LunixiApiException
{
    /// <summary>The gateway error code.</summary>
    public const string ErrorCode = WalletCustomerSessionErrorCodes.UpstreamError;
    internal WalletCustomerUpstreamException(LunixiApiException error)
        : base("The wallet customer session service failed upstream; the request was sent once and not retried.", error.StatusCode, error.Code, error.RequestId,
            error.Response, error.RetryAfterSeconds, error)
    { }
}

/// <summary>Maps gateway errors of the customer session routes and portal calls to the typed exceptions.</summary>
internal static class WalletCustomerSessionErrors
{
    private static readonly HashSet<string> EndedCodes = new(StringComparer.Ordinal)
    {
        WalletCustomerSessionErrorCodes.SessionExpired, WalletCustomerSessionErrorCodes.RefreshInvalid,
        WalletCustomerSessionErrorCodes.CustomerReauthRequired, WalletCustomerSessionErrorCodes.DeviceReverifyRequired,
    };

    /// <summary>
    /// The typed exception of a gateway error, or <paramref name="error"/> unchanged. <paramref name="sessionEnded"/> forces
    /// an ended session (a portal token refused right after a refresh).
    /// </summary>
    internal static Exception Map(Exception error, string? customerKey = null, bool sessionEnded = false)
    {
        switch (error)
        {
            case WalletCustomerSessionException typed:
                typed.CustomerKey ??= customerKey;
                return typed;
            case WalletCustomerSessionNotIssuedException or WalletCustomerRevokeIncompleteException or WalletCustomerUpstreamException:
                return error;
            case LunixiApiException api:
                return api.Code switch
                {
                    WalletCustomerSessionErrorCodes.SessionNotIssued => new WalletCustomerSessionNotIssuedException(api),
                    WalletCustomerSessionErrorCodes.RevokeIncomplete => new WalletCustomerRevokeIncompleteException(api),
                    WalletCustomerSessionErrorCodes.UpstreamError => new WalletCustomerUpstreamException(api),
                    WalletCustomerSessionErrorCodes.SessionBindingMismatch or WalletCustomerSessionErrorCodes.SessionBindingRequired
                        => new WalletCustomerSessionBindingException(api, customerKey),
                    WalletCustomerSessionErrorCodes.RefreshReused => new WalletCustomerRefreshReusedException(api, customerKey),
                    _ when sessionEnded || (api.Code is not null && EndedCodes.Contains(api.Code)) => new WalletCustomerSessionExpiredException(api, customerKey),
                    _ => error,
                };
            default:
                return error;
        }
    }
}
