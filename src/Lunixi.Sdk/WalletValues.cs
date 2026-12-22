using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary><c>accountType</c> of a wallet end user.</summary>
public static class WalletAccountTypes
{
    /// <summary><c>PERSONAL</c></summary>
    public const string Personal = "PERSONAL";
    /// <summary><c>BUSINESS</c></summary>
    public const string Business = "BUSINESS";
    /// <summary>Every account type.</summary>
    public static IReadOnlyList<string> All { get; } = [Personal, Business];
}

/// <summary>Movements a fee can be defined for: <c>operationType</c> of <c>Fees.QuoteAsync</c> (15). Card spending (<c>CARD_AUTH</c>) is charged on the authorisation.</summary>
public static class WalletFeeOperationTypes
{
    /// <summary><c>W2W_TRANSFER</c></summary>
    public const string W2WTransfer = "W2W_TRANSFER";
    /// <summary><c>W2IBAN_WITHDRAW</c></summary>
    public const string W2IbanWithdraw = "W2IBAN_WITHDRAW";
    /// <summary><c>WITHDRAW_BANK</c></summary>
    public const string WithdrawBank = "WITHDRAW_BANK";
    /// <summary><c>TOPUP_CARD</c></summary>
    public const string TopupCard = "TOPUP_CARD";
    /// <summary><c>TOPUP_AGENT</c></summary>
    public const string TopupAgent = "TOPUP_AGENT";
    /// <summary><c>PAYMENT_BUY</c></summary>
    public const string PaymentBuy = "PAYMENT_BUY";
    /// <summary><c>BILL_PAY</c></summary>
    public const string BillPay = "BILL_PAY";
    /// <summary><c>CASHOUT_ATM</c></summary>
    public const string CashoutAtm = "CASHOUT_ATM";
    /// <summary><c>CASHOUT_QR</c></summary>
    public const string CashoutQr = "CASHOUT_QR";
    /// <summary><c>TOPUP_TRANSFER</c></summary>
    public const string TopupTransfer = "TOPUP_TRANSFER";
    /// <summary><c>BULK_PAYOUT_WALLET</c></summary>
    public const string BulkPayoutWallet = "BULK_PAYOUT_WALLET";
    /// <summary><c>BULK_PAYOUT_IBAN</c></summary>
    public const string BulkPayoutIban = "BULK_PAYOUT_IBAN";
    /// <summary><c>CRYPTO_SWAP</c></summary>
    public const string CryptoSwap = "CRYPTO_SWAP";
    /// <summary><c>CRYPTO_TRANSFER</c></summary>
    public const string CryptoTransfer = "CRYPTO_TRANSFER";
    /// <summary><c>CARD_AUTH</c></summary>
    public const string CardAuth = "CARD_AUTH";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [W2WTransfer, W2IbanWithdraw, WithdrawBank, TopupCard, TopupAgent, PaymentBuy, BillPay, CashoutAtm, CashoutQr, TopupTransfer, BulkPayoutWallet, BulkPayoutIban, CryptoSwap, CryptoTransfer, CardAuth];
}

/// <summary><c>operationType</c> of an operation.</summary>
public static class WalletOperationTypes
{
    /// <summary><c>W2W_TRANSFER</c></summary>
    public const string W2WTransfer = "W2W_TRANSFER";
    /// <summary><c>W2IBAN_WITHDRAW</c></summary>
    public const string W2IbanWithdraw = "W2IBAN_WITHDRAW";
    /// <summary><c>WITHDRAW_BANK</c></summary>
    public const string WithdrawBank = "WITHDRAW_BANK";
    /// <summary><c>TOPUP_CARD</c></summary>
    public const string TopupCard = "TOPUP_CARD";
    /// <summary><c>TOPUP_TRANSFER</c></summary>
    public const string TopupTransfer = "TOPUP_TRANSFER";
    /// <summary><c>TOPUP_AGENT</c></summary>
    public const string TopupAgent = "TOPUP_AGENT";
    /// <summary><c>TOPUP_REFUND</c></summary>
    public const string TopupRefund = "TOPUP_REFUND";
    /// <summary><c>PAYMENT_BUY</c></summary>
    public const string PaymentBuy = "PAYMENT_BUY";
    /// <summary><c>REFUND_CREDIT</c></summary>
    public const string RefundCredit = "REFUND_CREDIT";
    /// <summary><c>CASHOUT_ATM</c></summary>
    public const string CashoutAtm = "CASHOUT_ATM";
    /// <summary><c>CASHOUT_QR</c></summary>
    public const string CashoutQr = "CASHOUT_QR";
    /// <summary><c>BILL_PAY</c></summary>
    public const string BillPay = "BILL_PAY";
    /// <summary><c>CRYPTO_SWAP</c></summary>
    public const string CryptoSwap = "CRYPTO_SWAP";
    /// <summary><c>CARD_AUTH</c></summary>
    public const string CardAuth = "CARD_AUTH";
    /// <summary><c>FEE_GOODWILL_CREDIT</c></summary>
    public const string FeeGoodwillCredit = "FEE_GOODWILL_CREDIT";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [W2WTransfer, W2IbanWithdraw, WithdrawBank, TopupCard, TopupTransfer, TopupAgent, TopupRefund, PaymentBuy, RefundCredit, CashoutAtm, CashoutQr, BillPay, CryptoSwap, CardAuth, FeeGoodwillCredit];
}

/// <summary><c>resultKind</c> of a fee quote and <c>feeResultKind</c> of an operation.</summary>
public static class WalletFeeResultKinds
{
    /// <summary><c>NO_TARIFF</c></summary>
    public const string NoTariff = "NO_TARIFF";
    /// <summary><c>TARIFF</c></summary>
    public const string Tariff = "TARIFF";
    /// <summary><c>OWN_FEE</c></summary>
    public const string OwnFee = "OWN_FEE";
    /// <summary><c>DISCOUNT</c></summary>
    public const string Discount = "DISCOUNT";
    /// <summary><c>FREE</c></summary>
    public const string Free = "FREE";
    /// <summary><c>ALLOWANCE</c></summary>
    public const string Allowance = "ALLOWANCE";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [NoTariff, Tariff, OwnFee, Discount, Free, Allowance];
}

/// <summary><c>feeReason</c> the customer portal returns (no internal rule key).</summary>
public static class WalletFeeReasons
{
    /// <summary><c>NO_FEE</c></summary>
    public const string NoFee = "NO_FEE";
    /// <summary><c>TARIFF</c></summary>
    public const string Tariff = "TARIFF";
    /// <summary><c>OWN_FEE</c></summary>
    public const string OwnFee = "OWN_FEE";
    /// <summary><c>DISCOUNT</c></summary>
    public const string Discount = "DISCOUNT";
    /// <summary><c>FREE</c></summary>
    public const string Free = "FREE";
    /// <summary><c>ALLOWANCE</c></summary>
    public const string Allowance = "ALLOWANCE";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [NoFee, Tariff, OwnFee, Discount, Free, Allowance];
}

