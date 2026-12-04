namespace Lunixi;

/// <summary>
/// Status of a bank connection. Data is read only while a connection is <c>ACTIVE</c> or <c>DEGRADED</c> (the last reads from
/// the bank failed, so the data may be older; see the account's <c>freshness</c>). <see cref="BankConnectClient.RequestSyncAsync"/>
/// on any other status is 409 <c>bank_connect.connection.not_active</c>.
/// </summary>
public static class BankConnectionStatuses
{
    /// <summary><c>PENDING_DOCUMENTS</c></summary>
    public const string PendingDocuments = "PENDING_DOCUMENTS";
    /// <summary><c>UNDER_REVIEW</c></summary>
    public const string UnderReview = "UNDER_REVIEW";
    /// <summary><c>PENDING_SETUP</c></summary>
    public const string PendingSetup = "PENDING_SETUP";
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary><c>DEGRADED</c></summary>
    public const string Degraded = "DEGRADED";
    /// <summary><c>SUSPENDED</c></summary>
    public const string Suspended = "SUSPENDED";
    /// <summary><c>DISCONNECTED</c></summary>
    public const string Disconnected = "DISCONNECTED";
    /// <summary>Every connection status.</summary>
    public static IReadOnlyList<string> All { get; } = [PendingDocuments, UnderReview, PendingSetup, Active, Degraded, Suspended, Disconnected];
}

/// <summary>Status of a connected bank account.</summary>
public static class BankAccountStatuses
{
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary><c>INACTIVE</c></summary>
    public const string Inactive = "INACTIVE";
    /// <summary>Every account status.</summary>
    public static IReadOnlyList<string> All { get; } = [Active, Inactive];
}

/// <summary>Money in (<c>CREDIT</c>) or out (<c>DEBIT</c>) of an account; <c>amountMinor</c> is always positive.</summary>
public static class BankTransactionDirections
{
    /// <summary><c>CREDIT</c></summary>
    public const string Credit = "CREDIT";
    /// <summary><c>DEBIT</c></summary>
    public const string Debit = "DEBIT";
    /// <summary>Both directions.</summary>
    public static IReadOnlyList<string> All { get; } = [Credit, Debit];
}

/// <summary>Lunixi's bank-independent transaction type (<c>canonicalType</c>).</summary>
public static class BankTransactionTypes
{
    /// <summary><c>TRANSFER_IN</c></summary>
    public const string TransferIn = "TRANSFER_IN";
    /// <summary><c>TRANSFER_OUT</c></summary>
    public const string TransferOut = "TRANSFER_OUT";
    /// <summary><c>INTERNAL_IN</c></summary>
    public const string InternalIn = "INTERNAL_IN";
    /// <summary><c>INTERNAL_OUT</c></summary>
    public const string InternalOut = "INTERNAL_OUT";
    /// <summary><c>POS_SETTLEMENT</c></summary>
    public const string PosSettlement = "POS_SETTLEMENT";
    /// <summary><c>POS_SETTLEMENT_REFUND</c></summary>
    public const string PosSettlementRefund = "POS_SETTLEMENT_REFUND";
    /// <summary><c>FEE</c></summary>
    public const string Fee = "FEE";
    /// <summary><c>TAX</c></summary>
    public const string Tax = "TAX";
    /// <summary><c>CASH_IN</c></summary>
    public const string CashIn = "CASH_IN";
    /// <summary><c>CASH_OUT</c></summary>
    public const string CashOut = "CASH_OUT";
    /// <summary><c>CARD</c></summary>
    public const string Card = "CARD";
    /// <summary><c>LOAN</c></summary>
    public const string Loan = "LOAN";
    /// <summary><c>FX</c></summary>
    public const string Fx = "FX";
    /// <summary><c>INTEREST</c></summary>
    public const string Interest = "INTEREST";
    /// <summary><c>OTHER</c></summary>
    public const string Other = "OTHER";
    /// <summary>Every transaction type.</summary>
    public static IReadOnlyList<string> All { get; } =
        [TransferIn, TransferOut, InternalIn, InternalOut, PosSettlement, PosSettlementRefund, Fee, Tax, CashIn, CashOut, Card, Loan, Fx, Interest, Other];
}

/// <summary>Whether a bank can be connected (<c>availability</c>); connections are started in the Lunixi dashboard.</summary>
public static class BankAvailabilities
{
    /// <summary><c>AVAILABLE</c></summary>
    public const string Available = "AVAILABLE";
    /// <summary><c>COMING_SOON</c></summary>
    public const string ComingSoon = "COMING_SOON";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Available, ComingSoon];
}

