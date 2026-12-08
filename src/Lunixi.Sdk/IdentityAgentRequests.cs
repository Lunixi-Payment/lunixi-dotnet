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
    /// <summary>
    /// The <c>Content-Digest</c> header, as received (at most 8192 characters); the server needs it when the signature covers
    /// <c>content-digest</c>.
    /// </summary>
    public string? ContentDigest { get; init; }
    /// <summary>
    /// The digest you computed over the body you received, one member in <c>Content-Digest</c> syntax (<c>sha-256=:&lt;base64&gt;:</c>
    /// or <c>sha-512=:&lt;base64&gt;:</c>, at most 160 characters); <see cref="IdentityAgentsClient.ContentDigest(string)"/> builds it.
    /// The raw body is never sent. The answer then carries <c>bodyBound</c> (and <c>bodyDigestAlgorithm</c> when bound).
    /// </summary>
    public string? BodyDigest { get; init; }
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
    /// <summary>
    /// Your reference of the account the action reads (same rule as <see cref="RecipientRef"/>), checked against the data
    /// scope of the mandate's action; stored only as a keyed hash.
    /// </summary>
    public string? AccountRef { get; init; }
    /// <summary>How many days back the action reads, 0-3660.</summary>
    public int? LookbackDays { get; init; }
    /// <summary>Your reference of the instrument (card, fund, …), checked against the action's allow-list (same rule as <see cref="RecipientRef"/>).</summary>
    public string? InstrumentRef { get; init; }
    /// <summary>Your reference of the institution, checked against the action's allow-list (same rule as <see cref="RecipientRef"/>).</summary>
    public string? InstitutionRef { get; init; }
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
    /// <summary>
    /// The UUID of a mandate to check; needs <see cref="Amount"/> and <see cref="Currency"/> unless <see cref="Action"/> is given
    /// (an action that moves no money needs no amount).
    /// </summary>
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
    /// signature, and says why not in <c>mandateConsumption.skippedReason</c>. Cannot be combined with <see cref="Reserve"/>.
    /// </summary>
    public bool? Consume { get; init; }
    /// <summary>
    /// Hold the amount (or the count) instead of debiting it. The answer's <c>mandateReservation.reservationId</c> is then
    /// committed with <see cref="IdentityAgentsClient.CommitReservationAsync"/> once your tool succeeded, or released with
    /// <see cref="IdentityAgentsClient.ReleaseReservationAsync"/> when it failed; a hold that is neither is given back when it
    /// expires. Same conditions as a debit; cannot be combined with <see cref="Consume"/>.
    /// </summary>
    public bool? Reserve { get; init; }
    /// <summary>How long the hold lives, 10-900 seconds (the server's default is 300); only with <c>Reserve = true</c>.</summary>
    public int? ReserveTtlSeconds { get; init; }
    /// <summary>
    /// What the agent is about to do: an action code <c>&lt;family&gt;.&lt;type&gt;</c> (<see cref="IdentityAgentValues.Actions"/>,
    /// e.g. <c>transfer.fast</c>) or <c>custom:&lt;name&gt;</c>.
    /// </summary>
    public string? Action { get; init; }
    /// <summary>
    /// The digest of the exact tool arguments (<c>sha256:</c> and 64 lowercase hex), from
    /// <see cref="IdentityAgentsClient.ArgumentsDigest"/>; a hold is bound to it.
    /// </summary>
    public string? ArgumentsDigest { get; init; }
    /// <summary>
    /// The agent session token the agent presented (<c>ags_</c> and 43 base64url characters, from
    /// <see cref="IdentityAgentsClient.OpenSessionAsync"/>). The answer then carries <c>session</c> (<c>status</c>, <c>binding</c>), and
    /// the mandate is not debited or held when the session is not active (<c>session_not_active</c>) or the agent that signed this call
    /// did not open it (<c>session_binding_mismatch</c>). A secret: it never appears in an exception message.
    /// </summary>
    public string? SessionToken { get; init; }
    /// <summary>
    /// Optional answer blocks, values of <see cref="IdentityAgentValues.VerifyIncludeValues"/> (each at most once): <c>trust</c> (the trust
    /// layers named separately: <c>publisher</c>, <c>session</c>, <c>bodyBound</c>, <c>userConfirmed</c>, <c>history</c>; "verified"
    /// is not "trusted") and <c>agentHistory</c> (facts about the publisher at your account, not a score). Null or empty sends nothing.
    /// </summary>
    public IReadOnlyList<string>? Include { get; init; }
}

