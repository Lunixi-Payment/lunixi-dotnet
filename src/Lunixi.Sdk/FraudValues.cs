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