/// <summary>
/// What a bank, a bank's provider or a connection offers (<c>capabilities</c>). <c>OUTGOING_TRANSFER</c> and
/// <c>FX_EXCHANGE</c> open <see cref="BankConnectClient.Transfers"/> and <see cref="BankConnectClient.Fx"/>;
/// <c>POS_ACQUIRING</c> opens <see cref="BankConnectClient.PosAccounts"/>. A connection's <c>capabilities</c> lists only the
/// features that are on (<see cref="BankCapabilityStatuses.Enabled"/>); its <c>capabilityStatus</c> says why the others are not.
/// Features are turned on and off in the Lunixi dashboard.
/// </summary>
public static class BankCapabilities
{
    /// <summary><c>ACCOUNT_LIST</c></summary>
    public const string AccountList = "ACCOUNT_LIST";
    /// <summary><c>BALANCE</c></summary>
    public const string Balance = "BALANCE";
    /// <summary><c>TRANSACTIONS</c></summary>
    public const string Transactions = "TRANSACTIONS";
    /// <summary><c>OUTGOING_TRANSFER</c></summary>
    public const string OutgoingTransfer = "OUTGOING_TRANSFER";
    /// <summary><c>FX_EXCHANGE</c></summary>
    public const string FxExchange = "FX_EXCHANGE";
    /// <summary><c>POS_ACQUIRING</c>: the bank's merchant (POS) records are read (<see cref="BankConnectClient.PosAccounts"/>). It can be turned off like any other feature.</summary>
    public const string PosAcquiring = "POS_ACQUIRING";
    /// <summary>Every capability.</summary>
    public static IReadOnlyList<string> All { get; } = [AccountList, Balance, Transactions, OutgoingTransfer, FxExchange, PosAcquiring];
}

/// <summary>
/// What kind of provider connects a bank (<c>kind</c> of a bank's <c>providers[]</c>): the bank's own channel
/// (<c>BANK_DIRECT</c>), an aggregator (<c>AGGREGATOR</c>) or the test bank (<c>SIMULATOR</c>). A later release may add kinds;
/// keep an unknown one.
/// </summary>
public static class BankProviderKinds
{
    /// <summary><c>BANK_DIRECT</c></summary>
    public const string BankDirect = "BANK_DIRECT";
    /// <summary><c>AGGREGATOR</c></summary>
    public const string Aggregator = "AGGREGATOR";
    /// <summary><c>SIMULATOR</c></summary>
    public const string Simulator = "SIMULATOR";
    /// <summary>Every provider kind.</summary>
    public static IReadOnlyList<string> All { get; } = [BankDirect, Aggregator, Simulator];
}

/// <summary>
/// How a connection through a provider is set up (<c>onboardingMode</c> of a bank's <c>providers[]</c>): <c>MANUAL</c> (set
/// up through the bank or a branch) or <c>API</c> (you enter the provider's credentials in the dashboard).
/// </summary>
public static class BankOnboardingModes
{
    /// <summary><c>MANUAL</c></summary>
    public const string Manual = "MANUAL";
    /// <summary><c>API</c></summary>
    public const string Api = "API";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Manual, Api];
}

/// <summary>
/// State of one feature of a connection (<c>status</c> of a connection's <c>capabilityStatus[]</c>, one row per feature with
/// <c>capability</c>, <c>status</c>, optional <c>reason</c> and <c>since</c>). Only <c>ENABLED</c> features are listed in the
/// connection's <c>capabilities</c>. A later release may add states; treat an unknown one as not enabled.
/// </summary>
public static class BankCapabilityStatuses
{
    /// <summary><c>ENABLED</c>: the feature is on.</summary>
    public const string Enabled = "ENABLED";
    /// <summary><c>DISABLED</c>: you turned the feature off in the dashboard.</summary>
    public const string Disabled = "DISABLED";
    /// <summary><c>SETUP_REQUIRED</c>: the connection's credentials or signing certificate do not cover the feature yet.</summary>
    public const string SetupRequired = "SETUP_REQUIRED";
    /// <summary><c>BANK_DENIED</c>: the bank refused access to the feature; the other features keep working.</summary>
    public const string BankDenied = "BANK_DENIED";
    /// <summary><c>UNAVAILABLE</c>: the connection's provider does not offer the feature.</summary>
    public const string Unavailable = "UNAVAILABLE";
    /// <summary>Every feature state.</summary>
    public static IReadOnlyList<string> All { get; } = [Enabled, Disabled, SetupRequired, BankDenied, Unavailable];
}

