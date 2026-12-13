using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lunixi;

/// <summary>
/// The single description of every identity route the SDK calls (<c>/api/v1/identity/live-sessions*</c>,
/// <c>/api/v1/identity/agents/*</c>, <c>/api/v1/identity/agent-mandates*</c>, <c>/api/v1/identity/agent-confirmation-keys*</c>). The surface is bearer-only; the browser
/// fingerprint SDK uses the publishable key (<c>/identity/sdk/init</c>), which is not here. The agent routes accept an API key
/// only (a dashboard session gets 403). The table is the Node SDK's <c>IDENTITY_ROUTES</c>, row for row, and the shared
/// catalog's group of the same name.
/// </summary>
public static class IdentityRoutes
{
    private const string Live = "/api/v1/identity/live-sessions";
    private const string Agents = "/api/v1/identity/agents";
    private const string Mandates = "/api/v1/identity/agent-mandates";
    private const string ConfirmationKeys = "/api/v1/identity/agent-confirmation-keys";

    /// <summary>
    /// Body of <c>analyze</c> / <c>analyzeSync</c>; the nested objects are forwarded as given. <c>requestNonce</c> is the
    /// replay-protection nonce; the SDK generates one per call when you give none.
    /// </summary>
    public static IReadOnlyList<string> AnalyzeFields { get; } =
    [
        "subjectType", "subjectId", "productContext", "integrationMode", "customer", "device",
        "session", "source", "account", "metadata", "paymentId", "requestNonce", "telemetry",
    ];

    /// <summary>Longest <c>requestNonce</c> of the analysis the gateway accepts.</summary>
    public const int RequestNonceMaxLength = 200;

    /// <summary>
    /// Body of <c>agents.verify</c>. The idempotency key travels in the body (<c>idempotencyKey</c>), not as an
    /// <c>Idempotency-Key</c> header.
    /// </summary>
    public static IReadOnlyList<string> AgentVerifyFields { get; } =
    [
        "agentProof", "surface", "idempotencyKey", "mandateId", "amount", "currency", "subjectRef", "context", "consume", "reserve",
        "reserveTtlSeconds", "action", "argumentsDigest", "sessionToken", "include",
    ];

    /// <summary>Body of <c>agents.openSession</c>.</summary>
    public static IReadOnlyList<string> AgentSessionOpenFields { get; } =
        ["agentProof", "surface", "mandateId", "subjectRef", "idempotencyKey", "ttlSeconds", "idleTimeoutSeconds", "context"];

    /// <summary><c>context</c> of <c>agents.openSession</c>.</summary>
    public static IReadOnlyList<string> AgentSessionOpenContextFields { get; } = ["toolName"];

    /// <summary>Body of <c>agents.introspectSession</c>: the token travels in the body, never in the URL.</summary>
    public static IReadOnlyList<string> AgentSessionIntrospectFields { get; } = ["sessionToken", "agentProof"];

    /// <summary>Body of <c>agents.refreshSession</c> (the session id is in the path).</summary>
    public static IReadOnlyList<string> AgentSessionRefreshFields { get; } = ["idempotencyKey", "ttlSeconds"];

    /// <summary>Body of <c>agents.endSession</c> (the session id is in the path).</summary>
    public static IReadOnlyList<string> AgentSessionEndFields { get; } = ["endReason"];

    /// <summary>
    /// <c>agentProof.httpSignature</c> of <c>agents.verify</c>: the agent's signature headers and the request components they
    /// cover, forwarded exactly as they reached your server; <c>contentDigest</c> is the request's <c>Content-Digest</c> header and
    /// <c>bodyDigest</c> the digest you computed over the body you received.
    /// </summary>
    public static IReadOnlyList<string> AgentHttpSignatureFields { get; } =
        ["signature", "signatureInput", "signatureAgent", "method", "authority", "path", "query", "contentDigest", "bodyDigest"];

