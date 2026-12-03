using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Lunixi;

/// <summary>
/// <c>routing.mode</c>: what happens when the pinned provider or connection cannot take the payment. On a method other than
/// card the provider pin is always strict (the method block's <c>providerCode</c>); the mode then applies to the connection
/// choice.
/// </summary>
public static class RoutingPinModes
{
    /// <summary>The gateway's default: the first attempt goes to the target, otherwise normal routing (<c>FALLBACK</c> with a reason).</summary>
    public const string Prefer = "PREFER";
    /// <summary>Only the target: 422 <c>payment.routing.pin_not_eligible</c> before any bank call; with a connection id no failover.</summary>
    public const string Strict = "STRICT";
    /// <summary>Both modes.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Prefer, Strict });
}

/// <summary>
/// <c>routing.outcome</c> of a pinned payment's response, detail and webhooks, and of an installment quote's
/// <c>data.routing</c>. In a quote with a <c>STRICT</c> pin whose target does not offer the installment the outcome is
/// null: the installment is answered as not offered (<c>offered: false</c>) and the reason says why.
/// </summary>
public static class RoutingPinOutcomes
{
    /// <summary>The payment went to the pinned target.</summary>
    public const string Applied = "APPLIED";
    /// <summary><c>PREFER</c> only: the target could not take the payment; the platform routed it (see the reason).</summary>
    public const string Fallback = "FALLBACK";
    /// <summary>Both outcomes.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Applied, Fallback });
}

/// <summary>
/// <c>routing.reason</c> of a <c>FALLBACK</c> and <c>details.reason</c> of 422 <c>payment.routing.pin_not_eligible</c>. The list
/// may grow; treat an unknown value as "not eligible".
/// </summary>
public static class RoutingPinReasons
{
    /// <summary><c>INACTIVE</c>.</summary>
    public const string Inactive = "INACTIVE";
    /// <summary><c>MAINTENANCE</c>.</summary>
    public const string Maintenance = "MAINTENANCE";
    /// <summary><c>CAPACITY</c>.</summary>
    public const string Capacity = "CAPACITY";
    /// <summary><c>ENVIRONMENT_MISMATCH</c>.</summary>
    public const string EnvironmentMismatch = "ENVIRONMENT_MISMATCH";
    /// <summary><c>CURRENCY_NOT_SUPPORTED</c>.</summary>
    public const string CurrencyNotSupported = "CURRENCY_NOT_SUPPORTED";
    /// <summary><c>AMOUNT_OUT_OF_RANGE</c>.</summary>
    public const string AmountOutOfRange = "AMOUNT_OUT_OF_RANGE";
    /// <summary><c>INSTALLMENT_NOT_AUTHORIZED</c>.</summary>
    public const string InstallmentNotAuthorized = "INSTALLMENT_NOT_AUTHORIZED";
    /// <summary><c>THREE_DS_NOT_SUPPORTED</c>.</summary>
    public const string ThreeDsNotSupported = "THREE_DS_NOT_SUPPORTED";
    /// <summary><c>TWO_D_NOT_SUPPORTED</c>.</summary>
    public const string TwoDNotSupported = "TWO_D_NOT_SUPPORTED";
    /// <summary><c>BANK_NOT_ENABLED</c>.</summary>
    public const string BankNotEnabled = "BANK_NOT_ENABLED";
    /// <summary>A card reward selection is bound to another connection (<c>PREFER</c>: the pin is dropped).</summary>
    public const string RewardBinding = "REWARD_BINDING";
    /// <summary>Every reason known to this SDK version.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[]
    {
        Inactive, Maintenance, Capacity, EnvironmentMismatch, CurrencyNotSupported, AmountOutOfRange, InstallmentNotAuthorized,
        ThreeDsNotSupported, TwoDNotSupported, BankNotEnabled, RewardBinding,
    });
}