/// <summary>Why a feature of a connection is not enabled (<c>reason</c> of <c>capabilityStatus[]</c>). A later release may add codes; keep an unknown one.</summary>
public static class BankCapabilityStatusReasons
{
    /// <summary><c>merchant_disabled</c>: you turned the feature off.</summary>
    public const string MerchantDisabled = "merchant_disabled";
    /// <summary><c>credential_fields</c>: the credentials lack the fields the feature needs.</summary>
    public const string CredentialFields = "credential_fields";
    /// <summary><c>signing_certificate</c>: the feature's signing certificate is not active.</summary>
    public const string SigningCertificate = "signing_certificate";
    /// <summary><c>provider_denied</c>: the bank did not grant access to the feature.</summary>
    public const string ProviderDenied = "provider_denied";
    /// <summary><c>not_supported_by_provider</c>: the provider does not offer the feature.</summary>
    public const string NotSupportedByProvider = "not_supported_by_provider";
    /// <summary>Every reason code.</summary>
    public static IReadOnlyList<string> All { get; } = [MerchantDisabled, CredentialFields, SigningCertificate, ProviderDenied, NotSupportedByProvider];
}

/// <summary>
/// Codes of a connection's <c>statusReasonCode</c> that the SDK names. The field carries other short codes too; keep an
/// unknown one.
/// </summary>
public static class BankConnectionStatusReasons
{
    /// <summary>
    /// <c>provider_migrated</c>: the connection was moved to another provider and is <c>DISCONNECTED</c>; the new connection is
    /// announced by <see cref="BankConnectionEvents.ProviderChanged"/>.
    /// </summary>
    public const string ProviderMigrated = "provider_migrated";
    /// <summary>The codes named here.</summary>
    public static IReadOnlyList<string> All { get; } = [ProviderMigrated];
}

/// <summary>How an account of the previous connection was matched to the new one (<c>matchedBy</c> of <see cref="BankConnectionAccountLink"/>).</summary>
public static class BankAccountLinkMatchedBy
{
    /// <summary><c>IBAN</c></summary>
    public const string Iban = "IBAN";
    /// <summary><c>ACCOUNT_NUMBER</c></summary>
    public const string AccountNumber = "ACCOUNT_NUMBER";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Iban, AccountNumber];
}

/// <summary>
/// Bank connection webhook event types (product <c>BANK_CONNECT</c>), delivered in the same signed envelope as every Lunixi
/// webhook (verify with <see cref="WebhookVerifier"/>, read with <see cref="BankConnectionProviderChangedData.FromWebhook"/>).
/// </summary>
public static class BankConnectionEvents
{
    /// <summary>
    /// <c>bank_connection.provider_changed</c>: a connection was moved to another provider of the same bank. The previous
    /// connection becomes <c>DISCONNECTED</c> (<see cref="BankConnectionStatusReasons.ProviderMigrated"/>), a new connection
    /// takes its place, and <c>accountLinks</c> maps each previous account id to the new one. Once per move; the event id is the
    /// same on every redelivery.
    /// </summary>
    public const string ProviderChanged = "bank_connection.provider_changed";
    /// <summary>Subscription pattern covering every bank connection event.</summary>
    public const string AllEvents = "bank_connection.*";
    /// <summary>Every bank connection event type.</summary>
    public static IReadOnlyList<string> All { get; } = [ProviderChanged];
}

/// <summary>Bank-connect error codes (<see cref="LunixiApiException.Code"/>) the SDK names.</summary>
public static class BankConnectErrorCodes
{
    /// <summary>
    /// 409 <c>bank_connect.capability.disabled</c>: the feature is turned off on this connection (<c>details.capability</c>);
    /// transfer and exchange calls answer it when <c>OUTGOING_TRANSFER</c> or <c>FX_EXCHANGE</c> is off. Turn it on in the dashboard.
    /// </summary>
    public const string CapabilityDisabled = "bank_connect.capability.disabled";
    /// <summary>
    /// 409 <c>bank_connect.capability.in_use_by_collection</c>: <c>TRANSACTIONS</c> cannot be turned off while bank transfer
    /// collection is on for the connection's accounts (<c>details.accountIds</c>); turn the collection off first.
    /// </summary>
    public const string CapabilityInUseByCollection = "bank_connect.capability.in_use_by_collection";
    /// <summary>
    /// 409 <c>bank_connect.connection.provider_not_available</c>: the connection's provider is no longer available for this
    /// bank; change the provider in the dashboard.
    /// </summary>
    public const string ProviderNotAvailable = "bank_connect.connection.provider_not_available";
    /// <summary>Every code named here.</summary>
    public static IReadOnlyList<string> All { get; } = [CapabilityDisabled, CapabilityInUseByCollection, ProviderNotAvailable];
}