    /// <summary><c>context</c> of <c>agents.verify</c>.</summary>
    public static IReadOnlyList<string> AgentVerifyContextFields { get; } =
        ["toolName", "productContext", "recipientRef", "accountRef", "lookbackDays", "instrumentRef", "institutionRef"];

    /// <summary>Body of <c>agents.commitReservation</c> (the reservation id is in the path).</summary>
    public static IReadOnlyList<string> AgentReservationCommitFields { get; } =
        ["amount", "argumentsDigest", "idempotencyKey", "confirmation", "currency", "action", "recipientRef", "agentKeyId"];

    /// <summary>
    /// Body of <c>agents.createReservationConfirmationChallenge</c> (the reservation id is in the path; the body is optional).
    /// </summary>
    public static IReadOnlyList<string> AgentReservationChallengeFields { get; } = ["recipientDisplay"];

    /// <summary>
    /// Body of <c>agents.confirmReservation</c> (the reservation id is in the path): the passkey assertion and the idempotency
    /// key, both required.
    /// </summary>
    public static IReadOnlyList<string> AgentReservationConfirmFields { get; } = ["confirmation", "idempotencyKey"];

    /// <summary>Body of <c>agents.releaseReservation</c> (the reservation id is in the path).</summary>
    public static IReadOnlyList<string> AgentReservationReleaseFields { get; } = ["idempotencyKey"];

    /// <summary>Body of <c>agentMandates.create</c>; <c>agentMandates.createConfirmationChallenge</c> takes it without <c>confirmation</c>.</summary>
    public static IReadOnlyList<string> AgentMandateCreateFields { get; } =
    [
        "subject", "agent", "limits", "scope", "validFrom", "validUntil", "actions", "tools", "audience", "velocity", "confirmationAbove",
        "integrity", "delegation", "confirmation",
    ];

    /// <summary><c>delegation</c> of <c>agentMandates.create</c>.</summary>
    public static IReadOnlyList<string> AgentMandateDelegationFields { get; } = ["allowed", "maxDepth"];

    /// <summary>
    /// Body of <c>agentMandates.createDelegation</c> (the parent mandate id is in the path): the create fields without
    /// <c>confirmation</c>, plus the delegating agent's proof and the idempotency key.
    /// </summary>
    public static IReadOnlyList<string> AgentDelegationCreateFields { get; } =
    [
        "subject", "agent", "limits", "scope", "validFrom", "validUntil", "actions", "tools", "audience", "velocity", "confirmationAbove",
        "integrity", "delegation", "agentProof", "idempotencyKey",
    ];

    /// <summary>Body of <c>agentMandates.revokeAll</c>: exactly one of <c>subjectRef</c> and <c>issuerId</c>.</summary>
    public static IReadOnlyList<string> AgentRevokeAllFields { get; } = ["subjectRef", "issuerId", "reason"];

    /// <summary>
    /// Body of <c>agentMandates.search</c>: <c>subjectRef</c> (required; your customer id, sent in the body and never in a URL),
    /// <c>status</c>, <c>issuerId</c>, <c>limit</c>, <c>cursor</c>.
    /// </summary>
    public static IReadOnlyList<string> AgentMandateSearchFields { get; } = ["subjectRef", "status", "issuerId", "limit", "cursor"];

    /// <summary>Body of <c>agents.setEmergencyStop</c>.</summary>
    public static IReadOnlyList<string> AgentEmergencyStopFields { get; } = ["suspended", "reason"];

    /// <summary>Body of <c>agents.addEndpointDomain</c>.</summary>
    public static IReadOnlyList<string> AgentEndpointDomainFields { get; } = ["domain"];

    /// <summary><c>limits</c> of <c>agentMandates.create</c>.</summary>
    public static IReadOnlyList<string> AgentMandateLimitsFields { get; } = ["perTransactionMax", "totalMax", "currency", "maxCount"];

    /// <summary><c>trust</c> of a verify answer with <c>include</c> <c>trust</c>.</summary>
    public static IReadOnlyList<string> AgentTrustFields { get; } = ["publisher", "session", "bodyBound", "userConfirmed", "history"];