/// <summary><c>rail</c> of a fee quote (IBAN transfer / bank withdrawal).</summary>
public static class WalletFeeRails
{
    /// <summary><c>FAST</c></summary>
    public const string Fast = "FAST";
    /// <summary><c>EFT</c></summary>
    public const string Eft = "EFT";
    /// <summary><c>HAVALE</c></summary>
    public const string Havale = "HAVALE";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Fast, Eft, Havale];
}

/// <summary><c>recipientType</c> of a fee quote (wallet-to-wallet transfer).</summary>
public static class WalletFeeRecipientTypes
{
    /// <summary><c>PERSONAL</c></summary>
    public const string Personal = "PERSONAL";
    /// <summary><c>BUSINESS</c></summary>
    public const string Business = "BUSINESS";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Personal, Business];
}

/// <summary><c>spendRegion</c> of a card spending (<c>CARD_AUTH</c>) fee quote.</summary>
public static class WalletFeeSpendRegions
{
    /// <summary><c>DOMESTIC</c></summary>
    public const string Domestic = "DOMESTIC";
    /// <summary><c>INTERNATIONAL</c></summary>
    public const string International = "INTERNATIONAL";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Domestic, International];
}

/// <summary><c>cardEntryMode</c> of a card spending (<c>CARD_AUTH</c>) fee quote: how the card was used.</summary>
public static class WalletFeeCardEntryModes
{
    /// <summary><c>CONTACTLESS</c></summary>
    public const string Contactless = "CONTACTLESS";
    /// <summary><c>CHIP</c></summary>
    public const string Chip = "CHIP";
    /// <summary><c>ECOMMERCE</c></summary>
    public const string Ecommerce = "ECOMMERCE";
    /// <summary><c>OTHER</c></summary>
    public const string Other = "OTHER";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Contactless, Chip, Ecommerce, Other];
}

/// <summary><c>clamp</c> of a fee quote: raised to the minimum or cut to the maximum.</summary>
public static class WalletFeeClamps
{
    /// <summary><c>MIN</c></summary>
    public const string Min = "MIN";
    /// <summary><c>MAX</c></summary>
    public const string Max = "MAX";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Min, Max];
}

/// <summary>Unit of a free allowance: movements or a minor-unit amount.</summary>
public static class WalletFeeAllowanceUnits
{
    /// <summary><c>COUNT</c></summary>
    public const string Count = "COUNT";
    /// <summary><c>AMOUNT</c></summary>
    public const string Amount = "AMOUNT";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Count, Amount];
}

/// <summary>Period of a free allowance.</summary>
public static class WalletFeeAllowancePeriods
{
    /// <summary><c>DAY</c></summary>
    public const string Day = "DAY";
    /// <summary><c>WEEK</c></summary>
    public const string Week = "WEEK";
    /// <summary><c>MONTH</c></summary>
    public const string Month = "MONTH";
    /// <summary><c>YEAR</c></summary>
    public const string Year = "YEAR";
    /// <summary><c>LIFETIME</c></summary>
    public const string Lifetime = "LIFETIME";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Day, Week, Month, Year, Lifetime];
}

/// <summary><c>initiationChannel</c> of an operation: where it was started (set by the gateway).</summary>
public static class WalletInitiationChannels
{
    /// <summary><c>APP</c></summary>
    public const string App = "APP";
    /// <summary><c>API</c></summary>
    public const string Api = "API";
    /// <summary><c>PANEL</c></summary>
    public const string Panel = "PANEL";
    /// <summary><c>QR_MERCHANT</c></summary>
    public const string QrMerchant = "QR_MERCHANT";
    /// <summary><c>QR_P2P</c></summary>
    public const string QrP2P = "QR_P2P";
    /// <summary><c>TERMINAL</c></summary>
    public const string Terminal = "TERMINAL";
    /// <summary><c>CPM</c></summary>
    public const string Cpm = "CPM";
    /// <summary><c>INVOICE</c></summary>
    public const string Invoice = "INVOICE";
    /// <summary><c>AGENT</c></summary>
    public const string Agent = "AGENT";
    /// <summary><c>ATM</c></summary>
    public const string Atm = "ATM";
    /// <summary><c>CARD_NETWORK</c></summary>
    public const string CardNetwork = "CARD_NETWORK";
    /// <summary><c>BANK_INBOUND</c></summary>
    public const string BankInbound = "BANK_INBOUND";
    /// <summary><c>BULK</c></summary>
    public const string Bulk = "BULK";
    /// <summary><c>SYSTEM</c></summary>
    public const string System = "SYSTEM";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [App, Api, Panel, QrMerchant, QrP2P, Terminal, Cpm, Invoice, Agent, Atm, CardNetwork, BankInbound, Bulk, System];
}

/// <summary>
/// <c>feeStatus</c> of a card spend (portal card movements): <c>NONE</c> no fee; <c>RESERVED</c> the authorisation is open,
/// the reserved fee is shown; <c>CHARGED</c> the spend cleared, the fee taken is shown; <c>RETURNED</c> declined, reversed
/// or expired: the reserved fee is shown and <c>totalCharge</c> is "0".
/// </summary>
public static class WalletCardFeeStatuses
{
    /// <summary><c>NONE</c></summary>
    public const string None = "NONE";
    /// <summary><c>RESERVED</c></summary>
    public const string Reserved = "RESERVED";
    /// <summary><c>CHARGED</c></summary>
    public const string Charged = "CHARGED";
    /// <summary><c>RETURNED</c></summary>
    public const string Returned = "RETURNED";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [None, Reserved, Charged, Returned];
}

/// <summary><c>unit</c> of a wallet basket item (how <c>quantity</c> is counted); the gateway default is <c>PIECE</c>.</summary>
public static class WalletBasketUnits
{
    /// <summary><c>PIECE</c></summary>
    public const string Piece = "PIECE";
    /// <summary><c>KG</c></summary>
    public const string Kg = "KG";
    /// <summary><c>G</c></summary>
    public const string G = "G";
    /// <summary><c>L</c></summary>
    public const string L = "L";
    /// <summary><c>ML</c></summary>
    public const string Ml = "ML";
    /// <summary><c>M</c></summary>
    public const string M = "M";
    /// <summary><c>HOUR</c></summary>
    public const string Hour = "HOUR";
    /// <summary><c>DAY</c></summary>
    public const string Day = "DAY";
    /// <summary><c>MONTH</c></summary>
    public const string Month = "MONTH";
    /// <summary><c>SERVICE</c></summary>
    public const string Service = "SERVICE";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = [Piece, Kg, G, L, Ml, M, Hour, Day, Month, Service];
}