/// <summary><c>syncStatus</c> of <see cref="BankConnectClient.RequestSyncAsync"/>: <c>QUEUED</c> runs now or already waits, <c>SCHEDULED</c> runs at <c>scheduledAt</c>.</summary>
public static class BankSyncStatuses
{
    /// <summary><c>QUEUED</c></summary>
    public const string Queued = "QUEUED";
    /// <summary><c>SCHEDULED</c></summary>
    public const string Scheduled = "SCHEDULED";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Queued, Scheduled];
}

/// <summary>
/// Bank-account webhook event types, delivered in the same signed envelope as every Lunixi webhook (verify with
/// <see cref="WebhookVerifier"/>, read with <see cref="BankAccountTransactionReceivedData.FromWebhook"/>).
/// </summary>
public static class BankConnectEvents
{
    /// <summary>
    /// <c>bank_account.transaction.received</c>: a new transaction (CREDIT or DEBIT) was read from one of your connected
    /// accounts, once per transaction; the history loaded when an account is first connected does not send it. The event id
    /// is the same on every redelivery: deduplicate on it.
    /// </summary>
    public const string TransactionReceived = "bank_account.transaction.received";
    /// <summary>Subscription pattern covering every bank-account event.</summary>
    public const string AllEvents = "bank_account.*";
    /// <summary>Every bank-account event type.</summary>
    public static IReadOnlyList<string> All { get; } = [TransactionReceived];
}

/// <summary>
/// Status of an outgoing transfer. <c>PENDING_OTP</c>: started in the dashboard, waiting for the user's e-mail code (an API-key
/// transfer never has it). <c>SUBMITTED</c>: queued or sent to the bank. <c>PROCESSING</c>: the bank is processing it.
/// <c>COMPLETED</c>: the bank completed it; it can still become <c>RETURNED</c>. <c>FAILED</c>, <c>RETURNED</c> and
/// <c>CANCELED</c> are final.
/// </summary>
public static class BankTransferStatuses
{
    /// <summary><c>PENDING_OTP</c></summary>
    public const string PendingOtp = "PENDING_OTP";
    /// <summary><c>SUBMITTED</c></summary>
    public const string Submitted = "SUBMITTED";
    /// <summary><c>PROCESSING</c></summary>
    public const string Processing = "PROCESSING";
    /// <summary><c>COMPLETED</c></summary>
    public const string Completed = "COMPLETED";
    /// <summary><c>FAILED</c></summary>
    public const string Failed = "FAILED";
    /// <summary><c>RETURNED</c></summary>
    public const string Returned = "RETURNED";
    /// <summary><c>CANCELED</c></summary>
    public const string Canceled = "CANCELED";
    /// <summary>Every transfer status.</summary>
    public static IReadOnlyList<string> All { get; } = [PendingOtp, Submitted, Processing, Completed, Failed, Returned, Canceled];
}

/// <summary>The rail the bank chose for a transfer: own accounts, same bank, FAST, EFT; <c>UNKNOWN</c> until the bank says.</summary>
public static class BankTransferRails
{
    /// <summary><c>INTERNAL</c></summary>
    public const string Internal = "INTERNAL";
    /// <summary><c>INTRABANK</c></summary>
    public const string Intrabank = "INTRABANK";
    /// <summary><c>FAST</c></summary>
    public const string Fast = "FAST";
    /// <summary><c>EFT</c></summary>
    public const string Eft = "EFT";
    /// <summary><c>UNKNOWN</c></summary>
    public const string Unknown = "UNKNOWN";
    /// <summary>Every rail.</summary>
    public static IReadOnlyList<string> All { get; } = [Internal, Intrabank, Fast, Eft, Unknown];
}

