using System.Text.Json.Nodes;

namespace Lunixi;

/// <summary>
/// Refund to wallet: <c>POST /api/v1/payments/{id}/refund-to-wallet</c> and the read-only
/// <c>POST /api/v1/payments/{id}/refund-to-wallet/eligibility</c> (permission <c>payment:refund-to-wallet</c>, signed).
/// Source of truth: nest-payment-gateway <c>payments/controllers/refund-to-wallet.controller.ts</c>,
/// <c>payments/dtos/refund-to-wallet.dto.ts</c> and <c>libs/proto/payment/payment-mgmt.proto</c>.
/// </summary>
public static class RefundToWallet
{
    /// <summary>Body members of <see cref="PaymentsClient.RefundToWalletAsync"/> (gateway <c>RefundToWalletDto</c>).</summary>
    public static IReadOnlyList<string> Fields { get; } = Array.AsReadOnly(new[] { "amount", "reason", "programId", "customerId" });
    /// <summary>Body members of <see cref="PaymentsClient.RefundToWalletEligibilityAsync"/> (gateway <c>RefundToWalletEligibilityDto</c>).</summary>
    public static IReadOnlyList<string> EligibilityFields { get; } = Array.AsReadOnly(new[] { "customerId", "programId" });
    /// <summary>A payment paid with the wallet is refunded only in full: a partial refund is answered with this code.</summary>
    public const string WalletPartialRefundUnsupported = "payment.refund.wallet_partial_unsupported";

    /// <summary>
    /// The checked body: only <paramref name="allowed"/> members, <c>amount</c> a positive canonical minor-unit string, every
    /// other member non-empty text. Nothing is sent when a member is refused.
    /// </summary>
    internal static JsonObject Body(object? request, IReadOnlyList<string> allowed, string operation)
    {
        var body = RouteRequest.ObjectOf(request, operation + " request");
        var unknown = body.Select(property => property.Key).Where(name => !allowed.Contains(name)).ToArray();
        if (unknown.Length > 0)
            throw new LunixiConfigurationException(
                $"{operation} does not accept {string.Join(", ", unknown)} (only {string.Join(", ", allowed)}; the gateway rejects unknown fields).");
        foreach (var (name, value) in body)
        {
            var text = RouteRequest.Text(value);
            if (name == "amount")
            {
                var positive = false;
                if (text is not null)
                {
                    try { Validation.Amount(text); positive = true; }
                    catch (LunixiConfigurationException) { }
                    catch (ArgumentException) { }
                }
                if (!positive) throw new LunixiConfigurationException($"{operation}.amount must be a positive canonical minor-unit string.");
                continue;
            }
            if (string.IsNullOrWhiteSpace(text)) throw new LunixiConfigurationException($"{operation}.{name} must be a non-empty string.");
        }
        return body;
    }
}

/// <summary><c>matchStrength</c> of a refund-to-wallet eligibility answer.</summary>
public static class RefundToWalletMatchStrengths
{
    /// <summary>Found by your <c>customerId</c> inside the wallet program.</summary>
    public const string Strong = "STRONG";
    /// <summary>Found only by the phone recorded on the order.</summary>
    public const string Weak = "WEAK";
    /// <summary>No candidate.</summary>
    public const string None = "NONE";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Strong, Weak, None });
}

/// <summary><c>matchedBy</c> of a refund-to-wallet eligibility answer.</summary>
public static class RefundToWalletMatchedBy
{
    /// <summary>Your <c>customerId</c>.</summary>
    public const string CustomerId = "CUSTOMER_ID";
    /// <summary>The phone recorded on the order.</summary>
    public const string Phone = "PHONE";
    /// <summary>No candidate.</summary>
    public const string None = "NONE";
}

/// <summary><c>reason</c> of a refund-to-wallet eligibility answer.</summary>
public static class RefundToWalletEligibilityReasons
{
    /// <summary>A wallet user was found.</summary>
    public const string Matched = "MATCHED";
    /// <summary>No <c>customerId</c> and no phone on the order.</summary>
    public const string NoCandidate = "NO_CANDIDATE";
    /// <summary>No wallet user for the candidate.</summary>
    public const string NotFound = "NOT_FOUND";
    /// <summary>The wallet could not be asked; the refund would go to the card.</summary>
    public const string LookupUnavailable = "LOOKUP_UNAVAILABLE";
    /// <summary>Marketplace / split payments are refunded to the card.</summary>
    public const string MarketplaceExcluded = "MARKETPLACE_EXCLUDED";
    /// <summary>Only a LIVE payment can be refunded to a wallet.</summary>
    public const string WalletRequiresLivePayment = "WALLET_REQUIRES_LIVE_PAYMENT";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Matched, NoCandidate, NotFound, LookupUnavailable, MarketplaceExcluded, WalletRequiresLivePayment });
}