/// <summary>400 basket errors of the wallet payment, collect and QR routes; nothing is booked.</summary>
public static class WalletBasketErrorCodes
{
    /// <summary><c>basketItems</c> is missing (payment request, collect, merchant dynamic QR).</summary>
    public const string Required = "WALLET_BASKET_REQUIRED";
    /// <summary>An item or <c>orderDescription</c> is not valid, or a basket was sent where none is taken.</summary>
    public const string Invalid = "WALLET_BASKET_INVALID";
    /// <summary>The item prices do not add up to <c>amount</c>.</summary>
    public const string TotalMismatch = "WALLET_BASKET_TOTAL_MISMATCH";
    /// <summary>More than 200 items, or a basket larger than 128 KB.</summary>
    public const string TooLarge = "WALLET_BASKET_TOO_LARGE";
}

/// <summary>
/// A wallet basket item: the card basket item fields plus the optional wallet fields. <c>price</c> is the line total in
/// minor units and the prices add up to <c>amount</c>; with <c>unitPrice</c>, <c>price</c> = <c>unitPrice</c> ×
/// <c>quantity</c> − <c>discountAmount</c>.
/// </summary>
public static class WalletBasketItemFields
{
    /// <summary>Fields every item needs.</summary>
    public static IReadOnlyList<string> Required { get; } = ["id", "name", "price", "category1", "itemType"];
    /// <summary>Fields an item may carry.</summary>
    public static IReadOnlyList<string> Optional { get; } =
        ["category2", "productCategory", "quantity", "unit", "unitPrice", "discountAmount", "vatRate", "vatAmount", "sku", "barcode", "description", "imageUrl", "productUrl"];
    /// <summary>Item fields that carry a minor-unit amount string (<c>"0"</c> allowed).</summary>
    public static IReadOnlyList<string> AmountFields { get; } = ["price", "unitPrice", "discountAmount", "vatAmount"];
    /// <summary>Basket fields of a payment / operation detail (<c>operation</c>); all <c>null</c> without a basket.</summary>
    public static IReadOnlyList<string> DetailFields { get; } = ["basketItems", "orderDescription", "basketItemCount", "basketDigest"];
    /// <summary>The most items a basket takes.</summary>
    public const int MaxItems = 200;
    /// <summary>The longest <c>orderDescription</c>, in characters.</summary>
    public const int OrderDescriptionMaxLength = 140;
    /// <summary><c>quantity</c>: a decimal string with at most 3 fraction digits, greater than 0.</summary>
    public const string QuantityPattern = @"^(0|[1-9][0-9]{0,6})(\.[0-9]{1,3})?$";
    /// <summary><c>vatRate</c>: a percentage string between 0 and 100, at most 2 fraction digits.</summary>
    public const string VatRatePattern = @"^(0|[1-9][0-9]?|100)(\.[0-9]{1,2})?$";
}

/// <summary>
/// A fee refund credit (<c>operationType</c> <c>FEE_GOODWILL_CREDIT</c>) carries <c>paymentPurpose</c>
/// <c>FEE_REFUND:&lt;movement&gt;</c> and <c>destinationRef</c> = the record the fee was taken on.
/// </summary>
public static class WalletFeeRefund
{
    /// <summary>The <c>paymentPurpose</c> prefix.</summary>
    public const string PurposePrefix = "FEE_REFUND:";

    private static readonly Regex Movement = new("^[A-Z0-9_]{1,48}\\z", RegexOptions.CultureInvariant);

    /// <summary><c>FEE_REFUND:CASHOUT_ATM</c> gives <c>CASHOUT_ATM</c>; <c>null</c> for any other purpose.</summary>
    public static string? MovementOf(string? paymentPurpose)
    {
        var value = (paymentPurpose ?? string.Empty).Trim();
        if (!value.StartsWith(PurposePrefix, StringComparison.Ordinal)) return null;
        var movement = value[PurposePrefix.Length..];
        return Movement.IsMatch(movement) ? movement : null;
    }
}

/// <summary>Fee related error codes of the wallet routes.</summary>
public static class WalletFeeErrorCodes
{
    /// <summary>400; with a <c>quote expired: … re-quote required</c> message the fee changed since the quote.</summary>
    public const string Validation = "WALLET_VALIDATION";
    /// <summary>400: the <c>feeQuoteToken</c> sent back was altered or is not readable. Quote again.</summary>
    public const string QuoteInvalid = "WALLET_INTEGRITY_INVALID";
    /// <summary>422: a bulk payout with fees whose balance does not cover amounts + fees + taxes.</summary>
    public const string BulkInsufficientFunds = "WALLET_BULK_INSUFFICIENT_FUNDS";
    /// <summary>
    /// 422: a card top-up whose fee + tax is not less than the amount, so nothing would reach the wallet. The card is
    /// not charged; ask for a higher amount (the fee quote flags it with <c>amountTooLow</c>).
    /// </summary>
    public const string TopupAmountTooLow = "WALLET_TOPUP_AMOUNT_TOO_LOW";
    /// <summary>The customer's free allowance was used up by another operation.</summary>
    public const string AllowanceExhausted = "WALLET_FEE_ALLOWANCE_EXHAUSTED";
    /// <summary>
    /// <c>details</c> of 422 <see cref="BulkInsufficientFunds"/> (<see cref="LunixiApiException.Response"/>): minor-unit
    /// amounts in the batch currency; <c>requiredMinor</c> = amounts + fees + taxes, <c>shortfallMinor</c> = what is missing.
    /// </summary>
    public static IReadOnlyList<string> BulkInsufficientFundsDetailFields { get; } =
        ["requiredMinor", "availableMinor", "shortfallMinor", "amountMinor", "feeTotalMinor", "taxTotalMinor", "currency"];

