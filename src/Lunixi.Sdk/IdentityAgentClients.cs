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
    /// <c>Currency</c>, <c>Action</c>, <c>RecipientRef</c> and <c>AgentKeyId</c> are compared with the hold only when given
    /// (<c>currency_mismatch</c>, <c>action_mismatch</c>, <c>recipient_mismatch</c>, <c>agent_key_mismatch</c>; the hold stays open).
    /// A committed hold gets a transaction receipt (<see cref="GetReservationReceiptAsync"/>).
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
    /// then needs no assertion. Get the challenge with <see cref="CreateReservationConfirmationChallengeAsync(string, IdentityAgentReservationChallengeRequest, CancellationToken)"/> first.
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
    /// <see cref="CreateReservationConfirmationChallengeAsync(string, IdentityAgentReservationChallengeRequest, CancellationToken)"/>
    /// without a recipient: the statement then has no <c>recipient</c>.
    /// </summary>
    public Task<JsonElement> CreateReservationConfirmationChallengeAsync(string reservationId, CancellationToken cancellationToken = default)
        => CreateReservationConfirmationChallengeAsync(reservationId, null, cancellationToken);

    /// <summary>
    /// A single-use challenge (5 minutes, never past the hold's expiry) for the user's confirmation of an open hold
    /// (<c>POST /api/v1/identity/agents/reservations/{reservationId}/confirmation-challenge</c>). The challenge is derived from the
    /// transaction: check the answer with <see cref="VerifyConfirmationChallenge"/>, show <c>statement</c> to the user exactly as
    /// returned, and only then run the passkey prompt on your page with <c>challenge</c> (base64url, used as is). Send the assertion
    /// to <see cref="ConfirmReservationAsync"/> or as <see cref="IdentityAgentReservationCommitRequest.Confirmation"/>.
    /// <para>
    /// The answer is <c>challengeId</c>, <c>challenge</c>, <c>purpose</c> (<c>reservation_commit</c>), <c>expiresAt</c>,
    /// <c>serverNonce</c> (32 bytes, base64url), <c>contextDigest</c> (lowercase hex SHA-256 of the canonical JSON of <c>context</c>),
    /// <c>context</c> (<c>typ</c>, <c>v</c>, <c>mandateId</c>, <c>reservationId</c>, <c>action</c>, <c>amount</c>, <c>currency</c>,
    /// <c>recipientHash</c> when the hold has a recipient, <c>argumentsDigest</c>, <c>agentIssuerId</c>, <c>agentKeyId</c>,
    /// <c>expiresAt</c>) and <c>statement</c> (<c>action</c>, <c>amount</c>, <c>currency</c>, <c>recipient</c> when you sent one,
    /// <c>agentPublisher</c>). A reservation that is not found throws <see cref="LunixiApiException"/> with 404 and
    /// <see cref="IdentityAgentErrorCodes.ReservationNotFound"/>; one that is no longer open, 409
    /// <see cref="IdentityAgentErrorCodes.ReservationNotOpen"/>.
    /// </para>
    /// </summary>
    public async Task<JsonElement> CreateReservationConfirmationChallengeAsync(string reservationId,
        IdentityAgentReservationChallengeRequest? request, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("reservationId", IdentityAgentBodies.ReservationId(reservationId)));
        var body = IdentityAgentBodies.ReservationChallenge(request);
        var response = await invoker.SendAsync("createAgentReservationConfirmationChallenge", ids, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// The transaction receipt of a committed hold (<c>GET /api/v1/identity/agents/reservations/{reservationId}/receipt</c>):
    /// <c>reservationId</c>, <c>mandateId</c>, <c>receipt</c> (the agent verification with <c>verificationId</c>, <c>bodyBound</c> and
    /// the signature digest; the hold; the user's confirmation with the credential hash, challenge, context and statement digests; the
    /// commit time; null after the customer's data was erased), <c>receiptDigest</c> (SHA-256 of the canonical JSON of
    /// <c>receipt</c>), <c>signingAlg</c>, <c>verifiable</c>, <c>receiptJws</c> and <c>signingKid</c> (only when <c>verifiable</c>),
    /// <c>createdAt</c> and <c>subjectErasedAt</c> (only after an erasure). A reservation that is not found throws
    /// <see cref="LunixiApiException"/> with 404 and <see cref="IdentityAgentErrorCodes.ReservationNotFound"/>; one without a receipt
    /// (not committed), 404 <see cref="IdentityAgentErrorCodes.ReceiptNotFound"/>.
    /// </summary>
    public async Task<JsonElement> GetReservationReceiptAsync(string reservationId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("reservationId", IdentityAgentBodies.ReservationId(reservationId)));
        var response = await invoker.SendAsync("getAgentReservationReceipt", ids, null, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Whether a reservation challenge (the answer of <see cref="CreateReservationConfirmationChallengeAsync(string, CancellationToken)"/>)
    /// is consistent: <c>challenge</c> is <c>base64url(SHA-256(serverNonce bytes ‖ contextDigest bytes))</c> of the digest of
    /// <c>context</c>, and <c>contextDigest</c>, when present, is that digest (the lowercase hex SHA-256 of the canonical JSON of
    /// <c>context</c>); both compared in constant time. Anything malformed, a context whose <c>typ</c> is not
    /// <c>agent_confirmation_context</c>, whose <c>v</c> is not 1 or with a member other than <c>v</c> that is not a string or null,
    /// or an answer without <c>serverNonce</c> / <c>context</c> (a challenge that is not derived) answers false; an answer that is not
    /// a JSON object throws <see cref="LunixiConfigurationException"/>. It does not check that the context is the transaction you
    /// expect: compare <c>context</c> with your own record before showing the statement. No request is sent.
    /// </summary>
    public static bool VerifyConfirmationChallenge(JsonElement answer) => IdentityAgentConfirmationChallenge.Verify(answer);

    /// <summary>
    /// <c>contextDigest</c> of a confirmation context: the lowercase hex SHA-256 of its canonical JSON. A value that is not a JSON
    /// object, or that canonical JSON cannot encode, throws <see cref="LunixiConfigurationException"/>.
    /// </summary>
    public static string ConfirmationContextDigest(JsonElement context) => IdentityAgentConfirmationChallenge.ContextDigest(context);

    /// <summary>
    /// The <c>challenge</c> derived from a server nonce (base64url of 32 bytes) and a context digest (64 lowercase hex):
    /// <c>base64url(SHA-256(serverNonce bytes ‖ contextDigest bytes))</c> without padding. A malformed input throws
    /// <see cref="LunixiConfigurationException"/> (the message never carries it).
    /// </summary>
    public static string DeriveConfirmationChallenge(string serverNonce, string contextDigest) =>
        IdentityAgentConfirmationChallenge.Derive(serverNonce, contextDigest);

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
    /// The agent emergency stop (<c>GET /api/v1/identity/agents/policy/emergency-stop</c>): <c>suspended</c>, <c>version</c>,
    /// <c>changedBy</c>, <c>changedAt</c>, <c>reason</c> (of the last change; null when never changed) and <c>history</c> (recent
    /// changes, newest first).
    /// </summary>
    public async Task<JsonElement> GetEmergencyStopAsync(CancellationToken cancellationToken = default)
    {
        var response = await invoker.SendAsync("getAgentEmergencyStop", null, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Turns the agent emergency stop on or off (<c>PUT /api/v1/identity/agents/policy/emergency-stop</c>). While it is on, no agent
    /// debit, hold, confirmation, commit, session opening or session refresh happens (reason <c>agent_operations_suspended</c>);
    /// <see cref="VerifyAsync"/> still returns evidence and, with an agent policy, recommends <c>deny</c>. Ending sessions, revoking
    /// mandates and releasing holds keep working. A reason is required when turning it on. Setting the current state again changes
    /// nothing (<c>changed</c> false). The answer is <c>changed</c> and the stop as <see cref="GetEmergencyStopAsync"/> returns it.
    /// </summary>
    public async Task<JsonElement> SetEmergencyStopAsync(IdentityAgentEmergencyStopRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.EmergencyStop(request);
        var response = await invoker.SendAsync("setAgentEmergencyStop", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Facts about one agent publisher registered for your account (<c>GET /api/v1/identity/agents/issuers/{issuerId}/history</c>;
    /// the issuer id is percent-encoded): <c>issuerId</c>, <c>keyId</c>, <c>firstSeenAt</c>, <c>lastSeenAt</c>, <c>last24h</c> and
    /// <c>last30d</c> (<c>verifications</c>, <c>failedProofs</c>), <c>windowCapped</c>, <c>mandateRefusals</c> and <c>sessionsEnded</c>
    /// (counts by reason per window), <c>invalidConfirmations</c>, <c>computedAt</c>. Facts, not a score. <paramref name="keyId"/>
    /// limits them to one signing key. A publisher that is not registered throws <see cref="LunixiApiException"/> with 404 and
    /// <see cref="IdentityAgentErrorCodes.HistoryIssuerNotFound"/>.
    /// </summary>
    public async Task<JsonElement> GetIssuerHistoryAsync(string issuerId, string? keyId = null, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("issuerId", IdentityAgentBodies.IssuerId(issuerId)));
        var query = IdentityAgentBodies.IssuerHistoryQuery(keyId);
        var response = await invoker.SendAsync("getAgentIssuerHistory", ids, null, query, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Your agent endpoint domains (<c>GET /api/v1/identity/agents/endpoint-domains</c>): <c>items</c> (<c>id</c>, <c>domain</c>,
    /// <c>createdBy</c>, <c>createdAt</c>) and <c>maxItems</c>. A verify signature whose <c>@authority</c> is one of them, or one of
    /// the origins of your identity publishable keys, is accepted. Passkey origins are not affected.
    /// </summary>
    public async Task<JsonElement> ListEndpointDomainsAsync(CancellationToken cancellationToken = default)
    {
        var response = await invoker.SendAsync("listAgentEndpointDomains", null, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Adds an agent endpoint domain (<c>POST /api/v1/identity/agents/endpoint-domains</c>). A domain the server would refuse throws
    /// <see cref="LunixiConfigurationException"/> before sending. Adding a registered domain again changes nothing (<c>added</c>
    /// false). At most <see cref="IdentityAgentValues.EndpointDomainMax"/> per account; one more throws with 409 and
    /// <see cref="IdentityAgentErrorCodes.EndpointDomainLimitReached"/>. The answer is <c>added</c> and <c>domain</c>.
    /// </summary>
    public async Task<JsonElement> AddEndpointDomainAsync(IdentityAgentEndpointDomainRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.EndpointDomain(request);
        var response = await invoker.SendAsync("addAgentEndpointDomain", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Removes an agent endpoint domain by its <c>id</c> (<c>DELETE /api/v1/identity/agents/endpoint-domains/{domainId}</c>); it
    /// takes effect for the next verification. The answer is <c>removed</c> and <c>domain</c>. Not found throws with 404 and
    /// <see cref="IdentityAgentErrorCodes.EndpointDomainNotFound"/>.
    /// </summary>
    public async Task<JsonElement> RemoveEndpointDomainAsync(string domainId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("domainId", IdentityAgentBodies.Uuid(domainId, "domainId")));
        var response = await invoker.SendAsync("removeAgentEndpointDomain", ids, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// The shared agent publisher directory curated by Lunixi (<c>GET /api/v1/identity/agents/publisher-directory</c>): <c>items</c>
    /// (<c>directoryId</c>, <c>displayName</c>, <c>issuerId</c>, <c>signatureAgent</c>, <c>keyDirectoryUrl</c>, <c>status</c>,
    /// <c>enabled</c>, <c>issuerStatus</c>, <c>updatedAt</c>). A suspended entry makes the publisher inactive for every account
    /// that enabled it.
    /// </summary>
    public async Task<JsonElement> ListPublisherDirectoryAsync(CancellationToken cancellationToken = default)
    {
        var response = await invoker.SendAsync("listAgentPublisherDirectory", null, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Registers a directory publisher for your account without manual setup
    /// (<c>POST /api/v1/identity/agents/publisher-directory/{directoryId}/enable</c>); idempotent (<c>changed</c> false when already
    /// enabled). The answer is <c>changed</c> and <c>entry</c>. Unknown: 404 <see cref="IdentityAgentErrorCodes.PublisherDirectoryNotFound"/>;
    /// suspended: 409 <see cref="IdentityAgentErrorCodes.PublisherDirectoryEntrySuspended"/>; registered by hand: 409
    /// <see cref="IdentityAgentErrorCodes.PublisherDirectoryIssuerConflict"/>.
    /// </summary>
    public async Task<JsonElement> EnablePublisherDirectoryEntryAsync(string directoryId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("directoryId", IdentityAgentBodies.DirectoryId(directoryId)));
        var response = await invoker.SendAsync("enableAgentPublisherDirectoryEntry", ids, null, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Makes a directory publisher inactive for your account (<c>DELETE /api/v1/identity/agents/publisher-directory/{directoryId}</c>).
    /// The answer is <c>changed</c> and <c>directoryId</c>. An entry that is not enabled for your account throws with 404 and
    /// <see cref="IdentityAgentErrorCodes.PublisherDirectoryNotEnabled"/>.
    /// </summary>
    public async Task<JsonElement> DisablePublisherDirectoryEntryAsync(string directoryId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("directoryId", IdentityAgentBodies.DirectoryId(directoryId)));
        var response = await invoker.SendAsync("disableAgentPublisherDirectoryEntry", ids, null, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Opens an agent session (<c>POST /api/v1/identity/agents/sessions</c>): the agent logs in with the user's mandate instead of the
    /// user's password. The proof is verified as in <see cref="VerifyAsync"/>, the mandate must allow <c>auth.login</c> (a mandate
    /// created before action catalog version 2 cannot open sessions) and one login is debited; the session is bound to the mandate,
    /// the customer and the agent (publisher and signing key).
    /// <para>
    /// The answer is the evidence of <see cref="VerifyAsync"/> plus <c>session</c>: <c>{ opened: true, id, mandateId, token,
    /// tokenReturned, expiresAt, idleExpiresAt }</c> or <c>{ opened: false, reason }</c>. Gate on <c>session.opened</c>, not on the HTTP
    /// status. The token is returned once: keep it on your server (never in a URL or a log); a replay with the same idempotency key
    /// returns the same session id without <c>token</c> (<c>tokenReturned</c> false, top-level <c>replayed</c> true). At most 10 open
    /// sessions per mandate (<c>session_limit</c>). Evidence only: whether to let the agent in is your decision.
    /// </para>
    /// </summary>
    public async Task<JsonElement> OpenSessionAsync(IdentityAgentSessionOpenRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.OpenSession(request);
        var response = await invoker.SendAsync("openAgentSession", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Whether a session token is still valid and, with the signature of the agent's current call, whether that agent opened it
    /// (<c>POST /api/v1/identity/agents/sessions/introspect</c>). The answer is <c>session</c> (<c>status</c>:
    /// <see cref="IdentityAgentValues.SessionLookupStatuses"/>; <c>id</c>, <c>mandateId</c>, <c>expiresAt</c>, <c>idleExpiresAt</c>,
    /// <c>endReason</c>, and <c>binding</c> (<see cref="IdentityAgentValues.SessionBindings"/>) only with a proof), <c>recommendation</c>
    /// when you chose a policy, and <c>checkedAt</c>. Allow the call only for <c>active</c> (and <c>matched</c> when you sent a proof).
    /// An unknown token and another merchant's token both answer <c>not_found</c>. An active session's idle timeout is renewed; an ended
    /// or expired one is never revived. The token travels in the body and never appears in an exception.
    /// </summary>
    public async Task<JsonElement> IntrospectSessionAsync(IdentityAgentSessionIntrospectRequest request,
        CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.IntrospectSession(request);
        var response = await invoker.SendAsync("introspectAgentSession", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Extends an active session within the mandate's validity (<c>POST /api/v1/identity/agents/sessions/{sessionId}/refresh</c>); the
    /// token does not change. The mandate must allow <c>auth.token_refresh</c> (one use is debited). The answer is <c>refreshed</c>,
    /// <c>replayed</c>, <c>reason</c> when not refreshed (<c>session_not_active</c> or a mandate reason) and <c>session</c> (the session
    /// view, never the token). A session that is not found throws <see cref="LunixiApiException"/> with 404.
    /// </summary>
    public async Task<JsonElement> RefreshSessionAsync(string sessionId, IdentityAgentSessionRefreshRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("sessionId", IdentityAgentBodies.Uuid(sessionId, "sessionId")));
        var body = IdentityAgentBodies.RefreshSession(request);
        var response = await invoker.SendAsync("refreshAgentSession", ids, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Ends a session at once (<c>POST /api/v1/identity/agents/sessions/{sessionId}/end</c>). Idempotent: an already ended or expired
    /// session answers <c>ended</c> false. The answer is <c>ended</c> and <c>session</c>. No request (or no reason) sends <c>{}</c>
    /// (logout). A session that is not found throws <see cref="LunixiApiException"/> with 404.
    /// </summary>
    public async Task<JsonElement> EndSessionAsync(string sessionId, IdentityAgentSessionEndRequest? request = null,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("sessionId", IdentityAgentBodies.Uuid(sessionId, "sessionId")));
        var body = IdentityAgentBodies.EndSession(request);
        var response = await invoker.SendAsync("endAgentSession", ids, body, null, null, cancellationToken).ConfigureAwait(false);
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
/// <c>subjectErasedAt</c> is set and the mandate is revoked.
/// </para>
/// <para>
/// A mandate is granted to the publisher's agent (<c>agent.issuerId</c>); <see cref="CreateAsync"/> takes no agent actor.
/// <c>agent.actorId</c> may be present in the view of mandates created before this change; such a mandate refuses a call that does
/// not present that actor (<c>agent_mismatch</c>).
/// </para>
/// <para>
/// A mandate created with <see cref="IdentityAgentMandateCreateRequest.Delegation"/> lets its agent create delegated mandates
/// (<see cref="CreateDelegationAsync"/>); a mandate view then carries <c>delegation</c>, and a delegated mandate <c>parentMandateId</c>,
/// <c>rootMandateId</c>, <c>depth</c> and <c>delegatedByIssuerId</c>. A mandate whose actions all move no amount may be created without
/// limits; its view has <c>limits.perTransactionMax</c>, <c>totalMax</c> and <c>currency</c> null, and it refuses a use with an amount
/// (<c>amount_not_allowed</c>).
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

    /// <summary>
    /// The agent sessions of a mandate, newest first (keyset): <c>id</c>, <c>mandateId</c>, <c>status</c>
    /// (<see cref="IdentityAgentValues.SessionStatuses"/>), <c>endReason</c>, <c>agent</c> (<c>issuerId</c>, <c>keyId</c>),
    /// <c>createdAt</c>, <c>expiresAt</c>, <c>idleExpiresAt</c>, <c>lastSeenAt</c>, <c>endedAt</c>, <c>endedBy</c>,
    /// <c>verificationId</c>, <c>subjectErased</c>; never the token. A mandate that is not found throws with 404 and
    /// <see cref="IdentityAgentErrorCodes.MandateNotFound"/>.
    /// </summary>
    public async Task<LunixiPage> ListSessionsAsync(string mandateId, IdentityAgentSessionListFilters? filters = null,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("mandateId", IdentityAgentBodies.MandateId(mandateId)));
        var query = IdentityAgentBodies.SessionListQuery(filters);
        var response = await invoker.SendAsync("listAgentMandateSessions", ids, null, query, null, cancellationToken)
            .ConfigureAwait(false);
        IdentityAgentBodies.RejectFailure(response);
        return new LunixiPage(response);
    }

    /// <summary>
    /// Every mandate one customer granted (delegated mandates of the same customer included), newest first, in the same page shape as
    /// <see cref="ListAsync"/> (<c>POST /api/v1/identity/agent-mandates/search</c>). The customer id travels in the body, never in a URL,
    /// and is not stored by Lunixi; a refusal before sending never contains it. Mandates of an erased customer are not matched. For the
    /// next page send the same request with <see cref="LunixiPage.NextCursor"/> as <see cref="IdentityAgentMandateSearchRequest.Cursor"/>.
    /// </summary>
    public async Task<LunixiPage> SearchAsync(IdentityAgentMandateSearchRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.MandateSearch(request);
        var response = await invoker.SendAsync("searchAgentMandates", null, body, null, null, cancellationToken).ConfigureAwait(false);
        IdentityAgentBodies.RejectFailure(response);
        return new LunixiPage(response);
    }

    /// <summary>
    /// Revokes every mandate of one customer (<c>SubjectRef</c>) or of one agent publisher (<c>IssuerId</c>)
    /// (<c>POST /api/v1/identity/agent-mandates/revoke-all</c>). Each mandate is revoked like <see cref="RevokeAsync"/>: its open
    /// holds are released (<c>releaseReason</c> <c>mandate_revoked</c>), its agent sessions end and its delegated mandates are revoked
    /// too. At most <see cref="IdentityAgentValues.RevokeAllBatchLimit"/> mandates per call: send the same request again while
    /// <c>hasMore</c> is true. The answer is <c>selector</c>, <c>mandatesRevoked</c>, <c>alreadyRevoked</c>,
    /// <c>reservationsReleased</c>, <c>sessionsEnded</c>, <c>processed</c>, <c>hasMore</c>, <c>batchLimit</c>. Idempotent.
    /// </summary>
    public async Task<JsonElement> RevokeAllAsync(IdentityAgentMandateRevokeAllRequest request, CancellationToken cancellationToken = default)
    {
        var body = IdentityAgentBodies.RevokeAll(request);
        var response = await invoker.SendAsync("revokeAllAgentMandates", null, body, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Creates a delegated mandate under <paramref name="mandateId"/>
    /// (<c>POST /api/v1/identity/agent-mandates/{mandateId}/delegations</c>): the agent holding the parent mandate lets another
    /// publisher's agent act under a narrower mandate. The parent must allow delegation; the child must fit inside it (same customer
    /// and currency, scope a subset, limits and validity within the parent's, depth at most <c>delegation.maxDepth</c>); constraints
    /// left out are inherited. Every use of the child also counts against every ancestor. The answer is the delegated mandate with
    /// <c>replayed</c>. A refusal throws <see cref="LunixiApiException"/> with 400 and
    /// <see cref="IdentityAgentErrorCodes.MandateDelegationRefused"/> (<c>details.field</c>, <c>details.reason</c>:
    /// <see cref="IdentityAgentValues.DelegationRefusalReasons"/>).
    /// </summary>
    public async Task<JsonElement> CreateDelegationAsync(string mandateId, IdentityAgentMandateDelegationRequest request,
        CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("mandateId", IdentityAgentBodies.MandateId(mandateId)));
        var body = IdentityAgentBodies.Delegation(request);
        var response = await invoker.SendAsync("createAgentMandateDelegation", ids, body, null, null, cancellationToken)
            .ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// The delegation chain of a mandate (<c>GET /api/v1/identity/agent-mandates/{mandateId}/chain</c>): <c>mandateId</c>,
    /// <c>depth</c>, <c>ancestors</c> (root first) and <c>children</c> (each <c>id</c>, <c>depth</c>, <c>status</c>,
    /// <c>agentIssuerId</c>, <c>delegatedByIssuerId</c>, <c>validUntil</c>), <c>childrenHasMore</c>.
    /// </summary>
    public async Task<JsonElement> GetChainAsync(string mandateId, CancellationToken cancellationToken = default)
    {
        var ids = RouteTableInvoker.Ids(("mandateId", IdentityAgentBodies.MandateId(mandateId)));
        var response = await invoker.SendAsync("getAgentMandateChain", ids, null, null, null, cancellationToken).ConfigureAwait(false);
        return IdentityAgentBodies.DataOrThrow(response);
    }

    /// <summary>
    /// Revokes a mandate; revoking a revoked mandate returns it unchanged. Its open holds are released, its agent sessions end and its
    /// delegated mandates are revoked too. <paramref name="reason"/>: at most 256 characters.
    /// </summary>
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
/// or of a held amount (<see cref="IdentityAgentsClient.CreateReservationConfirmationChallengeAsync(string, IdentityAgentReservationChallengeRequest, CancellationToken)"/>) is verified against it. A key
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
    private const int MinSessionTtl = 60;
    private const int MaxSessionTtl = 86_400;
    private const int MinSessionIdle = 60;
    private const int MaxSessionIdle = 3_600;
    private const int MaxRecipientDisplay = 128;
    private const int MaxRecipientDisplayDigits = 6;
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
    // An agent session token: "ags_" and base64url of 32 bytes.
    private static readonly Regex SessionTokenPattern = new(@"\Aags_[A-Za-z0-9_-]{43}\z", RegexOptions.CultureInvariant);
    /// <summary>An agent signing key id (<c>keyid</c>): 1-128 printable ASCII characters without spaces.</summary>
    private static readonly Regex AgentKeyIdPattern = new(@"\A[\x21-\x7e]{1,128}\z", RegexOptions.CultureInvariant);
    private static readonly Regex NonNegativeMinor = new(@"\A(?:0|[1-9][0-9]*)\z", RegexOptions.CultureInvariant);
    // A shared publisher directory entry id.
    private static readonly Regex DirectoryIdPattern = new(@"\A[a-z0-9][a-z0-9._-]{0,63}\z", RegexOptions.CultureInvariant);
    // Agent endpoint domain parts (the server's parseAgentEndpointDomain).
    private static readonly Regex PortPattern = new(@"\A[0-9]{1,5}\z", RegexOptions.CultureInvariant);
    private static readonly Regex DigitsPattern = new(@"\A[0-9]+\z", RegexOptions.CultureInvariant);
    private static readonly Regex DomainLabelPattern = new(@"\A[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.CultureInvariant);
    private static readonly Regex Ipv4Pattern = new(
        @"\A(?:(?:25[0-5]|2[0-4][0-9]|1[0-9][0-9]|[1-9][0-9]|[0-9])\.){3}(?:25[0-5]|2[0-4][0-9]|1[0-9][0-9]|[1-9][0-9]|[0-9])\z",
        RegexOptions.CultureInvariant);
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
        if (Text(request.SessionToken, "sessionToken", SessionTokenPattern) is { } token) body["sessionToken"] = token;
        if (request.Include is { Count: > 0 } include)
        {
            var allowed = IdentityAgentValues.VerifyIncludeValues;
            if (include.Count > allowed.Count) throw Fail($"include must be a list of at most {allowed.Count} entries.");
            var list = new JsonArray();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (var index = 0; index < include.Count; index++)
            {
                var value = OneOf(include[index], $"include[{index}]", allowed);
                if (!seen.Add(value)) throw Fail($"include[{index}] is listed twice.");
                list.Add(value);
            }
            body["include"] = list;
        }
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/sessions</c>: <c>surface</c>, <c>mandateId</c>, <c>subjectRef</c> and
    /// <c>idempotencyKey</c> are required.
    /// </summary>
    internal static JsonObject OpenSession(IdentityAgentSessionOpenRequest? request)
    {
        if (request is null) throw Fail("agents.openSession request must be an object.");
        var body = new JsonObject
        {
            ["agentProof"] = AgentProof(request.AgentProof),
            ["surface"] = OneOf(request.Surface, "surface", IdentityAgentValues.Surfaces),
            ["mandateId"] = MandateId(request.MandateId),
            ["subjectRef"] = Text(request.SubjectRef, "subjectRef", Reference, MaxReference, required: true),
            ["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true),
        };
        if (request.TtlSeconds is { } ttl) body["ttlSeconds"] = Within(ttl, "ttlSeconds", MinSessionTtl, MaxSessionTtl);
        if (request.IdleTimeoutSeconds is { } idle) body["idleTimeoutSeconds"] = Within(idle, "idleTimeoutSeconds", MinSessionIdle, MaxSessionIdle);
        if (Text(request.Context?.ToolName, "context.toolName", ToolName) is { } toolName) body["context"] = new JsonObject { ["toolName"] = toolName };
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/sessions/introspect</c>: <c>{ sessionToken, agentProof? }</c>. The proof is sent only
    /// when given (with it the answer carries <c>session.binding</c>).
    /// </summary>
    internal static JsonObject IntrospectSession(IdentityAgentSessionIntrospectRequest? request)
    {
        if (request is null) throw Fail("agents.introspectSession request must be an object.");
        var body = new JsonObject { ["sessionToken"] = Text(request.SessionToken, "sessionToken", SessionTokenPattern, required: true) };
        if (request.AgentProof is { } proof) body["agentProof"] = AgentProof(proof);
        return body;
    }

    /// <summary>Body of <c>POST /api/v1/identity/agents/sessions/{sessionId}/refresh</c>: <c>{ idempotencyKey, ttlSeconds? }</c>.</summary>
    internal static JsonObject RefreshSession(IdentityAgentSessionRefreshRequest? request)
    {
        if (request is null) throw Fail("agents.refreshSession request must be an object.");
        var body = new JsonObject { ["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true) };
        if (request.TtlSeconds is { } ttl) body["ttlSeconds"] = Within(ttl, "ttlSeconds", MinSessionTtl, MaxSessionTtl);
        return body;
    }

    /// <summary>Body of <c>POST /api/v1/identity/agents/sessions/{sessionId}/end</c>: <c>{ endReason? }</c>.</summary>
    internal static JsonObject EndSession(IdentityAgentSessionEndRequest? request)
    {
        var body = new JsonObject();
        if (!string.IsNullOrEmpty(request?.EndReason))
            body["endReason"] = OneOf(request.EndReason, "endReason", IdentityAgentValues.SessionRequestedEndReasons);
        return body;
    }

    /// <summary>Filters of <c>agentMandates.listSessions</c>: <c>limit</c> (1-100), <c>cursor</c>, <c>status</c>.</summary>
    internal static IReadOnlyDictionary<string, object?> SessionListQuery(IdentityAgentSessionListFilters? filters)
    {
        var query = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (filters is null) return query;
        if (PageLimit(filters.Limit) is { } limit) query["limit"] = limit;
        if (Text(filters.Cursor, "cursor", max: MaxCursor) is { } cursor) query["cursor"] = cursor;
        if (!string.IsNullOrEmpty(filters.Status)) query["status"] = OneOf(filters.Status, "status", IdentityAgentValues.SessionStatuses);
        return query;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agent-mandates</c>. <c>perTransactionMax</c> cannot exceed <c>totalMax</c> (compared
    /// exactly, without floating point). Without money limits (a no-money mandate) <c>Actions</c> must list catalog codes only
    /// (<see cref="IdentityAgentValues.Actions"/>, no <c>custom:</c>), and <c>ConfirmationAbove</c> and <c>Velocity[].MaxAmount</c>
    /// are refused; which catalog actions carry no amount is the server's decision.
    /// </summary>
    internal static JsonObject CreateMandate(IdentityAgentMandateCreateRequest? request)
    {
        if (request is null) throw Fail("agentMandates.create request must be an object.");
        return MandateFields(request, withConfirmation: true);
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agent-mandates/{mandateId}/delegations</c>: the mandate fields (checked as a create, the
    /// no-money rule included), the delegating agent's HTTP message signature and the idempotency key; no confirmation.
    /// </summary>
    internal static JsonObject Delegation(IdentityAgentMandateDelegationRequest? request)
    {
        if (request?.Mandate is not { } mandate) throw Fail("agentMandates.createDelegation request must be an object.");
        if (mandate.Confirmation is not null) throw Fail("confirmation is not accepted for a delegated mandate.");
        if (request.AgentProof is null) throw Fail("agentProof is required.");
        if (request.AgentProof.HttpSignature is null) throw Fail("agentProof.httpSignature is required: the delegating agent signs the request.");
        var body = MandateFields(mandate, withConfirmation: false);
        body["agentProof"] = AgentProof(request.AgentProof);
        body["idempotencyKey"] = Text(request.IdempotencyKey, "idempotencyKey", IdempotencyKey, required: true);
        return body;
    }

    private const string NoMoneyLimits = "limits.perTransactionMax, limits.totalMax and limits.currency are required unless actions " +
        "lists only catalog actions that carry no amount (a no-money mandate).";

    /// <summary>True for a non-empty <c>Actions</c> list whose every code is in the catalog (no <c>custom:</c> code).</summary>
    private static bool OnlyCatalogActions(IReadOnlyList<IdentityAgentMandateAction>? actions) =>
        actions is { Count: > 0 } && actions.All(action => action is not null && IdentityAgentValues.Actions.Contains(action.Code));

    /// <summary>A no-money mandate cannot carry <c>ConfirmationAbove</c> or <c>Velocity[].MaxAmount</c>.</summary>
    private static void NoMoneyRules(IdentityAgentMandateCreateRequest request)
    {
        if (request.ConfirmationAbove is not null)
            throw Fail("confirmationAbove needs the money limits (limits.perTransactionMax, totalMax, currency).");
        if (request.Velocity is null) return;
        for (var index = 0; index < request.Velocity.Count; index++)
        {
            if (request.Velocity[index]?.MaxAmount is not null)
                throw Fail($"velocity[{index}].maxAmount needs the money limits (limits.perTransactionMax, totalMax, currency).");
        }
    }

    /// <summary><c>limits</c>: the three money fields together (or none for catalog actions alone), <c>maxCount</c> when given.</summary>
    private static JsonObject? Limits(IdentityAgentMandateLimits? limits, bool onlyCatalogActions)
    {
        var money = !string.IsNullOrEmpty(limits?.PerTransactionMax) || !string.IsNullOrEmpty(limits?.TotalMax) ||
            !string.IsNullOrEmpty(limits?.Currency);
        var body = new JsonObject();
        if (!money && !onlyCatalogActions) throw Fail(NoMoneyLimits);
        if (money)
        {
            var perTransactionMax = Minor(limits!.PerTransactionMax, "limits.perTransactionMax");
            var totalMax = Minor(limits.TotalMax, "limits.totalMax");
            if (BigInteger.Parse(perTransactionMax, System.Globalization.CultureInfo.InvariantCulture) >
                BigInteger.Parse(totalMax, System.Globalization.CultureInfo.InvariantCulture))
                throw Fail("limits.perTransactionMax cannot exceed limits.totalMax.");
            body["perTransactionMax"] = perTransactionMax;
            body["totalMax"] = totalMax;
            body["currency"] = Currency(limits.Currency, "limits.currency");
        }
        if (limits?.MaxCount is { } maxCount)
        {
            if (maxCount is < 1 or > MaxCount) throw Fail($"limits.maxCount must be an integer from 1 to {MaxCount}.");
            body["maxCount"] = maxCount;
        }
        return body.Count > 0 ? body : null;
    }

    private static JsonObject MandateFields(IdentityAgentMandateCreateRequest request, bool withConfirmation)
    {
        var subjectBody = Subject(request.Subject);

        var agent = request.Agent ?? throw Fail("agent must be an object.");
        var agentBody = new JsonObject { ["issuerId"] = Text(agent.IssuerId, "agent.issuerId", AgentId, required: true) };

        var limitsBody = Limits(request.Limits, OnlyCatalogActions(request.Actions));

        var body = new JsonObject
        {
            ["subject"] = subjectBody,
            ["agent"] = agentBody,
        };
        if (limitsBody is not null) body["limits"] = limitsBody;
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
        if (request.Integrity is { } integrity)
        {
            body["integrity"] = new JsonObject
            {
                ["requireBodyBound"] = integrity.RequireBodyBound ?? throw Fail("integrity.requireBodyBound is required."),
            };
        }
        if (request.Delegation is { } delegation)
        {
            var allowed = delegation.Allowed ?? throw Fail("delegation.allowed is required.");
            var delegationBody = new JsonObject { ["allowed"] = allowed };
            if (allowed)
                delegationBody["maxDepth"] = Within(delegation.MaxDepth ?? 0, "delegation.maxDepth", IdentityAgentValues.DelegationMinDepth,
                    IdentityAgentValues.DelegationMaxDepth);
            else if (delegation.MaxDepth is not null)
                throw Fail("delegation.maxDepth is accepted only when delegation.allowed is true.");
            body["delegation"] = delegationBody;
        }
        if (limitsBody is null || !limitsBody.ContainsKey("perTransactionMax")) NoMoneyRules(request);
        if (withConfirmation && request.Confirmation is { } confirmation) body["confirmation"] = Confirmation(confirmation, "confirmation");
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
        if (!string.IsNullOrEmpty(filters.SessionId)) query["sessionId"] = Uuid(filters.SessionId, "sessionId");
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
            if (action.RequireBodyBound is { } bodyBound) rule["requireBodyBound"] = bodyBound;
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
        if (Text(request.Currency, "currency", CurrencyCode) is { } currency) body["currency"] = currency;
        if (Text(request.Action, "action", ActionCode) is { } action) body["action"] = action;
        if (Text(request.RecipientRef, "recipientRef", Reference, MaxReference) is { } recipient) body["recipientRef"] = recipient;
        if (Text(request.AgentKeyId, "agentKeyId", AgentKeyIdPattern) is { } keyId) body["agentKeyId"] = keyId;
        return body;
    }

    /// <summary>
    /// Body of <c>POST /api/v1/identity/agents/reservations/{reservationId}/confirmation-challenge</c>: nothing, or
    /// <c>{ recipientDisplay }</c> checked as the Node SDK does: at most 128 UTF-16 code units as given and at least one after
    /// trimming; the trimmed text has no control or line-separator characters and at most 6 decimal digits. The value is sent as
    /// given (the server trims it); messages never carry it.
    /// </summary>
    internal static JsonObject ReservationChallenge(IdentityAgentReservationChallengeRequest? request)
    {
        var body = new JsonObject();
        if (request?.RecipientDisplay is not { } value) return body;
        var display = TrimJs(value);
        if (display.Length == 0 || value.Length > MaxRecipientDisplay)
            throw Fail($"recipientDisplay must be 1 to {MaxRecipientDisplay} characters.");
        var digits = 0;
        for (var index = 0; index < display.Length; index++)
        {
            var unit = display[index];
            if (unit <= '\u001f' || unit is >= '\u007f' and <= '\u009f' || unit is '\u2028' or '\u2029')
                throw Fail("recipientDisplay has an invalid format.");
            var category = char.IsSurrogatePair(display, index)
                ? System.Globalization.CharUnicodeInfo.GetUnicodeCategory(display, index)
                : System.Globalization.CharUnicodeInfo.GetUnicodeCategory(unit);
            if (category == System.Globalization.UnicodeCategory.DecimalDigitNumber) digits++;
            if (char.IsSurrogatePair(display, index)) index++;
        }
        if (digits > MaxRecipientDisplayDigits) throw Fail($"recipientDisplay must be masked: at most {MaxRecipientDisplayDigits} digits.");
        body["recipientDisplay"] = value;
        return body;
    }

    /// <summary>JavaScript's <c>String.prototype.trim</c>: WhiteSpace (with U+FEFF) and LineTerminator at both ends.</summary>
    private static string TrimJs(string value)
    {
        var start = 0;
        var end = value.Length;
        while (start < end && JsWhitespace(value[start])) start++;
        while (end > start && JsWhitespace(value[end - 1])) end--;
        return value[start..end];
    }

    private static bool JsWhitespace(char unit) =>
        unit is '\t' or '\n' or '\v' or '\f' or '\r' or '\u2028' or '\u2029' or '\uFEFF' ||
        char.GetUnicodeCategory(unit) == System.Globalization.UnicodeCategory.SpaceSeparator;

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
        if (!string.IsNullOrEmpty(filters.ParentMandateId)) query["parentMandateId"] = Uuid(filters.ParentMandateId, "parentMandateId");
        return query;
    }

    /// <summary>Body of <c>agentMandates.revokeAll</c>: exactly one of <c>subjectRef</c> and <c>issuerId</c>.</summary>
    internal static JsonObject RevokeAll(IdentityAgentMandateRevokeAllRequest? request)
    {
        if (request is null) throw Fail("agentMandates.revokeAll request must be an object.");
        if (string.IsNullOrEmpty(request.SubjectRef) == string.IsNullOrEmpty(request.IssuerId))
            throw Fail("Exactly one of subjectRef and issuerId is required.");
        var body = new JsonObject();
        if (Text(request.SubjectRef, "subjectRef", Reference, MaxReference) is { } subjectRef) body["subjectRef"] = subjectRef;
        if (Text(request.IssuerId, "issuerId", AgentId) is { } issuerId) body["issuerId"] = issuerId;
        if (Text(request.Reason, "reason", max: MaxReason) is { } reason) body["reason"] = reason;
        return body;
    }

    /// <summary>
    /// Body of <c>agentMandates.search</c>: <c>subjectRef</c> (required, checked like <c>revokeAll</c>), <c>status?</c>,
    /// <c>issuerId?</c>, <c>limit?</c> (1-100), <c>cursor?</c>. The error never contains the customer id.
    /// </summary>
    internal static JsonObject MandateSearch(IdentityAgentMandateSearchRequest? request)
    {
        if (request is null) throw Fail("agentMandates.search request must be an object.");
        var body = new JsonObject { ["subjectRef"] = Text(request.SubjectRef, "subjectRef", Reference, MaxReference, required: true) };
        if (!string.IsNullOrEmpty(request.Status)) body["status"] = OneOf(request.Status, "status", IdentityAgentValues.MandateStatuses);
        if (Text(request.IssuerId, "issuerId", AgentId) is { } issuerId) body["issuerId"] = issuerId;
        if (request.Limit is { } limit)
        {
            if (limit is < 1 or > MaxPage) throw Fail($"limit must be an integer from 1 to {MaxPage}.");
            body["limit"] = limit;
        }
        if (Text(request.Cursor, "cursor", max: MaxCursor) is { } cursor) body["cursor"] = cursor;
        return body;
    }

    /// <summary>Body of <c>agents.setEmergencyStop</c>: <c>{ suspended, reason? }</c>; a reason is required to turn it on.</summary>
    internal static JsonObject EmergencyStop(IdentityAgentEmergencyStopRequest? request)
    {
        if (request is null) throw Fail("agents.setEmergencyStop request must be an object.");
        var body = new JsonObject { ["suspended"] = request.Suspended };
        var reason = Text(request.Reason, "reason", max: MaxReason, required: request.Suspended);
        // A blank reason is dropped when turning the stop off (the server normalises it), refused when turning it on.
        if (reason is not null && TrimJs(reason).Length > 0) body["reason"] = reason;
        else if (request.Suspended) throw Fail("reason is required.");
        return body;
    }

    /// <summary>An agent publisher (issuer) id; sent percent-encoded in the path.</summary>
    internal static string IssuerId(string? value) => Text(value?.Trim(), "issuerId", AgentId, required: true)!;

    /// <summary>Query of <c>agents.getIssuerHistory</c>: <c>{ keyId? }</c>.</summary>
    internal static IReadOnlyDictionary<string, object?> IssuerHistoryQuery(string? keyId)
    {
        var query = new Dictionary<string, object?>(StringComparer.Ordinal);
        if (Text(keyId, "keyId", AgentId) is { } key) query["keyId"] = key;
        return query;
    }

    /// <summary>A publisher directory entry id (trimmed).</summary>
    internal static string DirectoryId(string? value)
    {
        var id = value?.Trim();
        if (id is null || !DirectoryIdPattern.IsMatch(id)) throw Fail("directoryId has an invalid format.");
        return id;
    }

    /// <summary>
    /// Body of <c>agents.addEndpointDomain</c>: <c>{ domain }</c>, sent as given once it passes the server's rules
    /// (<see cref="EndpointDomainRejection"/>).
    /// </summary>
    internal static JsonObject EndpointDomain(IdentityAgentEndpointDomainRequest? request)
    {
        if (request is null) throw Fail("agents.addEndpointDomain request must be an object.");
        if (EndpointDomainRejection(request.Domain) is { } reason) throw Fail($"domain is not a valid agent endpoint domain ({reason}).");
        return new JsonObject { ["domain"] = request.Domain };
    }

    /// <summary>
    /// The server's <c>parseAgentEndpointDomain</c>: the rejection reason (<see cref="IdentityAgentValues.EndpointDomainRejections"/>),
    /// or null for a valid domain. A host with an optional port, lower-cased; no scheme, path, wildcard, user info, whitespace or IP
    /// address; at least two labels of 1-63 <c>[a-z0-9-]</c> (no leading or trailing hyphen), at most 253 characters, the last label
    /// not all digits.
    /// </summary>
    internal static string? EndpointDomainRejection(string? raw)
    {
        if (raw is null || TrimJs(raw).Length == 0) return "required";
        if (raw.Length > MaxAudience) return "too_long";
        var value = TrimJs(raw).ToLowerInvariant();
        if (value.Contains("://", StringComparison.Ordinal)) return "scheme_not_allowed";
        if (value.Any(unit => JsWhitespace(unit) || char.IsWhiteSpace(unit))) return "whitespace_not_allowed";
        if (value.Contains('*')) return "wildcard_not_allowed";
        if (value.Contains('@')) return "userinfo_not_allowed";
        if (value.IndexOfAny(['/', '?', '#']) >= 0) return "path_not_allowed";
        if (value.StartsWith('[')) return "ip_literal_not_allowed";
        var colon = value.LastIndexOf(':');
        if (colon >= 0)
        {
            var port = value[(colon + 1)..];
            value = value[..colon];
            if (!PortPattern.IsMatch(port) || int.Parse(port, System.Globalization.CultureInfo.InvariantCulture) is < 1 or > 65535 ||
                port.StartsWith('0')) return "invalid_port";
            if (value.Contains(':')) return "ip_literal_not_allowed";
        }
        if (value.EndsWith('.')) value = value[..^1];
        if (Ipv4Pattern.IsMatch(value)) return "ip_literal_not_allowed";
        var labels = value.Split('.');
        if (value.Length == 0 || value.Length > 253 || labels.Length < 2 || DigitsPattern.IsMatch(labels[^1])) return "invalid_hostname";
        return labels.All(label => DomainLabelPattern.IsMatch(label)) ? null : "invalid_hostname";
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
