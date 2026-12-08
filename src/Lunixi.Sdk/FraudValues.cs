namespace Lunixi;

/// <summary>Fraud webhook event types, in catalogue order.</summary>
public static class FraudEvents
{
    /// <summary><c>fraud.flow.async_completed</c></summary>
    public const string FlowAsyncCompleted = "fraud.flow.async_completed";
    /// <summary><c>fraud.flow.action_triggered</c></summary>
    public const string FlowActionTriggered = "fraud.flow.action_triggered";
    /// <summary><c>fraud.quota.threshold_reached</c></summary>
    public const string QuotaThresholdReached = "fraud.quota.threshold_reached";
    /// <summary><c>fraud.alert.triggered</c></summary>
    public const string AlertTriggered = "fraud.alert.triggered";
    /// <summary><c>fraud.service.degraded</c></summary>
    public const string ServiceDegraded = "fraud.service.degraded";
    /// <summary><c>fraud.service.recovered</c></summary>
    public const string ServiceRecovered = "fraud.service.recovered";
    /// <summary><c>fraud.report.ready</c>: a scheduled report is ready. Reports requested manually do not send this event.</summary>
    public const string ReportReady = "fraud.report.ready";
    /// <summary>
    /// <c>fraud.uk_claim.deadline</c>: a UK APP claim obligation (receiving-firm notice, reimbursement, hard close) is due soon
    /// or overdue. The obligation is one of <see cref="FraudUkClaimValues.DeadlineKinds"/>.
    /// </summary>
    public const string UkClaimDeadline = "fraud.uk_claim.deadline";
    /// <summary>Every fraud webhook event type.</summary>
    public static IReadOnlyList<string> All { get; } =
        [FlowAsyncCompleted, FlowActionTriggered, QuotaThresholdReached, AlertTriggered, ServiceDegraded, ServiceRecovered, ReportReady, UkClaimDeadline];
}

/// <summary>
/// Wire values of a UK APP reimbursement claim (<c>POST /api/v1/fraud/uk-claims</c>). The gateway answers an unknown key with
/// HTTP 400; <see cref="FraudUkClaimsClient.OpenAsync"/> uses these lists to fail locally with the offending key name.
/// </summary>
public static class FraudUkClaimValues
{
    /// <summary>Fields of the claim body.</summary>
    public static IReadOnlyList<string> Fields { get; } =
    [
        "role", "reportedAt", "externalClaimRef", "linkedClaimIds", "subMerchantRef", "victimRef", "payerType", "payerStaffCount",
        "payerTurnoverOrBalanceEurMinor", "payerAnnualIncomeGbpMinor", "reportedBy", "scamType", "currency", "counterpartyPspCode",
        "payments",
    ];
    /// <summary>Fields of one <c>payments</c> entry.</summary>
    public static IReadOnlyList<string> PaymentFields { get; } =
    [
        "paymentRef", "fraudDecisionLogId", "traceId", "scheme", "executedAt", "amountMinor", "receivingPspCode", "payeeIban",
        "payeeSortCode", "payeeAccountNumber", "warningRecord", "delayRecord",
    ];
    /// <summary><c>role</c>: your side of the payment.</summary>
    public static IReadOnlyList<string> Roles { get; } = ["sending", "receiving"];
    /// <summary><c>payerType</c></summary>
    public static IReadOnlyList<string> PayerTypes { get; } = ["individual", "micro_enterprise", "charity", "business_other"];
    /// <summary><c>reportedBy</c></summary>
    public static IReadOnlyList<string> ReportedBy { get; } = ["victim", "agent"];
    /// <summary><c>scamType</c></summary>
    public static IReadOnlyList<string> ScamTypes { get; } =
    [
        "impersonation_bank_police", "impersonation_other", "investment", "romance", "purchase", "advance_fee", "invoice_mandate",
        "ceo_fraud", "other",
    ];
    /// <summary><c>payments[].scheme</c></summary>
    public static IReadOnlyList<string> Schemes { get; } = ["faster_payments", "chaps", "bacs", "sepa", "swift", "on_us", "card", "other"];
    /// <summary>Deadline kinds carried by the <see cref="FraudEvents.UkClaimDeadline"/> webhook event.</summary>
    public static IReadOnlyList<string> DeadlineKinds { get; } = ["receiving_notify", "reimburse", "hard_close"];
}