    private static readonly Regex RequoteMessage = new("quote expired:.*re-quote required", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>
    /// True when an <c>Initiate…</c> call was refused because the fee shown to the customer is no longer the fee that would
    /// be charged (the fee changed, the <c>feeQuoteToken</c> expired after 10 minutes, or it belongs to another request).
    /// Quote again, show the new fee and ask the customer to confirm again; do not retry silently.
    /// </summary>
    /// <param name="code"><see cref="LunixiApiException.Code"/>.</param>
    /// <param name="message">The gateway's <c>message</c> (<see cref="LunixiApiException.Response"/>).</param>
    public static bool IsRequoteRequired(string? code, string? message)
        => code == QuoteInvalid || (code == Validation && message is not null && RequoteMessage.IsMatch(message));

    /// <summary>The same check on a refused call: reads <c>message</c> from <see cref="LunixiApiException.Response"/>.</summary>
    public static bool IsRequoteRequired(LunixiApiException error)
    {
        ArgumentNullException.ThrowIfNull(error);
        string? message = null;
        if (error.Response is { ValueKind: JsonValueKind.Object } response
            && response.TryGetProperty("message", out var value) && value.ValueKind == JsonValueKind.String)
        {
            message = value.GetString();
        }
        return IsRequoteRequired(error.Code, message);
    }
}

/// <summary><c>status</c> of a wallet end user.</summary>
public static class WalletEndUserStatuses
{
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary><c>FROZEN</c></summary>
    public const string Frozen = "FROZEN";
    /// <summary><c>CLOSED</c></summary>
    public const string Closed = "CLOSED";
    /// <summary>Every end-user status.</summary>
    public static IReadOnlyList<string> All { get; } = [Active, Frozen, Closed];
}

/// <summary><c>kycLevel</c> of a wallet end user.</summary>
public static class WalletKycLevels
{
    /// <summary><c>NONE</c></summary>
    public const string None = "NONE";
    /// <summary><c>LOW</c></summary>
    public const string Low = "LOW";
    /// <summary><c>SUBSTANTIAL</c></summary>
    public const string Substantial = "SUBSTANTIAL";
    /// <summary><c>HIGH</c></summary>
    public const string High = "HIGH";
    /// <summary>Every KYC level, lowest first.</summary>
    public static IReadOnlyList<string> All { get; } = [None, Low, Substantial, High];
}

/// <summary><c>otpChannel</c> of a two-step wallet operation.</summary>
public static class WalletOtpChannels
{
    /// <summary><c>EMAIL</c></summary>
    public const string Email = "EMAIL";
    /// <summary><c>SMS</c></summary>
    public const string Sms = "SMS";
    /// <summary><c>PUSH</c></summary>
    public const string Push = "PUSH";
    /// <summary>Every OTP channel.</summary>
    public static IReadOnlyList<string> All { get; } = [Email, Sms, Push];
}

/// <summary><c>qrType</c> of a wallet QR code. Static codes carry no amount; dynamic ones require it.</summary>
public static class WalletQrTypes
{
    /// <summary><c>P2P_STATIC</c></summary>
    public const string P2PStatic = "P2P_STATIC";
    /// <summary><c>P2P_DYNAMIC</c></summary>
    public const string P2PDynamic = "P2P_DYNAMIC";
    /// <summary><c>MERCHANT_STATIC</c></summary>
    public const string MerchantStatic = "MERCHANT_STATIC";
    /// <summary><c>MERCHANT_DYNAMIC</c></summary>
    public const string MerchantDynamic = "MERCHANT_DYNAMIC";
    /// <summary>Every QR type.</summary>
    public static IReadOnlyList<string> All { get; } = [P2PStatic, P2PDynamic, MerchantStatic, MerchantDynamic];
}

/// <summary>Image format of <see cref="WalletQrClient.ImageAsync"/>.</summary>
public static class WalletQrImageFormats
{
    /// <summary><c>svg</c> (the default).</summary>
    public const string Svg = "svg";
    /// <summary><c>png</c></summary>
    public const string Png = "png";
    /// <summary>Every image format.</summary>
    public static IReadOnlyList<string> All { get; } = [Svg, Png];
}

/// <summary><c>targetType</c> of a bulk payout item.</summary>
public static class WalletBulkTargetTypes
{
    /// <summary><c>WALLET</c>: <c>targetRef</c> is a wallet number.</summary>
    public const string Wallet = "WALLET";
    /// <summary><c>IBAN</c>: <c>targetRef</c> is an IBAN.</summary>
    public const string Iban = "IBAN";
    /// <summary>Every target type.</summary>
    public static IReadOnlyList<string> All { get; } = [Wallet, Iban];
}

/// <summary><c>status</c> of a corporate account.</summary>
public static class WalletCorporateAccountStatuses
{
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary><c>ARCHIVED</c></summary>
    public const string Archived = "ARCHIVED";
    /// <summary>Every corporate account status.</summary>
    public static IReadOnlyList<string> All { get; } = [Active, Archived];
}

/// <summary>The fields of a nested row or item list the gateway validates element by element.</summary>
/// <param name="Field">The body field holding the list.</param>
/// <param name="Required">Fields each element needs.</param>
/// <param name="Optional">Other fields an element may carry.</param>
public sealed record LunixiNestedFields(string Field, IReadOnlyList<string> Required, IReadOnlyList<string> Optional);

/// <summary>
/// The single description of every wallet route the SDK calls (<c>/api/v1/wallet/*</c>): method, path template, whether the
/// gateway requires an <c>Idempotency-Key</c>, and the body and query fields the gateway DTO accepts (it runs with
/// <c>forbidNonWhitelisted</c>, so an unknown body field would be a 400). <see cref="WalletClient"/> checks every call against
/// it before sending. The table is the Node SDK's <c>WALLET_ROUTES</c>, row for row, and the shared catalog's group of the
/// same name.
/// </summary>
public static class WalletRoutes
{
    /// <summary>Minor units as a digit string: <c>"12550"</c> is 125.50 TRY. Never a JSON number.</summary>
    public const string AmountPattern = @"^\d{1,18}$";
    /// <summary>Longest <c>Idempotency-Key</c> the wallet routes accept.</summary>
    public const int IdempotencyKeyMaxLength = 128;
    /// <summary>Body fields that carry a minor-unit amount string.</summary>
    public static IReadOnlyList<string> AmountFields { get; } = ["amount"];

    private const string Base = "/api/v1/wallet";
    private static readonly string[] Page = ["limit", "cursor"];
    private static readonly string[] IbanRequired = ["endUserId", "sourceWalletAccountId", "beneficiaryName", "iban", "amount", "currency"];
    private static readonly string[] IbanInitiateOptional = ["bankCode", "paymentPurpose", "scheduleVersionId", "feeQuoteToken", "otpDestination", "otpChannel", "locale"];
    private static readonly string[] CompleteRequired = ["endUserId", "operationId", "integrityHash", "nonce"];
    private static readonly string[] CompleteOptional = ["otpCode", "trustedActionToken"];

    /// <summary>Nested list rules by route name.</summary>
    public static IReadOnlyDictionary<string, LunixiNestedFields> NestedFields { get; } = new Dictionary<string, LunixiNestedFields>(StringComparer.Ordinal)
    {
        ["importCorporateEmployees"] = new("rows", ["phone"], ["displayName", "externalCustomerId", "kycRef"]),
        ["offboardCorporateEmployees"] = new("rows", [], ["endUserId", "externalCustomerId"]),
        ["createBulkPayout"] = new("items", ["targetType", "targetRef", "amount"], ["beneficiaryName"]),
    };