    /// <summary><c>agentHistory</c> of a verify answer with <c>include</c> <c>agentHistory</c>.</summary>
    public static IReadOnlyList<string> AgentHistoryFields { get; } =
        ["issuerId", "firstSeenAt", "lastSeenAt", "last24h", "last30d", "windowCapped"];

    /// <summary>The answer of <c>agents.getIssuerHistory</c>.</summary>
    public static IReadOnlyList<string> AgentIssuerHistoryFields { get; } =
    [
        "issuerId", "firstSeenAt", "lastSeenAt", "last24h", "last30d", "windowCapped", "keyId", "mandateRefusals", "invalidConfirmations",
        "sessionsEnded", "computedAt",
    ];

    /// <summary>One link (<c>ancestors[]</c>, <c>children[]</c>) of <c>agentMandates.getChain</c>.</summary>
    public static IReadOnlyList<string> AgentMandateChainLinkFields { get; } =
        ["id", "depth", "status", "agentIssuerId", "delegatedByIssuerId", "validUntil"];

    /// <summary>The answer of <c>agentMandates.revokeAll</c>.</summary>
    public static IReadOnlyList<string> AgentRevokeAllResultFields { get; } =
        ["selector", "mandatesRevoked", "alreadyRevoked", "reservationsReleased", "sessionsEnded", "processed", "hasMore", "batchLimit"];

    /// <summary>One entry (<c>items[]</c>) of <c>agents.listPublisherDirectory</c>.</summary>
    public static IReadOnlyList<string> AgentPublisherDirectoryEntryFields { get; } =
        ["directoryId", "displayName", "issuerId", "signatureAgent", "keyDirectoryUrl", "status", "enabled", "issuerStatus", "updatedAt"];

    /// <summary><c>integrity</c> of <c>agentMandates.create</c>.</summary>
    public static IReadOnlyList<string> AgentMandateIntegrityFields { get; } = ["requireBodyBound"];

    /// <summary>One <c>actions[]</c> entry of <c>agentMandates.create</c>.</summary>
    public static IReadOnlyList<string> AgentMandateActionFields { get; } =
        ["code", "attributes", "limits", "requiresConfirmation", "requireBodyBound"];

    /// <summary><c>context</c> of a reservation challenge answer (<c>recipientHash</c> only when the hold has a recipient).</summary>
    public static IReadOnlyList<string> AgentConfirmationContextFields { get; } =
    [
        "typ", "v", "mandateId", "reservationId", "action", "amount", "currency", "recipientHash", "argumentsDigest", "agentIssuerId",
        "agentKeyId", "expiresAt",
    ];

    /// <summary><c>statement</c> of a reservation challenge answer (<c>recipient</c> only when you sent one).</summary>
    public static IReadOnlyList<string> AgentConfirmationStatementFields { get; } =
        ["action", "amount", "currency", "recipient", "agentPublisher"];

    /// <summary>
    /// <c>confirmation</c> of <c>agentMandates.create</c> and <c>agents.commitReservation</c>: the passkey assertion (<c>type</c> is
    /// <c>webauthn</c>; the other values except <c>challengeId</c> are base64url).
    /// </summary>
    public static IReadOnlyList<string> AgentConfirmationFields { get; } =
        ["type", "challengeId", "credentialId", "clientDataJSON", "authenticatorData", "signature"];

    /// <summary>Body of <c>agentConfirmationKeys.register</c>.</summary>
    public static IReadOnlyList<string> AgentConfirmationKeyRegisterFields { get; } = ["subject", "credentialId", "publicKey", "algorithm", "rpId"];

    /// <summary><c>publicKey</c> (JWK) of <c>agentConfirmationKeys.register</c>: public members only.</summary>
    public static IReadOnlyList<string> AgentConfirmationKeyPublicKeyFields { get; } = ["kty", "crv", "x", "y", "n", "e", "alg", "use", "kid"];