/// <summary>When a previewed transfer arrives (<c>arrival</c> of <see cref="BankTransferClient.PreviewAsync"/>): <c>INSTANT</c> (own account, same bank, FAST) or <c>BANK_HOURS</c> (EFT).</summary>
public static class BankTransferArrivals
{
    /// <summary><c>INSTANT</c></summary>
    public const string Instant = "INSTANT";
    /// <summary><c>BANK_HOURS</c></summary>
    public const string BankHours = "BANK_HOURS";
    /// <summary><c>UNKNOWN</c></summary>
    public const string Unknown = "UNKNOWN";
    /// <summary>Every arrival.</summary>
    public static IReadOnlyList<string> All { get; } = [Instant, BankHours, Unknown];
}

/// <summary>The receiving bank's FAST status in a route preview (<c>fastStatus</c>); <c>UNKNOWN</c> means EFT is used (the safe default).</summary>
public static class BankFastStatuses
{
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary><c>NOT_PARTICIPANT</c></summary>
    public const string NotParticipant = "NOT_PARTICIPANT";
    /// <summary><c>OUT_OF_SERVICE</c></summary>
    public const string OutOfService = "OUT_OF_SERVICE";
    /// <summary><c>UNKNOWN</c></summary>
    public const string Unknown = "UNKNOWN";
    /// <summary>Every FAST status.</summary>
    public static IReadOnlyList<string> All { get; } = [Active, NotParticipant, OutOfService, Unknown];
}

/// <summary>Machine codes in <c>notes</c> of <see cref="BankTransferClient.PreviewAsync"/>: why a route was chosen. Keep an unknown code.</summary>
public static class BankTransferPreviewNotes
{
    /// <summary><c>own_account_internal</c></summary>
    public const string OwnAccountInternal = "own_account_internal";
    /// <summary><c>own_account_other_connection</c></summary>
    public const string OwnAccountOtherConnection = "own_account_other_connection";
    /// <summary><c>own_account_currency_mismatch</c></summary>
    public const string OwnAccountCurrencyMismatch = "own_account_currency_mismatch";
    /// <summary><c>fast_limit_exceeded</c></summary>
    public const string FastLimitExceeded = "fast_limit_exceeded";
    /// <summary><c>fast_receiver_not_participant</c></summary>
    public const string FastReceiverNotParticipant = "fast_receiver_not_participant";
    /// <summary><c>fast_receiver_out_of_service</c></summary>
    public const string FastReceiverOutOfService = "fast_receiver_out_of_service";
    /// <summary><c>fast_participants_unknown</c></summary>
    public const string FastParticipantsUnknown = "fast_participants_unknown";
    /// <summary><c>fast_sender_identity_missing</c></summary>
    public const string FastSenderIdentityMissing = "fast_sender_identity_missing";
    /// <summary><c>eft_large_amount_description_required</c></summary>
    public const string EftLargeAmountDescriptionRequired = "eft_large_amount_description_required";
    /// <summary>Every note code.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        OwnAccountInternal, OwnAccountOtherConnection, OwnAccountCurrencyMismatch, FastLimitExceeded, FastReceiverNotParticipant,
        FastReceiverOutOfService, FastParticipantsUnknown, FastSenderIdentityMissing, EftLargeAmountDescriptionRequired,
    ];
}

/// <summary>Where a transfer or an exchange order was started (<c>initiatedVia</c>).</summary>
public static class BankTransferInitiatedVia
{
    /// <summary><c>PANEL</c></summary>
    public const string Panel = "PANEL";
    /// <summary><c>API</c></summary>
    public const string Api = "API";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Panel, Api];
}

/// <summary>Status of a currency exchange order; an order is created <c>SUBMITTED</c>.</summary>
public static class BankFxOrderStatuses
{
    /// <summary><c>SUBMITTED</c></summary>
    public const string Submitted = "SUBMITTED";
    /// <summary><c>COMPLETED</c></summary>
    public const string Completed = "COMPLETED";
    /// <summary><c>FAILED</c></summary>
    public const string Failed = "FAILED";
    /// <summary>Every exchange order status.</summary>
    public static IReadOnlyList<string> All { get; } = [Submitted, Completed, Failed];
}

/// <summary>Which amount of an exchange quote you fixed (<c>requestedSide</c>): <c>SOURCE</c> (sell amount) or <c>TARGET</c> (buy amount).</summary>
public static class BankFxRequestedSides
{
    /// <summary><c>SOURCE</c></summary>
    public const string Source = "SOURCE";
    /// <summary><c>TARGET</c></summary>
    public const string Target = "TARGET";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Source, Target];
}

