using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// The single description of the wallet portal routes the SDK calls (<c>/api/portal/v1/wallet/me/*</c> and the wallet e-mail
/// change <c>/api/portal/v1/wallet/auth/email-change*</c>, the customer's own routes called with a merchant-vouched customer session), the Node SDK's <c>WALLET_PORTAL_ROUTES</c> row for row.
/// <see cref="LunixiRoute.IdempotencyKey"/> here means the SDK requires one: the gateway passes it through on these money
/// routes and the step-up start refuses to run without it. No route takes an end-user id; the OTP channel is never sent.
/// </summary>
public static class WalletPortalRoutes
{
    /// <summary>The portal base path.</summary>
    public const string Base = "/api/portal/v1/wallet";
    /// <summary>The <c>Idempotency-Key</c> of a step-up start (required).</summary>
    public const string ActionKeyPattern = "^[A-Za-z0-9_-]{8,100}$";
    /// <summary>The step-up verification code.</summary>
    public const string ActionCodePattern = "^\\d{6,10}$";
    /// <summary>The optional <c>Idempotency-Key</c> of a phone verification start.</summary>
    public const string PhoneVerificationKeyPattern = "^[A-Za-z0-9_-]{16,64}$";
    /// <summary>The <c>Idempotency-Key</c> of an e-mail change start (required).</summary>
    public const string ContactChangeKeyPattern = "^[A-Za-z0-9_-]{16,64}$";
    /// <summary>The e-mail change codes (current and new address).</summary>
    public const string ContactCodePattern = "^\\d{6,10}$";