    /// <summary>Every route by name, in the Node table's order.</summary>
    public static IReadOnlyDictionary<string, LunixiRoute> All { get; } = Build();

    private static IReadOnlyDictionary<string, LunixiRoute> Build()
    {
        var analyze = AnalyzeFields.ToArray();
        var routes = new OrderedRoutes
        {
            ["analyzeSync"] = LunixiRoute.Post(Live + "/analyze-sync").WithOptional(analyze),
            ["analyze"] = LunixiRoute.Post(Live + "/analyze").WithOptional(analyze),
            ["accountLinks"] = LunixiRoute.Get(Live + "/:traceId/account-links"),
            ["getSession"] = LunixiRoute.Get(Live + "/:traceId"),
            ["relatedSessions"] = LunixiRoute.Get(Live + "/:traceId/related-sessions").WithQuery("limit"),
            ["timeline"] = LunixiRoute.Get(Live + "/:traceId/timeline"),
            ["topSources"] = LunixiRoute.Get(Live + "/top-sources").WithQuery("days", "limit"),
            ["listSessions"] = LunixiRoute.Get(Live).WithQuery("fingerprintId", "deviceId", "paymentId", "limit"),
            ["verifyAgent"] = LunixiRoute.Post(Agents + "/verify")
                .WithRequired("agentProof", "surface", "idempotencyKey")
                .WithOptional("mandateId", "amount", "currency", "subjectRef", "context", "consume", "reserve", "reserveTtlSeconds", "action",
                    "argumentsDigest", "sessionToken", "include"),
            ["commitAgentReservation"] = LunixiRoute.Post(Agents + "/reservations/:reservationId/commit")
                .WithRequired("idempotencyKey")
                .WithOptional("amount", "argumentsDigest", "confirmation", "currency", "action", "recipientRef", "agentKeyId"),
            ["confirmAgentReservation"] = LunixiRoute.Post(Agents + "/reservations/:reservationId/confirm")
                .WithRequired("confirmation", "idempotencyKey"),
            ["releaseAgentReservation"] = LunixiRoute.Post(Agents + "/reservations/:reservationId/release")
                .WithRequired("idempotencyKey"),
            ["createAgentReservationConfirmationChallenge"] =
                LunixiRoute.Post(Agents + "/reservations/:reservationId/confirmation-challenge")
                    .WithOptional("recipientDisplay").WithOptionalBody(),
            ["getAgentReservationReceipt"] = LunixiRoute.Get(Agents + "/reservations/:reservationId/receipt"),
            ["listAgentVerifications"] = LunixiRoute.Get(Agents + "/verifications")
                .WithQuery("limit", "cursor", "classification", "mandateId", "action", "recommendation", "sessionId", "createdFrom",
                    "createdTo"),
            ["getAgentVerification"] = LunixiRoute.Get(Agents + "/verifications/:verificationId"),
            ["getAgentPolicy"] = LunixiRoute.Get(Agents + "/policy"),
            ["getAgentEmergencyStop"] = LunixiRoute.Get(Agents + "/policy/emergency-stop"),
            ["setAgentEmergencyStop"] = LunixiRoute.Put(Agents + "/policy/emergency-stop").WithRequired("suspended").WithOptional("reason"),
            ["getAgentIssuerHistory"] = LunixiRoute.Get(Agents + "/issuers/:issuerId/history").WithQuery("keyId"),
            ["listAgentEndpointDomains"] = LunixiRoute.Get(Agents + "/endpoint-domains"),
            ["addAgentEndpointDomain"] = LunixiRoute.Post(Agents + "/endpoint-domains").WithRequired("domain"),
            ["removeAgentEndpointDomain"] = LunixiRoute.Delete(Agents + "/endpoint-domains/:domainId"),
            ["listAgentPublisherDirectory"] = LunixiRoute.Get(Agents + "/publisher-directory"),
            ["enableAgentPublisherDirectoryEntry"] = LunixiRoute.Post(Agents + "/publisher-directory/:directoryId/enable"),
            ["disableAgentPublisherDirectoryEntry"] = LunixiRoute.Delete(Agents + "/publisher-directory/:directoryId"),
            ["openAgentSession"] = LunixiRoute.Post(Agents + "/sessions")
                .WithRequired("agentProof", "surface", "mandateId", "subjectRef", "idempotencyKey")
                .WithOptional("ttlSeconds", "idleTimeoutSeconds", "context"),
            ["introspectAgentSession"] = LunixiRoute.Post(Agents + "/sessions/introspect")
                .WithRequired("sessionToken")
                .WithOptional("agentProof"),
            ["refreshAgentSession"] = LunixiRoute.Post(Agents + "/sessions/:sessionId/refresh")
                .WithRequired("idempotencyKey")
                .WithOptional("ttlSeconds"),
            ["endAgentSession"] = LunixiRoute.Post(Agents + "/sessions/:sessionId/end").WithOptional("endReason"),
            ["createAgentMandate"] = LunixiRoute.Post(Mandates)
                .WithRequired("subject", "agent", "validUntil")
                .WithOptional("limits", "scope", "validFrom", "actions", "tools", "audience", "velocity", "confirmationAbove", "integrity",
                    "delegation", "confirmation"),
            ["createAgentMandateConfirmationChallenge"] = LunixiRoute.Post(Mandates + "/confirmation-challenges")
                .WithRequired("subject", "agent", "validUntil")
                .WithOptional("limits", "scope", "validFrom", "actions", "tools", "audience", "velocity", "confirmationAbove", "integrity",
                    "delegation"),
            ["revokeAllAgentMandates"] = LunixiRoute.Post(Mandates + "/revoke-all").WithOptional("subjectRef", "issuerId", "reason"),
            ["searchAgentMandates"] = LunixiRoute.Post(Mandates + "/search").WithRequired("subjectRef")
                .WithOptional("status", "issuerId", "limit", "cursor"),
            ["createAgentMandateDelegation"] = LunixiRoute.Post(Mandates + "/:mandateId/delegations")
                .WithRequired("subject", "agent", "validUntil", "agentProof", "idempotencyKey")
                .WithOptional("limits", "scope", "validFrom", "actions", "tools", "audience", "velocity", "confirmationAbove", "integrity",
                    "delegation"),
            ["getAgentMandateChain"] = LunixiRoute.Get(Mandates + "/:mandateId/chain"),
            ["getAgentMandate"] = LunixiRoute.Get(Mandates + "/:mandateId"),
            ["listAgentMandates"] = LunixiRoute.Get(Mandates).WithQuery("limit", "cursor", "status", "parentMandateId"),
            ["listAgentMandateReservations"] = LunixiRoute.Get(Mandates + "/:mandateId/reservations").WithQuery("limit", "cursor", "status"),
            ["listAgentMandateSessions"] = LunixiRoute.Get(Mandates + "/:mandateId/sessions").WithQuery("limit", "cursor", "status"),
            ["revokeAgentMandate"] = LunixiRoute.Post(Mandates + "/:mandateId/revoke").WithOptional("reason"),
            ["registerAgentConfirmationKey"] = LunixiRoute.Post(ConfirmationKeys)
                .WithRequired("subject", "credentialId", "publicKey", "algorithm", "rpId"),
            ["listAgentConfirmationKeys"] = LunixiRoute.Post(ConfirmationKeys + "/query")
                .WithRequired("subject")
                .WithOptional("status", "limit", "cursor"),
            ["revokeAgentConfirmationKey"] = LunixiRoute.Post(ConfirmationKeys + "/:keyId/revoke"),
        };
        return routes.Freeze();
    }
}

