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

/// <summary>
/// History import (<c>/api/v1/fraud/history-imports</c>): wire values. A job imports up to 13 months of past events, outcome
/// labels, block / trusted list entries and declared customer profiles, in batches. Imported rows are not billed and raise no
/// alerts; counters are built once the job is sealed. Same lists as every other Lunixi SDK.
/// </summary>
public static class FraudHistoryImportValues
{
    /// <summary>What a job imports (<c>kinds</c>); also the <c>kind</c> of <see cref="FraudHistoryImportsClient.UploadAsync"/>.</summary>
    public static IReadOnlyList<string> Kinds { get; } = ["events", "labels", "list_entries", "customer_profiles"];
    /// <summary>Job <c>status</c> values.</summary>
    public static IReadOnlyList<string> Statuses { get; } = ["OPEN", "SEALED", "REBUILDING", "DONE", "FAILED", "CANCELLED", "ROLLED_BACK"];
    /// <summary><c>label</c> of an outcome label row.</summary>
    public static IReadOnlyList<string> LabelOutcomes { get; } = ["fraud", "legit", "loss_non_fraud"];
    /// <summary><c>listType</c> of a list entry row.</summary>
    public static IReadOnlyList<string> ListTypes { get; } = ["block", "trusted"];
    /// <summary>Fields of a create body.</summary>
    public static IReadOnlyList<string> CreateFields { get; } = ["rangeFrom", "cutoverAt", "kinds", "label"];
    /// <summary>Fields of an outcome label row.</summary>
    public static IReadOnlyList<string> LabelFields { get; } = ["eventId", "paymentId", "label", "labeledAt", "reasonCode"];
    /// <summary>Fields of a list entry row.</summary>
    public static IReadOnlyList<string> ListEntryFields { get; } = ["ref", "listType", "dataType", "value", "description", "expiresAt"];
    /// <summary>Fields of a declared customer profile row.</summary>
    public static IReadOnlyList<string> CustomerProfileFields { get; } =
        ["ref", "customerId", "declaredMonthlyIncome", "expectedMonthlyVolume", "declaredAt"];
    /// <summary>ISO-8601 with an explicit offset (<c>Z</c> or <c>±hh:mm</c>), matched case-insensitively; a timestamp without one
    /// is rejected.</summary>
    public const string TimestampPattern = @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}(?::\d{2}(?:\.\d{1,9})?)?(?:Z|[+-]\d{2}:?\d{2})$";
    /// <summary>Events per batch.</summary>
    public const int MaxEventsPerBatch = 500;
    /// <summary>Outcome labels per batch.</summary>
    public const int MaxLabelsPerBatch = 1000;
    /// <summary>List entries per batch.</summary>
    public const int MaxListEntriesPerBatch = 1000;
    /// <summary>Customer profiles per batch.</summary>
    public const int MaxCustomerProfilesPerBatch = 1000;
    /// <summary>Longest import range, in months before <c>cutoverAt</c>.</summary>
    public const int MaxDepthMonths = 13;
    /// <summary>Longest job label.</summary>
    public const int MaxLabelLength = 120;
    /// <summary>Largest <c>batchSeq</c>.</summary>
    public const int MaxBatchSeq = int.MaxValue;
    /// <summary>Largest page of <see cref="FraudHistoryImportsClient.ListAsync"/>.</summary>
    public const int MaxListPageSize = 100;
    /// <summary>Largest page of <see cref="FraudHistoryImportsClient.ListRejectionsAsync"/>.</summary>
    public const int MaxRejectionsPageSize = 500;
}

/// <summary>
/// <c>warnings</c> of a fraud decision (<see cref="FraudClient.EvaluateAsync"/> response, <c>Data.warnings</c>): each names a
/// request field that was missing (<c>field</c>) and the check family that is weaker without it (<c>affects</c>). Warnings are
/// informational: they never change the decision. New codes and families may be added; ignore unknown ones.
/// </summary>
public static class FraudDecisionWarningValues
{
    /// <summary>A request field that would strengthen a check was not sent.</summary>
    public const string FieldMissing = "field_missing";
    /// <summary>Warning <c>code</c> values.</summary>
    public static IReadOnlyList<string> Codes { get; } = [FieldMissing];
    /// <summary>Check families a warning can name (<c>affects</c>).</summary>
    public static IReadOnlyList<string> Affects { get; } =
        ["customer_history", "amount_rules", "outcome_labels", "device_signals", "network_signals", "card_signals", "payee_history"];
}