    /// <summary>Every route by name, in the Node table's order.</summary>
    public static IReadOnlyDictionary<string, LunixiRoute> All { get; } = Build();

    /// <summary>The per-field checks of the routes that carry them (the customer session routes).</summary>
    internal static IReadOnlyDictionary<string, IReadOnlyDictionary<string, WalletFieldRule>> FieldRules { get; } =
        new Dictionary<string, IReadOnlyDictionary<string, WalletFieldRule>>(StringComparer.Ordinal)
        {
            ["startCustomerSession"] = WalletCustomerSessionFormats.Rules,
            ["resendCustomerSession"] = WalletCustomerSessionFormats.Rules,
            ["completeCustomerSession"] = WalletCustomerSessionFormats.Rules,
            ["refreshCustomerSession"] = WalletCustomerSessionFormats.Rules,
            ["revokeCustomerSession"] = WalletCustomerSessionFormats.Rules,
        };

    private static LunixiRoute Get(string path) => LunixiRoute.Get(Base + path);
    private static LunixiRoute Post(string path) => LunixiRoute.Post(Base + path);
    private static LunixiRoute Put(string path) => LunixiRoute.Put(Base + path);
    private static LunixiRoute Patch(string path) => LunixiRoute.Patch(Base + path);
    private static string[] Paged(params string[] fields) => [.. fields, .. Page];

