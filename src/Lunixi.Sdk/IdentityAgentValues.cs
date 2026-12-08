namespace Lunixi;

/// <summary>
/// Value sets of the agent routes (<c>agents.*</c>, <c>agentMandates.*</c>, <c>agentConfirmationKeys.*</c>), the Node SDK's <c>IDENTITY_AGENT_*</c> lists.
/// Answers may carry values added later: keep values you do not know.
/// </summary>
public static class IdentityAgentValues
{
    /// <summary>Where the agent's request reached you (<c>surface</c>).</summary>
    public static IReadOnlyList<string> Surfaces { get; } = ["api", "mcp"];

    /// <summary><c>context.productContext</c> of <c>agents.verify</c> and <c>scope.productContexts</c> of a mandate.</summary>
    public static IReadOnlyList<string> ProductContexts { get; } =
        ["live_session", "payment_form", "hosted_payment_form", "kyc", "direct_api", "manual_review", "simulation"];

    /// <summary>
    /// <c>agent.classification</c>. <c>none</c> means no agent proof (not "a human"); <c>verification_failed</c> is an answer,
    /// not an error.
    /// </summary>
    public static IReadOnlyList<string> Classifications { get; } =
        ["none", "suspected_agent", "declared_unverified", "verified_agent", "verification_failed"];

    /// <summary><c>agent.mandate.status</c> in the evidence.</summary>
    public static IReadOnlyList<string> MandateEvidenceStatuses { get; } =
        ["none", "valid", "exceeded", "expired", "revoked", "mismatch", "not_yet_valid"];

    /// <summary>Stored status of a mandate (the <c>status</c> filter of <see cref="IdentityAgentMandatesClient.ListAsync"/>).</summary>
    public static IReadOnlyList<string> MandateStatuses { get; } = ["active", "revoked", "exhausted", "expired"];

    /// <summary><c>agent.mandate.reason</c> and <c>mandateConsumption.outcome</c> (besides <c>allowed</c>).</summary>
    public static IReadOnlyList<string> MandateReasonCodes { get; } =
    [
        "subject_mismatch", "revoked", "expired", "not_yet_valid", "exhausted", "agent_mismatch", "context_not_allowed",
        "recipient_not_allowed", "currency_mismatch", "per_transaction_limit", "count_limit", "total_limit", "not_found",
        "action_not_allowed", "tool_not_allowed", "audience_mismatch", "amount_missing", "data_scope_not_allowed",
        "instrument_not_allowed", "institution_not_allowed", "action_per_transaction_limit", "action_count_limit",
        "action_total_limit", "velocity_amount_limit", "velocity_count_limit", "confirmation_required",
    ];

    /// <summary><c>mandateConsumption.skippedReason</c> and <c>mandateReservation.skippedReason</c>: why the mandate was not debited or held.</summary>
    public static IReadOnlyList<string> ConsumptionSkipReasons { get; } =
        ["consume_not_requested", "mandate_not_provided", "agent_not_verified", "subject_ref_missing", "replay_unprotected"];

    /// <summary>
    /// <c>outcome</c> of <see cref="IdentityAgentsClient.CommitReservationAsync"/> / <see cref="IdentityAgentsClient.ReleaseReservationAsync"/>.
    /// With <c>confirmation_required</c> (no confirmation sent) and <c>confirmation_invalid</c> (the assertion did not verify; the
    /// reason is in <c>confirmationReason</c>) the hold stays open. <c>confirmed</c> is the outcome of
    /// <see cref="IdentityAgentsClient.ConfirmReservationAsync"/>: the assertion is recorded and the hold stays <c>reserved</c>.
    /// </summary>
    public static IReadOnlyList<string> ReservationOutcomes { get; } =
    [
        "committed", "released", "reservation_expired", "reservation_committed", "reservation_released", "amount_mismatch",
        "arguments_mismatch", "confirmation_required", "confirmation_invalid", "confirmed",
    ];

    /// <summary>
    /// <c>reservationStatus</c> of a reservation (an open reservation past its expiry reads <c>expired</c>). The <c>status</c> filter
    /// of <see cref="IdentityAgentMandatesClient.ListReservationsAsync"/> takes the first four.
    /// </summary>
    public static IReadOnlyList<string> ReservationStatuses { get; } = ["reserved", "committed", "released", "expired", "rejected"];

    /// <summary>
    /// <c>recommendation.decision</c> of <see cref="IdentityAgentsClient.VerifyAsync"/> (and the <c>recommendation</c> filter of
    /// <see cref="IdentityAgentsClient.ListVerificationsAsync"/>). Advice about the agent's call only: it never starts or stops a
    /// payment and is not a fraud decision; your own rule still decides.
    /// </summary>
    public static IReadOnlyList<string> RecommendationDecisions { get; } = ["allow", "deny", "require_confirmation"];

