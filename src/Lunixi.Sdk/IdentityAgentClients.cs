using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// Agent verification without a browser — <c>POST /api/v1/identity/agents/verify</c>, <c>lunixi.Identity.Agents</c>. Call it
/// from your server with your API key.
/// <para>
/// The answer is evidence (<c>verificationId</c>, <c>snapshotId</c>, <c>surface</c>, <c>agent</c>, <c>mandateConsumption</c>,
/// <c>proof</c>, <c>computedAt</c>, <c>expiresAt</c>, <c>replayed</c>), not an allow / deny decision, and it does not start a
/// payment: your own rule decides. An agent that could not be verified is an answer (<c>agent.classification</c>
/// <c>verification_failed</c> or <c>none</c>), not an exception. The signed evidence (<c>proof.token</c>) is returned only
/// for an asymmetric signature (<c>proof.verifiable</c> true).
/// </para>
/// </summary>
public sealed class IdentityAgentsClient
{
    private readonly RouteTableInvoker invoker;
    internal IdentityAgentsClient(RouteTableInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Verifies the agent proof that reached your server and checks (optionally debits) an agent mandate. Every rule of the
    /// gateway is checked before sending and fails with <see cref="LunixiConfigurationException"/> naming the field, never its
    /// value. Gateway refusals (400, 409 <c>identity.agent_verify.idempotency_conflict</c>, 503) throw
    /// <see cref="LunixiApiException"/>; codes are in <see cref="IdentityAgentErrorCodes"/>.
    /// </summary>
    public async Task<JsonElement> VerifyAsync(IdentityAgentVerifyRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.Verify(request);
        var response = await invoker.SendAsync("verifyAgent", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }
}

/// <summary>
/// Agent mandates — <c>/api/v1/identity/agent-mandates</c>, <c>lunixi.Identity.AgentMandates</c>.
/// <para>
/// A mandate records what a user allowed an agent to do: for which customer (<c>subject.id</c>, stored only as a keyed hash),
/// which agent, the amount limits (minor-unit strings) and the validity window. It is evidence; it does not start or stop a
/// payment. Debiting happens through <see cref="IdentityAgentsClient.VerifyAsync"/> with <c>Consume</c>. A mandate that does
/// not exist or belongs to another merchant throws <see cref="LunixiApiException"/> with <see cref="LunixiApiException.StatusCode"/>
/// 404 and code <see cref="IdentityAgentErrorCodes.MandateNotFound"/>. The signed document (<c>documentJws</c>,
/// <c>signingKid</c>) is returned only for an asymmetric signature (<c>documentVerifiable</c> true).
/// </para>
/// </summary>
public sealed class IdentityAgentMandatesClient
{
    private readonly RouteTableInvoker invoker;
    internal IdentityAgentMandatesClient(RouteTableInvoker invoker) => this.invoker = invoker;

    /// <summary>Creates a mandate and returns it (<c>id</c>, <c>status</c>, <c>limits</c>, <c>usage</c>, <c>validUntil</c>, …).</summary>
    public async Task<JsonElement> CreateAsync(IdentityAgentMandateCreateRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.CreateMandate(request);
        var response = await invoker.SendAsync("createAgentMandate", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>One mandate.</summary>
    public async Task<JsonElement> GetAsync(string mandateId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("mandateId", IdentityAgentBodies.MandateId(mandateId)));
        var response = await invoker.SendAsync("getAgentMandate", ids, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// One page of mandates, newest first (keyset). Send <see cref="LunixiPage.NextCursor"/> back unchanged as
    /// <see cref="IdentityAgentMandateListFilters.Cursor"/>.
    /// </summary>
    public async Task<LunixiPage> ListAsync(IdentityAgentMandateListFilters? filters = null, CancellationToken cancellationToken = default)
    {
        var query = IdentityAgentBodies.ListQuery(filters);
        var response = await invoker.SendAsync("listAgentMandates", null, null, query, null, cancellationToken).ConfigureAwait(false);
        IdentityAgentBodies.RejectFailure(response);
        return new LunixiPage(response);
    }

    /// <summary>Revokes a mandate; revoking a revoked mandate returns it unchanged. <paramref name="reason"/>: at most 256 characters.</summary>
    public async Task<JsonElement> RevokeAsync(string mandateId, string? reason = null, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("mandateId", IdentityAgentBodies.MandateId(mandateId)));
        var body = IdentityAgentBodies.Revoke(reason);
        var response = await invoker.SendAsync("revokeAgentMandate", ids, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }
}

/// <summary>
/// Request checks of the agent routes, the Node SDK's <c>agent-request.js</c>. The rules mirror the gateway and identity
/// validation so that a request the gateway would refuse fails before it leaves the process. Messages name the field, never
/// its value: signature headers, customer and recipient references stay out of them. Amounts stay canonical minor-unit
/// strings; they are never turned into numbers on the wire.
/// </summary>
internal static class IdentityAgentBodies
{
    private const int MaxSignatureHeader = 8192;
    private const int MaxAuthority = 255;
    private const int MaxPath = 2048;
    private const int MaxReference = 256;
    private const int MaxCursor = 512;
    private const int MaxReason = 256;
    private const int MaxRecipients = 50;
    private const int MaxCount = 1_000_000;
    private const int MaxPage = 100;

    private static readonly Regex IdempotencyKey = new(@"\A[A-Za-z0-9._:-]{8,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex ToolName = new(@"\A[A-Za-z0-9._:/-]{1,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex AgentId = new(@"\A[A-Za-z0-9._:/@-]{1,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Method = new(@"\A[A-Za-z]{1,16}\z", RegexOptions.CultureInvariant);
    private static readonly Regex CurrencyCode = new(@"\A[A-Z]{3}\z", RegexOptions.CultureInvariant);
    // No leading or trailing whitespace (identity REF pattern); the length is checked separately.
    private static readonly Regex Reference = new(@"\A(?:\S.*\S|\S)\z", RegexOptions.CultureInvariant);
    private static readonly Regex Uuid = new(@"\A[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}\z",
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    private static LunixiConfigurationException Fail(string message) => new(message);

    /// <summary>Text when given (null and empty are "not given"): length, then format; the message never carries the value.</summary>
    private static string? Text(string? value, string field, Regex? pattern = null, int? max = null, bool required = false)
    {
        if (string.IsNullOrEmpty(value))
        {
            if (required) throw Fail($"{field} is required.");
            return null;
        }
        if (max is { } limit && value.Length > limit) throw Fail($"{field} is longer than {limit} characters.");
        if (pattern is not null && !pattern.IsMatch(value)) throw Fail($"{field} has an invalid format.");
        return value;
    }

    private static string OneOf(string? value, string field, IReadOnlyList<string> allowed)
    {
        if (value is null || !allowed.Contains(value)) throw Fail($"{field} must be one of {string.Join(", ", allowed)}.");
        return value;
    }

    /// <summary>A positive canonical minor-unit string within the signed 64-bit range.</summary>
    private static string Minor(string? value, string field)
    {
        try
        {
            if (value is not null)
            {
                Money.Parse(value, positive: true);
                return value;
            }
        }
        catch (LunixiConfigurationException) { }
        throw Fail($"{field} must be a canonical string in minor units.");
    }

    private static string Currency(string? value, string field) => Text(value, field, CurrencyCode, required: true)!;

    /// <summary>A mandate id: the UUID the create call returned (trimmed).</summary>
    internal static string MandateId(string? value)
    {
        var id = value?.Trim();
        if (id is null || !Uuid.IsMatch(id)) throw Fail("mandateId must be a UUID.");
        return id;
    }

    private static JsonObject HttpSignature(IdentityAgentHttpSignature proof)
    {
        var body = new JsonObject();
        if (Text(proof.Signature, "agentProof.httpSignature.signature", max: MaxSignatureHeader) is { } signature) body["signature"] = signature;
        if (Text(proof.SignatureInput, "agentProof.httpSignature.signatureInput", max: MaxSignatureHeader) is { } input) body["signatureInput"] = input;
        if (Text(proof.SignatureAgent, "agentProof.httpSignature.signatureAgent", max: MaxSignatureHeader) is { } agent) body["signatureAgent"] = agent;
        body["method"] = Text(proof.Method, "agentProof.httpSignature.method", Method, required: true)!.ToUpperInvariant();
        body["authority"] = Text(proof.Authority, "agentProof.httpSignature.authority", max: MaxAuthority, required: true);
        var path = Text(proof.Path, "agentProof.httpSignature.path", max: MaxPath, required: true)!;
        if (!path.StartsWith('/')) throw Fail("agentProof.httpSignature.path must start with \"/\".");
        body["path"] = path;
        if (Text(proof.Query, "agentProof.httpSignature.query", max: MaxPath) is { } query) body["query"] = query.StartsWith('?') ? query[1..] : query;
        return body;
    }

    /// <summary>Only an HTTP message signature; no proof is sent as an empty object.</summary>
    private static JsonObject AgentProof(IdentityAgentProof? proof)
        => proof?.HttpSignature is { } signature ? new JsonObject { ["httpSignature"] = HttpSignature(signature) } : new JsonObject();

    private static JsonObject? VerifyContext(IdentityAgentVerifyContext? context)
    {
        if (context is null) return null;
        var body = new JsonObject();
        if (Text(context.ToolName, "context.toolName", ToolName) is { } toolName) body["toolName"] = toolName;
        if (!string.IsNullOrEmpty(context.ProductContext))
            body["productContext"] = OneOf(context.ProductContext, "context.productContext", IdentityAgentValues.ProductContexts);
        if (Text(context.RecipientRef, "context.recipientRef", Reference, MaxReference) is { } recipient) body["recipientRef"] = recipient;
        return body.Count > 0 ? body : null;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/verify</c>: <c>surface</c> and <c>idempotencyKey</c> are required;
    /// <c>mandateId</c> needs <c>amount</c>; <c>amount</c> and <c>currency</c> go together.
    /// </summary>
    internal static JsonObject Verify(IdentityAgentVerifyRequest? request)
    {
        if (request is null) throw Fail("agents.verify request must be an object.");
        var body = new JsonObject
        {
            ["agentProof"] = AgentProof(request.AgentProof),
            ["surface"] = OneOf(request.Surface, "surface", IdentityAgentValues.Surfaces),
            ["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true),
        };
        var mandateGiven = !string.IsNullOrEmpty(request.MandateId);
        if (mandateGiven) body["mandateId"] = MandateId(request.MandateId);
        var amountGiven = !string.IsNullOrEmpty(request.Amount);
        if (mandateGiven && !amountGiven) throw Fail("amount is required with mandateId.");
        if (amountGiven != !string.IsNullOrEmpty(request.Currency)) throw Fail("amount and currency go together.");
        if (amountGiven)
        {
            body["amount"] = Minor(request.Amount, "amount");
            body["currency"] = Currency(request.Currency, "currency");
        }
        if (Text(request.SubjectRef, "subjectRef", Reference, MaxReference) is { } subjectRef) body["subjectRef"] = subjectRef;
        if (VerifyContext(request.Context) is { } context) body["context"] = context;
        if (request.Consume is { } consume) body["consume"] = consume;
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agent-mandates</c>. <c>perTransactionMax</c> cannot exceed <c>totalMax</c> (compared
    /// exactly, without floating point).
    /// </summary>
    internal static JsonObject CreateMandate(IdentityAgentMandateCreateRequest? request)
    {
        if (request is null) throw Fail("agentMandates.create request must be an object.");

        var subject = request.Subject ?? throw Fail("subject must be an object.");
        if (subject.Type != "account") throw Fail("subject.type must be account.");
        var subjectId = Text(subject.Id, "subject.id", Reference, MaxReference, required: true);

        var agent = request.Agent ?? throw Fail("agent must be an object.");
        var agentBody = new JsonObject { ["issuerId"] = Text(agent.IssuerId, "agent.issuerId", AgentId, required: true) };
        if (Text(agent.ActorId, "agent.actorId", AgentId) is { } actorId) agentBody["actorId"] = actorId;

        var limits = request.Limits ?? throw Fail("limits must be an object.");
        var perTransactionMax = Minor(limits.PerTransactionMax, "limits.perTransactionMax");
        var totalMax = Minor(limits.TotalMax, "limits.totalMax");
        if (BigInteger.Parse(perTransactionMax, System.Globalization.CultureInfo.InvariantCulture) >
            BigInteger.Parse(totalMax, System.Globalization.CultureInfo.InvariantCulture))
            throw Fail("limits.perTransactionMax cannot exceed limits.totalMax.");
        var limitsBody = new JsonObject
        {
            ["perTransactionMax"] = perTransactionMax,
            ["totalMax"] = totalMax,
            ["currency"] = Currency(limits.Currency, "limits.currency"),
        };
        if (limits.MaxCount is { } maxCount)
        {
            if (maxCount is < 1 or > MaxCount) throw Fail($"limits.maxCount must be an integer from 1 to {MaxCount}.");
            limitsBody["maxCount"] = maxCount;
        }

        var body = new JsonObject
        {
            ["subject"] = new JsonObject { ["type"] = "account", ["id"] = subjectId },
            ["agent"] = agentBody,
            ["limits"] = limitsBody,
        };
        if (request.Scope is { } scope) body["scope"] = Scope(scope);
        if (request.ValidFrom is { } validFrom) body["validFrom"] = RouteRequest.Instant(validFrom);
        body["validUntil"] = request.ValidUntil is { } validUntil ? RouteRequest.Instant(validUntil) : throw Fail("validUntil is required.");
        return body;
    }

    private static JsonObject Scope(IdentityAgentMandateScope scope)
    {
        var body = new JsonObject();
        if (scope.ProductContexts is { } contexts)
        {
            var allowed = IdentityAgentValues.ProductContexts;
            if (contexts.Count > allowed.Count) throw Fail($"scope.productContexts must be a list of at most {allowed.Count} entries.");
            var list = new JsonArray();
            for (var index = 0; index < contexts.Count; index++) list.Add(OneOf(contexts[index], $"scope.productContexts[{index}]", allowed));
            body["productContexts"] = list;
        }
        if (scope.RecipientRefs is { } recipients)
        {
            if (recipients.Count > MaxRecipients) throw Fail($"scope.recipientRefs must be a list of at most {MaxRecipients} entries.");
            var list = new JsonArray();
            for (var index = 0; index < recipients.Count; index++)
                list.Add(Text(recipients[index], $"scope.recipientRefs[{index}]", Reference, MaxReference, required: true));
            body["recipientRefs"] = list;
        }
        return body;
    }

    /// <summary>Filters of <c>agentMandates.list</c>: <c>limit</c> (1-100), <c>cursor</c>, <c>status</c>.</summary>
    internal static IReadOnlyDictionary<string, object?> ListQuery(IdentityAgentMandateListFilters? filters)
    {
        var query = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (filters is null) return query;
        if (filters.Limit is { } limit)
        {
            if (limit is < 1 or > MaxPage) throw Fail($"limit must be an integer from 1 to {MaxPage}.");
            query["limit"] = limit;
        }
        if (Text(filters.Cursor, "cursor", max: MaxCursor) is { } cursor) query["cursor"] = cursor;
        if (!string.IsNullOrEmpty(filters.Status)) query["status"] = OneOf(filters.Status, "status", IdentityAgentValues.MandateStatuses);
        return query;
    }

    /// <summary>Body of <c>agentMandates.revoke</c>: <c>{ reason? }</c>; no reason is sent as <c>{}</c>.</summary>
    internal static JsonObject Revoke(string? reason)
    {
        var body = new JsonObject();
        if (Text(reason, "reason", max: MaxReason) is { } text) body["reason"] = text;
        return body;
    }

    /// <summary>
    /// The agent routes can answer HTTP 200 with <c>success: false</c> (a mandate that is not found: code
    /// <c>identity.agent_mandate.not_found</c>, <c>meta.statusCode</c> 404). That is raised as a <see cref="LunixiApiException"/>
    /// with the status from <c>meta.statusCode</c> (0 when absent) and the code kept, instead of returning an empty value.
    /// </summary>
    internal static void RejectFailure(LunixiResponse response)
    {
        var envelope = response.Envelope;
        if (envelope.ValueKind != JsonValueKind.Object || !envelope.TryGetProperty("success", out var success) ||
            success.ValueKind != JsonValueKind.False) return;
        var status = envelope.TryGetProperty("meta", out var meta) && meta.ValueKind == JsonValueKind.Object &&
            meta.TryGetProperty("statusCode", out var code) && code.ValueKind == JsonValueKind.Number && code.TryGetInt32(out var value)
            ? value : 0;
        throw new LunixiApiException(status, LunixiClient.Property(envelope, "code"), response.RequestId, envelope);
    }

    internal static JsonElement DataOrThrow(LunixiResponse response)
    {
        RejectFailure(response);
        return response.Data;
    }
}
