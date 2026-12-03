using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary><c>reason</c> of <see cref="WalletCustomerSessionsClient.RevokeAsync"/>.</summary>
public static class WalletCustomerSessionRevokeReasons
{
    /// <summary><c>USER_DELETED</c></summary>
    public const string UserDeleted = "USER_DELETED";
    /// <summary><c>WALLET_DETACHED</c> (the gateway default).</summary>
    public const string WalletDetached = "WALLET_DETACHED";
    /// <summary><c>CREDENTIALS_CHANGED</c></summary>
    public const string CredentialsChanged = "CREDENTIALS_CHANGED";
    /// <summary>Every revoke reason.</summary>
    public static IReadOnlyList<string> All { get; } = [UserDeleted, WalletDetached, CredentialsChanged];
}

/// <summary><c>deliveryChannel</c> of a customer session start: where the code was sent (information only; the merchant does not choose it).</summary>
public static class WalletCustomerSessionDeliveryChannels
{
    /// <summary><c>EMAIL</c></summary>
    public const string Email = "EMAIL";
    /// <summary><c>SMS</c></summary>
    public const string Sms = "SMS";
    /// <summary>Every delivery channel.</summary>
    public static IReadOnlyList<string> All { get; } = [Email, Sms];
}

/// <summary><c>otpPurpose</c> of a customer session start: <c>MERCHANT_LOGIN</c> is the first activation; <c>LOGIN</c> and <c>DEVICE_VERIFY</c> an active customer signing in again.</summary>
public static class WalletCustomerSessionOtpPurposes
{
    /// <summary><c>MERCHANT_LOGIN</c></summary>
    public const string MerchantLogin = "MERCHANT_LOGIN";
    /// <summary><c>LOGIN</c></summary>
    public const string Login = "LOGIN";
    /// <summary><c>DEVICE_VERIFY</c></summary>
    public const string DeviceVerify = "DEVICE_VERIFY";
    /// <summary>Every OTP purpose.</summary>
    public static IReadOnlyList<string> All { get; } = [MerchantLogin, Login, DeviceVerify];
}

/// <summary><c>enrollment.status</c> of a create-end-user answer that carried <c>customerContact</c>.</summary>
public static class WalletCustomerEnrollmentStatuses
{
    /// <summary><c>CREATED</c></summary>
    public const string Created = "CREATED";
    /// <summary><c>ALREADY_ENROLLED</c></summary>
    public const string AlreadyEnrolled = "ALREADY_ENROLLED";
    /// <summary><c>LINKED_EXISTING</c>: an existing, phone-verified wallet identity was linked; codes go to its own address and start needs the wallet password.</summary>
    public const string LinkedExisting = "LINKED_EXISTING";
    /// <summary>Every enrollment status.</summary>
    public static IReadOnlyList<string> All { get; } = [Created, AlreadyEnrolled, LinkedExisting];
}

/// <summary><c>enrollment.identityStatus</c> of a create-end-user answer.</summary>
public static class WalletCustomerIdentityStatuses
{
    /// <summary><c>PENDING_ACTIVATION</c></summary>
    public const string PendingActivation = "PENDING_ACTIVATION";
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary>Every identity status.</summary>
    public static IReadOnlyList<string> All { get; } = [PendingActivation, Active];
}

/// <summary><c>enrollment.attachStatus</c> of a create-end-user answer.</summary>
public static class WalletCustomerAttachStatuses
{
    /// <summary><c>ATTACHED</c></summary>
    public const string Attached = "ATTACHED";
    /// <summary><c>ALREADY_ATTACHED</c></summary>
    public const string AlreadyAttached = "ALREADY_ATTACHED";
    /// <summary>Every attach status.</summary>
    public static IReadOnlyList<string> All { get; } = [Attached, AlreadyAttached];
}