/// <summary>
/// Outgoing transfer webhook event types (product <c>BANK_CONNECT</c>, read with <see cref="BankTransferWebhookData.FromWebhook"/>).
/// One event per transfer and type; the event id is the same on every redelivery. They are distinct from the payment
/// <c>payment.bank_transfer.*</c> events (<see cref="PaymentBankTransferEvents"/>). Exchange orders have no webhook.
/// </summary>
public static class BankTransferEvents
{
    /// <summary><c>bank_transfer.created</c>: a transfer was created (API: <c>SUBMITTED</c>; dashboard: <c>PENDING_OTP</c>).</summary>
    public const string Created = "bank_transfer.created";
    /// <summary><c>bank_transfer.completed</c>: the bank completed the transfer.</summary>
    public const string Completed = "bank_transfer.completed";
    /// <summary><c>bank_transfer.failed</c>: the transfer failed; <c>failureCode</c> says why.</summary>
    public const string Failed = "bank_transfer.failed";
    /// <summary><c>bank_transfer.returned</c>: the receiving bank sent a completed transfer back.</summary>
    public const string Returned = "bank_transfer.returned";
    /// <summary>Subscription pattern covering every transfer event.</summary>
    public const string AllEvents = "bank_transfer.*";
    /// <summary>Every transfer event type.</summary>
    public static IReadOnlyList<string> All { get; } = [Created, Completed, Failed, Returned];
}

/// <summary>
/// Query filters of the bank-connect read routes (the gateway rejects any other with 400) and their limits. The filter lists
/// are the Node SDK's <c>BANK_CONNECT_FILTERS</c>.
/// </summary>
public static class BankConnectFilters
{
    /// <summary>Largest page (<c>limit</c> 1–100; the gateway's default is 25).</summary>
    public const int MaxLimit = 100;
    /// <summary>Most account ids one <c>accountId</c> filter may carry.</summary>
    public const int MaxAccountIds = 100;
    /// <summary>Widest <c>bookedFrom</c> … <c>bookedTo</c> window of one transaction request, in days.</summary>
    public const int BookedRangeMaxDays = 92;
    /// <summary>Longest cursor the gateway accepts.</summary>
    public const int CursorMaxLength = 2048;

    /// <summary>Filters by list route name.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["listBanks"] = ["limit", "cursor"],
        ["listConnections"] = ["limit", "cursor", "status", "bankId"],
        ["listAccounts"] = ["limit", "cursor", "connectionId", "bankId", "currency", "status"],
        ["listBalances"] = ["limit", "cursor", "accountId", "currency"],
        ["listTransactions"] = ["limit", "cursor", "accountId", "bookedFrom", "bookedTo", "direction", "minAmountMinor", "maxAmountMinor", "canonicalType"],
    };
}

/// <summary>
/// Transfer, saved recipient and exchange routes (<c>/api/v1/bank-connect</c>): the single source of method, path, body fields,
/// query fields and the <c>Idempotency-Key</c> rule of <see cref="BankTransferClient"/>, <see cref="BankTransferRecipientClient"/>
/// and <see cref="BankFxClient"/> (the gateway runs
/// with <c>forbidNonWhitelisted</c>: any other field is a 400). Every route is signed and needs <c>bank-connect:transfer</c>
/// plus a key with an IP allowlist. The table is the Node SDK's <c>BANK_TRANSFER_ROUTES</c>, row for row, and the shared
/// catalog's group of the same name.
/// </summary>
public static class BankTransferRoutes
{
    /// <summary><c>Idempotency-Key</c> of a transfer or an exchange order: 8–200 printable ASCII characters.</summary>
    public const string IdempotencyKeyPattern = @"^[\x21-\x7E]{8,200}$";
    /// <summary><c>paymentPurpose</c>: a code from <see cref="BankTransferClient.ListPurposesAsync"/>.</summary>
    public const string PaymentPurposePattern = "^[A-Za-z0-9_]{1,64}$";
    /// <summary>Longest <c>description</c> of a transfer or an exchange order, in characters.</summary>
    public const int DescriptionMaxLength = 140;
    /// <summary>Shortest <c>receiverName</c>, in characters.</summary>
    public const int ReceiverNameMinLength = 2;
    /// <summary>Longest <c>receiverName</c>, in characters.</summary>
    public const int ReceiverNameMaxLength = 140;
    /// <summary>Longest <c>receiverIban</c> the gateway accepts (spaces included); the service checks the TR IBAN checksum.</summary>
    public const int IbanMaxLength = 42;
    /// <summary>Longest <c>nickname</c> of a saved recipient, in characters.</summary>
    public const int RecipientNicknameMaxLength = 64;
    /// <summary>Longest <c>q</c> filter of <see cref="BankTransferRecipientClient.ListAsync"/>, in characters.</summary>
    public const int RecipientSearchMaxLength = 64;