/// <summary>Error codes of the routing pin.</summary>
public static class RoutingPinErrorCodes
{
    /// <summary>400: <c>credentialId</c> is not one of your connections.</summary>
    public const string CredentialUnknown = "payment.routing.credential_unknown";
    /// <summary>400: <c>providerCode</c> is not connected to your account (the same answer in <c>STRICT</c> and <c>PREFER</c>).</summary>
    public const string ProviderNotConnected = "payment.routing.provider_not_connected";
    /// <summary>400: the pin does not fit the request; <c>details.mismatch</c> is a <see cref="RoutingPinMismatches"/> value.</summary>
    public const string PinMismatch = "payment.routing.pin_mismatch";
    /// <summary>422 (<c>STRICT</c>): the target cannot take this payment; <c>details.reason</c>. Nothing was charged.</summary>
    public const string PinNotEligible = "payment.routing.pin_not_eligible";
    /// <summary>422 (<c>STRICT</c>): the pin conflicts with a card reward selection bound to another connection.</summary>
    public const string PinConflict = "payment.routing.pin_conflict";
    /// <summary>500: the payment could not be completed; nothing was charged. Retry later.</summary>
    public const string PinViolation = "payment.routing.pin_violation";
    /// <summary>422: the installment quote was made with another pin (or without one); ask for a new quote with the same pin.</summary>
    public const string InstallmentQuotePinMismatch = "installment.quote.pin_mismatch";
}

/// <summary><c>details.mismatch</c> of 400 <c>payment.routing.pin_mismatch</c>: what does not fit.</summary>
public static class RoutingPinMismatches
{
    /// <summary>The connection (<c>credentialId</c>) does not belong to <c>routing.providerCode</c>.</summary>
    public const string ProviderCredential = "PROVIDER_CREDENTIAL";
    /// <summary>The method block's <c>providerCode</c> differs from <c>routing.providerCode</c>.</summary>
    public const string BlockProvider = "BLOCK_PROVIDER";
    /// <summary>The target does not support this payment method (or none of the checkout's methods).</summary>
    public const string PaymentMethod = "PAYMENT_METHOD";
    /// <summary>Payment link: the target has no connection in the link's environment (<c>details.environment</c>).</summary>
    public const string Environment = "ENVIRONMENT";
    /// <summary>Every value.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { ProviderCredential, BlockProvider, PaymentMethod, Environment });
}

/// <summary>
/// <c>status</c> of a connection in <see cref="PaymentConnectionsClient.ListAsync"/> (<c>ACTIVE</c>, <c>MAINTENANCE</c>,
/// <c>INACTIVE</c>) and in the <c>payment.connection.status_changed</c> event (status and previous status; also
/// <c>DELETED</c>).
/// </summary>
public static class PaymentConnectionStatuses
{
    /// <summary><c>ACTIVE</c>.</summary>
    public const string Active = "ACTIVE";
    /// <summary>Listed so you can see why a <c>STRICT</c> pin to it answers 422.</summary>
    public const string Maintenance = "MAINTENANCE";
    /// <summary><c>INACTIVE</c>.</summary>
    public const string Inactive = "INACTIVE";
    /// <summary>Only in the event: the connection was deleted. A deleted connection is not listed.</summary>
    public const string Deleted = "DELETED";
    /// <summary>Every status.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Active, Maintenance, Inactive, Deleted });
}

/// <summary><c>environment</c> of a connection.</summary>
public static class PaymentConnectionEnvironments
{
    /// <summary><c>LIVE</c>.</summary>
    public const string Live = "LIVE";
    /// <summary><c>TEST</c>.</summary>
    public const string Test = "TEST";
    /// <summary>Both environments.</summary>
    public static IReadOnlyList<string> All { get; } = Array.AsReadOnly(new[] { Live, Test });
}

/// <summary>
/// Webhook event of a connection (one of the <c>payment.*</c> events): delivered when the status of one of your
/// connections changes (put into or taken out of maintenance, deactivated, reactivated or deleted), so a <c>STRICT</c>
/// integration learns about it before a payment is refused.
/// </summary>
public static class PaymentConnectionEvents
{
    /// <summary><c>payment.connection.status_changed</c>; read the data with <see cref="PaymentConnectionStatusChanged.FromWebhook"/>.</summary>
    public const string StatusChanged = "payment.connection.status_changed";
}