/// <summary>
/// Error codes of the customer session routes and of the portal calls made with its tokens: only the codes the gateway
/// returns. A missing key permission is always 403 <c>auth.permission.forbidden</c> on these routes, never
/// <c>WALLET_INSUFFICIENT_SCOPE</c>.
/// </summary>
public static class WalletCustomerSessionErrorCodes
{
    /// <summary><c>auth.permission.forbidden</c> (403; body <c>required</c>, <c>missing</c>).</summary>
    public const string PermissionForbidden = "auth.permission.forbidden";
    /// <summary><c>RATE_LIMIT_EXCEEDED</c></summary>
    public const string RateLimitExceeded = "RATE_LIMIT_EXCEEDED";
    /// <summary><c>WALLET_NOT_FOUND</c></summary>
    public const string NotFound = "WALLET_NOT_FOUND";
    /// <summary><c>WALLET_CUSTOMER_CONTACT_PINNED</c></summary>
    public const string ContactPinned = "WALLET_CUSTOMER_CONTACT_PINNED";
    /// <summary><c>WALLET_CUSTOMER_CONTACT_CONFLICT</c></summary>
    public const string ContactConflict = "WALLET_CUSTOMER_CONTACT_CONFLICT";
    /// <summary><c>WALLET_ENDUSER_ATTACH_MISMATCH</c></summary>
    public const string EndUserAttachMismatch = "WALLET_ENDUSER_ATTACH_MISMATCH";
    /// <summary><c>WALLET_CUSTOMER_ATTACH_UNCONFIRMED</c></summary>
    public const string AttachUnconfirmed = "WALLET_CUSTOMER_ATTACH_UNCONFIRMED";
    /// <summary><c>WALLET_CUSTOMER_NOT_ENROLLED</c></summary>
    public const string NotEnrolled = "WALLET_CUSTOMER_NOT_ENROLLED";
    /// <summary><c>WALLET_STATE_INVALID</c></summary>
    public const string StateInvalid = "WALLET_STATE_INVALID";
    /// <summary><c>WALLET_STORE_NAME_UNAVAILABLE</c></summary>
    public const string StoreNameUnavailable = "WALLET_STORE_NAME_UNAVAILABLE";
    /// <summary><c>WALLET_CUSTOMER_SESSION_NOT_ISSUED</c> (<see cref="WalletCustomerSessionNotIssuedException"/>).</summary>
    public const string SessionNotIssued = "WALLET_CUSTOMER_SESSION_NOT_ISSUED";
    /// <summary><c>WALLET_CUSTOMER_REVOKE_INCOMPLETE</c> (<see cref="WalletCustomerRevokeIncompleteException"/>).</summary>
    public const string RevokeIncomplete = "WALLET_CUSTOMER_REVOKE_INCOMPLETE";
    /// <summary><c>AUTH_SESSION_BINDING_MISMATCH</c></summary>
    public const string SessionBindingMismatch = "AUTH_SESSION_BINDING_MISMATCH";
    /// <summary><c>AUTH_SESSION_BINDING_REQUIRED</c></summary>
    public const string SessionBindingRequired = "AUTH_SESSION_BINDING_REQUIRED";
    /// <summary><c>AUTH_REFRESH_REUSED</c></summary>
    public const string RefreshReused = "AUTH_REFRESH_REUSED";
    /// <summary><c>AUTH_REFRESH_INVALID</c></summary>
    public const string RefreshInvalid = "AUTH_REFRESH_INVALID";
    /// <summary><c>AUTH_REFRESH_IN_PROGRESS</c></summary>
    public const string RefreshInProgress = "AUTH_REFRESH_IN_PROGRESS";
    /// <summary><c>AUTH_SESSION_EXPIRED</c></summary>
    public const string SessionExpired = "AUTH_SESSION_EXPIRED";
    /// <summary><c>AUTH_CUSTOMER_SESSION_INVALID</c></summary>
    public const string CustomerSessionInvalid = "AUTH_CUSTOMER_SESSION_INVALID";
    /// <summary><c>AUTH_CUSTOMER_REAUTH_REQUIRED</c></summary>
    public const string CustomerReauthRequired = "AUTH_CUSTOMER_REAUTH_REQUIRED";
    /// <summary><c>AUTH_DEVICE_REVERIFY_REQUIRED</c></summary>
    public const string DeviceReverifyRequired = "AUTH_DEVICE_REVERIFY_REQUIRED";
    /// <summary><c>AUTH_MERCHANT_SESSION_INPUT_INVALID</c></summary>
    public const string MerchantSessionInputInvalid = "AUTH_MERCHANT_SESSION_INPUT_INVALID";
    /// <summary><c>AUTH_MERCHANT_SESSION_UNAVAILABLE</c></summary>
    public const string MerchantSessionUnavailable = "AUTH_MERCHANT_SESSION_UNAVAILABLE";
    /// <summary><c>AUTH_MERCHANT_SESSION_RATE_LIMITED</c></summary>
    public const string MerchantSessionRateLimited = "AUTH_MERCHANT_SESSION_RATE_LIMITED";
    /// <summary><c>AUTH_MERCHANT_SESSION_PASSWORD_NOT_EXPECTED</c></summary>
    public const string MerchantSessionPasswordNotExpected = "AUTH_MERCHANT_SESSION_PASSWORD_NOT_EXPECTED";
    /// <summary><c>AUTH_MERCHANT_REVOKE_REASON_INVALID</c></summary>
    public const string MerchantRevokeReasonInvalid = "AUTH_MERCHANT_REVOKE_REASON_INVALID";
    /// <summary><c>AUTH_CUSTOMER_PHONE_INVALID</c></summary>
    public const string CustomerPhoneInvalid = "AUTH_CUSTOMER_PHONE_INVALID";
    /// <summary><c>AUTH_CUSTOMER_EMAIL_REQUIRED</c></summary>
    public const string CustomerEmailRequired = "AUTH_CUSTOMER_EMAIL_REQUIRED";
    /// <summary><c>AUTH_CUSTOMER_PASSWORD_REQUIRED</c></summary>
    public const string CustomerPasswordRequired = "AUTH_CUSTOMER_PASSWORD_REQUIRED";
    /// <summary><c>AUTH_CUSTOMER_PASSWORD_EXPIRED</c></summary>
    public const string CustomerPasswordExpired = "AUTH_CUSTOMER_PASSWORD_EXPIRED";
    /// <summary><c>AUTH_CUSTOMER_OTP_DESTINATION_NOT_VERIFIED</c></summary>
    public const string CustomerOtpDestinationNotVerified = "AUTH_CUSTOMER_OTP_DESTINATION_NOT_VERIFIED";
    /// <summary><c>AUTH_INVALID_CREDENTIALS</c></summary>
    public const string InvalidCredentials = "AUTH_INVALID_CREDENTIALS";
    /// <summary><c>AUTH_CREDENTIAL_BINDING_MISMATCH</c></summary>
    public const string CredentialBindingMismatch = "AUTH_CREDENTIAL_BINDING_MISMATCH";
    /// <summary><c>AUTH_ACCOUNT_NOT_ACTIVE</c></summary>
    public const string AccountNotActive = "AUTH_ACCOUNT_NOT_ACTIVE";
    /// <summary><c>AUTH_ACCOUNT_LOCKED</c></summary>
    public const string AccountLocked = "AUTH_ACCOUNT_LOCKED";
    /// <summary><c>AUTH_CONTACT_SYNC_PENDING</c></summary>
    public const string ContactSyncPending = "AUTH_CONTACT_SYNC_PENDING";
    /// <summary><c>AUTH_OTP_INVALID</c></summary>
    public const string OtpInvalid = "AUTH_OTP_INVALID";
    /// <summary><c>AUTH_OTP_INVALID_INPUT</c></summary>
    public const string OtpInvalidInput = "AUTH_OTP_INVALID_INPUT";
    /// <summary><c>AUTH_OTP_VERIFY_FAILED</c></summary>
    public const string OtpVerifyFailed = "AUTH_OTP_VERIFY_FAILED";
    /// <summary><c>AUTH_OTP_EXPIRED</c></summary>
    public const string OtpExpired = "AUTH_OTP_EXPIRED";
    /// <summary><c>AUTH_OTP_NOT_PENDING</c></summary>
    public const string OtpNotPending = "AUTH_OTP_NOT_PENDING";
    /// <summary><c>AUTH_OTP_FRESH_START_REQUIRED</c></summary>
    public const string OtpFreshStartRequired = "AUTH_OTP_FRESH_START_REQUIRED";
    /// <summary><c>AUTH_OTP_RESEND_THROTTLED</c></summary>
    public const string OtpResendThrottled = "AUTH_OTP_RESEND_THROTTLED";
    /// <summary><c>AUTH_OTP_ACCOUNT_LOCKED</c></summary>
    public const string OtpAccountLocked = "AUTH_OTP_ACCOUNT_LOCKED";
    /// <summary><c>AUTH_OTP_ACCOUNT_UNAVAILABLE</c></summary>
    public const string OtpAccountUnavailable = "AUTH_OTP_ACCOUNT_UNAVAILABLE";
    /// <summary><c>AUTH_OTP_DEVICE_UNAVAILABLE</c></summary>
    public const string OtpDeviceUnavailable = "AUTH_OTP_DEVICE_UNAVAILABLE";
    /// <summary><c>AUTH_OTP_CHANNEL_UNAVAILABLE</c></summary>
    public const string OtpChannelUnavailable = "AUTH_OTP_CHANNEL_UNAVAILABLE";
    /// <summary><c>AUTH_SERVICE_UNAVAILABLE</c></summary>
    public const string ServiceUnavailable = "AUTH_SERVICE_UNAVAILABLE";
    /// <summary><c>AUTH_INTERNAL_ERROR</c></summary>
    public const string InternalError = "AUTH_INTERNAL_ERROR";
    /// <summary>
    /// <c>AUTH_UPSTREAM_ERROR</c> (502, customer session routes only): the auth service answered a code outside the
    /// contract (<see cref="WalletCustomerUpstreamException"/>). The customer session calls are sent once.
    /// </summary>
    public const string UpstreamError = "AUTH_UPSTREAM_ERROR";
    /// <summary><c>AUTH_CONTACT_CHANGE_IN_PROGRESS</c></summary>
    public const string ContactChangeInProgress = "AUTH_CONTACT_CHANGE_IN_PROGRESS";
    /// <summary><c>AUTH_CUSTOMER_IDENTITY_NOT_FOUND</c></summary>
    public const string CustomerIdentityNotFound = "AUTH_CUSTOMER_IDENTITY_NOT_FOUND";
    /// <summary><c>AUTH_CUSTOMER_PHONE_VERIFICATION_BINDING_INVALID</c></summary>
    public const string PhoneVerificationBindingInvalid = "AUTH_CUSTOMER_PHONE_VERIFICATION_BINDING_INVALID";
    /// <summary><c>AUTH_CUSTOMER_PHONE_VERIFICATION_REJECTED</c></summary>
    public const string PhoneVerificationRejected = "AUTH_CUSTOMER_PHONE_VERIFICATION_REJECTED";
    /// <summary><c>AUTH_CUSTOMER_PHONE_VERIFICATION_UNAVAILABLE</c></summary>
    public const string PhoneVerificationUnavailable = "AUTH_CUSTOMER_PHONE_VERIFICATION_UNAVAILABLE";

