using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// UK APP reimbursement claims. Opening a claim is the only claim action available with an API key; the assessment, approval,
/// milestones and clock stops are done in the panel.
/// </summary>
public sealed class FraudUkClaimsClient
{
    /// <summary>Most payments one claim carries.</summary>
    public const int PaymentLimit = 200;
    private const string Path = "/api/v1/fraud/uk-claims";
    private static readonly Regex PositiveMinor = new("^[1-9][0-9]*\\z", RegexOptions.CultureInvariant);
    private static readonly Regex NonNegativeMinor = new("^(0|[1-9][0-9]*)\\z", RegexOptions.CultureInvariant);
    private readonly LunixiClient client;
    internal FraudUkClaimsClient(LunixiClient client) => this.client = client;

    /// <summary>
    /// Records a UK APP reimbursement claim (<c>POST /api/v1/fraud/uk-claims</c>) and returns the claim view (<c>id</c>,
    /// <c>caseId</c>, <c>regime</c>, <c>claimState</c>, <c>amounts</c>, <c>deadlines</c>, <c>deadlineAlerts</c>,
    /// <c>channel: "api"</c>). Sending the same <c>externalClaimRef</c> again returns the existing claim.
    /// </summary>
    /// <param name="claim">The claim body (fields in <see cref="FraudUkClaimValues.Fields"/>). GBP only; amounts are
    /// minor-unit strings. Unknown fields, numeric amounts and non-GBP claims are rejected before sending.</param>
    /// <param name="actorId">Sent as <c>X-Actor-Id</c>: the analyst recording the claim, required with an API key and stored
    /// as your declaration (1-64 characters of letters, digits and <c>. _ @ + -</c>).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    public Task<LunixiResponse> OpenAsync(object claim, string actorId, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(claim);
        var actor = Validation.ActorId(actorId, "the analyst recording the claim");
        var body = CanonicalJson.Element(claim);
        Validate(body);
        return client.SendCoreAsync(HttpMethod.Post, Path, body, null, false, Validation.MaxIdempotencyKeyLength, cancellationToken,
            actorId: actor);
    }

    private static void Validate(JsonElement claim)
    {
        if (claim.ValueKind != JsonValueKind.Object) throw new LunixiConfigurationException("UK claim must be an object.");
        RejectUnknown(claim, FraudUkClaimValues.Fields, "UK claim");
        if (!claim.TryGetProperty("role", out _)) throw new LunixiConfigurationException("role is required (sending | receiving).");
        OneOf(claim, "role", FraudUkClaimValues.Roles, "role");
        Iso(claim, "reportedAt", "reportedAt");
        OneOf(claim, "payerType", FraudUkClaimValues.PayerTypes, "payerType");
        OneOf(claim, "reportedBy", FraudUkClaimValues.ReportedBy, "reportedBy");
        OneOf(claim, "scamType", FraudUkClaimValues.ScamTypes, "scamType");
        if (claim.TryGetProperty("currency", out var currency) && !(currency.ValueKind == JsonValueKind.String && currency.GetString() == "GBP"))
            throw new LunixiConfigurationException("UK reimbursement claims are GBP only.");
        if (claim.TryGetProperty("payerStaffCount", out var staff) && !(staff.ValueKind == JsonValueKind.Number && staff.TryGetInt64(out var count) && count >= 0))
            throw new LunixiConfigurationException("payerStaffCount must be a non-negative integer.");
        Minor(claim, "payerTurnoverOrBalanceEurMinor", NonNegativeMinor, "payerTurnoverOrBalanceEurMinor");
        Minor(claim, "payerAnnualIncomeGbpMinor", NonNegativeMinor, "payerAnnualIncomeGbpMinor");
        if (claim.TryGetProperty("linkedClaimIds", out var linked) && !(linked.ValueKind == JsonValueKind.Array && linked.GetArrayLength() <= 20))
            throw new LunixiConfigurationException("linkedClaimIds must be an array of at most 20 ids.");
        if (!claim.TryGetProperty("payments", out var payments) || payments.ValueKind != JsonValueKind.Array ||
            payments.GetArrayLength() is < 1 or > PaymentLimit)
            throw new LunixiConfigurationException($"payments must be an array of 1 to {PaymentLimit} payments.");
        var index = 0;
        foreach (var payment in payments.EnumerateArray())
        {
            var where = $"payments[{index++}]";
            if (payment.ValueKind != JsonValueKind.Object) throw new LunixiConfigurationException($"{where} must be an object.");
            RejectUnknown(payment, FraudUkClaimValues.PaymentFields, where);
            Iso(payment, "executedAt", where + ".executedAt");
            if (!payment.TryGetProperty("amountMinor", out _)) throw new LunixiConfigurationException($"{where}.amountMinor is required.");
            Minor(payment, "amountMinor", PositiveMinor, where + ".amountMinor");
            OneOf(payment, "scheme", FraudUkClaimValues.Schemes, where + ".scheme");
        }
    }

    private static void RejectUnknown(JsonElement value, IReadOnlyList<string> allowed, string where)
    {
        foreach (var property in value.EnumerateObject())
            if (!allowed.Contains(property.Name))
                throw new LunixiConfigurationException($"Unknown {where} field \"{property.Name}\"; the gateway rejects it with 400.");
    }

    private static void OneOf(JsonElement value, string name, IReadOnlyList<string> values, string field)
    {
        if (value.TryGetProperty(name, out var item) && !(item.ValueKind == JsonValueKind.String && values.Contains(item.GetString()!)))
            throw new LunixiConfigurationException($"{field} must be one of: {string.Join(", ", values)}.");
    }

    private static void Iso(JsonElement value, string name, string field)
    {
        if (!value.TryGetProperty(name, out var item) || item.ValueKind != JsonValueKind.String ||
            !DateTimeOffset.TryParse(item.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out _))
            throw new LunixiConfigurationException($"{field} must be an ISO 8601 date-time string.");
    }

    private static void Minor(JsonElement value, string name, Regex pattern, string field)
    {
        if (value.TryGetProperty(name, out var item) && !(item.ValueKind == JsonValueKind.String && pattern.IsMatch(item.GetString()!)))
            throw new LunixiConfigurationException($"{field} must be a minor-unit integer string (e.g. \"250000\"), not a number.");
    }
}