    /// <summary>The agent policy you choose in the panel (<c>recommendation.policy</c>, <see cref="IdentityAgentsClient.GetPolicyAsync"/>).</summary>
    public static IReadOnlyList<string> PolicyPresets { get; } = ["strict", "balanced", "observe"];

    /// <summary>
    /// <c>recommendation.reasonCodes</c> (and <c>wouldDecideReasonCodes</c>); with <c>mandate_refused</c> the mandate's own reason
    /// (<see cref="MandateReasonCodes"/>) is listed too.
    /// </summary>
    public static IReadOnlyList<string> RecommendationReasonCodes { get; } =
        ["agent_proof_failed", "agent_proof_missing", "mandate_not_provided", "mandate_refused", "confirmation_required"];

    /// <summary>
    /// Why a confirmation did not verify: <c>details.reason</c> of 400 <see cref="IdentityAgentErrorCodes.MandateConfirmationInvalid"/>
    /// on create, <c>confirmationReason</c> of a commit with <c>outcome</c> <c>confirmation_invalid</c>.
    /// </summary>
    public static IReadOnlyList<string> ConfirmationReasonCodes { get; } =
    [
        "challenge_not_found", "challenge_used", "challenge_expired", "challenge_purpose_mismatch", "challenge_binding_mismatch",
        "key_not_found", "key_revoked", "client_data_malformed", "client_data_type_mismatch", "client_data_challenge_mismatch",
        "origin_not_allowed", "authenticator_data_malformed", "rp_id_hash_mismatch", "user_not_present", "user_not_verified",
        "signature_invalid", "sign_count_regressed",
    ];

    /// <summary><c>algorithm</c> of a confirmation key (WebAuthn COSE ES256 -7, RS256 -257, EdDSA -8).</summary>
    public static IReadOnlyList<string> ConfirmationAlgorithms { get; } = ["ES256", "RS256", "EdDSA"];

    /// <summary><c>status</c> of a confirmation key (and the filter of <see cref="IdentityAgentConfirmationKeysClient.ListAsync"/>).</summary>
    public static IReadOnlyList<string> ConfirmationKeyStatuses { get; } = ["active", "revoked"];

    /// <summary>Algorithms of <c>bodyDigest</c> and <c>bodyDigestAlgorithm</c> of <see cref="IdentityAgentsClient.VerifyAsync"/>.</summary>
    public static IReadOnlyList<string> ContentDigestAlgorithms { get; } = ["sha-256", "sha-512"];

    /// <summary>
    /// <c>agent.reasonCodes</c> when the agent's signature covers <c>content-digest</c> but the body could not be bound to it.
    /// </summary>
    public static IReadOnlyList<string> ContentDigestReasonCodes { get; } =
    [
        "signature_content_digest_missing", "signature_content_digest_malformed", "signature_content_digest_algorithm_unsupported",
        "signature_body_digest_missing", "signature_body_digest_malformed", "signature_content_digest_algorithm_mismatch",
        "signature_content_digest_mismatch",
    ];

    /// <summary>Version of the action catalog below (<c>actionCatalogVersion</c> of a mandate with actions).</summary>
    public const int ActionCatalogVersion = 1;

    /// <summary>Product families of the action catalog: the part of an action code before the dot.</summary>
    public static IReadOnlyList<string> ActionFamilies { get; } =
    [
        "account", "transfer", "payee", "card", "payment", "wallet", "loan", "investment", "insurance", "open_banking", "commercial",
        "profile", "support",
    ];