/// <summary>The optional context of <see cref="IdentityAgentsClient.OpenSessionAsync"/>.</summary>
public sealed class IdentityAgentSessionContext
{
    /// <summary>Your MCP tool or API operation name (1-128 of <c>A-Z a-z 0-9 . _ : / -</c>), for example <c>login</c>.</summary>
    public string? ToolName { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentsClient.OpenSessionAsync"/> (<c>POST /api/v1/identity/agents/sessions</c>): the agent logs in
/// with the user's mandate instead of the user's password.
/// </summary>
public sealed class IdentityAgentSessionOpenRequest
{
    /// <summary>
    /// The signature of the agent's login request; null is sent as an empty object (no proof: the session is not opened). A
    /// replay-protected signature is needed.
    /// </summary>
    public IdentityAgentProof? AgentProof { get; init; }
    /// <summary>Required: one of <see cref="IdentityAgentValues.Surfaces"/> (<c>api</c>, <c>mcp</c>).</summary>
    public string? Surface { get; init; }
    /// <summary>Required: the UUID of a mandate created with action catalog version 2 or later that allows <c>auth.login</c>.</summary>
    public string? MandateId { get; init; }
    /// <summary>
    /// Required: your customer id (1-256 characters, no surrounding spaces); it must match the mandate's subject. Stored only as a
    /// keyed hash.
    /// </summary>
    public string? SubjectRef { get; init; }
    /// <summary>
    /// Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body. The same key returns the same session without the token
    /// (<c>tokenReturned</c> false, <c>replayed</c> true).
    /// </summary>
    public string? IdempotencyKey { get; init; }
    /// <summary>The life of the session, 60-86400 seconds (the server's default is 900); never past the mandate's <c>validUntil</c>.</summary>
    public int? TtlSeconds { get; init; }
    /// <summary>The idle limit, 60-3600 seconds, renewed on every valid use (none by default).</summary>
    public int? IdleTimeoutSeconds { get; init; }
    /// <summary>The optional context.</summary>
    public IdentityAgentSessionContext? Context { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentsClient.IntrospectSessionAsync"/>. <see cref="ToString"/> prints no values.
/// </summary>
public sealed class IdentityAgentSessionIntrospectRequest
{
    /// <summary>Required: the token the agent presented (<c>ags_</c> and 43 base64url characters).</summary>
    public string? SessionToken { get; init; }
    /// <summary>The signature of the agent's current call; with it the answer carries <c>session.binding</c>. Null sends nothing.</summary>
    public IdentityAgentProof? AgentProof { get; init; }

    /// <summary>A description without the token.</summary>
    public override string ToString() => "IdentityAgentSessionIntrospectRequest { SessionToken = [REDACTED] }";
}

/// <summary>The request of <see cref="IdentityAgentsClient.RefreshSessionAsync"/>.</summary>
public sealed class IdentityAgentSessionRefreshRequest
{
    /// <summary>Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body; the same key returns the first answer.</summary>
    public string? IdempotencyKey { get; init; }
    /// <summary>The new life, 60-86400 seconds (null: the life given at opening); never past the mandate's <c>validUntil</c>.</summary>
    public int? TtlSeconds { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentsClient.EndSessionAsync"/>; no request (or no reason) sends <c>{}</c> (logout).</summary>
public sealed class IdentityAgentSessionEndRequest
{
    /// <summary>One of <see cref="IdentityAgentValues.SessionRequestedEndReasons"/>; null sends nothing (logout).</summary>
    public string? EndReason { get; init; }
}

/// <summary>The filters of <see cref="IdentityAgentMandatesClient.ListSessionsAsync"/>.</summary>
public sealed class IdentityAgentSessionListFilters
{
    /// <summary>Page size, 1-100 (the server's default is 25).</summary>
    public int? Limit { get; init; }
    /// <summary>The previous page's <see cref="LunixiPage.NextCursor"/>, sent back unchanged (at most 512 characters).</summary>
    public string? Cursor { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.SessionStatuses"/> (an active session past its expiry reads <c>expired</c>).</summary>
    public string? Status { get; init; }
}

/// <summary>The subject of a mandate: only your own customer id (<c>type</c> <c>account</c>).</summary>
public sealed class IdentityAgentMandateSubject
{
    /// <summary>Always <c>account</c>.</summary>
    public string? Type { get; init; } = "account";
    /// <summary>Your customer id (1-256 characters, no surrounding spaces); stored only as a keyed hash.</summary>
    public string? Id { get; init; }
}

/// <summary>
/// The agent a mandate is for. A mandate is granted to the publisher's agent (<c>agent.issuerId</c>); an agent actor cannot be named
/// (the server refuses <c>agent.actorId</c>).
/// </summary>
public sealed class IdentityAgentMandateAgent
{
    /// <summary>Required: the agent issuer id (1-128 of <c>A-Z a-z 0-9 . _ : / @ -</c>).</summary>
    public string? IssuerId { get; init; }
}

/// <summary>
/// The amount limits of a mandate: positive canonical minor-unit strings, <c>PerTransactionMax</c> ≤ <c>TotalMax</c>. The three money
/// fields go together; they may all be left out only when <c>Actions</c> lists catalog codes alone (a no-money mandate).
/// </summary>
public sealed class IdentityAgentMandateLimits
{
    /// <summary>The most one payment may use (<c>"50000"</c>).</summary>
    public string? PerTransactionMax { get; init; }
    /// <summary>The most all payments may use together (<c>"200000"</c>).</summary>
    public string? TotalMax { get; init; }
    /// <summary>An ISO 4217 code (<c>TRY</c>).</summary>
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
    /// <summary>
    /// The amount limits. Required unless <see cref="Actions"/> is given and every action moves no amount (data reads, access,
    /// settings): such a mandate refuses a use with an amount (<c>amount_not_allowed</c>). Leaving them out needs <c>Actions</c> made of
    /// catalog codes only (no <c>custom:</c>); <c>ConfirmationAbove</c> and <c>Velocity[].MaxAmount</c> are then refused.
    /// </summary>
    public IdentityAgentMandateLimits? Limits { get; init; }
    /// <summary>The optional scope; an empty scope is sent as <c>{}</c>.</summary>
    public IdentityAgentMandateScope? Scope { get; init; }
    /// <summary>Start of validity; the server's default is now.</summary>
    public DateTimeOffset? ValidFrom { get; init; }
    /// <summary>Required: end of validity, at most 366 days after the start.</summary>
    public DateTimeOffset? ValidUntil { get; init; }
    /// <summary>The allowed actions (1-50, each code once); when given, only these actions are covered.</summary>
    public IReadOnlyList<IdentityAgentMandateAction>? Actions { get; init; }
    /// <summary>
    /// The allowed tool names (1-50, each 1-128 of <c>A-Z a-z 0-9 . _ : / -</c>), compared with <c>context.toolName</c> of
    /// <see cref="IdentityAgentsClient.VerifyAsync"/>.
    /// </summary>
    public IReadOnlyList<string>? Tools { get; init; }
    /// <summary>The host the mandate is valid for (the authority the agent's request reached, at most 260 characters).</summary>
    public string? Audience { get; init; }
    /// <summary>Limits per time window (1-5 rules, one per window).</summary>
    public IReadOnlyList<IdentityAgentMandateVelocity>? Velocity { get; init; }
    /// <summary>
    /// Above this amount the evidence carries "user confirmation required": a non-negative canonical minor-unit string
    /// (<c>"0"</c> for every amount).
    /// </summary>
    public string? ConfirmationAbove { get; init; }
    /// <summary>
    /// The integrity requirement: with <see cref="IdentityAgentMandateIntegrity.RequireBodyBound"/> true, a call whose agent signature
    /// does not cover the request body is neither debited nor held (reason <c>body_not_bound</c>). Null sends nothing.
    /// </summary>
    public IdentityAgentMandateIntegrity? Integrity { get; init; }
    /// <summary>
    /// Lets the mandate's agent create delegated mandates (<see cref="IdentityAgentMandatesClient.CreateDelegationAsync"/>); null
    /// sends nothing (no delegation).
    /// </summary>
    public IdentityAgentMandateDelegation? Delegation { get; init; }
    /// <summary>
    /// The passkey assertion for the challenge of <see cref="IdentityAgentMandatesClient.CreateConfirmationChallengeAsync"/>; not
    /// sent by that call itself. The created mandate then reads <c>userConfirmation</c> <c>{ method: "passkey", confirmed: true,
    /// confirmedAt, credentialIdHash }</c>.
    /// </summary>
    public IdentityAgentConfirmation? Confirmation { get; init; }
}

/// <summary><c>integrity</c> of a mandate (<see cref="IdentityAgentMandateCreateRequest.Integrity"/>).</summary>
public sealed class IdentityAgentMandateIntegrity
{
    /// <summary>
    /// Required: when true, the agent's signature must cover the request body; an action's
    /// <see cref="IdentityAgentMandateAction.RequireBodyBound"/> overrides it.
    /// </summary>
    public bool? RequireBodyBound { get; init; }
}

/// <summary>
/// The user's confirmation of an agent mandate or of a held amount: the passkey assertion your page received from
/// <c>navigator.credentials.get()</c>. <c>type</c> is always <c>webauthn</c>; every value except <see cref="ChallengeId"/> is
/// base64url without padding. The SDK checks the shape and sizes only; Lunixi verifies the signature against the key registered
/// with <see cref="IdentityAgentConfirmationKeysClient.RegisterAsync"/>.
/// </summary>
public sealed class IdentityAgentConfirmation
{
    /// <summary>Required: <c>challengeId</c> of the challenge (a UUID; single use, valid for 5 minutes).</summary>
    public string? ChallengeId { get; init; }
    /// <summary>Required: the credential's <c>rawId</c>, base64url (at most 1364 characters).</summary>
    public string? CredentialId { get; init; }
    /// <summary>Required: <c>response.clientDataJSON</c>, base64url (at most 4096 characters).</summary>
    public string? ClientDataJSON { get; init; }
    /// <summary>Required: <c>response.authenticatorData</c>, base64url (at most 2048 characters).</summary>
    public string? AuthenticatorData { get; init; }
    /// <summary>Required: <c>response.signature</c>, base64url (at most 1024 characters).</summary>
    public string? Signature { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentConfirmationKeysClient.RegisterAsync"/> (<c>POST /api/v1/identity/agent-confirmation-keys</c>):
/// the public key of a passkey your user created on your domain. The subject and the credential id are stored only as keyed hashes.
/// </summary>
public sealed class IdentityAgentConfirmationKeyRegisterRequest
{
    /// <summary>Required: the customer (the same one the mandate names).</summary>
    public IdentityAgentMandateSubject? Subject { get; init; }
    /// <summary>Required: the credential's <c>rawId</c>, base64url (at most 1364 characters).</summary>
    public string? CredentialId { get; init; }
    /// <summary>
    /// Required: the public key as a JWK (<c>kty</c> <c>EC</c>, <c>RSA</c> or <c>OKP</c> and the members of
    /// <see cref="IdentityRoutes.AgentConfirmationKeyPublicKeyFields"/>, string values) matching <see cref="Algorithm"/> (ES256:
    /// <c>EC</c> <c>P-256</c> with <c>x</c>, <c>y</c>; RS256: <c>RSA</c> with <c>n</c>, <c>e</c>; EdDSA: <c>OKP</c> <c>Ed25519</c>
    /// with <c>x</c>); a private member such as <c>d</c> is refused.
    /// </summary>
    public IReadOnlyDictionary<string, string?>? PublicKey { get; init; }
    /// <summary>Required: one of <see cref="IdentityAgentValues.ConfirmationAlgorithms"/>.</summary>
    public string? Algorithm { get; init; }
    /// <summary>Required: the domain the passkey is bound to; one of your registered domains (at most 253 characters).</summary>
    public string? RpId { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentConfirmationKeysClient.ListAsync"/> (<c>POST /api/v1/identity/agent-confirmation-keys/query</c>);
/// the customer travels in the body, not in the URL.
/// </summary>
public sealed class IdentityAgentConfirmationKeyListRequest
{
    /// <summary>Required: the customer.</summary>
    public IdentityAgentMandateSubject? Subject { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.ConfirmationKeyStatuses"/>.</summary>
    public string? Status { get; init; }
    /// <summary>Page size, 1-100.</summary>
    public int? Limit { get; init; }
    /// <summary>The previous page's <see cref="LunixiPage.NextCursor"/>, sent back unchanged (at most 512 characters).</summary>
    public string? Cursor { get; init; }
}

/// <summary>
/// One allowed action of a mandate (<c>actions[]</c>). <see cref="Attributes"/> are accepted only for an action outside the
/// catalog (<see cref="IdentityAgentValues.Actions"/>); without them the most cautious defaults apply.
/// </summary>
public sealed class IdentityAgentMandateAction
{
    /// <summary>Required: an action code <c>&lt;family&gt;.&lt;type&gt;</c> or <c>custom:&lt;name&gt;</c>.</summary>
    public string? Code { get; init; }
    /// <summary>The attributes of an action outside the catalog.</summary>
    public IdentityAgentActionAttributes? Attributes { get; init; }
    /// <summary>The limits of this action.</summary>
    public IdentityAgentActionLimits? Limits { get; init; }
    /// <summary>Whether evidence for this action carries "user confirmation required"; without it the catalog default applies.</summary>
    public bool? RequiresConfirmation { get; init; }
    /// <summary>
    /// Whether, for this action, the agent's signature must cover the request body; overrides
    /// <see cref="IdentityAgentMandateCreateRequest.Integrity"/>. Null leaves the mandate's value.
    /// </summary>
    public bool? RequireBodyBound { get; init; }
}

/// <summary>The attributes of an action outside the catalog.</summary>
public sealed class IdentityAgentActionAttributes
{
    /// <summary>One of <see cref="IdentityAgentValues.ActionNatures"/>.</summary>
    public string? Nature { get; init; }
    /// <summary>1-4 of <see cref="IdentityAgentValues.ActionLimitForms"/>.</summary>
    public IReadOnlyList<string>? LimitForms { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.ActionRisks"/>.</summary>
    public string? Risk { get; init; }
    /// <summary>Whether the user can undo the action.</summary>
    public bool? Reversible { get; init; }
}

/// <summary>The limits of one action: amounts are positive canonical minor-unit strings in the mandate currency.</summary>
public sealed class IdentityAgentActionLimits
{
    /// <summary>The most one use may move (<c>"25000"</c>).</summary>
    public string? PerTransactionMax { get; init; }
    /// <summary>The most all uses may move together; at least <see cref="PerTransactionMax"/>.</summary>
    public string? TotalMax { get; init; }
    /// <summary>The most uses of this action, 1-1,000,000.</summary>
    public int? MaxCount { get; init; }
    /// <summary>What the action may read.</summary>
    public IdentityAgentActionDataScope? DataScope { get; init; }
    /// <summary>Who or what the action may target.</summary>
    public IdentityAgentActionAllowList? AllowList { get; init; }
}

/// <summary>The data scope of an action; at least one field.</summary>
public sealed class IdentityAgentActionDataScope
{
    /// <summary>The accounts the action may read (1-50 references); stored only as keyed hashes.</summary>
    public IReadOnlyList<string>? AccountRefs { get; init; }
    /// <summary>How many days back the action may read, 1-3660.</summary>
    public int? LookbackDays { get; init; }
}

/// <summary>The allow-list of an action; at least one list. References are stored only as keyed hashes.</summary>
public sealed class IdentityAgentActionAllowList
{
    /// <summary>Allowed recipients (1-50 references).</summary>
    public IReadOnlyList<string>? RecipientRefs { get; init; }
    /// <summary>Allowed instruments (1-50 references).</summary>
    public IReadOnlyList<string>? InstrumentRefs { get; init; }
    /// <summary>Allowed institutions (1-50 references).</summary>
    public IReadOnlyList<string>? InstitutionRefs { get; init; }
}

/// <summary>A limit per time window of a mandate (<c>velocity[]</c>): at least one of <see cref="MaxAmount"/> and <see cref="MaxCount"/>.</summary>
public sealed class IdentityAgentMandateVelocity
{
    /// <summary>Required: the sliding window, 60-2,678,400 seconds (31 days); one rule per window.</summary>
    public int? WindowSeconds { get; init; }
    /// <summary>The most amount per window: a positive canonical minor-unit string.</summary>
    public string? MaxAmount { get; init; }
    /// <summary>The most uses per window, 1-1,000,000.</summary>
    public int? MaxCount { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentsClient.CommitReservationAsync"/>: the amount and arguments digest must be the ones
/// the hold was made with (leave the amount out for an action that moves no money).
/// </summary>
public sealed class IdentityAgentReservationCommitRequest
{
    /// <summary>The held amount: a positive canonical minor-unit string.</summary>
    public string? Amount { get; init; }
    /// <summary>The digest the hold was made with (<c>sha256:</c> and 64 lowercase hex).</summary>
    public string? ArgumentsDigest { get; init; }
    /// <summary>Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body; the same key returns the first answer.</summary>
    public string? IdempotencyKey { get; init; }
    /// <summary>
    /// The passkey assertion for the challenge of <see cref="IdentityAgentsClient.CreateReservationConfirmationChallengeAsync(string, IdentityAgentReservationChallengeRequest, CancellationToken)"/>.
    /// When the hold needs the user's confirmation, a commit without it answers <c>outcome</c> <c>confirmation_required</c> and the
    /// hold stays open; an assertion that does not verify answers <c>confirmation_invalid</c> with <c>confirmationReason</c>.
    /// </summary>
    public IdentityAgentConfirmation? Confirmation { get; init; }
    /// <summary>When given, must equal the hold's currency (ISO 4217, <c>TRY</c>); otherwise <c>currency_mismatch</c>.</summary>
    public string? Currency { get; init; }
    /// <summary>When given, must equal the hold's action (<c>transfer.fast</c> or <c>custom:&lt;name&gt;</c>); otherwise <c>action_mismatch</c>.</summary>
    public string? Action { get; init; }
    /// <summary>
    /// When given, your recipient reference (1-256 characters, no surrounding spaces): hashed by the server and compared with the hold's
    /// recipient, never stored; otherwise <c>recipient_mismatch</c>.
    /// </summary>
    public string? RecipientRef { get; init; }
    /// <summary>
    /// When given, the <c>keyid</c> of the agent call that runs the tool (1-128 printable ASCII characters, no spaces): it must be the key
    /// that signed the hold; otherwise <c>agent_key_mismatch</c>.
    /// </summary>
    public string? AgentKeyId { get; init; }
}

/// <summary>The optional request of <see cref="IdentityAgentsClient.CreateReservationConfirmationChallengeAsync(string, IdentityAgentReservationChallengeRequest, CancellationToken)"/>.</summary>
public sealed class IdentityAgentReservationChallengeRequest
{
    /// <summary>
    /// The recipient as you will show it, masked by you (<c>TR** **** **** **** **** **26</c>): at most 128 characters, not blank, no
    /// control characters, at most 6 digits. It is sent as given (the server trims it), comes back in <c>statement.recipient</c> and
    /// is not stored. Null sends no body.
    /// </summary>
    public string? RecipientDisplay { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentsClient.ConfirmReservationAsync"/>: both members are required.</summary>
public sealed class IdentityAgentReservationConfirmRequest
{
    /// <summary>Required: the passkey assertion for the challenge of <see cref="IdentityAgentsClient.CreateReservationConfirmationChallengeAsync(string, IdentityAgentReservationChallengeRequest, CancellationToken)"/>.</summary>
    public IdentityAgentConfirmation? Confirmation { get; init; }
    /// <summary>Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body; the same key returns the first answer.</summary>
    public string? IdempotencyKey { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentsClient.ReleaseReservationAsync"/>.</summary>
public sealed class IdentityAgentReservationReleaseRequest
{
    /// <summary>Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body; the same key returns the first answer.</summary>
    public string? IdempotencyKey { get; init; }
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
    /// <summary>Only the direct delegated mandates of this mandate (a UUID).</summary>
    public string? ParentMandateId { get; init; }
}

/// <summary><c>delegation</c> of a mandate (<see cref="IdentityAgentMandateCreateRequest.Delegation"/>).</summary>
public sealed class IdentityAgentMandateDelegation
{
    /// <summary>Required: whether the mandate's agent may let another publisher's agent act under a narrower delegated mandate.</summary>
    public bool? Allowed { get; init; }
    /// <summary>The deepest the chain may grow (the root mandate is depth 0), 1-3; required with <c>Allowed = true</c>, not sent otherwise.</summary>
    public int? MaxDepth { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentMandatesClient.CreateDelegationAsync"/>: the delegated mandate, the delegating agent's
/// proof and an idempotency key. Constraints the server inherits from the parent (count, lists, tools, actions, windows, confirmation
/// threshold, body rule) may be left out; the money limits follow the create rule.
/// </summary>
public sealed class IdentityAgentMandateDelegationRequest
{
    /// <summary>
    /// Required: the delegated mandate (<c>Agent.IssuerId</c> is the publisher that receives the delegation). Its
    /// <see cref="IdentityAgentMandateCreateRequest.Confirmation"/> must be null: a delegated mandate takes no passkey confirmation.
    /// </summary>
    public IdentityAgentMandateCreateRequest? Mandate { get; init; }
    /// <summary>
    /// Required: the HTTP message signature of the delegating agent (the parent mandate's publisher), forwarded as it reached your
    /// server; verified like <see cref="IdentityAgentsClient.VerifyAsync"/> and replay-protected.
    /// </summary>
    public IdentityAgentProof? AgentProof { get; init; }
    /// <summary>
    /// Required: 8-128 of <c>A-Z a-z 0-9 . _ : -</c>, sent in the body; the same key with the same request returns the first delegated
    /// mandate (<c>replayed: true</c>).
    /// </summary>
    public string? IdempotencyKey { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentMandatesClient.RevokeAllAsync"/>: exactly one of <see cref="SubjectRef"/> and <see cref="IssuerId"/>.</summary>
public sealed class IdentityAgentMandateRevokeAllRequest
{
    /// <summary>Your customer id (1-256 characters, no surrounding spaces): every mandate of that customer; never stored raw.</summary>
    public string? SubjectRef { get; init; }
    /// <summary>An agent publisher (1-128 of <c>A-Z a-z 0-9 . _ : / @ -</c>): every mandate granted to that publisher's agent.</summary>
    public string? IssuerId { get; init; }
    /// <summary>The reason (at most 256 characters), or null.</summary>
    public string? Reason { get; init; }
}

/// <summary>
/// The request of <see cref="IdentityAgentMandatesClient.SearchAsync"/>: the mandates of one customer. The customer id travels in the
/// request body, never in a URL.
/// </summary>
public sealed class IdentityAgentMandateSearchRequest
{
    /// <summary>Required: your customer id (1-256 characters, no surrounding spaces); not stored by Lunixi.</summary>
    public string? SubjectRef { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.MandateStatuses"/>, or null.</summary>
    public string? Status { get; init; }
    /// <summary>Only the mandates granted to this agent publisher, or null.</summary>
    public string? IssuerId { get; init; }
    /// <summary>Page size, 1-100.</summary>
    public int? Limit { get; init; }
    /// <summary>The previous page's <see cref="LunixiPage.NextCursor"/>, sent back with the same request (at most 512 characters).</summary>
    public string? Cursor { get; init; }

    /// <summary>A description without values.</summary>
    public override string ToString() => "IdentityAgentMandateSearchRequest { … }";
}

/// <summary>The request of <see cref="IdentityAgentsClient.SetEmergencyStopAsync"/>.</summary>
public sealed class IdentityAgentEmergencyStopRequest
{
    /// <summary>True stops every agent debit, hold, confirmation, commit, session opening and refresh; false resumes them.</summary>
    public bool Suspended { get; init; }
    /// <summary>Required when <see cref="Suspended"/> is true (at most 256 characters, not blank); optional otherwise.</summary>
    public string? Reason { get; init; }
}

/// <summary>The request of <see cref="IdentityAgentsClient.AddEndpointDomainAsync"/>.</summary>
public sealed class IdentityAgentEndpointDomainRequest
{
    /// <summary>
    /// Required: the host of your agent endpoint (MCP / API server), with an optional port: <c>mcp.shop.example</c> or
    /// <c>api.shop.example:8443</c>. No scheme, path, wildcard or IP address. Sent as given; the server stores it lower-cased.
    /// </summary>
    public string? Domain { get; init; }
}

/// <summary>The filters of <see cref="IdentityAgentMandatesClient.ListReservationsAsync"/>.</summary>
public sealed class IdentityAgentReservationListFilters
{
    /// <summary>Page size, 1-100.</summary>
    public int? Limit { get; init; }
    /// <summary>The previous page's <see cref="LunixiPage.NextCursor"/>, sent back unchanged (at most 512 characters).</summary>
    public string? Cursor { get; init; }
    /// <summary><c>reserved</c>, <c>committed</c>, <c>released</c> or <c>expired</c> (the first four of <see cref="IdentityAgentValues.ReservationStatuses"/>).</summary>
    public string? Status { get; init; }
}

/// <summary>The filters of <see cref="IdentityAgentsClient.ListVerificationsAsync"/>.</summary>
public sealed class IdentityAgentVerificationListFilters
{
    /// <summary>Page size, 1-100 (the server's default is 25).</summary>
    public int? Limit { get; init; }
    /// <summary>The previous page's <see cref="LunixiPage.NextCursor"/>, sent back unchanged (at most 512 characters).</summary>
    public string? Cursor { get; init; }
    /// <summary>One of <see cref="IdentityAgentValues.Classifications"/>.</summary>
    public string? Classification { get; init; }
    /// <summary>A mandate UUID.</summary>
    public string? MandateId { get; init; }
    /// <summary>An action code (<see cref="IdentityAgentValues.IsActionCode"/>).</summary>
    public string? Action { get; init; }
    /// <summary>
    /// One of <see cref="IdentityAgentValues.RecommendationDecisions"/>; only verifications made after you chose a policy carry one.
    /// </summary>
    public string? Recommendation { get; init; }
    /// <summary>An agent session UUID: the verification that opened the session and those made with its token.</summary>
    public string? SessionId { get; init; }
    /// <summary>Created at or after this instant.</summary>
    public DateTimeOffset? CreatedFrom { get; init; }
    /// <summary>Created at or before this instant.</summary>
    public DateTimeOffset? CreatedTo { get; init; }
}