    /// <summary>
    /// The receiver of a transfer or a preview: exactly one of <c>receiverIban</c> (typed IBAN), <c>recipientId</c> (a saved
    /// recipient) or <c>receiverAccountId</c> (your own account on the same connection: internal transfer).
    /// </summary>
    public static IReadOnlyList<string> ReceiverFields { get; } = ["receiverIban", "recipientId", "receiverAccountId"];

    private const string Base = "/api/v1/bank-connect";

    /// <summary>Every route by name, in the Node table's order.</summary>
    public static IReadOnlyDictionary<string, LunixiRoute> All { get; } = new OrderedRoutes
    {
        ["listTransferPurposes"] = LunixiRoute.Get(Base + "/transfer-purposes").WithQuery("connectionId"),
        ["previewTransfer"] = LunixiRoute.Post(Base + "/transfers/preview").WithRequired("accountId", "amountMinor")
            .WithOptional("receiverIban", "recipientId", "receiverAccountId", "currency"),
        ["createTransfer"] = LunixiRoute.Post(Base + "/transfers").Keyed().WithRequired("accountId", "amountMinor")
            .WithOptional("receiverIban", "recipientId", "receiverAccountId", "receiverName", "currency", "paymentPurpose", "description", "saveRecipient"),
        ["listTransfers"] = LunixiRoute.Get(Base + "/transfers").WithQuery("limit", "cursor", "accountId", "status", "createdFrom", "createdTo"),
        ["getTransfer"] = LunixiRoute.Get(Base + "/transfers/:transferId"),
        ["listFxRates"] = LunixiRoute.Get(Base + "/fx/rates").WithQuery("connectionId"),
        ["createFxQuote"] = LunixiRoute.Post(Base + "/fx/quotes").WithRequired("sourceAccountId", "targetAccountId").WithOptional("sourceAmountMinor", "targetAmountMinor"),
        ["createFxOrder"] = LunixiRoute.Post(Base + "/fx/orders").Keyed().WithRequired("quoteId").WithOptional("description"),
        ["listFxOrders"] = LunixiRoute.Get(Base + "/fx/orders").WithQuery("limit", "cursor", "status"),
        ["getFxOrder"] = LunixiRoute.Get(Base + "/fx/orders/:orderId"),
        ["listTransferRecipients"] = LunixiRoute.Get(Base + "/transfer-recipients").WithQuery("limit", "cursor", "q"),
        ["createTransferRecipient"] = LunixiRoute.Post(Base + "/transfer-recipients").WithRequired("iban", "name").WithOptional("nickname"),
        ["updateTransferRecipient"] = LunixiRoute.Patch(Base + "/transfer-recipients/:recipientId").WithOptional("name", "nickname"),
        ["deleteTransferRecipient"] = LunixiRoute.Delete(Base + "/transfer-recipients/:recipientId"),
    }.Freeze();
}

/// <summary>Type of a POS transaction in the bank's records (<c>type</c>); the amount is positive and the direction comes from the type.</summary>
public static class BankPosTransactionTypes
{
    /// <summary><c>SALE</c></summary>
    public const string Sale = "SALE";
    /// <summary><c>INSTALLMENT_SALE</c></summary>
    public const string InstallmentSale = "INSTALLMENT_SALE";
    /// <summary><c>REFUND</c></summary>
    public const string Refund = "REFUND";
    /// <summary><c>VOID</c></summary>
    public const string Void = "VOID";
    /// <summary><c>PREAUTH_CLOSE</c></summary>
    public const string PreauthClose = "PREAUTH_CLOSE";
    /// <summary><c>BONUS_SALE</c></summary>
    public const string BonusSale = "BONUS_SALE";
    /// <summary><c>OTHER</c></summary>
    public const string Other = "OTHER";
    /// <summary>Every POS transaction type.</summary>
    public static IReadOnlyList<string> All { get; } = [Sale, InstallmentSale, Refund, Void, PreauthClose, BonusSale, Other];
}