    private static readonly Regex ActionKey = new("^[A-Za-z0-9_-]{8,100}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex ActionCode = new("^[0-9]{6,10}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex PhoneKey = new("^[A-Za-z0-9_-]{16,64}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex ContactChangeKey = new("^[A-Za-z0-9_-]{16,64}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex ContactCode = new("^[0-9]{6,10}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex Email = new("^[^\\s@]+@[^\\s@]+\\.[^\\s@]+\\z", RegexOptions.CultureInvariant);
    private static readonly Regex CurrencyCode = new("^[A-Za-z]{3,8}\\z", RegexOptions.CultureInvariant);
    private static readonly Regex Date = new("^[0-9]{4}-[0-9]{2}-[0-9]{2}(T[0-9:.]+(Z|[+-][0-9]{2}:[0-9]{2})?)?\\z", RegexOptions.CultureInvariant);
    private static readonly Regex Status = new("^[A-Z_]{3,24}\\z", RegexOptions.CultureInvariant);

    private static readonly WalletFieldRule UuidRule = new() { Pattern = WalletCustomerSessionFormats.Uuid };
    private static readonly WalletFieldRule CurrencyRule = new() { Pattern = CurrencyCode };
    private static WalletFieldRule Text(int max) => new() { Max = max };
    private static Dictionary<string, WalletFieldRule> Rules(params (string Field, WalletFieldRule Rule)[] rules)
        => rules.ToDictionary(rule => rule.Field, rule => rule.Rule, StringComparer.Ordinal);

    private static readonly Dictionary<string, WalletFieldRule> TransferRules = Rules(
        ("easyAddressResolutionId", UuidRule), ("sourceWalletAccountId", UuidRule),
        ("destinationWalletNo", new() { Pattern = new Regex("^[0-9]{10}\\z", RegexOptions.CultureInvariant) }),
        ("destinationPhone", new() { Pattern = new Regex("^[+0-9 ()-]{8,20}\\z", RegexOptions.CultureInvariant) }),
        ("currency", CurrencyRule), ("paymentPurpose", Text(64)), ("scheduleVersionId", Text(64)),
        ("feeQuoteToken", Text(2048)), ("locale", Text(8)));

    /// <summary>Every route by name, in the Node table's order.</summary>
    public static IReadOnlyDictionary<string, LunixiRoute> All { get; } = Build();

    /// <summary>The per-field checks of the portal routes (body and query), by route name.</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, WalletFieldRule>> FieldRules { get; } =
        new Dictionary<string, IReadOnlyDictionary<string, WalletFieldRule>>(StringComparer.Ordinal)
        {
            ["getLimits"] = Rules(("operationType", new() { Pattern = new Regex("^[A-Za-z0-9_]{1,32}\\z", RegexOptions.CultureInvariant) }), ("currency", CurrencyRule)),
            ["listOperations"] = Rules(
                ("operationType", new() { Pattern = new Regex("^[A-Z0-9_]{3,64}\\z", RegexOptions.CultureInvariant) }),
                ("createdFrom", new() { Pattern = Date }), ("createdTo", new() { Pattern = Date }), ("search", Text(140)),
                ("statuses", new() { List = (12, Status) }), ("walletAccountId", UuidRule), ("status", new() { Pattern = Status }),
                ("limit", new() { Integer = (1, 100) }), ("cursor", Text(512))),
            ["startCardTopup"] = Rules(("creditWalletAccountId", UuidRule), ("currency", CurrencyRule), ("fundingCardId", UuidRule), ("returnUrl", Text(2048))),
            ["quoteW2W"] = TransferRules,
            ["initiateW2W"] = TransferRules,
            ["completeW2W"] = Rules(("integrityHash", Text(128)), ("nonce", Text(64)), ("otpCode", Text(16)), ("trustedActionToken", Text(2048))),
            ["startOperationStepUp"] = Rules(("password", new() { Min = 1, Max = 256 }), ("locale", Text(8))),
            ["verifyOperationStepUp"] = Rules(("challengeId", UuidRule), ("code", new() { Pattern = ActionCode })),
            ["payQr"] = Rules(("payload", Text(2048)), ("sourceWalletAccountId", UuidRule), ("locale", Text(8))),
            ["completeQrPay"] = Rules(("operationId", UuidRule), ("integrityHash", Text(256)), ("nonce", Text(128)), ("otpCode", Text(16)), ("trustedActionToken", Text(2048))),
            ["mintPaymentCode"] = Rules(("currency", CurrencyRule)),
            ["getLoyaltyBalance"] = Rules(("loyaltyProgramId", UuidRule), ("lotLimit", new() { Integer = (1, 500) })),
            ["getLoyaltyHistory"] = Rules(("loyaltyProgramId", UuidRule), ("limit", new() { Integer = (1, 200) })),
            ["redeemLoyaltyPoints"] = Rules(("loyaltyProgramId", UuidRule), ("walletAccountId", UuidRule),
                ("points", new() { Pattern = new Regex("^[0-9]{1,19}\\z", RegexOptions.CultureInvariant) }), ("idempotencyKey", new() { Min = 8, Max = 128 })),
            ["getCashback"] = Rules(("limit", new() { Integer = (1, null) })),
            ["startPhoneVerification"] = Rules(("locale", new() { Pattern = WalletCustomerSessionFormats.Locale })),
            ["completePhoneVerification"] = Rules(("challengeId", UuidRule), ("code", new() { Pattern = WalletCustomerSessionFormats.SessionCode })),
            ["startEmailChange"] = Rules(("newEmail", new() { Max = 160, Pattern = Email }), ("password", new() { Min = 1, Max = 256 }), ("locale", Text(8))),
            ["resendEmailChange"] = Rules(("locale", Text(8))),
            ["verifyCurrentEmailChange"] = Rules(("code", new() { Pattern = ContactCode }), ("locale", Text(8))),
            ["completeEmailChange"] = Rules(("code", new() { Pattern = ContactCode }), ("locale", Text(8))),
        };

    /// <summary>The routes whose <c>Idempotency-Key</c> has its own format.</summary>
    internal static IReadOnlyDictionary<string, Regex> KeyPatterns { get; } = new Dictionary<string, Regex>(StringComparer.Ordinal)
    {
        ["startOperationStepUp"] = ActionKey,
        ["startPhoneVerification"] = PhoneKey,
        ["startEmailChange"] = ContactChangeKey,
    };

    /// <summary>Body objects the gateway validates (sent as given; each must be an object).</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyList<string>> PassThrough { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["startCardTopup"] = ["buyer", "billingAddress", "shippingAddress"],
    };

    private static LunixiRoute Get(string path) => LunixiRoute.Get(Base + path);
    private static LunixiRoute Post(string path) => LunixiRoute.Post(Base + path);

    private static IReadOnlyDictionary<string, LunixiRoute> Build()
    {
        var routes = new OrderedRoutes
        {
            ["getMe"] = Get("/me"),
            ["getBalances"] = Get("/me/balances"),
            ["listWallets"] = Get("/me/wallets"),
            ["getLimits"] = Get("/me/limits").WithQuery("operationType", "currency"),
            ["getKycLevel"] = Get("/me/kyc-level"),

            ["listOperations"] = Get("/me/operations").WithQuery("operationType", "createdFrom", "createdTo", "search", "statuses", "walletAccountId", "status", "limit", "cursor"),
            ["getOperation"] = Get("/me/operations/:operationId"),
            ["getOperationReceipt"] = Get("/me/operations/:operationId/receipt"),

            ["startCardTopup"] = Post("/me/topups/card").Keyed().WithRequired("creditWalletAccountId", "amount", "currency")
                .WithOptional("fundingCardId", "returnUrl", "buyer", "billingAddress", "shippingAddress"),
            ["getTopup"] = Get("/me/topups/:operationId"),

            ["quoteW2W"] = Post("/me/transfers/w2w/quote").WithRequired("sourceWalletAccountId", "amount", "currency")
                .WithOptional("easyAddressResolutionId", "destinationWalletNo", "destinationPhone", "paymentPurpose"),
            ["initiateW2W"] = Post("/me/transfers/w2w").Keyed().WithRequired("sourceWalletAccountId", "amount", "currency")
                .WithOptional("easyAddressResolutionId", "destinationWalletNo", "destinationPhone", "paymentPurpose", "scheduleVersionId", "feeQuoteToken", "locale"),
            ["completeW2W"] = Post("/me/transfers/w2w/:operationId/complete").Keyed().WithRequired("integrityHash", "nonce").WithOptional("otpCode", "trustedActionToken"),

            // Step-up of a money operation: wallet password + a code bound to the operation → a single-use trustedActionToken.
            ["startOperationStepUp"] = Post("/me/operations/:operationId/step-up").Keyed().WithRequired("password").WithOptional("locale"),
            ["verifyOperationStepUp"] = Post("/me/operations/:operationId/step-up/verify").WithRequired("challengeId", "code"),

            // amount only for a static QR; a dynamic QR carries its own.
            ["payQr"] = Post("/me/qr/pay").Keyed().WithRequired("payload", "sourceWalletAccountId").WithOptional("amount", "locale"),
            ["completeQrPay"] = Post("/me/qr/pay/:qrId/complete").Keyed().WithRequired("operationId", "integrityHash", "nonce").WithOptional("otpCode", "trustedActionToken"),

            ["mintPaymentCode"] = Post("/me/payment-code").WithRequired("currency"),
            ["revokePaymentCode"] = LunixiRoute.Delete(Base + "/me/payment-code"),

            ["listLoyaltyPrograms"] = Get("/me/loyalty/programs"),
            ["getLoyaltyBalance"] = Get("/me/loyalty/balance").WithQuery("loyaltyProgramId", "lotLimit").WithRequiredQuery("loyaltyProgramId"),
            ["getLoyaltyHistory"] = Get("/me/loyalty/history").WithQuery("loyaltyProgramId", "limit").WithRequiredQuery("loyaltyProgramId"),
            // The idempotency key travels in the body (idempotencyKey), not as a header.
            ["redeemLoyaltyPoints"] = Post("/me/loyalty/redeem").WithRequired("loyaltyProgramId", "walletAccountId", "points", "idempotencyKey"),
            ["getCashback"] = Get("/me/cashback").WithQuery("limit"),
            ["getTier"] = Get("/me/tier"),

            // Phone verification of the session's identity (always by SMS).
            ["startPhoneVerification"] = Post("/me/phone-verification/start").KeyAccepted().WithOptional("locale"),
            ["completePhoneVerification"] = Post("/me/phone-verification/complete").WithRequired("challengeId", "code"),

            // Wallet e-mail change (the address codes go to): wallet password + a code to the current address, then a code to
            // the new address. Completion answers reauthRequired: true (the platform ends the customer's sessions).
            ["startEmailChange"] = Post("/auth/email-change").Keyed().WithRequired("newEmail", "password").WithOptional("locale"),
            ["getEmailChange"] = Get("/auth/email-change/:changeId"),
            ["resendEmailChange"] = Post("/auth/email-change/:changeId/resend").WithOptional("locale"),
            ["verifyCurrentEmailChange"] = Post("/auth/email-change/:changeId/current").WithRequired("code").WithOptional("locale"),
            ["completeEmailChange"] = Post("/auth/email-change/:changeId/complete").WithRequired("code").WithOptional("locale"),
        };
        return routes.Freeze();
    }
}