    /// <summary>
    /// Action codes of catalog version 1 (<c>&lt;family&gt;.&lt;type&gt;</c>) for <c>Action</c> of <c>agents.verify</c> and
    /// <c>actions[].code</c> of a mandate. The list is not closed: a well-formed code outside it and <c>custom:&lt;name&gt;</c> are
    /// accepted too (see <see cref="IsActionCode"/>).
    /// </summary>
    public static IReadOnlyList<string> Actions { get; } =
    [
        "account.balance_read", "account.transactions_read", "account.statement_read", "account.details_read", "account.open",
        "account.close",
        "transfer.internal", "transfer.havale", "transfer.eft", "transfer.fast", "transfer.swift", "transfer.easy_address",
        "transfer.bulk",
        "payee.add", "payee.remove", "payee.standing_order_create", "payee.auto_payment_create",
        "payee.scheduled_transfer_create",
        "card.virtual_create", "card.status_change", "card.limit_change", "card.usage_settings_change", "card.installment",
        "card.cash_advance", "card.debt_payment",
        "payment.card", "payment.wallet", "payment.qr", "payment.bill", "payment.tax", "payment.institution", "payment.lottery",
        "payment.donation",
        "wallet.transfer", "wallet.withdraw_iban", "wallet.top_up", "wallet.points_spend",
        "loan.application", "loan.offer_read", "loan.drawdown", "loan.early_repayment", "loan.restructure",
        "loan.overdraft_limit_change",
        "investment.time_deposit_open", "investment.time_deposit_break", "investment.fund_trade", "investment.equity_trade",
        "investment.bond_trade", "investment.fx_trade", "investment.gold_trade", "investment.order_cancel",
        "insurance.quote_read", "insurance.policy_purchase", "insurance.policy_cancel", "insurance.pension_contribution_change",
        "open_banking.account_consent_grant", "open_banking.payment_consent_grant", "open_banking.consent_revoke",
        "commercial.cheque_book_request", "commercial.letter_of_guarantee", "commercial.collection",
        "commercial.supplier_payment", "commercial.payroll_payment",
        "profile.contact_change", "profile.credential_change", "profile.limit_setting_change", "profile.notification_change",
        "support.ticket_create", "support.dispute_create", "support.document_request",
    ];

    /// <summary><c>actions[].attributes.nature</c> of an action outside the catalog.</summary>
    public static IReadOnlyList<string> ActionNatures { get; } = ["money_movement", "commitment", "setting_change", "data_read"];

    /// <summary><c>actions[].attributes.limitForms</c> of an action outside the catalog.</summary>
    public static IReadOnlyList<string> ActionLimitForms { get; } = ["amount", "count", "data_scope", "allow_list"];

    /// <summary><c>actions[].attributes.risk</c> of an action outside the catalog.</summary>
    public static IReadOnlyList<string> ActionRisks { get; } = ["low", "medium", "high"];

