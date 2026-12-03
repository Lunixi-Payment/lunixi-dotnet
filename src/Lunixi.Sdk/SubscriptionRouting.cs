using System.Text.Json;

namespace Lunixi;

/// <summary>
/// <c>routing</c> of a subscription with a pin (<see cref="SubscriptionRoutes.RoutingFields"/>): the pin of its charges and,
/// while they are stopped by the pin, the block.
/// </summary>
/// <param name="Requested">The pin of the charges.</param>
/// <param name="BlockCode">The <c>payment.routing.*</c> code of the block; null when the charges are not stopped.</param>
/// <param name="BlockReason">A <see cref="RoutingPinReasons"/> value, or null.</param>
/// <param name="BlockedAt">The ISO 8601 time the block was first seen, or null.</param>
public sealed record SubscriptionRouting(RoutingPin Requested, string? BlockCode, string? BlockReason, string? BlockedAt)
{
    /// <summary>Whether the charges are stopped by the pin.</summary>
    public bool Blocked => BlockCode is not null;

    /// <summary>Reads <c>routing</c> of a subscription (the data of a subscription call, or one list row); null without a pin.</summary>
    public static SubscriptionRouting? FromData(JsonElement subscription)
    {
        if (subscription.ValueKind != JsonValueKind.Object || !subscription.TryGetProperty("routing", out var routing) || routing.ValueKind != JsonValueKind.Object) return null;
        var requested = routing.TryGetProperty("requested", out var given) ? given : default;
        var block = routing.TryGetProperty("blocked", out var blocked) && blocked.ValueKind == JsonValueKind.Object ? blocked : default;
        return new SubscriptionRouting(Pin(requested), Text(block, "code"), Text(block, "reason"), Text(block, "at"));
    }

    internal static RoutingPin Pin(JsonElement value)
        => new(Text(value, "providerCode"), Text(value, "credentialId"), Text(value, "mode"));

    internal static string? Text(JsonElement source, string name)
        => source.ValueKind == JsonValueKind.Object && source.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            && value.GetString() is { Length: > 0 } text ? text : null;
}

/// <summary>
/// The data of a verified <c>subscription.routing_pin_blocked</c> webhook (<see cref="SubscriptionRoutes.RoutingPinBlockedFields"/>):
/// a charge of the subscription stopped because of its routing pin.
/// </summary>
/// <param name="SubscriptionId">The subscription id.</param>
/// <param name="InvoiceId">The invoice id.</param>
/// <param name="Routing">The pin; null when the event carries none.</param>
/// <param name="Code">The <c>payment.routing.*</c> error code.</param>
/// <param name="Reason">A <see cref="RoutingPinReasons"/> value, or null.</param>
/// <param name="BlockedAt">ISO 8601, or null.</param>
/// <param name="Raw">The whole event data.</param>
public sealed record SubscriptionRoutingPinBlocked(string SubscriptionId, string InvoiceId, RoutingPin? Routing, string Code,
    string? Reason, string? BlockedAt, JsonElement Raw)
{
    /// <summary>Reads a verified event; another event type throws <see cref="LunixiConfigurationException"/>.</summary>
    public static SubscriptionRoutingPinBlocked FromWebhook(LunixiWebhook webhook)
    {
        ArgumentNullException.ThrowIfNull(webhook);
        if (webhook.Type != SubscriptionEvents.RoutingPinBlocked)
            throw new LunixiConfigurationException($"Expected a '{SubscriptionEvents.RoutingPinBlocked}' event, got '{webhook.Type}'.");
        var data = webhook.Data;
        var routing = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("routing", out var pin) && pin.ValueKind == JsonValueKind.Object
            ? SubscriptionRouting.Pin(pin) : null;
        return new SubscriptionRoutingPinBlocked(SubscriptionRouting.Text(data, "subscriptionId") ?? "", SubscriptionRouting.Text(data, "invoiceId") ?? "",
            routing, SubscriptionRouting.Text(data, "code") ?? "", SubscriptionRouting.Text(data, "reason"), SubscriptionRouting.Text(data, "blockedAt"),
            data.Clone());
    }
}