    private static IReadOnlyDictionary<string, LunixiRoute> Build()
    {
        var routes = new OrderedRoutes
        {
            ["ping"] = Get("/ping"),

            ["listMyPrograms"] = Get("/programs/me"),
            ["setCollectionAnchor"] = Put("/programs/:programId/collection-anchor").WithOptional("collectionEndUserId", "reason", "expectedVersion"),

            // phone: required for PERSONAL; a BUSINESS end user without it needs externalCustomerId.
            ["createEndUser"] = Post("/end-users").Keyed().WithRequired("programId", "accountType")
                .WithOptional("phone", "externalCustomerId", "kycRef", "kycLevelCache", "displayName", "corporateAccountId", "defaultCurrency", "customerContact",
                    "referralCode", "deviceRef"),
            ["listEndUsers"] = Get("/end-users").WithQuery(Paged("programId", "accountType", "status", "corporateAccountId", "merchantCategoryState")),
            ["getEndUserByExternalId"] = Get("/end-users/by-external/:externalCustomerId").WithQuery("programId"),
            ["getEndUser"] = Get("/end-users/:endUserId"),
            ["freezeEndUser"] = Post("/end-users/:endUserId/freeze").Keyed().WithOptional("reason"),
            ["closeEndUser"] = Post("/end-users/:endUserId/close").Keyed().WithOptional("reason"),
            ["reopenEndUser"] = Post("/end-users/:endUserId/reopen").Keyed().WithOptional("reason", "externalCustomerId"),
            ["getBalances"] = Get("/end-users/:endUserId/balances"),
            ["getKycLevel"] = Get("/end-users/:endUserId/kyc-level"),
            ["updateKycLevel"] = Put("/end-users/:endUserId/kyc-level").Keyed().WithRequired("kycLevel", "sourceRef")
                .WithOptional("externalCustomerId", "programId", "reason", "effectiveAt", "expectedCurrentLevel"),
            ["getLimits"] = Get("/end-users/:endUserId/limits").WithQuery("operationType", "currency"),
            ["createWallet"] = Post("/end-users/:endUserId/wallets").Keyed().WithOptional("name", "currencies"),

            ["createWalletAccount"] = Post("/wallets/:walletId/accounts").Keyed().WithRequired("currency"),
            ["lookupWallet"] = Post("/wallets/lookup").WithOptional("programId", "phone", "walletNo"),

            ["listDepositInstructions"] = Get("/end-users/:endUserId/deposit-instructions"),
            ["createDepositInstruction"] = Post("/end-users/:endUserId/deposit-instructions").WithRequired("walletAccountId").WithOptional("currency"),
            ["simulateInboundCredit"] = Post("/bank-integrations/inbound-credits").WithRequired("programId", "railId", "amount", "currency", "rawReference")
                .WithOptional("senderName", "senderIban", "creditedIban", "receiptNumber"),

            ["createCorporateAccount"] = Post("/corporate-accounts").Keyed().WithRequired("programId", "code", "name", "ownerEndUserId").WithOptional("fundingCurrency"),
            ["listCorporateAccounts"] = Get("/corporate-accounts").WithQuery(Paged("programId", "status")),
            ["importCorporateEmployees"] = Post("/corporate-accounts/:corporateAccountId/employees/import").Keyed().WithRequired("rows"),
            ["offboardCorporateEmployees"] = Post("/corporate-accounts/:corporateAccountId/employees/offboard").Keyed().WithRequired("rows").WithOptional("reason"),

            // endUserId: fee rules for this customer + a signed feeQuoteToken in the answer.
            // merchantCode (4 digits), spendRegion, cardEntryMode: card spending (operationType CARD_AUTH) only;
            // the gateway refuses them otherwise.
            ["quoteFees"] = Post("/fees/quote").WithRequired("programId", "operationType", "currency", "amount")
                .WithOptional("at", "endUserId", "rail", "recipientType", "merchantEndUserId", "merchantCode", "spendRegion", "cardEntryMode"),

            ["quoteW2W"] = Post("/transfers/w2w/quote").WithRequired("endUserId", "sourceWalletAccountId", "amount", "currency")
                .WithOptional("destinationWalletNo", "destinationPhone", "paymentPurpose"),
            ["initiateW2W"] = Post("/transfers/w2w").Keyed().WithRequired("endUserId", "sourceWalletAccountId", "amount", "currency")
                .WithOptional("destinationWalletNo", "destinationPhone", "paymentPurpose", "scheduleVersionId", "feeQuoteToken", "otpDestination", "otpChannel", "locale"),
            ["completeW2W"] = Post("/transfers/w2w/:operationId/complete").Keyed().WithRequired(CompleteRequired).WithOptional(CompleteOptional),
            // Sends the code again: merchant-API transfers waiting for the code only; no key.
            ["resendW2WOtp"] = Post("/transfers/w2w/:operationId/otp/resend").WithRequired("endUserId").WithOptional("otpDestination", "locale"),
            ["cancelW2W"] = Post("/transfers/w2w/:operationId/cancel").WithRequired("endUserId"),

            ["quoteW2Iban"] = Post("/transfers/w2iban/quote").WithRequired(IbanRequired).WithOptional("bankCode", "paymentPurpose"),
            ["initiateW2Iban"] = Post("/transfers/w2iban").Keyed().WithRequired(IbanRequired).WithOptional(IbanInitiateOptional),
            ["completeW2Iban"] = Post("/transfers/w2iban/:operationId/complete").Keyed().WithRequired(CompleteRequired).WithOptional(CompleteOptional),

            ["quoteBankWithdrawal"] = Post("/withdrawals/bank/quote").WithRequired(IbanRequired).WithOptional("bankCode", "paymentPurpose"),
            ["initiateBankWithdrawal"] = Post("/withdrawals/bank").Keyed().WithRequired(IbanRequired).WithOptional(IbanInitiateOptional),
            ["completeBankWithdrawal"] = Post("/withdrawals/bank/:operationId/complete").Keyed().WithRequired(CompleteRequired).WithOptional(CompleteOptional),
            ["getWithdrawal"] = Get("/withdrawals/:operationId"),

            ["listOperations"] = Get("/operations").WithQuery(Paged("endUserId", "walletAccountId", "status", "operationType", "destinationWalletAccountId", "participantWalletAccountId",
                "createdFrom", "createdTo", "orderRefPrefix", "idempotencyKey")),
            ["getOperation"] = Get("/operations/:operationId"),
            ["getOperationReceipt"] = Get("/operations/:operationId/receipt"),

            // The payment provider requires the buyer and the billing address (buyer.ip: the user's browser IP); a missing
            // field is 400 payment.order.field_required with the paths in details.fields.
            ["startCardTopup"] = Post("/topups/card").Keyed().WithRequired("creditWalletAccountId", "amount", "currency", "buyer", "billingAddress")
                .WithOptional("fundingMerchantId", "savedCardUserKey", "savedCardToken", "savedConsumerToken", "savedPublicCardStorageToken", "returnUrl",
                    "shippingAddress"),
            ["getTopup"] = Get("/topups/:operationId"),
            // The gateway DTO marks approverPrincipal optional, but the wallet service refuses the refund without it.
            ["refundTopup"] = Post("/topups/:operationId/refund").WithRequired("reason", "requesterPrincipal", "approverPrincipal"),
            ["agentTopup"] = Post("/agent-topups").Keyed().WithRequired("agentId", "creditWalletAccountId", "amount", "currency"),

            ["requestPayment"] = Post("/payments/buy").Keyed().WithRequired("amount", "currency", "paymentPurpose", "basketItems")
                .WithOptional("buyerWalletNo", "buyerPhone", "orderRef", "cashierRef", "otpDestination", "otpChannel", "locale", "orderDescription", "couponCode", "pointsToUse"),
            // Platform payment (wallet:payment:platform): no cashierRef, no businessAccountId.
            ["requestPlatformPayment"] = Post("/payments/platform/buy").Keyed().WithRequired("amount", "currency", "paymentPurpose", "basketItems", "businessExternalCustomerId")
                .WithOptional("buyerWalletNo", "buyerPhone", "buyerExternalCustomerId", "orderRef", "otpDestination", "otpChannel", "locale", "orderDescription", "couponCode", "pointsToUse"),
            // Coupon / points preview at payment: reserves nothing; fees and tax are not part of it.
            ["quotePaymentDiscount"] = Post("/payments/quote").WithRequired("amount", "currency").WithOptional("buyerWalletNo", "buyerPhone", "couponCode", "pointsToUse"),
            ["approvePayment"] = Post("/payments/:operationId/approve").Keyed().WithRequired("buyerEndUserId", "integrityHash", "nonce").WithOptional(CompleteOptional),
            // No pointsToUse: the customer attaches points to the payment code in the app (400 WALLET_POINTS_NOT_ACCEPTED).
            ["collectByCode"] = Post("/collect").Keyed().WithRequired("code", "amount", "currency", "basketItems").WithOptional("orderRef", "paymentPurpose", "locale", "orderDescription", "couponCode"),
            ["getPayment"] = Get("/payments/:operationId"),
            ["refundPayment"] = Post("/payments/:operationId/refund").Keyed().WithOptional("amount", "currency", "orderRef", "reason", "items"),
            ["getBusinessCommission"] = Get("/business-accounts/:businessAccountId/commission"),

            ["createQr"] = Post("/qr").Keyed().WithRequired("qrType", "currency")
                // basketItems / orderDescription: MERCHANT_DYNAMIC only, where basketItems is required.
                .WithOptional("targetEndUserId", "targetExternalCustomerId", "programId", "amount", "expiresInSeconds", "metadata", "basketItems", "orderDescription"),
            ["listQr"] = Get("/qr").WithQuery(Paged("programId", "qrType", "status", "targetEndUserId")),
            ["getQr"] = Get("/qr/:qrId"),
            ["getQrImage"] = Get("/qr/:qrId/image").AsBinary().WithQuery("format", "scale"),
            ["revokeQr"] = Post("/qr/:qrId/revoke"),
            ["parseQr"] = Post("/qr/parse").WithRequired("payload"),

            ["createBulkPayout"] = Post("/bulk-payouts").Keyed().WithRequired("programId", "sourceWalletAccountId", "currency", "items").WithOptional("reason"),
            ["listBulkPayouts"] = Get("/bulk-payouts").WithQuery("programId", "status", "limit"),
            ["getBulkPayout"] = Get("/bulk-payouts/:batchId"),
            ["listBulkPayoutItems"] = Get("/bulk-payouts/:batchId/items").WithQuery("status", "limit"),
            ["submitBulkPayout"] = Post("/bulk-payouts/:batchId/submit"),
            ["approveBulkPayout"] = Post("/bulk-payouts/:batchId/approve").WithRequired("approve").WithOptional("reason"),
            ["rejectBulkPayout"] = Post("/bulk-payouts/:batchId/reject").WithOptional("reason"),
            ["processBulkPayout"] = Post("/bulk-payouts/:batchId/process"),
            ["retryFailedBulkPayout"] = Post("/bulk-payouts/:batchId/retry-failed"),

            // Event rewards (reads and event reports).
            ["listRewardEventTypes"] = Get("/reward-event-types").WithQuery("programId", "status"),
            ["submitRewardEvent"] = Post("/reward-events")
                .WithRequired("programId", "eventTypeCode", "eventId", "endUserId", "occurredAt")
                .WithOptional("attributes", "triggeringOperationId", "deviceRef", "attestation"),
            ["dryRunRewardEvent"] = Post("/reward-events/dry-run")
                .WithRequired("programId", "eventTypeCode", "eventId", "endUserId", "occurredAt")
                .WithOptional("attributes", "triggeringOperationId", "deviceRef", "attestation"),
            ["attestRewardEvent"] = Post("/reward-events/:rewardEventId/attestation").WithRequired("attestation"),
            ["listRewardEvents"] = Get("/reward-events").WithQuery("programId", "endUserId", "status", "eventTypeCode", "limit"),
            ["getRewardEvent"] = Get("/reward-events/:rewardEventId"),
            ["cancelRewardEvent"] = Post("/reward-events/:rewardEventId/cancel").WithOptional("reason"),
            ["listRewardAwards"] = Get("/reward-awards").WithQuery("campaignId", "status", "endUserId", "beneficiaryRole", "limit"),
            ["listRewardGrants"] = Get("/reward-grants").WithQuery("campaignId", "endUserId", "status", "sourceKind", "limit"),
            ["exportRewardGrants"] = Get("/reward-grants/export").WithQuery("from", "to", "campaignId", "limit", "cursor"),
            ["getEarnOpportunities"] = Get("/end-users/:endUserId/earn-opportunities")
                .WithQuery("programId", "language", "merchantId").WithRequiredQuery("programId"),
            ["listEndUserRewardHistory"] = Get("/end-users/:endUserId/reward-history")
                .WithQuery("language", "limit", "cursor", "kinds"),

            // Promo credit, granted from a campaign budget.
            ["grantPromoCredit"] = Post("/promo-credits").Keyed()
                .WithRequired("programId", "campaignId", "endUserId", "amountMinor", "reasonCode", "externalRef").WithOptional("reasonText"),
            ["listPromoCredits"] = Get("/promo-credits").WithQuery("campaignId", "endUserId", "status", "limit"),
            ["reversePromoCredit"] = Post("/promo-credits/:promoCreditId/reverse").WithOptional("reason"),

            // Unified reward ledger: every reward type in one stream; types comma-separated.
            ["exportRewardLedger"] = Get("/reward-ledger/export").WithQuery("from", "to", "campaignId", "endUserId", "types", "limit", "cursor"),

            // Customer groups (segments): lists, members, bulk add / remove on a manual group.
            ["listSegments"] = Get("/segments").WithQuery("programId"),
            ["listSegmentMembers"] = Get("/segments/:segmentId/members").WithQuery("limit", "cursor"),
            ["addSegmentMembers"] = Post("/segments/:segmentId/members").Keyed().WithRequired("endUserIds", "reason"),
            ["removeSegmentMembers"] = Post("/segments/:segmentId/members/remove").Keyed().WithRequired("endUserIds", "reason"),

            // Loyalty: summary (points, expiring points, tier, badges), points ledger, redeem.
            ["getLoyaltySummary"] = Get("/end-users/:endUserId/loyalty").WithQuery("loyaltyProgramId", "expiringWithinDays"),
            ["listLoyaltyLedger"] = Get("/end-users/:endUserId/loyalty/ledger").WithQuery("loyaltyProgramId", "limit", "cursor"),
            ["redeemLoyaltyPoints"] = Post("/end-users/:endUserId/loyalty/redeem").Keyed()
                .WithRequired("loyaltyProgramId", "walletAccountId", "points"),

            // Referrals (invite and earn).
            ["getOrCreateReferralCode"] = Post("/end-users/:endUserId/referral-code"),
            ["setCustomReferralCode"] = Put("/end-users/:endUserId/referral-code").WithRequired("referralCode").WithOptional("campaignId"),
            ["getEndUserReferral"] = Get("/end-users/:endUserId/referral").WithQuery("language"),
            ["createReferralInvite"] = Post("/end-users/:endUserId/referral-invites").WithRequired("phone")
                .WithOptional("sendSms", "language"),
            ["listReferralInvites"] = Get("/end-users/:endUserId/referral-invites").WithQuery("limit"),
            ["validateReferralCode"] = Get("/referral-codes/:code").WithQuery("programId", "language").WithRequiredQuery("programId"),
            ["attachReferral"] = Post("/referrals/attach")
                .WithRequired("refereeEndUserId").WithOptional("referralCode", "referrerEndUserId", "deviceRef"),
            ["getReferralFunnel"] = Get("/referrals/funnel").WithQuery("programId", "campaignId", "from", "to"),
            ["listTopReferrers"] = Get("/referrals/top-referrers")
                .WithQuery("programId", "campaignId", "from", "to", "limit").WithRequiredQuery("programId"),
            ["listReferrals"] = Get("/referrals")
                .WithQuery("programId", "campaignId", "status", "reason", "referrerEndUserId", "refereeEndUserId", "from", "to", "cursor", "limit"),
            ["getReferral"] = Get("/referrals/:referralId"),

            // Coupons.
            ["redeemCoupon"] = Post("/coupons/redeem").Keyed()
                .WithRequired("programId", "endUserId").WithOptional("couponCode", "qrPayload", "channel", "requestRef"),
            ["listEndUserCoupons"] = Get("/end-users/:endUserId/coupons").WithQuery("programId", "language").WithRequiredQuery("programId"),
            ["createCouponCode"] = Post("/campaigns/:campaignId/coupon-codes")
                .WithRequired("code").WithOptional("maxRedemptions", "validFrom", "validUntil"),
            ["generateCouponCodes"] = Post("/campaigns/:campaignId/coupon-codes/generate").Keyed()
                .WithRequired("count").WithOptional("length", "prefix", "validFrom", "validUntil"),
            ["listCouponCodes"] = Get("/campaigns/:campaignId/coupon-codes").WithQuery("status", "batchId", "beforeId", "limit"),
            ["setCouponCodeStatus"] = Post("/coupon-codes/:couponCodeId/status").WithRequired("status"),
            ["getCouponCodeQr"] = Get("/coupon-codes/:couponCodeId/qr"),
            ["listCouponRedemptions"] = Get("/coupon-redemptions").WithQuery("campaignId", "endUserId", "status", "limit"),

            // Quests.
            ["listEndUserQuests"] = Get("/end-users/:endUserId/quests").WithQuery("programId", "language").WithRequiredQuery("programId"),
            ["listQuestProgress"] = Get("/quest-progress").WithQuery("campaignId", "endUserId", "status", "limit"),

            // Leaderboards.
            ["getLeaderboard"] = Get("/leaderboards/:campaignId").WithQuery("periodId", "endUserId"),
            ["listLeaderboardPeriods"] = Get("/campaigns/:campaignId/leaderboard-periods").WithQuery("limit"),
            ["listLeaderboardStandings"] = Get("/leaderboard-periods/:periodId/standings").WithQuery("afterRank", "limit"),

            // Campaigns through the API (permission wallet:campaign:api). Approval stays in the panel (four eyes); a
            // business-funded budget is confirmed with the business's one-time code.
            ["listCampaignTemplates"] = Get("/campaign-templates"),
            ["createCampaignFromTemplate"] = Post("/campaign-templates/campaigns")
                .WithRequired("templateKey", "programId", "name", "asset", "rewardQuantity")
                .WithOptional("eventTypeCode", "minAmountMinor", "rewardType", "rewardOptions", "payerType", "payerAccountRef", "totalBudgetMinor", "startsAt", "endsAt", "displayMetadata", "refereeRewardQuantity", "bonusQuantity", "tierEveryN"),
            ["listCampaigns"] = Get("/campaigns").WithQuery("programId", "kind", "merchantId"),
            ["createCampaign"] = Post("/campaigns")
                .WithRequired("programId", "name", "asset")
                .WithOptional("payerType", "payerAccountRef", "accrualTiming", "accrualDelayDays", "startsAt", "endsAt", "stackable", "priority", "exclusiveGroup", "perOperationCapMinor", "minTransactionAmountMinor", "totalBudgetMinor", "perUserCapMinor", "displayMetadata", "ruleSet", "calculatorType", "calculatorParams", "kind", "rewardForm", "rewardTransferable", "rewardExpiryDays", "rewardConfig", "rewardLimits", "reviewTimeoutHours", "reviewTimeoutAction", "budgetAlertPercent", "paidRewardOnReversal", "rewardType", "rewardOptions", "variants", "ownerMerchantId"),
            ["getCampaign"] = Get("/campaigns/:campaignId"),
            ["copyCampaign"] = Post("/campaigns/:campaignId/copy").WithOptional("name", "startsAt", "endsAt"),
            ["createCampaignVersion"] = Post("/campaigns/:campaignId/versions")
                .WithOptional("ruleSet", "calculatorType", "calculatorParams", "rewardConfig"),
            ["updateCampaignVersion"] = Patch("/campaign-versions/:versionId")
                .WithOptional("ruleSet", "calculatorType", "calculatorParams", "rewardConfig"),
            ["submitCampaignVersion"] = Post("/campaign-versions/:versionId/submit"),
            ["setCampaignStatus"] = Post("/campaigns/:campaignId/status").WithRequired("targetStatus"),
            ["resumeCampaign"] = Post("/campaigns/:campaignId/resume"),
            ["updateCampaignDisplay"] = Put("/campaigns/:campaignId/display").WithRequired("displayMetadata"),
            ["updateCampaignEngagementSettings"] = Put("/campaigns/:campaignId/engagement-settings")
                .WithOptional("rewardType", "rewardOptions", "variants"),
            ["updateCampaignCouponPaymentSettings"] = Put("/campaigns/:campaignId/coupon-payment")
                .WithRequired("usableAtPayment").WithOptional("minPaymentAmountMinor"),
            ["requestSponsorActivation"] = Post("/campaign-versions/:versionId/sponsor-activation"),
            ["resendSponsorCode"] = Post("/sponsor-requests/:requestId/resend"),
            ["confirmSponsorCode"] = Post("/sponsor-requests/:requestId/confirm").WithRequired("code"),
            ["cancelSponsorRequest"] = Post("/sponsor-requests/:requestId/cancel"),
            ["getSponsorBudget"] = Get("/campaigns/:campaignId/sponsor-budget"),
            ["increaseSponsorBudget"] = Post("/campaigns/:campaignId/sponsor-budget/increase").WithRequired("newTotalBudgetMinor"),
            ["decreaseSponsorBudget"] = Post("/campaigns/:campaignId/sponsor-budget/decrease").WithRequired("newTotalBudgetMinor"),
            ["getCampaignEngagementReport"] = Get("/campaigns/:campaignId/engagement-report").WithQuery("from", "to"),
            // Budget change of a live campaign you fund yourself (not business-funded); another person approves it in the panel.
            ["requestCampaignBudgetChange"] = Post("/campaigns/:campaignId/budget-changes").WithRequired("newBudgetMinor", "reason"),
            ["listCampaignBudgetChanges"] = Get("/campaigns/:campaignId/budget-changes").WithQuery("status", "limit"),
            // Campaign announcement: sent once when the campaign first goes live; changeable only before that.
            ["getCampaignAnnouncement"] = Get("/campaigns/:campaignId/announcement"),
            ["setCampaignAnnouncement"] = Put("/campaigns/:campaignId/announcement").WithRequired("channels", "audience", "title", "body").WithOptional("segmentId", "sendAt"),
            ["removeCampaignAnnouncement"] = LunixiRoute.Delete(Base + "/campaigns/:campaignId/announcement"),
            ["previewCampaignAnnouncement"] = Post("/campaigns/:campaignId/announcement/preview").WithRequired("channels", "audience", "title", "body").WithOptional("segmentId", "sendAt"),

            // Top-up by open banking / request-to-pay / shopping loan (method); the loan steps follow the operation the
            // method top-up returned.
            ["startMethodTopup"] = Post("/topups/method").Keyed()
                .WithRequired("method", "creditWalletAccountId", "amount", "currency")
                .WithOptional("returnUrl", "bankCode", "iban", "accountHolderName", "buyer", "billingAddress", "shippingAddress"),
            ["startLoanTopupVerification"] = Post("/topups/:operationId/loan/verification").WithRequired("identityNumber", "birthDate", "phone"),
            ["getLoanTopupOffers"] = Post("/topups/:operationId/loan/offers").WithRequired("verificationId", "code"),
            ["startLoanTopupOffer"] = Post("/topups/:operationId/loan/start").Keyed().WithRequired("offerId"),

            // Merchant-vouched customer session (permission wallet:customer-session:create). No end-user id, identity id,
            // tenant, channel or shop name in the body (400). password: required when the customer is ACTIVE, refused while
            // PENDING_ACTIVATION; newPassword: required on first activation (passwordSetupRequired).
            ["startCustomerSession"] = Post("/customer-sessions").Keyed()
                .WithRequired("programId", "externalCustomerId", "clientInstanceId", "clientLabel", "locale").WithOptional("password"),
            ["resendCustomerSession"] = Post("/customer-sessions/resend").KeyAccepted()
                .WithRequired("programId", "externalCustomerId", "clientInstanceId", "challengeId").WithOptional("locale"),
            ["completeCustomerSession"] = Post("/customer-sessions/complete").KeyAccepted()
                .WithRequired("programId", "externalCustomerId", "clientInstanceId", "challengeId", "code").WithOptional("newPassword", "locale"),
            ["refreshCustomerSession"] = Post("/customer-sessions/refresh").WithRequired("refreshToken"),
            ["revokeCustomerSession"] = LunixiRoute.Delete(Base + "/customer-sessions")
                .WithQuery("programId", "externalCustomerId", "clientInstanceId", "reason")
                .WithRequiredQuery("programId", "externalCustomerId", "clientInstanceId"),
        };
        return routes.Freeze();
    }
}
