namespace Lunixi;

/// <summary>
/// Value sets of the agent routes (<c>agents.*</c> with the agent sessions, <c>agentMandates.*</c>, <c>agentConfirmationKeys.*</c>), the Node SDK's <c>IDENTITY_AGENT_*</c> lists.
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

    /// <summary>
    /// <c>agent.mandate.reason</c> and <c>mandateConsumption.outcome</c> (besides <c>allowed</c>). <c>body_not_bound</c>: the
    /// mandate (or the action) requires that the agent's signature covers the request body and it does not.
    /// <c>agent_operations_suspended</c>: your emergency stop is on. <c>issuer_inactive</c>: the agent publisher of the mandate (or of
    /// an ancestor) is inactive for your account. <c>parent_not_active</c>: an ancestor of a delegated mandate is no longer active.
    /// <c>amount_not_allowed</c>: a mandate that moves no money was used with an amount.
    /// </summary>
    public static IReadOnlyList<string> MandateReasonCodes { get; } =
    [
        "subject_mismatch", "revoked", "expired", "not_yet_valid", "exhausted", "agent_mismatch", "context_not_allowed",
        "recipient_not_allowed", "currency_mismatch", "per_transaction_limit", "count_limit", "total_limit", "not_found",
        "action_not_allowed", "tool_not_allowed", "audience_mismatch", "amount_missing", "data_scope_not_allowed",
        "instrument_not_allowed", "institution_not_allowed", "action_per_transaction_limit", "action_count_limit",
        "action_total_limit", "velocity_amount_limit", "velocity_count_limit", "confirmation_required", "body_not_bound",
        "agent_operations_suspended", "issuer_inactive", "parent_not_active", "amount_not_allowed",
    ];

    /// <summary>
    /// <c>mandateConsumption.skippedReason</c> and <c>mandateReservation.skippedReason</c>: why the mandate was not debited or held.
    /// <c>session_not_active</c> / <c>session_binding_mismatch</c> come with a <c>SessionToken</c>; <c>session_limit</c> /
    /// <c>catalog_version_unsupported</c> are also the <c>reason</c> of a session that was not opened.
    /// </summary>
    public static IReadOnlyList<string> ConsumptionSkipReasons { get; } =
    [
        "consume_not_requested", "mandate_not_provided", "agent_not_verified", "subject_ref_missing", "replay_unprotected",
        "session_not_active", "session_binding_mismatch", "session_limit", "catalog_version_unsupported", "agent_operations_suspended",
    ];

    /// <summary>
    /// <c>outcome</c> of <see cref="IdentityAgentsClient.CommitReservationAsync"/> / <see cref="IdentityAgentsClient.ReleaseReservationAsync"/>.
    /// With <c>confirmation_required</c> (no confirmation sent) and <c>confirmation_invalid</c> (the assertion did not verify; the
    /// reason is in <c>confirmationReason</c>) the hold stays open. <c>confirmed</c> is the outcome of
    /// <see cref="IdentityAgentsClient.ConfirmReservationAsync"/>: the assertion is recorded and the hold stays <c>reserved</c>.
    /// <c>currency_mismatch</c>, <c>action_mismatch</c>, <c>recipient_mismatch</c> and <c>agent_key_mismatch</c>: a binding field
    /// sent with the commit differs from the hold; the hold stays open. <c>agent_operations_suspended</c>, <c>issuer_inactive</c> and
    /// <c>parent_not_active</c>: no commit or confirmation happens and the hold stays open (releasing it still works).
    /// </summary>
    public static IReadOnlyList<string> ReservationOutcomes { get; } =
    [
        "committed", "released", "reservation_expired", "reservation_committed", "reservation_released", "amount_mismatch",
        "arguments_mismatch", "confirmation_required", "confirmation_invalid", "confirmed", "currency_mismatch", "action_mismatch",
        "recipient_mismatch", "agent_key_mismatch", "agent_operations_suspended", "issuer_inactive", "parent_not_active",
    ];

    /// <summary><c>releaseReason</c> of a released hold; <c>mandate_revoked</c>: the mandate (or an ancestor) was revoked.</summary>
    public static IReadOnlyList<string> ReservationReleaseReasons { get; } = ["requested", "expired", "subject_erased", "mandate_revoked"];

    /// <summary>
    /// <c>Include</c> of <see cref="IdentityAgentsClient.VerifyAsync"/>: <c>trust</c> (the trust layers named separately) and
    /// <c>agentHistory</c> (facts about the publisher at your account).
    /// </summary>
    public static IReadOnlyList<string> VerifyIncludeValues { get; } = ["trust", "agentHistory"];

    /// <summary>
    /// <c>trust.publisher</c> of <see cref="IdentityAgentsClient.VerifyAsync"/>: <c>verified</c> means the publisher's signature checked
    /// out, not that the agent is trustworthy.
    /// </summary>
    public static IReadOnlyList<string> TrustPublisherStates { get; } = ["verified", "unverified", "failed"];

    /// <summary><c>selector</c> of the answer of <see cref="IdentityAgentMandatesClient.RevokeAllAsync"/>.</summary>
    public static IReadOnlyList<string> RevokeAllSelectors { get; } = ["subject", "issuer"];

    /// <summary>
    /// Known <c>details.reason</c> values of 400 <see cref="IdentityAgentErrorCodes.MandateDelegationRefused"/> (<c>details.field</c>
    /// names the body field). A failed <c>agentProof</c> carries the verification reason instead, so the list is not closed.
    /// </summary>
    public static IReadOnlyList<string> DelegationRefusalReasons { get; } =
    [
        "not_subset", "exceeds_parent", "looser_than_parent", "currency_mismatch", "before_parent", "after_parent", "differs_from_parent",
        "not_allowed", "exceeds_max_depth", "same_issuer", "subject_mismatch", "parent_not_active", "agent_operations_suspended",
        "issuer_inactive", "issuer_not_registered", "issuer_mismatch", "not_supported",
    ];

    /// <summary><c>trust.session.status</c> of <see cref="IdentityAgentsClient.VerifyAsync"/> (<c>not_presented</c>: no session token sent).</summary>
    public static IReadOnlyList<string> TrustSessionStatuses { get; } =
        ["active", "ended", "expired", "not_found", "not_presented", "not_opened"];

    /// <summary>
    /// <c>details.reason</c> of 400 <see cref="IdentityAgentErrorCodes.EndpointDomainInvalidInput"/>; the SDK refuses the same domains
    /// before sending.
    /// </summary>
    public static IReadOnlyList<string> EndpointDomainRejections { get; } =
    [
        "required", "too_long", "scheme_not_allowed", "path_not_allowed", "wildcard_not_allowed", "userinfo_not_allowed",
        "whitespace_not_allowed", "ip_literal_not_allowed", "invalid_port", "invalid_hostname",
    ];

    /// <summary><c>status</c> of a shared publisher directory entry.</summary>
    public static IReadOnlyList<string> PublisherDirectoryStatuses { get; } = ["listed", "suspended"];

    /// <summary>The most mandates one <see cref="IdentityAgentMandatesClient.RevokeAllAsync"/> call handles; repeat while <c>hasMore</c>.</summary>
    public const int RevokeAllBatchLimit = 500;

    /// <summary>The shallowest <c>delegation.maxDepth</c> (the root mandate is depth 0).</summary>
    public const int DelegationMinDepth = 1;

    /// <summary>The deepest delegation chain (<c>delegation.maxDepth</c> 1-3; the root mandate is depth 0).</summary>
    public const int DelegationMaxDepth = 3;

    /// <summary>The most agent endpoint domains per account.</summary>
    public const int EndpointDomainMax = 50;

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
    [
        "agent_proof_failed", "agent_proof_missing", "mandate_not_provided", "mandate_refused", "confirmation_required",
        "session_not_active", "session_binding_mismatch", "body_not_bound", "agent_operations_suspended",
    ];

    /// <summary>
    /// Stored status of an agent session (the <c>status</c> filter of <see cref="IdentityAgentMandatesClient.ListSessionsAsync"/>). An
    /// active session past its expiry or idle timeout reads <c>expired</c>.
    /// </summary>
    public static IReadOnlyList<string> SessionStatuses { get; } = ["active", "ended", "expired"];

    /// <summary>
    /// <c>session.status</c> of <see cref="IdentityAgentsClient.IntrospectSessionAsync"/> and of <see cref="IdentityAgentsClient.VerifyAsync"/>
    /// with a <c>SessionToken</c>: a stored status or <c>not_found</c> (an unknown token and another merchant's token get the same answer).
    /// </summary>
    public static IReadOnlyList<string> SessionLookupStatuses { get; } = ["active", "ended", "expired", "not_found"];

    /// <summary><c>endReason</c> of a session.</summary>
    public static IReadOnlyList<string> SessionEndReasons { get; } =
        ["logout", "mandate_revoked", "subject_erased", "expired", "idle_timeout", "ended_by_merchant"];

    /// <summary><c>EndReason</c> you can send to <see cref="IdentityAgentsClient.EndSessionAsync"/> (the others are written by Lunixi).</summary>
    public static IReadOnlyList<string> SessionRequestedEndReasons { get; } = ["logout", "ended_by_merchant"];

    /// <summary>
    /// <c>session.binding</c>: whether the agent that signed the call opened the session. Present only when the call carried an agent
    /// proof and the session was found.
    /// </summary>
    public static IReadOnlyList<string> SessionBindings { get; } = ["matched", "issuer_mismatch", "key_mismatch", "proof_failed", "proof_missing"];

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

    /// <summary>
    /// Version of the action catalog below (<c>actionCatalogVersion</c> of a mandate). Version 2 added the <c>auth</c> family and the
    /// <c>access</c> nature; a mandate created before version 2 cannot open agent sessions (<c>catalog_version_unsupported</c>).
    /// </summary>
    public const int ActionCatalogVersion = 2;

    /// <summary>Product families of the action catalog: the part of an action code before the dot.</summary>
    public static IReadOnlyList<string> ActionFamilies { get; } =
    [
        "account", "transfer", "payee", "card", "payment", "wallet", "loan", "investment", "insurance", "open_banking", "commercial",
        "profile", "support", "auth",
    ];

    /// <summary>
    /// Action codes of catalog version 2 (<c>&lt;family&gt;.&lt;type&gt;</c>) for <c>Action</c> of <c>agents.verify</c> and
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
        "auth.login", "auth.token_refresh", "auth.logout", "auth.signup", "auth.password_reset", "auth.session_list",
    ];

    /// <summary><c>actions[].attributes.nature</c> of an action outside the catalog.</summary>
    public static IReadOnlyList<string> ActionNatures { get; } = ["money_movement", "commitment", "setting_change", "data_read", "access"];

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
    /// <summary>
    /// 404: the reservation has no transaction receipt (not committed, or committed before receipts existed);
    /// <see cref="IdentityAgentsClient.GetReservationReceiptAsync"/>.
    /// </summary>
    public const string ReceiptNotFound = "identity.agent_mandate.receipt_not_found";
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
    /// <summary>400: the agent session request is invalid.</summary>
    public const string SessionInvalidInput = "identity.agent_session.invalid_input";
    /// <summary>400: the agent session request body could not be read.</summary>
    public const string SessionInvalidPayload = "identity.agent_session.invalid_payload";
    /// <summary>400: the session token is malformed (the token is never echoed).</summary>
    public const string SessionInvalidToken = "identity.agent_session.invalid_token";
    /// <summary>404: the agent session does not exist or belongs to another merchant.</summary>
    public const string SessionNotFound = "identity.agent_session.not_found";
    /// <summary>503: agent sessions are temporarily unavailable; retry.</summary>
    public const string SessionUnavailable = "identity.agent_session.unavailable";
    /// <summary>400: the cursor of <see cref="IdentityAgentMandatesClient.ListSessionsAsync"/> is invalid.</summary>
    public const string SessionInvalidCursor = "identity.agent_session.invalid_cursor";
    /// <summary>400: the <c>status</c> filter of <see cref="IdentityAgentMandatesClient.ListSessionsAsync"/> is invalid.</summary>
    public const string SessionInvalidStatusFilter = "identity.agent_session.invalid_status_filter";
    /// <summary>400: the delegated mandate breaks a delegation rule (<c>details.field</c>, <c>details.reason</c>).</summary>
    public const string MandateDelegationRefused = "identity.agent_mandate.delegation_refused";
    /// <summary>400: the emergency stop request is invalid (<c>reason</c> is required when turning it on).</summary>
    public const string PolicyInvalidInput = "identity.agent_policy.invalid_input";
    /// <summary>400: the issuer or key id of <see cref="IdentityAgentsClient.GetIssuerHistoryAsync"/> is invalid.</summary>
    public const string HistoryInvalidInput = "identity.agent_history.invalid_input";
    /// <summary>404: the agent publisher is not registered for your account.</summary>
    public const string HistoryIssuerNotFound = "identity.agent_history.issuer_not_found";
    /// <summary>400: a publisher registry request (issuer id, directory id) is invalid.</summary>
    public const string RegistryInvalidInput = "identity.agent_registry.invalid_input";
    /// <summary>400: the agent endpoint domain is invalid (<c>details.reason</c>).</summary>
    public const string EndpointDomainInvalidInput = "identity.agent_endpoint_domain.invalid_input";
    /// <summary>409: the account already has the most agent endpoint domains (50).</summary>
    public const string EndpointDomainLimitReached = "identity.agent_endpoint_domain.limit_reached";
    /// <summary>404: the agent endpoint domain does not exist or belongs to another merchant.</summary>
    public const string EndpointDomainNotFound = "identity.agent_endpoint_domain.not_found";
    /// <summary>400: the publisher directory id is invalid.</summary>
    public const string PublisherDirectoryInvalidInput = "identity.agent_publisher_directory.invalid_input";
    /// <summary>404: the publisher directory entry does not exist.</summary>
    public const string PublisherDirectoryNotFound = "identity.agent_publisher_directory.not_found";
    /// <summary>404: the publisher directory entry is not enabled for your account.</summary>
    public const string PublisherDirectoryNotEnabled = "identity.agent_publisher_directory.not_enabled";
    /// <summary>409: the publisher directory entry is suspended.</summary>
    public const string PublisherDirectoryEntrySuspended = "identity.agent_publisher_directory.entry_suspended";
    /// <summary>409: the same publisher is registered by hand for your account.</summary>
    public const string PublisherDirectoryIssuerConflict = "identity.agent_publisher_directory.issuer_conflict";

    /// <summary>Every code, in the Node SDK's order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        VerifyInvalidInput, VerifyProofTypeUnsupported, VerifyIdempotencyConflict, VerifyInProgress, VerifyVerificationUnavailable,
        VerifySigningUnavailable, VerifyIdempotencyUnavailable, VerifyConsumptionUncertain, VerifyMerchantDomainsUnavailable,
        VerifyReservationUncertain, VerifyPolicyUnavailable, MandateInvalidInput, MandateNotFound, MandateIdempotencyConflict,
        MandateConfirmationInvalid, MandateInvalidCursor, MandateInvalidStatusFilter, ReservationNotFound, ReservationNotOpen,
        ReceiptNotFound, ConfirmationKeyInvalidInput, ConfirmationKeyAlreadyRegistered, ConfirmationKeyRpIdNotRegistered, ConfirmationKeyNotFound,
        ConfirmationKeyInvalidCursor, ConfirmationKeyInvalidStatusFilter, VerificationInvalidFilter, VerificationInvalidCursor,
        VerificationNotFound, SessionInvalidInput, SessionInvalidPayload, SessionInvalidToken, SessionNotFound, SessionUnavailable,
        SessionInvalidCursor, SessionInvalidStatusFilter, MandateDelegationRefused, PolicyInvalidInput, HistoryInvalidInput,
        HistoryIssuerNotFound, RegistryInvalidInput, EndpointDomainInvalidInput, EndpointDomainLimitReached, EndpointDomainNotFound,
        PublisherDirectoryInvalidInput, PublisherDirectoryNotFound, PublisherDirectoryNotEnabled, PublisherDirectoryEntrySuspended,
        PublisherDirectoryIssuerConflict,
    ];
}