/// <summary>Readers of an <see cref="IdentityClient.AccountLinksAsync"/> answer.</summary>
public static class IdentitySignals
{
    /// <summary>
    /// True when the device is shared by at least <paramref name="threshold"/> accounts, counting the current one
    /// (<c>linkedAccounts</c> excludes it). With the default 2, a second account on the device trips it.
    /// </summary>
    public static bool IsDeviceShared(JsonElement accountLinks, int threshold = 2)
    {
        var linked = accountLinks.ValueKind == JsonValueKind.Object && accountLinks.TryGetProperty("linkedAccounts", out var accounts) &&
            accounts.ValueKind == JsonValueKind.Array ? accounts.GetArrayLength() : 0;
        return linked + 1 >= Math.Max(2, threshold);
    }

    /// <summary>The distinct <c>linkReasons</c> of the answer's sessions (<c>same_device_cluster</c>, <c>same_fingerprint</c>, …), in first-seen order.</summary>
    public static IReadOnlyList<string> LinkReasons(JsonElement accountLinks)
    {
        var reasons = new List<string>();
        if (accountLinks.ValueKind != JsonValueKind.Object || !accountLinks.TryGetProperty("sessions", out var sessions) || sessions.ValueKind != JsonValueKind.Array)
            return reasons;
        foreach (var session in sessions.EnumerateArray())
        {
            if (session.ValueKind != JsonValueKind.Object || !session.TryGetProperty("linkReasons", out var list) || list.ValueKind != JsonValueKind.Array) continue;
            foreach (var reason in list.EnumerateArray())
            {
                var text = reason.ValueKind == JsonValueKind.String ? reason.GetString()! : reason.GetRawText();
                if (!reasons.Contains(text)) reasons.Add(text);
            }
        }
        return reasons;
    }
}