/// <summary>How a POS transaction was taken (<c>channel</c>): card present, e-commerce, mail/telephone order (<c>MOTO</c>) or unknown.</summary>
public static class BankPosChannels
{
    /// <summary><c>CARD_PRESENT</c></summary>
    public const string CardPresent = "CARD_PRESENT";
    /// <summary><c>ECOMMERCE</c></summary>
    public const string Ecommerce = "ECOMMERCE";
    /// <summary><c>MOTO</c></summary>
    public const string Moto = "MOTO";
    /// <summary><c>UNKNOWN</c></summary>
    public const string Unknown = "UNKNOWN";
    /// <summary>Every channel.</summary>
    public static IReadOnlyList<string> All { get; } = [CardPresent, Ecommerce, Moto, Unknown];
}

/// <summary>
/// Which bank list a POS transaction was read from (<c>source</c>): <c>DAILY</c> (intraday, provisional), <c>END_OF_DAY</c>
/// (the bank's final record) or <c>FORWARD</c> (the forward value date list).
/// </summary>
public static class BankPosTransactionSources
{
    /// <summary><c>DAILY</c></summary>
    public const string Daily = "DAILY";
    /// <summary><c>END_OF_DAY</c></summary>
    public const string EndOfDay = "END_OF_DAY";
    /// <summary><c>FORWARD</c></summary>
    public const string Forward = "FORWARD";
    /// <summary>Every source.</summary>
    public static IReadOnlyList<string> All { get; } = [Daily, EndOfDay, Forward];
}

/// <summary>Status of a POS account or terminal: <c>MISSING</c> when it is not in the bank's latest list (the record is kept).</summary>
public static class BankPosRecordStatuses
{
    /// <summary><c>ACTIVE</c></summary>
    public const string Active = "ACTIVE";
    /// <summary><c>MISSING</c></summary>
    public const string Missing = "MISSING";
    /// <summary>Both values.</summary>
    public static IReadOnlyList<string> All { get; } = [Active, Missing];
}

/// <summary>End-of-day read status of one POS account day (<c>status</c> of <see cref="BankPosClient.GetDaySummaryAsync(string, string, CancellationToken)"/>).</summary>
public static class BankPosDayStatuses
{
    /// <summary><c>PENDING</c></summary>
    public const string Pending = "PENDING";
    /// <summary><c>COMPLETE</c></summary>
    public const string Complete = "COMPLETE";
    /// <summary><c>FAILED</c></summary>
    public const string Failed = "FAILED";
    /// <summary>Every day status.</summary>
    public static IReadOnlyList<string> All { get; } = [Pending, Complete, Failed];
}

/// <summary>
/// POS account webhook event types (product <c>BANK_CONNECT</c>), delivered in the same signed envelope as every Lunixi
/// webhook (verify with <see cref="WebhookVerifier"/>, read with <see cref="BankPosDayClosedData.FromWebhook"/>).
/// </summary>
public static class BankPosEvents
{
    /// <summary>
    /// <c>bank_pos.day_closed</c>: a POS account's day closed, that is the bank's end of day was read for the first time. Once
    /// per account and day, usually after 01:30 the next day.
    /// </summary>
    public const string DayClosed = "bank_pos.day_closed";
    /// <summary>Subscription pattern covering every POS account event.</summary>
    public const string AllEvents = "bank_pos.*";
    /// <summary>Every POS account event type.</summary>
    public static IReadOnlyList<string> All { get; } = [DayClosed];
}

/// <summary>
/// Query filters of the POS account lists (<see cref="BankPosClient"/>; the gateway rejects any other with 400) and their
/// limits. The filter lists are the Node SDK's <c>BANK_POS_FILTERS</c>.
/// </summary>
public static class BankPosFilters
{
    /// <summary>Widest <c>from</c> … <c>to</c> window of one POS transaction request, in days.</summary>
    public const int TransactionRangeMaxDays = 92;
    /// <summary><c>cardBrand</c> filter: 1–16 letters, such as <c>VISA</c>, <c>MASTERCARD</c>, <c>TROY</c> or <c>AMEX</c>.</summary>
    public const string CardBrandPattern = "^[A-Za-z]{1,16}$";

    /// <summary>Filters by list route name.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> All { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["listPosAccounts"] = ["limit", "cursor", "connectionId"],
        ["listPosTerminals"] = ["limit", "cursor"],
        ["listPosTransactions"] = ["limit", "cursor", "terminalId", "from", "to", "type", "cardBrand", "minAmountMinor", "maxAmountMinor", "provisional"],
        ["listPosStatement"] = ["limit", "cursor", "terminalId", "from", "to"],
    };
}