/// <summary>
/// The <c>routing</c> object: pins a payment to a provider and/or one of your connections (direct payments, checkout and
/// marketplace intents, marketplace card charges, split payment legs, a payment link's <c>checkout.routing</c>,
/// subscriptions and the installment quote). At least one of <see cref="ProviderCode"/> and <see cref="CredentialId"/> is required; null fields
/// are left out. <see cref="CredentialId"/> comes from <see cref="PaymentConnectionsClient.ListAsync"/> or the panel and does
/// not change, so keep it in your configuration. Whether the connection is yours is checked by the gateway.
/// </summary>
/// <param name="ProviderCode">A provider code from <see cref="PaymentsClient.ListMethodsAsync"/>.</param>
/// <param name="CredentialId">A connection id (uuid).</param>
/// <param name="Mode"><see cref="RoutingPinModes.Prefer"/> (the default when null) or <see cref="RoutingPinModes.Strict"/>.</param>
public sealed record RoutingPin(string? ProviderCode = null, string? CredentialId = null, string? Mode = null)
{
    /// <summary>Fields of the <c>routing</c> request object.</summary>
    public static IReadOnlyList<string> Fields { get; } = Array.AsReadOnly(new[] { "providerCode", "credentialId", "mode" });
    /// <summary>Fields of the <c>routing</c> result of a pinned payment.</summary>
    public static IReadOnlyList<string> ResultFields { get; } = Array.AsReadOnly(new[] { "requested", "outcome", "reason" });

    internal void Validate(string path = "routing")
    {
        if (ProviderCode is null && CredentialId is null)
            throw new LunixiConfigurationException($"{path} needs providerCode, credentialId or both.");
        if (ProviderCode is not null) RequestValidation.ProviderCode(ProviderCode);
        if (CredentialId is not null && !Guid.TryParseExact(CredentialId, "D", out _))
            throw new LunixiConfigurationException($"{path}.credentialId must be a connection id (uuid) from Payments.Connections.ListAsync.");
        if (Mode is not null && !RoutingPinModes.All.Contains(Mode))
            throw new LunixiConfigurationException($"{path}.mode must be PREFER or STRICT.");
    }
}

/// <summary>The checks of a <c>routing</c> member of a raw body.</summary>
internal static class RoutingPinValidation
{
    /// <summary>
    /// Checks <c>body.routing</c> when present: a JSON object of the known fields, a valid pin, no pin with
    /// <c>BANK_TRANSFER</c> and, with a non-card method block, the same provider code as the block.
    /// </summary>
    internal static void Field(JsonElement body, string path = "routing", string? paymentMethod = null, string? blockProviderCode = null)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("routing", out var value)) return;
        var pin = Pin(value, path);
        if (paymentMethod is not null && PaymentMethodValidation.Normalize(paymentMethod) == PaymentMethods.BankTransfer)
            throw new LunixiConfigurationException($"paymentMethod BANK_TRANSFER takes no {path}: the platform picks its single provider.");
        if (blockProviderCode is not null && pin.ProviderCode is not null && pin.ProviderCode != blockProviderCode)
            throw new LunixiConfigurationException($"{path}.providerCode ({pin.ProviderCode}) must equal the method block's providerCode ({blockProviderCode}).");
    }

    /// <summary>Same as <see cref="Field(JsonElement, string, string?, string?)"/> for a body being built.</summary>
    internal static void Field(JsonObject body, string path = "routing", string? paymentMethod = null, string? blockProviderCode = null)
        => Field(CanonicalJson.Element(body), path, paymentMethod, blockProviderCode);

    internal static RoutingPin Pin(JsonElement value, string path)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new LunixiConfigurationException($"{path} must be a JSON object such as {{ credentialId, mode: STRICT }}; leave it out for no pin.");
        string? providerCode = null, credentialId = null, mode = null;
        foreach (var property in value.EnumerateObject())
        {
            if (!RoutingPin.Fields.Contains(property.Name))
                throw new LunixiConfigurationException($"Unknown {path} field: {property.Name}; {path} takes providerCode, credentialId and mode.");
            if (property.Value.ValueKind == JsonValueKind.Null) continue;
            if (property.Value.ValueKind != JsonValueKind.String) throw new LunixiConfigurationException($"{path}.{property.Name} must be a string.");
            var text = property.Value.GetString();
            switch (property.Name)
            {
                case "providerCode": providerCode = text; break;
                case "credentialId": credentialId = text; break;
                default: mode = text; break;
            }
        }
        var pin = new RoutingPin(providerCode, credentialId, mode);
        pin.Validate(path);
        return pin;
    }
}