    /// <summary>Every code above.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        PermissionForbidden, RateLimitExceeded,
        NotFound, ContactPinned, ContactConflict, EndUserAttachMismatch, AttachUnconfirmed, NotEnrolled, StateInvalid,
        StoreNameUnavailable, SessionNotIssued, RevokeIncomplete,
        SessionBindingMismatch, SessionBindingRequired, RefreshReused, RefreshInvalid, RefreshInProgress, SessionExpired,
        CustomerSessionInvalid, CustomerReauthRequired, DeviceReverifyRequired,
        MerchantSessionInputInvalid, MerchantSessionUnavailable, MerchantSessionRateLimited, MerchantSessionPasswordNotExpected,
        MerchantRevokeReasonInvalid, CustomerPhoneInvalid, CustomerEmailRequired, CustomerPasswordRequired, CustomerPasswordExpired,
        CustomerOtpDestinationNotVerified, InvalidCredentials, CredentialBindingMismatch, AccountNotActive, AccountLocked,
        ContactSyncPending, OtpInvalid, OtpInvalidInput, OtpVerifyFailed, OtpExpired, OtpNotPending, OtpFreshStartRequired,
        OtpResendThrottled, OtpAccountLocked, OtpAccountUnavailable, OtpDeviceUnavailable, OtpChannelUnavailable,
        ServiceUnavailable, InternalError, UpstreamError,
        ContactChangeInProgress, CustomerIdentityNotFound, PhoneVerificationBindingInvalid, PhoneVerificationRejected,
        PhoneVerificationUnavailable,
    ];
}