/// <summary>
/// Named lists (<c>/api/v1/fraud/named-lists</c>): wire values. A list is referenced in a rule value as <c>@list:&lt;slug&gt;</c>
/// and resolved at decision time. Same lists as every other Lunixi SDK.
/// </summary>
public static class FraudNamedListValues
{
    /// <summary>Kinds of values a list holds (<c>valueKind</c>); it cannot be changed later.</summary>
    public static IReadOnlyList<string> ValueKinds { get; } =
    [
        "country", "currency", "mcc", "bin", "ip", "asn", "customer_id", "terminal_id", "text", "email", "phone", "tc_number",
        "card_fingerprint",
    ];
    /// <summary>Kinds stored only as a keyed digest plus a mask; their values are returned masked.</summary>
    public static IReadOnlyList<string> PersonalDataKinds { get; } = ["email", "phone", "tc_number", "card_fingerprint"];
    /// <summary>Per-row result of <see cref="FraudNamedListsClient.AddItemsAsync"/> (<c>rows[].verdict</c>).</summary>
    public static IReadOnlyList<string> ItemVerdicts { get; } = ["new", "duplicate_in_request", "already_listed", "invalid"];
    /// <summary><c>reason</c> of an <c>invalid</c> row.</summary>
    public static IReadOnlyList<string> ItemReasons { get; } = ["invalid_value", "note_too_long", "invalid_expires_at"];
    /// <summary><c>scope</c> values; platform lists are read-only.</summary>
    public static IReadOnlyList<string> Scopes { get; } = ["platform", "merchant"];
    /// <summary><c>status</c> values.</summary>
    public static IReadOnlyList<string> Statuses { get; } = ["ACTIVE", "ARCHIVED"];
    /// <summary>Fields of a create body.</summary>
    public static IReadOnlyList<string> CreateFields { get; } = ["slug", "label", "valueKind", "description"];
    /// <summary>Fields of an update body.</summary>
    public static IReadOnlyList<string> UpdateFields { get; } = ["label", "description"];
    /// <summary>Fields of one added value.</summary>
    public static IReadOnlyList<string> ItemFields { get; } = ["value", "note", "expiresAt"];
    /// <summary>Fields of a remove body.</summary>
    public static IReadOnlyList<string> RemoveFields { get; } = ["values", "itemIds"];
    /// <summary>Precedes the slug in a rule value.</summary>
    public const string ReferencePrefix = "@list:";
    /// <summary>Reference name: a lowercase letter, then 1-63 lowercase letters, digits or underscores.</summary>
    public const string SlugPattern = "^[a-z][a-z0-9_]{1,63}$";
    /// <summary>Active lists per merchant.</summary>
    public const int MaxListsPerMerchant = 200;
    /// <summary>Values per list.</summary>
    public const int MaxItemsPerList = 100000;
    /// <summary>Values added or removed in one call.</summary>
    public const int MaxItemsPerCall = 5000;
    /// <summary>Longest label.</summary>
    public const int MaxLabelLength = 120;
    /// <summary>Longest description.</summary>
    public const int MaxDescriptionLength = 500;
    /// <summary>Longest note of a value.</summary>
    public const int MaxNoteLength = 200;
    /// <summary>Longest value.</summary>
    public const int MaxValueLength = 256;
    /// <summary>Largest page of <see cref="FraudNamedListsClient.ListItemsAsync"/>.</summary>
    public const int MaxPageSize = 500;
}