/// <summary>The <c>routing</c> result of a pinned payment's response, detail and webhooks, and of an installment quote.</summary>
/// <param name="Requested">The pin as sent.</param>
/// <param name="Outcome">A <see cref="RoutingPinOutcomes"/> value; empty only in an installment quote the <c>STRICT</c> target does not offer.</param>
/// <param name="Reason">A <see cref="RoutingPinReasons"/> value when the pin was not applied; an unknown value is kept as it is.</param>
public sealed record RoutingPinResult(RoutingPin Requested, string Outcome, string? Reason)
{
    /// <summary>Reads <c>data.routing</c> of a payment or an installment quote; null when the request carried no pin.</summary>
    public static RoutingPinResult? FromResponse(LunixiResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return FromData(response.Data);
    }

    /// <summary>Reads <c>routing</c> of a payment object (a response's or a webhook's <c>data</c>); null when there is none.</summary>
    public static RoutingPinResult? FromData(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("routing", out var routing) || routing.ValueKind != JsonValueKind.Object) return null;
        string? Text(JsonElement source, string name) => source.ValueKind == JsonValueKind.Object && source.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
        var requested = routing.TryGetProperty("requested", out var given) ? given : default;
        return new RoutingPinResult(new RoutingPin(Text(requested, "providerCode"), Text(requested, "credentialId"), Text(requested, "mode")),
            Text(routing, "outcome") ?? "", Text(routing, "reason"));
    }
}

/// <summary>One row of <c>GET /payments/connections</c>. Secrets and provider-side account numbers are never returned.</summary>
public sealed record PaymentConnection
{
    /// <summary>Fields of one row.</summary>
    public static IReadOnlyList<string> Fields { get; } = Array.AsReadOnly(new[]
    {
        "credentialId", "providerCode", "providerName", "displayName", "paymentMethods", "environment", "status",
        "supports2D", "supports3DS", "installment", "currencies",
    });
    /// <summary>The connection id to send as <c>routing.credentialId</c>.</summary>
    public string CredentialId { get; init; } = "";
    /// <summary>The code to send as <c>routing.providerCode</c>.</summary>
    public string ProviderCode { get; init; } = "";
    /// <summary>The provider's name.</summary>
    public string ProviderName { get; init; } = "";
    /// <summary>The name you gave the connection.</summary>
    public string DisplayName { get; init; } = "";
    /// <summary>Payment method codes of the connection.</summary>
    public IReadOnlyList<string> PaymentMethods { get; init; } = Array.Empty<string>();
    /// <summary>A <see cref="PaymentConnectionEnvironments"/> value.</summary>
    public string Environment { get; init; } = "";
    /// <summary>A <see cref="PaymentConnectionStatuses"/> value.</summary>
    public string Status { get; init; } = "";
    /// <summary>Charges without 3D Secure.</summary>
    [JsonPropertyName("supports2D")] public bool Supports2D { get; init; }
    /// <summary>Charges with 3D Secure.</summary>
    [JsonPropertyName("supports3DS")] public bool Supports3DS { get; init; }
    /// <summary>Installments are offered.</summary>
    public bool Installment { get; init; }
    /// <summary>Currency codes.</summary>
    public IReadOnlyList<string> Currencies { get; init; } = Array.Empty<string>();