    private static readonly System.Text.RegularExpressions.Regex ActionCode = new(
        @"\A(?:[a-z][a-z0-9_]{0,31}\.[a-z][a-z0-9_]{0,63}|custom:[a-z0-9][a-z0-9._-]{0,63})\z",
        System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>
    /// True when <paramref name="code"/> is well-formed: <c>&lt;family&gt;.&lt;type&gt;</c> (lower case, digits and <c>_</c>) or
    /// <c>custom:&lt;name&gt;</c>; a code outside <see cref="Actions"/> is well-formed too.
    /// </summary>
    public static bool IsActionCode(string? code) => code is not null && ActionCode.IsMatch(code);
}

/// <summary>Error codes of the agent routes (<see cref="LunixiApiException.Code"/>), the Node SDK's <c>IdentityAgentErrorCode</c>.</summary>
public static class IdentityAgentErrorCodes
{
    /// <summary>400: the verification request is invalid.</summary>
    public const string VerifyInvalidInput = "identity.agent_verify.invalid_input";
    /// <summary>400: a proof other than an HTTP message signature was sent.</summary>
    public const string VerifyProofTypeUnsupported = "identity.agent_verify.proof_type_unsupported";
    /// <summary>409: the idempotency key was already used with another request.</summary>
    public const string VerifyIdempotencyConflict = "identity.agent_verify.idempotency_conflict";
    /// <summary>409: a request with the same idempotency key is still running.</summary>
    public const string VerifyInProgress = "identity.agent_verify.in_progress";
    /// <summary>503: verification is temporarily unavailable; retry.</summary>
    public const string VerifyVerificationUnavailable = "identity.agent_verify.verification_unavailable";
    /// <summary>503: signing the evidence is temporarily unavailable.</summary>
    public const string VerifySigningUnavailable = "identity.agent_verify.signing_unavailable";
    /// <summary>503: the idempotency store is temporarily unavailable.</summary>
    public const string VerifyIdempotencyUnavailable = "identity.agent_verify.idempotency_unavailable";
    /// <summary>The mandate debit could not be confirmed; retry with the same idempotency key.</summary>
    public const string VerifyConsumptionUncertain = "identity.agent_verify.consumption_uncertain";
    /// <summary>503: your registered origins could not be read.</summary>
    public const string VerifyMerchantDomainsUnavailable = "identity.agent_verify.merchant_domains_unavailable";
    /// <summary>400: the mandate request is invalid.</summary>
    public const string MandateInvalidInput = "identity.agent_mandate.invalid_input";
    /// <summary>404: the mandate does not exist or belongs to another merchant.</summary>
    public const string MandateNotFound = "identity.agent_mandate.not_found";
    /// <summary>The mandate hold outcome is unknown; retry with the same idempotency key.</summary>
    public const string VerifyReservationUncertain = "identity.agent_verify.reservation_uncertain";
    /// <summary>404: the reservation does not exist or belongs to another merchant.</summary>
    public const string ReservationNotFound = "identity.agent_mandate.reservation_not_found";
    /// <summary>409: the commit or release idempotency key was already used with another request.</summary>
    public const string MandateIdempotencyConflict = "identity.agent_mandate.idempotency_conflict";
    /// <summary>503: your agent policy could not be read; retry.</summary>
    public const string VerifyPolicyUnavailable = "identity.agent_verify.policy_unavailable";
    /// <summary>400: the user's confirmation did not verify; the reason is in <c>details.reason</c>.</summary>
    public const string MandateConfirmationInvalid = "identity.agent_mandate.confirmation_invalid";
    /// <summary>409: the reservation is not open (committed, released or expired); no challenge is issued.</summary>
    public const string ReservationNotOpen = "identity.agent_mandate.reservation_not_open";
    /// <summary>400: the cursor of <c>AgentMandates.ListAsync</c> / <c>ListReservationsAsync</c> is invalid.</summary>
    public const string MandateInvalidCursor = "identity.agent_mandate.invalid_cursor";
    /// <summary>400: the <c>status</c> filter of <c>AgentMandates.ListAsync</c> / <c>ListReservationsAsync</c> is invalid.</summary>
    public const string MandateInvalidStatusFilter = "identity.agent_mandate.invalid_status_filter";
    /// <summary>400: the cursor of <see cref="IdentityAgentConfirmationKeysClient.ListAsync"/> is invalid.</summary>
    public const string ConfirmationKeyInvalidCursor = "identity.agent_confirmation_key.invalid_cursor";
    /// <summary>400: the <c>status</c> filter of <see cref="IdentityAgentConfirmationKeysClient.ListAsync"/> is invalid.</summary>
    public const string ConfirmationKeyInvalidStatusFilter = "identity.agent_confirmation_key.invalid_status_filter";
    /// <summary>400: the confirmation key request is invalid.</summary>
    public const string ConfirmationKeyInvalidInput = "identity.agent_confirmation_key.invalid_input";
    /// <summary>400: <c>rpId</c> is not one of your registered domains.</summary>
    public const string ConfirmationKeyRpIdNotRegistered = "identity.agent_confirmation_key.rp_id_not_registered";
    /// <summary>409: this credential is already registered as an active key.</summary>
    public const string ConfirmationKeyAlreadyRegistered = "identity.agent_confirmation_key.already_registered";
    /// <summary>404: the confirmation key does not exist or belongs to another merchant.</summary>
    public const string ConfirmationKeyNotFound = "identity.agent_confirmation_key.not_found";
    /// <summary>400: a filter of <see cref="IdentityAgentsClient.ListVerificationsAsync"/> is invalid.</summary>
    public const string VerificationInvalidFilter = "identity.agent_verification.invalid_filter";
    /// <summary>400: the cursor of <see cref="IdentityAgentsClient.ListVerificationsAsync"/> is invalid.</summary>
    public const string VerificationInvalidCursor = "identity.agent_verification.invalid_cursor";
    /// <summary>404: the verification does not exist or belongs to another merchant.</summary>
    public const string VerificationNotFound = "identity.agent_verification.not_found";

    /// <summary>Every code, in the Node SDK's order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        VerifyInvalidInput, VerifyProofTypeUnsupported, VerifyIdempotencyConflict, VerifyInProgress, VerifyVerificationUnavailable,
        VerifySigningUnavailable, VerifyIdempotencyUnavailable, VerifyConsumptionUncertain, VerifyMerchantDomainsUnavailable,
        VerifyReservationUncertain, VerifyPolicyUnavailable, MandateInvalidInput, MandateNotFound, MandateIdempotencyConflict,
        MandateConfirmationInvalid, MandateInvalidCursor, MandateInvalidStatusFilter, ReservationNotFound, ReservationNotOpen,
        ConfirmationKeyInvalidInput, ConfirmationKeyAlreadyRegistered, ConfirmationKeyRpIdNotRegistered, ConfirmationKeyNotFound,
        ConfirmationKeyInvalidCursor, ConfirmationKeyInvalidStatusFilter, VerificationInvalidFilter, VerificationInvalidCursor,
        VerificationNotFound,
    ];
}
