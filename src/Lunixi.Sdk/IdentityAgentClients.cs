using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// Agent verification without a browser — <c>POST /api/v1/identity/agents/verify</c>, <c>lunixi.Identity.Agents</c>. Call it
/// from your server with your API key.
/// <para>
/// The answer is evidence (<c>verificationId</c>, <c>snapshotId</c>, <c>surface</c>, <c>agent</c>, <c>mandateConsumption</c>,
/// <c>proof</c>, <c>computedAt</c>, <c>expiresAt</c>, <c>replayed</c>; with <c>Reserve</c> also <c>mandateReservation</c>:
/// <c>requested</c>, <c>performed</c>, <c>skippedReason</c>, <c>outcome</c>, <c>reservationId</c>, <c>expiresAt</c>,
/// <c>reservationStatus</c>, <c>replayed</c>, <c>status</c>, <c>availableTotal</c>; with <c>Action</c> also <c>action</c>), not
/// an allow / deny decision, and it does not start a
/// payment: your own rule decides. An agent that could not be verified is an answer (<c>agent.classification</c>
/// <c>verification_failed</c> or <c>none</c>), not an exception. The signed evidence (<c>proof.token</c>) is returned only
/// for an asymmetric signature (<c>proof.verifiable</c> true).
/// </para>
/// <para>
/// The answer also carries <c>bodyBound</c>: true when the verified signature covers <c>content-digest</c> and that header matches
/// the <c>BodyDigest</c> you computed over the body you received (then <c>bodyDigestAlgorithm</c> names the algorithm compared).
/// When you chose an agent policy in the panel it carries <c>recommendation</c> (<c>decision</c> <c>allow</c>, <c>deny</c> or
/// <c>require_confirmation</c>, <c>reasonCodes</c>, <c>policy</c>, <c>policyVersion</c>; with <c>observe</c> also
/// <c>wouldDecide</c> and <c>wouldDecideReasonCodes</c>). The recommendation is advice about the agent's call: it never starts or
/// stops a payment, is not a fraud decision, and Lunixi does not act on it (a hold made by the call stays held until you release
/// it); your own rule still decides. When a debit or hold is attempted (<c>Consume</c> / <c>Reserve</c>),
/// <c>agent.mandate.userConfirmed</c> is true when the mandate itself was confirmed with a passkey when it was created
/// (<c>mandateUserConfirmed</c> of the debit / hold); that is not a confirmation of this use. Answers may carry fields added later:
/// keep what you do not know.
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

    /// <summary>
    /// Confirms a hold made by <see cref="VerifyAsync"/> with <c>Reserve = true</c> once your tool succeeded
    /// (<c>POST /api/v1/identity/agents/reservations/{reservationId}/commit</c>). The amount and the arguments digest must be the
    /// ones the hold was made with.
    /// <para>
    /// The answer is <c>mandateId</c>, <c>reservationId</c>, <c>outcome</c> (<c>committed</c>, or why not:
    /// <c>reservation_expired</c>, <c>reservation_released</c>, <c>amount_mismatch</c>, <c>arguments_mismatch</c>,
    /// <c>confirmation_required</c>, <c>confirmation_invalid</c>), <c>applied</c>, <c>replayed</c>, <c>reservationStatus</c>,
    /// <c>status</c>, <c>consumedTotal</c>, <c>consumedCount</c>, <c>availableTotal</c>, <c>userConfirmed</c> (always present: a
    /// verified confirmation is recorded on the hold), and when they apply <c>confirmationRequired</c> and <c>confirmationReason</c>
    /// (<see cref="IdentityAgentValues.ConfirmationReasonCodes"/>).
    /// With <c>confirmation_required</c> or <c>confirmation_invalid</c> the hold stays open: get a new challenge and commit again.
    /// A reservation that is not found throws <see cref="LunixiApiException"/> with <see cref="LunixiApiException.StatusCode"/> 404
    /// and code <see cref="IdentityAgentErrorCodes.ReservationNotFound"/>.
    /// </para>
    /// </summary>
    public async Task<JsonElement> CommitReservationAsync(string reservationId, IdentityAgentReservationCommitRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("reservationId", IdentityAgentBodies.ReservationId(reservationId)));
        var body = IdentityAgentBodies.Commit(request);
        var response = await invoker.SendAsync("commitAgentReservation", ids, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Records the user's passkey confirmation of an open hold before your tool runs
    /// (<c>POST /api/v1/identity/agents/reservations/{reservationId}/confirm</c>). Lunixi verifies the assertion and keeps it on the
    /// hold; the hold stays <c>reserved</c>, keeps its expiry and can still be released. A later <see cref="CommitReservationAsync"/>
    /// then needs no assertion. Get the challenge with <see cref="CreateReservationConfirmationChallengeAsync"/> first.
    /// <para>
    /// Same answer shape as <see cref="CommitReservationAsync"/>; <c>outcome</c> is <c>confirmed</c>, or why not:
    /// <c>confirmation_invalid</c> (with <c>confirmationReason</c>), <c>reservation_expired</c>, <c>reservation_committed</c>,
    /// <c>reservation_released</c>. A hold that is already confirmed answers <c>confirmed</c> with <c>applied</c> false. A reservation
    /// that is not found throws <see cref="LunixiApiException"/> with 404 and <see cref="IdentityAgentErrorCodes.ReservationNotFound"/>.
    /// </para>
    /// </summary>
    public async Task<JsonElement> ConfirmReservationAsync(string reservationId, IdentityAgentReservationConfirmRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("reservationId", IdentityAgentBodies.ReservationId(reservationId)));
        var body = IdentityAgentBodies.Confirm(request);
        var response = await invoker.SendAsync("confirmAgentReservation", ids, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Gives a hold back when your tool failed or your own rule refused
    /// (<c>POST /api/v1/identity/agents/reservations/{reservationId}/release</c>). A committed hold is never reversed
    /// (<c>outcome</c> <c>reservation_committed</c>, <c>applied</c> false); an expired one was already given back
    /// (<c>reservation_expired</c>). Same answer shape and not-found error as <see cref="CommitReservationAsync"/>.
    /// </summary>
    public async Task<JsonElement> ReleaseReservationAsync(string reservationId, IdentityAgentReservationReleaseRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("reservationId", IdentityAgentBodies.ReservationId(reservationId)));
        var body = IdentityAgentBodies.Release(request);
        var response = await invoker.SendAsync("releaseAgentReservation", ids, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// A single-use challenge (5 minutes, never past the hold's expiry) for the user's confirmation of an open hold
    /// (<c>POST /api/v1/identity/agents/reservations/{reservationId}/confirmation-challenge</c>). Run the passkey prompt on your page
    /// with <c>challenge</c> (base64url, used as is), then send the assertion as
    /// <see cref="IdentityAgentReservationCommitRequest.Confirmation"/>. The answer is <c>challengeId</c>, <c>challenge</c>,
    /// <c>purpose</c> (<c>reservation_commit</c>), <c>expiresAt</c>. A reservation that is not found throws
    /// <see cref="LunixiApiException"/> with 404 and <see cref="IdentityAgentErrorCodes.ReservationNotFound"/>; one that is no longer
    /// open, 409 <see cref="IdentityAgentErrorCodes.ReservationNotOpen"/>.
    /// </summary>
    public async Task<JsonElement> CreateReservationConfirmationChallengeAsync(string reservationId,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("reservationId", IdentityAgentBodies.ReservationId(reservationId)));
        var response = await invoker.SendAsync("createAgentReservationConfirmationChallenge", ids, null, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// The durable record of every agent verification, newest first (keyset). Send <see cref="LunixiPage.NextCursor"/> back
    /// unchanged as <see cref="IdentityAgentVerificationListFilters.Cursor"/>. A record carries <c>verificationId</c>,
    /// <c>snapshotId</c>, <c>surface</c>, <c>createdAt</c>, <c>computedAt</c>, <c>classification</c>, <c>declaredBy</c>,
    /// <c>verificationOutcome</c>, <c>verificationPath</c>, <c>agent</c>, <c>reasonCodes</c>, <c>proofPresent</c>,
    /// <c>signatureVerified</c>, <c>replayProtected</c>, <c>bodyBound</c>, <c>bodyDigestAlgorithm</c>, <c>toolName</c>,
    /// <c>productContext</c>, <c>action</c>, <c>argumentsDigest</c>, <c>amount</c>, <c>currency</c>, <c>mandate</c>,
    /// <c>consumption</c>, <c>reservation</c>, <c>recommendation</c> (null without a policy) and <c>subjectErased</c>. No signature,
    /// customer reference or body is kept.
    /// </summary>
    public async Task<LunixiPage> ListVerificationsAsync(IdentityAgentVerificationListFilters? filters = null,
        CancellationToken cancellationToken = default)
    {
        var query = IdentityAgentBodies.VerificationListQuery(filters);
        var response = await invoker.SendAsync("listAgentVerifications", null, null, query, null, cancellationToken).ConfigureAwait(false);
        IdentityAgentBodies.RejectFailure(response);
        return new LunixiPage(response);
    }

    /// <summary>
    /// One verification record (see <see cref="ListVerificationsAsync"/>). <paramref name="verificationId"/>: <c>verificationId</c>
    /// of a verify answer (<c>agv_</c> and 32 lowercase hex). A record that is not found throws <see cref="LunixiApiException"/>
    /// with 404 and <see cref="IdentityAgentErrorCodes.VerificationNotFound"/>.
    /// </summary>
    public async Task<JsonElement> GetVerificationAsync(string verificationId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("verificationId", IdentityAgentBodies.VerificationId(verificationId)));
        var response = await invoker.SendAsync("getAgentVerification", ids, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// The agent policy chosen in the panel and its recent changes: <c>policy</c> (<c>preset</c>, <c>version</c>, <c>changedBy</c>,
    /// <c>changedAt</c>; null when none was chosen, and verify answers then carry no recommendation) and <c>history</c>, newest
    /// first. Read only: the policy is changed in the panel.
    /// </summary>
    public async Task<JsonElement> GetPolicyAsync(CancellationToken cancellationToken = default)
    {
        var response = await invoker.SendAsync("getAgentPolicy", null, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// The <c>Content-Digest</c> (RFC 9530) of a request body, for <see cref="IdentityAgentHttpSignature.BodyDigest"/>:
    /// <c>sha-256=:</c>, the standard base64 (with padding) of the SHA-256 of the bytes, then <c>:</c>. Hash the bytes exactly as
    /// they arrived.
    /// </summary>
    public static string ContentDigest(byte[] body) => IdentityAgentBodies.ContentDigest(body);

    /// <summary><see cref="ContentDigest(byte[])"/> of the UTF-8 bytes of <paramref name="body"/>.</summary>
    public static string ContentDigest(string body) => IdentityAgentBodies.ContentDigest(body);

    /// <summary>
    /// The digest of a tool call's arguments for <see cref="IdentityAgentVerifyRequest.ArgumentsDigest"/> and
    /// <see cref="IdentityAgentReservationCommitRequest.ArgumentsDigest"/>: <c>"sha256:"</c> and the lowercase hex SHA-256 of the
    /// canonical JSON (RFC 8785, integers only) of <paramref name="value"/>. Object members are sorted by key, so the order you
    /// build them in does not matter.
    /// <para>
    /// <paramref name="value"/>: a <see cref="JsonElement"/> or <see cref="JsonNode"/>, a dictionary with string keys, a list or
    /// array, a string, a bool, null, or an integer from -9007199254740991 to 9007199254740991. A fraction, a number outside that
    /// range, NaN / infinity or another type throws <see cref="LunixiConfigurationException"/>: pass amounts and decimals as
    /// strings.
    /// </para>
    /// </summary>
    public static string ArgumentsDigest(object? value) => IdentityAgentArgumentsDigest.Digest(value);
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
/// <para>
/// A mandate created with <c>Actions</c>, <c>Tools</c>, <c>Audience</c>, <c>Velocity</c> or <c>ConfirmationAbove</c> returns them,
/// with references as keyed hashes (<c>limits.dataScope.accountHashes</c>, <c>limits.allowList.recipientHashes</c>,
/// <c>instrumentHashes</c>, <c>institutionHashes</c>), the <c>actionCatalogVersion</c> it was created with and, once used,
/// <c>actionUsage</c> per action code (<c>consumedTotal</c>, <c>consumedCount</c>). A mandate without them is returned as before.
/// </para>
/// <para>
/// Every mandate carries <c>userConfirmation</c> (<c>method</c> <c>none</c> or <c>passkey</c>, <c>confirmed</c>, and when confirmed
/// <c>confirmedAt</c> and <c>credentialIdHash</c>). After the customer's data is erased, <c>subject.hash</c> is null,
/// <c>subjectErasedAt</c> is set and the mandate is revoked. A mandate limited to one agent actor (<c>agent.actorId</c>) refuses a
/// call that does not present that actor (<c>agent_mismatch</c>).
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

    /// <summary>
    /// A single-use challenge (5 minutes) for the user's confirmation of the mandate you are about to create
    /// (<c>POST /api/v1/identity/agent-mandates/confirmation-challenges</c>). Send the exact request you will create the mandate
    /// with; the confirmation is bound to it (<see cref="IdentityAgentMandateCreateRequest.Confirmation"/> is not sent here). Run the
    /// passkey prompt on your page with <c>challenge</c> (base64url, used as is), then call <see cref="CreateAsync"/> with the same
    /// request and <c>Confirmation</c>. An assertion that does not verify makes <see cref="CreateAsync"/> fail with 400
    /// <see cref="IdentityAgentErrorCodes.MandateConfirmationInvalid"/> (<c>details.reason</c> one of
    /// <see cref="IdentityAgentValues.ConfirmationReasonCodes"/>). The answer is <c>challengeId</c>, <c>challenge</c>, <c>purpose</c>
    /// (<c>mandate_create</c>), <c>expiresAt</c>.
    /// </summary>
    public async Task<JsonElement> CreateConfirmationChallengeAsync(IdentityAgentMandateCreateRequest request,
        CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.MandateChallenge(request);
        var response = await invoker.SendAsync("createAgentMandateConfirmationChallenge", null, body, null, null, cancellationToken)
            .ConfigureAwait(false);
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

    /// <summary>
    /// The holds of a mandate, newest first (keyset): <c>id</c>, <c>status</c> (<see cref="IdentityAgentValues.ReservationStatuses"/>;
    /// an open hold past its expiry reads <c>expired</c>), <c>releaseReason</c>, <c>action</c>, <c>toolName</c>, <c>amount</c>,
    /// <c>currency</c>, <c>confirmationRequired</c>, <c>userConfirmed</c>, <c>createdAt</c>, <c>expiresAt</c>, <c>committedAt</c>,
    /// <c>releasedAt</c>. A mandate that is not found throws with 404 and <see cref="IdentityAgentErrorCodes.MandateNotFound"/>.
    /// </summary>
    public async Task<LunixiPage> ListReservationsAsync(string mandateId, IdentityAgentReservationListFilters? filters = null,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("mandateId", IdentityAgentBodies.MandateId(mandateId)));
        var query = IdentityAgentBodies.ReservationListQuery(filters);
        var response = await invoker.SendAsync("listAgentMandateReservations", ids, null, query, null, cancellationToken)
            .ConfigureAwait(false);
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
/// User confirmation keys — <c>/api/v1/identity/agent-confirmation-keys</c>, <c>lunixi.Identity.AgentConfirmationKeys</c>. Call it
/// from your server with your API key.
/// <para>
/// The user creates a passkey on your domain (the registration ceremony runs on your page); you register its public key here.
/// Afterwards the user's confirmation of an agent mandate (<see cref="IdentityAgentMandatesClient.CreateConfirmationChallengeAsync"/>)
/// or of a held amount (<see cref="IdentityAgentsClient.CreateReservationConfirmationChallengeAsync"/>) is verified against it. A key
/// is returned as <c>id</c>, <c>status</c>, <c>subject</c> (<c>type</c>, <c>hash</c>), <c>credentialIdHash</c>, <c>algorithm</c>,
/// <c>rpId</c>, <c>createdBy</c>, <c>createdAt</c>, <c>lastUsedAt</c>, <c>revokedAt</c>; neither the public key nor the raw
/// credential id is returned. After the customer's data is erased, <c>subject.hash</c> and <c>credentialIdHash</c> are null and the
/// key is revoked.
/// </para>
/// </summary>
public sealed class IdentityAgentConfirmationKeysClient
{
    private readonly RouteTableInvoker invoker;
    internal IdentityAgentConfirmationKeysClient(RouteTableInvoker invoker) => this.invoker = invoker;

    /// <summary>
    /// Registers a passkey's public key. The gateway answers 400 <see cref="IdentityAgentErrorCodes.ConfirmationKeyRpIdNotRegistered"/>
    /// when <c>rpId</c> is not one of your registered domains and 409 <see cref="IdentityAgentErrorCodes.ConfirmationKeyAlreadyRegistered"/>
    /// when the credential is already an active key.
    /// </summary>
    public async Task<JsonElement> RegisterAsync(IdentityAgentConfirmationKeyRegisterRequest request,
        CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.ConfirmationKey(request);
        var response = await invoker.SendAsync("registerAgentConfirmationKey", null, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// One page of a customer's keys, newest first (keyset). Send <see cref="LunixiPage.NextCursor"/> back unchanged as
    /// <see cref="IdentityAgentConfirmationKeyListRequest.Cursor"/>.
    /// </summary>
    public async Task<LunixiPage> ListAsync(IdentityAgentConfirmationKeyListRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.ConfirmationKeyQuery(request);
        var response = await invoker.SendAsync("listAgentConfirmationKeys", null, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        IdentityAgentBodies.RejectFailure(response);
        return new LunixiPage(response);
    }

    /// <summary>
    /// Revokes a key; revoking a revoked key returns it unchanged. A revoked key verifies nothing. A key that does not exist or
    /// belongs to another merchant throws <see cref="LunixiApiException"/> with 404 and
    /// <see cref="IdentityAgentErrorCodes.ConfirmationKeyNotFound"/>.
    /// </summary>
    public async Task<JsonElement> RevokeAsync(string keyId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("keyId", IdentityAgentBodies.Uuid(keyId, "keyId")));
        var response = await invoker.SendAsync("revokeAgentConfirmationKey", ids, null, null, null, cancellationToken)
            .ConfigureAwait(false);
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
    private const int MinReserveTtl = 10;
    private const int MaxReserveTtl = 900;
    private const int MaxLookbackDays = 3660;
    private const int MaxActions = 50;
    private const int MaxTools = 50;
    private const int MaxListRefs = 50;
    private const int MaxVelocity = 5;
    private const int MinWindowSeconds = 60;
    private const int MaxWindowSeconds = 2_678_400;
    private const int MaxAudience = 260;
    private const int MaxBodyDigest = 160;
    private const int MaxCredentialId = 1364;
    private const int MaxClientDataJson = 4096;
    private const int MaxAuthenticatorData = 2048;
    private const int MaxAssertionSignature = 1024;
    private const int MaxJwkMember = 700;
    private const int MaxJwkAlg = 16;
    private const int MaxJwkKid = 128;
    private const int MaxRpId = 253;
    private static readonly string[] JwkKeyTypes = ["EC", "RSA", "OKP"];
    private static readonly string[] JwkCurves = ["P-256", "Ed25519"];
    private static readonly string[] JwkUses = ["sig"];
    // The status filter of a mandate's reservations: rejected holds are not listed.
    private static readonly string[] ReservationFilterStatuses = IdentityAgentValues.ReservationStatuses.Take(4).ToArray();

    private static readonly Regex IdempotencyKey = new(@"\A[A-Za-z0-9._:-]{8,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex ToolName = new(@"\A[A-Za-z0-9._:/-]{1,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex AgentId = new(@"\A[A-Za-z0-9._:/@-]{1,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Method = new(@"\A[A-Za-z]{1,16}\z", RegexOptions.CultureInvariant);
    private static readonly Regex CurrencyCode = new(@"\A[A-Z]{3}\z", RegexOptions.CultureInvariant);
    // No leading or trailing whitespace (identity REF pattern); the length is checked separately.
    private static readonly Regex Reference = new(@"\A(?:\S.*\S|\S)\z", RegexOptions.CultureInvariant);
    private static readonly Regex ActionCode = new(@"\A(?:[a-z][a-z0-9_]{0,31}\.[a-z][a-z0-9_]{0,63}|custom:[a-z0-9][a-z0-9._-]{0,63})\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex Digest = new(@"\Asha256:[0-9a-f]{64}\z", RegexOptions.CultureInvariant);
    private static readonly Regex BodyDigestPattern = new(@"\A(?:sha-256|sha-512)=:[A-Za-z0-9+/]+={0,2}:\z", RegexOptions.CultureInvariant);
    private static readonly Regex Base64Url = new(@"\A[A-Za-z0-9_-]+\z", RegexOptions.CultureInvariant);
    private static readonly Regex VerificationIdPattern = new(@"\Aagv_[0-9a-f]{32}\z", RegexOptions.CultureInvariant);
    private static readonly Regex NonNegativeMinor = new(@"\A(?:0|[1-9][0-9]*)\z", RegexOptions.CultureInvariant);
    private static readonly Regex UuidPattern = new(@"\A[0-9a-f]{8}-[0-9a-f]{4}-[1-8][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}\z",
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

    /// <summary>A non-negative canonical minor-unit string (<c>"0"</c> allowed) within the signed 64-bit range.</summary>
    private static string NonNegative(string? value, string field)
    {
        if (value is null || !NonNegativeMinor.IsMatch(value) ||
            BigInteger.Parse(value, System.Globalization.CultureInfo.InvariantCulture) > long.MaxValue)
            throw Fail($"{field} must be a non-negative canonical string in minor units.");
        return value;
    }

    private static int Within(int value, string field, int min, int max)
    {
        if (value < min || value > max) throw Fail($"{field} must be an integer from {min} to {max}.");
        return value;
    }

    private static void Bounded(int count, string field, int max)
    {
        if (count < 1 || count > max) throw Fail($"{field} must be a list of 1 to {max} entries.");
    }

    private static BigInteger Exact(string minor) => BigInteger.Parse(minor, System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A UUID path or filter value (trimmed).</summary>
    internal static string Uuid(string? value, string field)
    {
        var id = value?.Trim();
        if (id is null || !UuidPattern.IsMatch(id)) throw Fail($"{field} must be a UUID.");
        return id;
    }

    /// <summary>A reservation id: the UUID of <c>mandateReservation.reservationId</c> (trimmed).</summary>
    internal static string ReservationId(string? value) => Uuid(value, "reservationId");

    /// <summary>A mandate id: the UUID the create call returned (trimmed).</summary>
    internal static string MandateId(string? value) => Uuid(value, "mandateId");

    /// <summary>A verification id: <c>verificationId</c> of a verify answer (<c>agv_</c> and 32 lowercase hex, trimmed).</summary>
    internal static string VerificationId(string? value)
    {
        var id = value?.Trim();
        if (id is null || !VerificationIdPattern.IsMatch(id)) throw Fail("verificationId has an invalid format.");
        return id;
    }

    /// <summary><c>sha-256=:&lt;base64&gt;:</c> over the bytes: the <c>Content-Digest</c> (RFC 9530) of a body, standard base64 with padding.</summary>
    internal static string ContentDigest(byte[]? body)
    {
        if (body is null) throw Fail("body must be a string or bytes.");
        return "sha-256=:" + Convert.ToBase64String(SHA256.HashData(body)) + ":";
    }

    /// <summary><see cref="ContentDigest(byte[])"/> of the UTF-8 bytes of the text.</summary>
    internal static string ContentDigest(string? body)
    {
        if (body is null) throw Fail("body must be a string or bytes.");
        return ContentDigest(Encoding.UTF8.GetBytes(body));
    }

    /// <summary>
    /// <c>confirmation</c>: <c>{ type: "webauthn", challengeId, credentialId, clientDataJSON, authenticatorData, signature }</c>;
    /// shape and sizes only (Lunixi verifies the assertion).
    /// </summary>
    private static JsonObject Confirmation(IdentityAgentConfirmation confirmation, string field) => new()
    {
        ["type"] = "webauthn",
        ["challengeId"] = Uuid(confirmation.ChallengeId, $"{field}.challengeId"),
        ["credentialId"] = Text(confirmation.CredentialId, $"{field}.credentialId", Base64Url, MaxCredentialId, required: true),
        ["clientDataJSON"] = Text(confirmation.ClientDataJSON, $"{field}.clientDataJSON", Base64Url, MaxClientDataJson, required: true),
        ["authenticatorData"] = Text(confirmation.AuthenticatorData, $"{field}.authenticatorData", Base64Url, MaxAuthenticatorData,
            required: true),
        ["signature"] = Text(confirmation.Signature, $"{field}.signature", Base64Url, MaxAssertionSignature, required: true),
    };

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
        if (Text(proof.ContentDigest, "agentProof.httpSignature.contentDigest", max: MaxSignatureHeader) is { } contentDigest)
            body["contentDigest"] = contentDigest;
        if (Text(proof.BodyDigest, "agentProof.httpSignature.bodyDigest", BodyDigestPattern, MaxBodyDigest) is { } bodyDigest)
            body["bodyDigest"] = bodyDigest;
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
        if (Text(context.AccountRef, "context.accountRef", Reference, MaxReference) is { } account) body["accountRef"] = account;
        if (context.LookbackDays is { } lookback) body["lookbackDays"] = Within(lookback, "context.lookbackDays", 0, MaxLookbackDays);
        if (Text(context.InstrumentRef, "context.instrumentRef", Reference, MaxReference) is { } instrument) body["instrumentRef"] = instrument;
        if (Text(context.InstitutionRef, "context.institutionRef", Reference, MaxReference) is { } institution) body["institutionRef"] = institution;
        return body.Count > 0 ? body : null;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/verify</c>: <c>surface</c> and <c>idempotencyKey</c> are required;
    /// <c>mandateId</c> needs <c>amount</c> unless <c>action</c> is given; <c>amount</c> and <c>currency</c> go together;
    /// <c>reserve</c> and <c>consume</c> are exclusive and <c>reserveTtlSeconds</c> needs <c>reserve</c>.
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
        var action = Text(request.Action, "action", ActionCode);
        if (mandateGiven && !amountGiven && action is null) throw Fail("amount is required with mandateId when no action is given.");
        if (amountGiven != !string.IsNullOrEmpty(request.Currency)) throw Fail("amount and currency go together.");
        if (amountGiven)
        {
            body["amount"] = Minor(request.Amount, "amount");
            body["currency"] = Currency(request.Currency, "currency");
        }
        if (Text(request.SubjectRef, "subjectRef", Reference, MaxReference) is { } subjectRef) body["subjectRef"] = subjectRef;
        if (VerifyContext(request.Context) is { } context) body["context"] = context;
        if (request.Reserve == true && request.Consume == true) throw Fail("reserve and consume cannot both be true.");
        if (request.Consume is { } consume) body["consume"] = consume;
        if (request.Reserve is { } reserve) body["reserve"] = reserve;
        if (request.ReserveTtlSeconds is { } ttl)
        {
            if (request.Reserve != true) throw Fail("reserveTtlSeconds is only accepted with Reserve = true.");
            body["reserveTtlSeconds"] = Within(ttl, "reserveTtlSeconds", MinReserveTtl, MaxReserveTtl);
        }
        if (action is not null) body["action"] = action;
        if (Text(request.ArgumentsDigest, "argumentsDigest", Digest) is { } digest) body["argumentsDigest"] = digest;
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agent-mandates</c>. <c>perTransactionMax</c> cannot exceed <c>totalMax</c> (compared
    /// exactly, without floating point).
    /// </summary>
    internal static JsonObject CreateMandate(IdentityAgentMandateCreateRequest? request)
    {
        if (request is null) throw Fail("agentMandates.create request must be an object.");

        var subjectBody = Subject(request.Subject);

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
            ["subject"] = subjectBody,
            ["agent"] = agentBody,
            ["limits"] = limitsBody,
        };
        if (request.Scope is { } scope) body["scope"] = Scope(scope);
        if (request.ValidFrom is { } validFrom) body["validFrom"] = RouteRequest.Instant(validFrom);
        body["validUntil"] = request.ValidUntil is { } validUntil ? RouteRequest.Instant(validUntil) : throw Fail("validUntil is required.");
        if (request.Actions is { } actions) body["actions"] = Actions(actions);
        if (request.Tools is { } tools)
        {
            Bounded(tools.Count, "tools", MaxTools);
            var list = new JsonArray();
            for (var index = 0; index < tools.Count; index++) list.Add(Text(tools[index], $"tools[{index}]", ToolName, required: true));
            body["tools"] = list;
        }
        if (Text(request.Audience, "audience", max: MaxAudience) is { } audience) body["audience"] = audience;
        if (request.Velocity is { } velocity) body["velocity"] = Velocity(velocity);
        if (request.ConfirmationAbove is not null) body["confirmationAbove"] = NonNegative(request.ConfirmationAbove, "confirmationAbove");
        if (request.Confirmation is { } confirmation) body["confirmation"] = Confirmation(confirmation, "confirmation");
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agent-mandates/confirmation-challenges</c>: the create body the confirmation will be bound
    /// to, without <c>confirmation</c>.
    /// </summary>
    internal static JsonObject MandateChallenge(IdentityAgentMandateCreateRequest? request)
    {
        var body = CreateMandate(request);
        body.Remove("confirmation");
        return body;
    }

    private static JsonObject Subject(IdentityAgentMandateSubject? subject)
    {
        if (subject is null) throw Fail("subject must be an object.");
        if (subject.Type != "account") throw Fail("subject.type must be account.");
        return new JsonObject { ["type"] = "account", ["id"] = Text(subject.Id, "subject.id", Reference, MaxReference, required: true) };
    }

    /// <summary>
    /// <c>publicKey</c>: a public JWK with the members of <see cref="IdentityRoutes.AgentConfirmationKeyPublicKeyFields"/> only
    /// (a private member such as <c>d</c> is refused), matching the algorithm: ES256 <c>EC</c> <c>P-256</c> with <c>x</c> and
    /// <c>y</c>, RS256 <c>RSA</c> with <c>n</c> and <c>e</c>, EdDSA <c>OKP</c> <c>Ed25519</c> with <c>x</c>.
    /// </summary>
    private static JsonObject PublicKey(IReadOnlyDictionary<string, string?>? jwk, string algorithm)
    {
        if (jwk is null || jwk.Count == 0) throw Fail("publicKey is required.");
        var body = new JsonObject();
        foreach (var (name, value) in jwk)
        {
            if (!IdentityRoutes.AgentConfirmationKeyPublicKeyFields.Contains(name))
                throw Fail($"publicKey.{name} is not accepted; send the public key members only.");
            if (value is null) continue;
            var field = $"publicKey.{name}";
            string? member = name switch
            {
                "kty" => OneOf(value, field, JwkKeyTypes),
                "crv" => OneOf(value, field, JwkCurves),
                "use" => OneOf(value, field, JwkUses),
                "alg" => Text(value, field, max: MaxJwkAlg),
                "kid" => Text(value, field, max: MaxJwkKid),
                _ => Text(value, field, Base64Url, MaxJwkMember),
            };
            if (member is not null) body[name] = member;
        }
        if (!body.ContainsKey("kty")) throw Fail($"publicKey.kty must be one of {string.Join(", ", JwkKeyTypes)}.");
        var (keyType, curve, members) = algorithm switch
        {
            "ES256" => ("EC", "P-256", new[] { "x", "y" }),
            "RS256" => ("RSA", (string?)null, new[] { "n", "e" }),
            _ => ("OKP", "Ed25519", new[] { "x" }),
        };
        if ((string?)body["kty"] != keyType || (curve is not null && (string?)body["crv"] != curve))
            throw Fail($"publicKey does not match algorithm {algorithm}.");
        foreach (var member in members)
            if (!body.ContainsKey(member)) throw Fail($"publicKey.{member} is required for {algorithm}.");
        return body;
    }

    /// <summary>Body of <c>POST /api/v1/identity/agent-confirmation-keys</c>.</summary>
    internal static JsonObject ConfirmationKey(IdentityAgentConfirmationKeyRegisterRequest? request)
    {
        if (request is null) throw Fail("agentConfirmationKeys.register request must be an object.");
        var subject = Subject(request.Subject);
        var credentialId = Text(request.CredentialId, "credentialId", Base64Url, MaxCredentialId, required: true);
        var algorithm = OneOf(request.Algorithm, "algorithm", IdentityAgentValues.ConfirmationAlgorithms);
        return new JsonObject
        {
            ["subject"] = subject,
            ["credentialId"] = credentialId,
            ["publicKey"] = PublicKey(request.PublicKey, algorithm),
            ["algorithm"] = algorithm,
            ["rpId"] = Text(request.RpId, "rpId", max: MaxRpId, required: true),
        };
    }

    /// <summary>Body of <c>POST /api/v1/identity/agent-confirmation-keys/query</c>: the subject and the page filters.</summary>
    internal static JsonObject ConfirmationKeyQuery(IdentityAgentConfirmationKeyListRequest? request)
    {
        if (request is null) throw Fail("agentConfirmationKeys.list request must be an object.");
        var body = new JsonObject { ["subject"] = Subject(request.Subject) };
        if (!string.IsNullOrEmpty(request.Status))
            body["status"] = OneOf(request.Status, "status", IdentityAgentValues.ConfirmationKeyStatuses);
        if (PageLimit(request.Limit) is { } limit) body["limit"] = limit;
        if (Text(request.Cursor, "cursor", max: MaxCursor) is { } cursor) body["cursor"] = cursor;
        return body;
    }

    private static int? PageLimit(int? limit)
    {
        if (limit is { } value && value is < 1 or > MaxPage) throw Fail($"limit must be an integer from 1 to {MaxPage}.");
        return limit;
    }

    /// <summary>Filters of <c>agentMandates.listReservations</c>: <c>limit</c> (1-100), <c>cursor</c>, <c>status</c>.</summary>
    internal static IReadOnlyDictionary<string, object?> ReservationListQuery(IdentityAgentReservationListFilters? filters)
    {
        var query = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (filters is null) return query;
        if (PageLimit(filters.Limit) is { } limit) query["limit"] = limit;
        if (Text(filters.Cursor, "cursor", max: MaxCursor) is { } cursor) query["cursor"] = cursor;
        if (!string.IsNullOrEmpty(filters.Status))
            query["status"] = OneOf(filters.Status, "status", ReservationFilterStatuses);
        return query;
    }

    /// <summary>
    /// Filters of <c>agents.listVerifications</c>: <c>limit</c> (1-100), <c>cursor</c>, <c>classification</c>, <c>mandateId</c>,
    /// <c>action</c>, <c>recommendation</c>, <c>createdFrom</c>, <c>createdTo</c>.
    /// </summary>
    internal static IReadOnlyDictionary<string, object?> VerificationListQuery(IdentityAgentVerificationListFilters? filters)
    {
        var query = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (filters is null) return query;
        if (PageLimit(filters.Limit) is { } limit) query["limit"] = limit;
        if (Text(filters.Cursor, "cursor", max: MaxCursor) is { } cursor) query["cursor"] = cursor;
        if (!string.IsNullOrEmpty(filters.Classification))
            query["classification"] = OneOf(filters.Classification, "classification", IdentityAgentValues.Classifications);
        if (!string.IsNullOrEmpty(filters.MandateId)) query["mandateId"] = Uuid(filters.MandateId, "mandateId");
        if (Text(filters.Action, "action", ActionCode) is { } action) query["action"] = action;
        if (!string.IsNullOrEmpty(filters.Recommendation))
            query["recommendation"] = OneOf(filters.Recommendation, "recommendation", IdentityAgentValues.RecommendationDecisions);
        if (filters.CreatedFrom > filters.CreatedTo) throw Fail("createdFrom cannot be after createdTo.");
        if (filters.CreatedFrom is { } from) query["createdFrom"] = RouteRequest.Instant(from);
        if (filters.CreatedTo is { } to) query["createdTo"] = RouteRequest.Instant(to);
        return query;
    }

    private static JsonArray References(IReadOnlyList<string> values, string field)
    {
        Bounded(values.Count, field, MaxListRefs);
        var list = new JsonArray();
        for (var index = 0; index < values.Count; index++) list.Add(Text(values[index], $"{field}[{index}]", Reference, MaxReference, required: true));
        return list;
    }

    /// <summary>
    /// <c>actions[]</c>: each code once; amount limits as positive canonical strings (<c>perTransactionMax</c> at most
    /// <c>totalMax</c>); a data scope or allow-list is not empty. Whether attributes or a limit form fit a catalog action is
    /// checked by the server.
    /// </summary>
    private static JsonArray Actions(IReadOnlyList<IdentityAgentMandateAction> actions)
    {
        Bounded(actions.Count, "actions", MaxActions);
        var list = new JsonArray();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var index = 0; index < actions.Count; index++)
        {
            var field = $"actions[{index}]";
            var action = actions[index] ?? throw Fail($"{field} must be an object.");
            var code = Text(action.Code, $"{field}.code", ActionCode, required: true)!;
            if (!seen.Add(code)) throw Fail($"{field}.code is listed twice.");
            var rule = new JsonObject { ["code"] = code };
            if (action.Attributes is { } attributes) rule["attributes"] = Attributes(attributes, $"{field}.attributes");
            if (action.Limits is { } limits) rule["limits"] = ActionLimits(limits, $"{field}.limits");
            if (action.RequiresConfirmation is { } confirmation) rule["requiresConfirmation"] = confirmation;
            list.Add(rule);
        }
        return list;
    }

    private static JsonObject Attributes(IdentityAgentActionAttributes attributes, string field)
    {
        var body = new JsonObject();
        if (attributes.Nature is not null) body["nature"] = OneOf(attributes.Nature, $"{field}.nature", IdentityAgentValues.ActionNatures);
        if (attributes.LimitForms is { } forms)
        {
            var allowed = IdentityAgentValues.ActionLimitForms;
            Bounded(forms.Count, $"{field}.limitForms", allowed.Count);
            var list = new JsonArray();
            for (var index = 0; index < forms.Count; index++) list.Add(OneOf(forms[index], $"{field}.limitForms[{index}]", allowed));
            body["limitForms"] = list;
        }
        if (attributes.Risk is not null) body["risk"] = OneOf(attributes.Risk, $"{field}.risk", IdentityAgentValues.ActionRisks);
        if (attributes.Reversible is { } reversible) body["reversible"] = reversible;
        return body;
    }

    private static JsonObject ActionLimits(IdentityAgentActionLimits limits, string field)
    {
        var body = new JsonObject();
        var perTransactionMax = limits.PerTransactionMax is null ? null : Minor(limits.PerTransactionMax, $"{field}.perTransactionMax");
        var totalMax = limits.TotalMax is null ? null : Minor(limits.TotalMax, $"{field}.totalMax");
        if (perTransactionMax is not null && totalMax is not null && Exact(perTransactionMax) > Exact(totalMax))
            throw Fail($"{field}.perTransactionMax cannot exceed {field}.totalMax.");
        if (perTransactionMax is not null) body["perTransactionMax"] = perTransactionMax;
        if (totalMax is not null) body["totalMax"] = totalMax;
        if (limits.MaxCount is { } maxCount) body["maxCount"] = Within(maxCount, $"{field}.maxCount", 1, MaxCount);
        if (limits.DataScope is { } scope)
        {
            var scopeBody = new JsonObject();
            if (scope.AccountRefs is { } accounts) scopeBody["accountRefs"] = References(accounts, $"{field}.dataScope.accountRefs");
            if (scope.LookbackDays is { } lookback)
                scopeBody["lookbackDays"] = Within(lookback, $"{field}.dataScope.lookbackDays", 1, MaxLookbackDays);
            if (scopeBody.Count == 0) throw Fail($"{field}.dataScope needs accountRefs or lookbackDays.");
            body["dataScope"] = scopeBody;
        }
        if (limits.AllowList is { } allow)
        {
            var allowBody = new JsonObject();
            if (allow.RecipientRefs is { } recipients) allowBody["recipientRefs"] = References(recipients, $"{field}.allowList.recipientRefs");
            if (allow.InstrumentRefs is { } instruments) allowBody["instrumentRefs"] = References(instruments, $"{field}.allowList.instrumentRefs");
            if (allow.InstitutionRefs is { } institutions)
                allowBody["institutionRefs"] = References(institutions, $"{field}.allowList.institutionRefs");
            if (allowBody.Count == 0) throw Fail($"{field}.allowList needs recipientRefs, instrumentRefs or institutionRefs.");
            body["allowList"] = allowBody;
        }
        return body;
    }

    /// <summary><c>velocity[]</c>: one rule per window, each with a maximum amount and / or count.</summary>
    private static JsonArray Velocity(IReadOnlyList<IdentityAgentMandateVelocity> rules)
    {
        Bounded(rules.Count, "velocity", MaxVelocity);
        var list = new JsonArray();
        var windows = new HashSet<int>();
        for (var index = 0; index < rules.Count; index++)
        {
            var field = $"velocity[{index}]";
            var rule = rules[index] ?? throw Fail($"{field} must be an object.");
            if (rule.WindowSeconds is not { } window) throw Fail($"{field}.windowSeconds is required.");
            Within(window, $"{field}.windowSeconds", MinWindowSeconds, MaxWindowSeconds);
            if (!windows.Add(window)) throw Fail($"{field}.windowSeconds is listed twice.");
            if (rule.MaxAmount is null && rule.MaxCount is null) throw Fail($"{field} needs maxAmount or maxCount.");
            var entry = new JsonObject { ["windowSeconds"] = window };
            if (rule.MaxAmount is not null) entry["maxAmount"] = Minor(rule.MaxAmount, $"{field}.maxAmount");
            if (rule.MaxCount is { } count) entry["maxCount"] = Within(count, $"{field}.maxCount", 1, MaxCount);
            list.Add(entry);
        }
        return list;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/reservations/{reservationId}/commit</c>: <c>idempotencyKey</c> required;
    /// <c>amount</c> and <c>argumentsDigest</c> as the hold was made.
    /// </summary>
    internal static JsonObject Commit(IdentityAgentReservationCommitRequest? request)
    {
        if (request is null) throw Fail("agents.commitReservation request must be an object.");
        var body = new JsonObject();
        if (!string.IsNullOrEmpty(request.Amount)) body["amount"] = Minor(request.Amount, "amount");
        if (Text(request.ArgumentsDigest, "argumentsDigest", Digest) is { } digest) body["argumentsDigest"] = digest;
        body["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true);
        if (request.Confirmation is { } confirmation) body["confirmation"] = Confirmation(confirmation, "confirmation");
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/reservations/{reservationId}/confirm</c>: <c>{ confirmation, idempotencyKey }</c>,
    /// both required.
    /// </summary>
    internal static JsonObject Confirm(IdentityAgentReservationConfirmRequest? request)
    {
        if (request is null) throw Fail("agents.confirmReservation request must be an object.");
        var confirmation = request.Confirmation ?? throw Fail("confirmation is required.");
        return new JsonObject
        {
            ["confirmation"] = Confirmation(confirmation, "confirmation"),
            ["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true),
        };
    }

    /// <summary>Body of <c>POST /api/v1/identity/agents/reservations/{reservationId}/release</c>: <c>{ idempotencyKey }</c>.</summary>
    internal static JsonObject Release(IdentityAgentReservationReleaseRequest? request)
    {
        if (request is null) throw Fail("agents.releaseReservation request must be an object.");
        return new JsonObject { ["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true) };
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
    /// A mandate or reservation that is not found is answered with HTTP 404 (codes <c>identity.agent_mandate.not_found</c>,
    /// <c>identity.agent_mandate.reservation_not_found</c>), which the transport raises. An envelope with <c>success: false</c> that
    /// still arrives with a 2xx status is raised the same way: a <see cref="LunixiApiException"/> with the status from
    /// <c>meta.statusCode</c> (0 when absent) and the code kept, instead of returning an empty value.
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