/// <summary>
/// Card-present (physical POS) wire values. Terminal, store, cashier and card-reading details travel with the decision request
/// in <c>pointOfSale</c> (with channel <c>card_present</c>) and flat on an ingested event. Every field is optional. A value
/// outside a dictionary is dropped from a decision request (the decision still runs) and is a 400 at event ingest. There is no
/// field for a card number, track data, PIN or CVV: identify the card with your own digest or token (<c>payment.cardFingerprint</c>).
/// Ids are letters, digits and <c>. _ : @ / -</c> (1-128 characters); amounts are minor-unit integer strings with a currency.
/// </summary>
public static class FraudCardPresentValues
{
    /// <summary>Channel of a card-present decision request.</summary>
    public const string CardPresentChannel = "card_present";
    /// <summary>Card-present operation kinds (<c>operationKind</c>).</summary>
    public static IReadOnlyList<string> OperationKinds { get; } =
        ["pos_sale", "pos_preauth", "pos_preauth_close", "pos_void", "pos_refund", "pos_unmatched_refund"];
    /// <summary>Payment instrument; separates cards from non-card instruments.</summary>
    public static IReadOnlyList<string> PaymentInstruments { get; } =
        ["card", "meal_card", "gift_card", "city_card", "qr", "wallet", "cash", "bank_transfer", "other"];
    /// <summary>How the card was read at the terminal.</summary>
    public static IReadOnlyList<string> EntryModes { get; } = ["chip", "contactless", "swipe", "manual", "qr", "other"];
    /// <summary>Cardholder verification method (CVM).</summary>
    public static IReadOnlyList<string> CardholderVerifications { get; } = ["pin", "signature", "consumer_device", "none"];
    /// <summary>Card type.</summary>
    public static IReadOnlyList<string> CardTypes { get; } = ["credit", "debit", "prepaid"];
    /// <summary>Terminal events at event ingest; not money movements.</summary>
    public static IReadOnlyList<string> TerminalEventTypes { get; } =
        ["terminal_relocated", "terminal_bank_list_changed", "terminal_software_changed", "terminal_went_offline",
         "terminal_came_online", "terminal_paired", "terminal_pairing_rejected", "terminal_key_rotated"];
    /// <summary>Cashier events at event ingest.</summary>
    public static IReadOnlyList<string> CashierEventTypes { get; } = ["cashier_login_failed", "cashier_locked"];
    /// <summary>The bank's end-of-day versus your system; needs <c>settlement.bankCount</c> or <c>settlement.bankAmount</c>.</summary>
    public const string SettlementEventType = "settlement_reported";
    /// <summary>Every card-present context event type accepted by event ingest.</summary>
    public static IReadOnlyList<string> ContextEventTypes { get; } = [.. TerminalEventTypes, .. CashierEventTypes, SettlementEventType];
    /// <summary>Keys of <c>pointOfSale</c>.</summary>
    public static IReadOnlyList<string> PointOfSaleFields { get; } =
        ["terminalId", "terminalLocation", "storeId", "registerId", "cashierId", "timezone", "paymentInstrument", "entryMode",
         "cardholderVerification", "offlineApproved", "fallbackUsed", "cardType", "cardDomestic", "terminalSoftwareVersion", "original"];
    /// <summary>Keys of <c>pointOfSale.terminalLocation</c>.</summary>
    public static IReadOnlyList<string> PointOfSaleLocationFields { get; } = ["country", "city", "district"];
    /// <summary>Keys of <c>original</c>: the original transaction of a refund, void or pre-authorization close.</summary>
    public static IReadOnlyList<string> PointOfSaleOriginalFields { get; } =
        ["paymentId", "transactionRef", "occurredAt", "amount", "currency", "terminalId", "storeId", "cashierId", "cardFingerprint"];
    /// <summary>Card-present fields that sit flat on an ingested event.</summary>
    public static IReadOnlyList<string> EventFields { get; } =
        ["terminalCountry", "terminalCity", "terminalDistrict", "terminalTimezone", "terminalSoftwareVersion", "storeId", "registerId",
         "cashierId", "paymentInstrument", "entryMode", "cardholderVerification", "offlineApproved", "fallbackUsed", "cardType",
         "cardDomestic", "cardCountry", "original", "settlement"];
    /// <summary>Keys of an event's <c>settlement</c> object.</summary>
    public static IReadOnlyList<string> SettlementFields { get; } =
        ["businessDate", "bankCount", "bankAmount", "systemCount", "systemAmount", "currency"];
}