    /// <summary>The rows of a <see cref="PaymentConnectionsClient.ListAsync"/> answer.</summary>
    public static IReadOnlyList<PaymentConnection> ListFrom(LunixiResponse response)
    {
        ArgumentNullException.ThrowIfNull(response);
        var data = response.Data;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty("connections", out var rows) || rows.ValueKind != JsonValueKind.Array)
            return Array.Empty<PaymentConnection>();
        return rows.Deserialize<PaymentConnection[]>(CanonicalJson.SerializerOptions) ?? Array.Empty<PaymentConnection>();
    }
}

/// <summary>
/// Your payment provider connections (<c>client.Payments.Connections</c>): the accounts a payment can be pinned to with
/// <see cref="RoutingPin.CredentialId"/>. Call it when you set up your integration, not before each payment: a connection's
/// id does not change for its lifetime, so keep it in your configuration. A pin with a provider code only needs no listing.
/// </summary>
public sealed class PaymentConnectionsClient
{
    private readonly LunixiClient client;
    internal PaymentConnectionsClient(LunixiClient client) => this.client = client;

    /// <summary>
    /// <c>GET /api/v1/payments/connections</c> (signed, server only); read the rows with <see cref="PaymentConnection.ListFrom"/>.
    /// Ordered by <c>providerCode</c>, then <c>displayName</c>; connections in maintenance and inactive ones are listed too,
    /// deleted ones are not. <paramref name="paymentMethod"/> lists the connections of that method only (<c>QR</c> is sent as
    /// <c>QR_CODE</c>); an unknown code is a 400 <c>payment.method.unknown</c>.
    /// </summary>
    public Task<LunixiResponse> ListAsync(string? paymentMethod = null, CancellationToken cancellationToken = default)
    {
        var query = paymentMethod is null ? "" : "?paymentMethod=" + Uri.EscapeDataString(PaymentMethodValidation.Normalize(paymentMethod));
        return client.SendAsync(HttpMethod.Get, "/api/v1/payments/connections" + query, cancellationToken: cancellationToken);
    }
}

/// <summary>
/// The connection of a verified <c>payment.connection.status_changed</c> webhook (<see cref="Fields"/>); other fields are
/// in <see cref="Raw"/>.
/// </summary>
/// <param name="CredentialId">The connection id.</param>
/// <param name="ProviderCode">The provider code.</param>
/// <param name="Status">The new status (a <see cref="PaymentConnectionStatuses"/> value; <c>DELETED</c> when the connection was deleted).</param>
/// <param name="Raw">The whole event data.</param>
public sealed record PaymentConnectionStatusChanged(string CredentialId, string ProviderCode, string Status, JsonElement Raw)
{
    /// <summary>Fields of the event data.</summary>
    public static IReadOnlyList<string> Fields { get; } = Array.AsReadOnly(new[]
    {
        "credentialId", "merchantId", "providerCode", "displayName", "environment", "status", "previousStatus",
    });
    /// <summary>Your merchant id.</summary>
    public string MerchantId { get; init; } = "";
    /// <summary>The name of the connection.</summary>
    public string DisplayName { get; init; } = "";
    /// <summary>The connection's environment (a <see cref="PaymentConnectionEnvironments"/> value).</summary>
    public string Environment { get; init; } = "";
    /// <summary>The status before the change.</summary>
    public string PreviousStatus { get; init; } = "";
    /// <summary>Whether the connection was deleted.</summary>
    public bool Deleted => Status == PaymentConnectionStatuses.Deleted;

    /// <summary>Reads a verified event; another event type throws <see cref="LunixiConfigurationException"/>.</summary>
    public static PaymentConnectionStatusChanged FromWebhook(LunixiWebhook webhook)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        if (webhook.Type != PaymentConnectionEvents.StatusChanged)
            throw new LunixiConfigurationException($"Expected a '{PaymentConnectionEvents.StatusChanged}' event, got '{webhook.Type}'.");
        var data = webhook.Data;
        string Text(string name) => data.ValueKind == JsonValueKind.Object && data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()! : "";
        return new PaymentConnectionStatusChanged(Text("credentialId"), Text("providerCode"), Text("status"), data.Clone())
        {
            MerchantId = Text("merchantId"),
            DisplayName = Text("displayName"),
            Environment = Text("environment"),
            PreviousStatus = Text("previousStatus"),
        };
    }
}