/// <summary>
/// Identity signals (<c>/api/v1/identity/*</c>). Bearer-only. The browser fingerprint SDK produces a <c>traceId</c>; your
/// server reads the linked accounts of that trace and flags or blocks when the device is shared ("one person, many accounts",
/// <see cref="IdentitySignals.IsDeviceShared"/>).
/// <para>
/// This is a signal surface: it carries risk flags, reason codes, similarity probabilities and the identity snapshot, not an
/// allow / review / block verdict (that is the fraud decision). Calls are checked against <see cref="IdentityRoutes"/>; they
/// return the envelope's <c>data</c>, and <see cref="ListSessionsAsync"/> returns <see cref="LunixiPage"/>.
/// </para>
/// <para>
/// <see cref="Agents"/> verifies an agent that called your API or MCP tool without a browser; <see cref="AgentMandates"/>
/// records what a user allowed an agent to do; <see cref="AgentConfirmationKeys"/> registers the passkeys that let the user
/// confirm a mandate or a held amount.
/// </para>
/// </summary>
public sealed class IdentityClient
{
    private static readonly string[] NestedObjects = ["customer", "device", "session", "source", "account", "metadata"];
    private readonly RouteTableInvoker invoker;

    internal IdentityClient(LunixiClient client)
    {
        invoker = new RouteTableInvoker(client, IdentityRoutes.All);
        Agents = new IdentityAgentsClient(invoker);
        AgentMandates = new IdentityAgentMandatesClient(invoker);
        AgentConfirmationKeys = new IdentityAgentConfirmationKeysClient(invoker);
    }

    /// <summary>Agent verification without a browser (<c>POST /api/v1/identity/agents/verify</c>).</summary>
    public IdentityAgentsClient Agents { get; }

    /// <summary>Agent mandates (<c>/api/v1/identity/agent-mandates</c>).</summary>
    public IdentityAgentMandatesClient AgentMandates { get; }

    /// <summary>User confirmation keys (<c>/api/v1/identity/agent-confirmation-keys</c>).</summary>
    public IdentityAgentConfirmationKeysClient AgentConfirmationKeys { get; }