/// <summary>
/// 422 password policy refusals of <see cref="WalletCustomerSessionsClient.CompleteAsync"/> (<c>newPassword</c>). The code
/// is not consumed: ask for another password and complete again with the same code.
/// </summary>
public static class WalletCustomerPasswordPolicyCodes
{
    /// <summary>Every password policy code.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        "AUTH_CUSTOMER_PASSWORD_TOO_SHORT", "AUTH_CUSTOMER_PASSWORD_TOO_LONG", "AUTH_CUSTOMER_PASSWORD_SEQUENTIAL",
        "AUTH_CUSTOMER_PASSWORD_REPEATED", "AUTH_CUSTOMER_PASSWORD_DATE_PATTERN", "AUTH_CUSTOMER_PASSWORD_CONTAINS_PHONE",
        "AUTH_CUSTOMER_PASSWORD_TOO_COMMON", "AUTH_CUSTOMER_PASSWORD_INVALID", "AUTH_CUSTOMER_PASSWORD_REUSED",
    ];
}

/// <summary>
/// Field formats of the customer session routes (the Node SDK's patterns, as strings), checked before sending. The SDK checks
/// them with end-anchored, ASCII-digit regular expressions; <see cref="ClientLabelPattern"/> is checked by Unicode code point.
/// </summary>
public static class WalletCustomerSessionFormats
{
    /// <summary>The plugin installation id (one per installation, stable); the customer's MERCHANT device is derived from it.</summary>
    public const string ClientInstanceIdPattern = "^[A-Za-z0-9][A-Za-z0-9._:-]{7,127}$";
    /// <summary>
    /// The device name the customer sees ("Mağaza: example.com"): 2-64 characters, starting with a letter or digit, no
    /// <c>&lt; &gt; { } "</c> and no line break (trimmed before the check). It is not a trust source; the shop name in the
    /// message is your registered organization name.
    /// </summary>
    public const string ClientLabelPattern = "^[\\p{L}\\p{N}][^<>{}\"\\r\\n\\u0000-\\u001f\\u007f]{1,63}$";
    /// <summary>The language of the code message.</summary>
    public const string LocalePattern = "^[a-z]{2,3}(-[A-Za-z]{2,4})?$";
    /// <summary>The code the customer received, as text.</summary>
    public const string SessionCodePattern = "^\\d{4,10}$";
    /// <summary>The longest <c>customerContact.email</c>.</summary>
    public const int CustomerContactEmailMaxLength = 160;
    /// <summary>The only field of <c>customerContact</c>.</summary>
    public static IReadOnlyList<string> CustomerContactFields { get; } = ["email"];

