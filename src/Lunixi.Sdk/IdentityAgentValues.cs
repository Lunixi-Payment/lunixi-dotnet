namespace Lunixi;

/// <summary>
/// Value sets of the agent routes (<c>agents.verify</c>, <c>agentMandates.*</c>), the Node SDK's <c>IDENTITY_AGENT_*</c> lists.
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
    ];

    /// <summary><c>mandateConsumption.skippedReason</c>: why the mandate was not debited.</summary>
    public static IReadOnlyList<string> ConsumptionSkipReasons { get; } =
        ["consume_not_requested", "mandate_not_provided", "agent_not_verified", "subject_ref_missing", "replay_unprotected"];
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
    /// <summary>The mandate does not exist or belongs to another merchant (HTTP 200 <c>success: false</c>, <c>meta.statusCode</c> 404).</summary>
    public const string MandateNotFound = "identity.agent_mandate.not_found";

    /// <summary>Every code, in the Node SDK's order.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        VerifyInvalidInput, VerifyProofTypeUnsupported, VerifyIdempotencyConflict, VerifyInProgress, VerifyVerificationUnavailable,
        VerifySigningUnavailable, VerifyIdempotencyUnavailable, VerifyConsumptionUncertain, VerifyMerchantDomainsUnavailable,
        MandateInvalidInput, MandateNotFound,
    ];
}
