namespace Lunixi;

/// <summary>
/// The agent's HTTP message signature, forwarded exactly as it reached your server. <c>Method</c>, <c>Authority</c> and
/// <c>Path</c> are required; the three headers may be left out (the answer then says the proof is missing or incomplete).
/// </summary>
public sealed class IdentityAgentHttpSignature
{
    /// <summary>The <c>Signature</c> header, as received (at most 8192 characters).</summary>
    public string? Signature { get; init; }
    /// <summary>The <c>Signature-Input</c> header, as received (at most 8192 characters).</summary>
    public string? SignatureInput { get; init; }
    /// <summary>The <c>Signature-Agent</c> header, as received (at most 8192 characters).</summary>
    public string? SignatureAgent { get; init; }
    /// <summary>The request method (<c>POST</c>); sent upper-cased.</summary>
    public string? Method { get; init; }
    /// <summary>The host the agent addressed (<c>shop.example.com</c>); checked against your registered origins.</summary>
    public string? Authority { get; init; }
    /// <summary>The request path, starting with <c>/</c> (a query in it is split off by the server).</summary>
    public string? Path { get; init; }
    /// <summary>The raw query string; a leading <c>?</c> is dropped.</summary>
    public string? Query { get; init; }
}

/// <summary>
/// The agent proof of <c>agents.verify</c>: only an HTTP message signature. No proof (an empty object, or no
/// <see cref="IdentityAgentVerifyRequest.AgentProof"/>) is an answer with classification <c>none</c>. A bot-trust proof is not
/// offered: the gateway refuses it (400 <c>identity.agent_verify.proof_type_unsupported</c>).
/// </summary>
public sealed class IdentityAgentProof
{
    /// <summary>The forwarded HTTP message signature, or null for no proof.</summary>
    public IdentityAgentHttpSignature? HttpSignature { get; init; }
}

/// <summary>The optional context of <c>agents.verify</c>, checked against the mandate's scope.</summary>
public sealed class IdentityAgentVerifyContext
{
    /// <summary>Your MCP tool or API operation name (1-128 of <c>A-Z a-z 0-9 . _ : / -</c>).</summary>
    public string? ToolName { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.ProductContexts"/>.</summary>
    public string? ProductContext { get; init; }
    /// <summary>Your recipient reference (1-256 characters, no surrounding spaces); stored only as a keyed hash.</summary>
    public string? RecipientRef { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentsClient.VerifyAsync"/> (<c>POST /api/v1/identity/agents/verify</c>).</summary>
public sealed class IdentityAgentVerifyRequest
{
    /// <summary>The proof; null is sent as an empty object (no proof).</summary>
    public IdentityAgentProof? AgentProof { get; init; }
    /// <summary>Required: one of <see cref="IdentityAgentValues.Surfaces"/> (<c>api</c>, <c>mcp</c>).</summary>
    public string? Surface { get; init; }
    /// <summary>
    /// Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body (not as an <c>Idempotency-Key</c> header). The same
    /// key with the same request returns the first answer (<c>replayed: true</c>); with another request it is 409
    /// <c>identity.agent_verify.idempotency_conflict</c>.
    /// </summary>
    public string? IdempotencyKey { get; init; }
    /// <summary>The UUID of a mandate to check; needs <see cref="Amount"/> and <see cref="Currency"/>.</summary>
    public string? MandateId { get; init; }
    /// <summary>A positive canonical minor-unit string (<c>"12500"</c>); goes with <see cref="Currency"/>.</summary>
    public string? Amount { get; init; }
    /// <summary>An ISO 4217 code (<c>TRY</c>); goes with <see cref="Amount"/>.</summary>
    public string? Currency { get; init; }
    /// <summary>Your customer id (1-256 characters, no surrounding spaces), stored only as a keyed hash; needed for a debit.</summary>
    public string? SubjectRef { get; init; }
    /// <summary>The optional context.</summary>
    public IdentityAgentVerifyContext? Context { get; init; }
    /// <summary>
    /// Debit the mandate. The server does it only for a verified agent with <see cref="SubjectRef"/> and a replay-protected
    /// signature, and says why not in <c>mandateConsumption.skippedReason</c>.
    /// </summary>
    public bool? Consume { get; init; }
}

/// <summary>The subject of a mandate: only your own customer id (<c>type</c> <c>account</c>).</summary>
public sealed class IdentityAgentMandateSubject
{
    /// <summary>Always <c>account</c>.</summary>
    public string? Type { get; init; } = "account";
    /// <summary>Your customer id (1-256 characters, no surrounding spaces); stored only as a keyed hash.</summary>
    public string? Id { get; init; }
}

/// <summary>The agent a mandate is for.</summary>
public sealed class IdentityAgentMandateAgent
{
    /// <summary>Required: the agent issuer id (1-128 of <c>A-Z a-z 0-9 . _ : / @ -</c>).</summary>
    public string? IssuerId { get; init; }
    /// <summary>The agent actor id (same format), or null for any actor of the issuer.</summary>
    public string? ActorId { get; init; }
}

/// <summary>The amount limits of a mandate: positive canonical minor-unit strings, <c>PerTransactionMax</c> ≤ <c>TotalMax</c>.</summary>
public sealed class IdentityAgentMandateLimits
{
    /// <summary>Required: the most one payment may use (<c>"50000"</c>).</summary>
    public string? PerTransactionMax { get; init; }
    /// <summary>Required: the most all payments may use together (<c>"200000"</c>).</summary>
    public string? TotalMax { get; init; }
    /// <summary>Required: an ISO 4217 code (<c>TRY</c>).</summary>
    public string? Currency { get; init; }
    /// <summary>The most uses, 1-1,000,000, or null for no count limit.</summary>
    public int? MaxCount { get; init; }
}

/// <summary>The optional scope of a mandate.</summary>
public sealed class IdentityAgentMandateScope
{
    /// <summary>Allowed product contexts (<see cref="IdentityAgentValues.ProductContexts"/>).</summary>
    public IReadOnlyList<string>? ProductContexts { get; init; }
    /// <summary>Allowed recipient references (at most 50); stored only as keyed hashes.</summary>
    public IReadOnlyList<string>? RecipientRefs { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentMandatesClient.CreateAsync"/> (<c>POST /api/v1/identity/agent-mandates</c>).</summary>
public sealed class IdentityAgentMandateCreateRequest
{
    /// <summary>Required: the customer.</summary>
    public IdentityAgentMandateSubject? Subject { get; init; }
    /// <summary>Required: the agent.</summary>
    public IdentityAgentMandateAgent? Agent { get; init; }
    /// <summary>Required: the amount limits.</summary>
    public IdentityAgentMandateLimits? Limits { get; init; }
    /// <summary>The optional scope; an empty scope is sent as <c>{}</c>.</summary>
    public IdentityAgentMandateScope? Scope { get; init; }
    /// <summary>Start of validity; the server's default is now.</summary>
    public DateTimeOffset? ValidFrom { get; init; }
    /// <summary>Required: end of validity, at most 366 days after the start.</summary>
    public DateTimeOffset? ValidUntil { get; init; }
}

/// <summary>The filters of <see cref="IdentityAgentMandatesClient.ListAsync"/>.</summary>
public sealed class IdentityAgentMandateListFilters
{
    /// <summary>Page size, 1-100.</summary>
    public int? Limit { get; init; }
    /// <summary>The previous page's <see cref="LunixiPage.NextCursor"/>, sent back unchanged (at most 512 characters).</summary>
    public string? Cursor { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.MandateStatuses"/>.</summary>
    public string? Status { get; init; }
}