    internal static readonly Regex Uuid = new("^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}\\z", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    internal static readonly Regex ClientInstanceId = new("^[A-Za-z0-9][A-Za-z0-9._:-]{7,127}\\z", RegexOptions.CultureInvariant);
    internal static readonly Regex Locale = new("^[a-z]{2,3}(-[A-Za-z]{2,4})?\\z", RegexOptions.CultureInvariant);
    internal static readonly Regex SessionCode = new("^[0-9]{4,10}\\z", RegexOptions.CultureInvariant);
    internal static readonly Regex RefreshToken = new("^at_custr_", RegexOptions.CultureInvariant);
    internal static readonly Regex Email = new("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+\\z", RegexOptions.CultureInvariant);

    /// <summary>The per-field checks of the customer session routes (the gateway DTO rules).</summary>
    internal static IReadOnlyDictionary<string, WalletFieldRule> Rules { get; } = new Dictionary<string, WalletFieldRule>(StringComparer.Ordinal)
    {
        ["programId"] = new() { Pattern = Uuid },
        ["externalCustomerId"] = new() { Trim = true, Min = 1, Max = 128 },
        ["clientInstanceId"] = new() { Pattern = ClientInstanceId },
        ["clientLabel"] = new() { Trim = true, ClientLabel = true },
        ["locale"] = new() { Pattern = Locale },
        ["password"] = new() { Min = 1, Max = 256 },
        ["challengeId"] = new() { Pattern = Uuid },
        ["code"] = new() { Pattern = SessionCode },
        ["newPassword"] = new() { Min = 8, Max = 256 },
        ["refreshToken"] = new() { Pattern = RefreshToken, Max = 200 },
        ["reason"] = new() { OneOf = WalletCustomerSessionRevokeReasons.All },
    };
}