    /// <summary>
    /// Synchronous analysis: <c>{ subjectType?, subjectId?, productContext?, integrationMode?, customer?, device?, session?,
    /// source?, account?, metadata?, paymentId?, requestNonce? }</c>. Returns <c>{ traceId, analysisStatus, riskFlags,
    /// reasonCodes, identitySnapshot, … }</c>.
    /// <para>Replay protection: the server refuses a synchronous analysis without <c>requestNonce</c>
    /// (<c>identity.analysis.nonce_required</c>). Without one the SDK generates a random nonce for the call (32 hex
    /// characters); every attempt of the call sends the same nonce, so a repeat gets the stored result. Give your own
    /// (1-200 characters) to repeat a call yourself; a nonce reused with a different body is refused
    /// (<c>identity.analysis.nonce_reuse</c>).</para>
    /// </summary>
    public Task<JsonElement> AnalyzeSyncAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("analyzeSync", body: AnalyzeBody(request), cancellationToken: cancellationToken);

    /// <summary>Queues the analysis and returns the <c>traceId</c> at once; the same body (<c>requestNonce</c> included) as <see cref="AnalyzeSyncAsync"/>.</summary>
    public Task<JsonElement> AnalyzeAsync(object request, CancellationToken cancellationToken = default)
        => invoker.DataAsync("analyze", body: AnalyzeBody(request), cancellationToken: cancellationToken);

    /// <summary>Other accounts seen on this device / fingerprint / IP (account keys hashed).</summary>
    public Task<JsonElement> AccountLinksAsync(string traceId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("accountLinks", Id(traceId), cancellationToken: cancellationToken);

    /// <summary>One identity session.</summary>
    public Task<JsonElement> GetSessionAsync(string traceId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("getSession", Id(traceId), cancellationToken: cancellationToken);

    /// <summary>Recent sessions of the same device-identity cluster.</summary>
    public Task<JsonElement> RelatedSessionsAsync(string traceId, int? limit = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("relatedSessions", Id(traceId), query: RouteTableInvoker.Filters(("limit", limit)), cancellationToken: cancellationToken);

    /// <summary>The session summary and its recorded lifecycle events.</summary>
    public Task<JsonElement> TimelineAsync(string traceId, CancellationToken cancellationToken = default)
        => invoker.DataAsync("timeline", Id(traceId), cancellationToken: cancellationToken);

    /// <summary>Source domains ranked by repeated risky activity; filters <c>days</c>, <c>limit</c>.</summary>
    public Task<JsonElement> TopSourcesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.DataAsync("topSources", query: filters, cancellationToken: cancellationToken);

    /// <summary>Identity sessions; filters <c>fingerprintId</c>, <c>deviceId</c>, <c>paymentId</c>, <c>limit</c>.</summary>
    public Task<LunixiPage> ListSessionsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => invoker.PageAsync("listSessions", null, filters, cancellationToken);

    private static IReadOnlyDictionary<string, string?> Id(string traceId) => RouteTableInvoker.Ids(("traceId", traceId));

    private static JsonObject AnalyzeBody(object request)
    {
        var body = RouteTableInvoker.Changes(request, "analyze");
        foreach (var field in NestedObjects) RouteTableInvoker.ObjectField(body, field);
        if (body.ContainsKey("subjectType") != body.ContainsKey("subjectId"))
            throw new LunixiConfigurationException("subjectType and subjectId go together.");
        body["requestNonce"] = RequestNonce(body["requestNonce"]);
        return body;
    }

    /// <summary>
    /// The caller's nonce (checked, never shown in an error) or a new random one. Runs once per call, before the transport,
    /// so a repeated attempt carries the same nonce and the server answers it idempotently.
    /// </summary>
    private static string RequestNonce(JsonNode? value)
    {
        if (value is null) return Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
        var text = RouteRequest.Text(value);
        if (string.IsNullOrWhiteSpace(text) || text.Length > IdentityRoutes.RequestNonceMaxLength)
            throw new LunixiConfigurationException(
                $"requestNonce must be a non-blank string of at most {IdentityRoutes.RequestNonceMaxLength} characters.");
        return text;
    }
}
