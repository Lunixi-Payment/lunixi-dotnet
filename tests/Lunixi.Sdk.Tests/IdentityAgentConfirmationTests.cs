using System.Net;
using System.Text;
using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// User confirmation (passkey), the agent policy recommendation, verification records and the body digest. Contract source:
/// api-gateway <c>identity-agent-confirmation-key.controller.ts</c>, <c>identity-agent.controller.ts</c>,
/// <c>identity-agent-mandate.controller.ts</c> and their DTOs (<c>agent-confirmation.dto.ts</c>,
/// <c>agent-confirmation-assertion.dto.ts</c>, <c>query-agent-verification.dto.ts</c>, <c>verify-agent.dto.ts</c>). Every key, id,
/// credential and reference here is made up.
/// </summary>
public class IdentityAgentConfirmationTests
{
    private const string MandateId = "3b2e8f4a-1c5d-4e7f-9a0b-c1d2e3f4a5b6";
    private const string ReservationId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string KeyId = "5f0c3b1e-2a4d-4c6e-8f10-a2b3c4d5e6f7";
    private const string ChallengeId = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";
    private const string VerificationId = "agv_0123456789abcdef0123456789abcdef";
    private const string Agents = "/api/v1/identity/agents";
    private const string Mandates = "/api/v1/identity/agent-mandates";
    private const string Keys = "/api/v1/identity/agent-confirmation-keys";
    private static readonly string Digest = "sha256:" + string.Concat(Enumerable.Repeat("0f", 32));

    private const string Challenge = "{\"challengeId\":\"" + ChallengeId + "\",\"challenge\":\"Y2hhbGxlbmdlLXRlc3Q\"," +
        "\"purpose\":\"mandate_create\",\"expiresAt\":\"2026-12-08T10:05:00.000Z\"}";
    private const string Key = "{\"id\":\"" + KeyId + "\",\"status\":\"active\",\"subject\":{\"type\":\"account\",\"hash\":\"h_0a0a0a\"}," +
        "\"credentialIdHash\":\"c_0b0b0b\",\"algorithm\":\"ES256\",\"rpId\":\"shop.example.com\",\"createdBy\":\"api_key\"," +
        "\"createdAt\":\"2026-12-08T10:00:00.000Z\",\"lastUsedAt\":null,\"revokedAt\":null}";
    private const string Step = "{\"mandateId\":\"" + MandateId + "\",\"reservationId\":\"" + ReservationId + "\",\"outcome\":\"committed\"," +
        "\"applied\":true,\"replayed\":false,\"reservationStatus\":\"committed\",\"status\":\"active\",\"consumedTotal\":\"12500\"," +
        "\"consumedCount\":1,\"availableTotal\":\"187500\",\"confirmationRequired\":true,\"userConfirmed\":true}";

    private static IdentityAgentConfirmation Assertion(string? challengeId = ChallengeId, string? credentialId = "Y3JlZC10ZXN0LTAx",
        string? clientData = "eyJ0eXBlIjoid2ViYXV0aG4uZ2V0In0", string? authenticatorData = "AAAAAAAAAAAAAAAAAAAA",
        string? signature = "c2lnbmF0dXJlLXRlc3Q") => new()
        {
            ChallengeId = challengeId,
            CredentialId = credentialId,
            ClientDataJSON = clientData,
            AuthenticatorData = authenticatorData,
            Signature = signature,
        };

    private static Dictionary<string, string?> Jwk() => new()
    {
        ["kty"] = "EC",
        ["crv"] = "P-256",
        ["x"] = "eC1jb29yZGluYXRlLXRlc3Q",
        ["y"] = "eS1jb29yZGluYXRlLXRlc3Q",
    };

    private static IdentityAgentConfirmationKeyRegisterRequest KeyRequest(Dictionary<string, string?>? jwk = null,
        string credentialId = "Y3JlZC10ZXN0LTAx", string algorithm = "ES256", string rpId = "shop.example.com", string subjectId = "customer-test-42")
        => new()
        {
            Subject = new IdentityAgentMandateSubject { Id = subjectId },
            CredentialId = credentialId,
            PublicKey = jwk ?? Jwk(),
            Algorithm = algorithm,
            RpId = rpId,
        };

    private static IdentityAgentMandateCreateRequest Mandate(IdentityAgentConfirmation? confirmation = null) => new()
    {
        Subject = new IdentityAgentMandateSubject { Id = "customer-test-42" },
        Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },
        Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY" },
        ConfirmationAbove = "0",
        ValidUntil = new DateTimeOffset(2027, 1, 8, 0, 0, 0, TimeSpan.Zero),
        Confirmation = confirmation,
    };

    private static async Task<string> Refused(Func<Task> call)
        => (await Assert.ThrowsAsync<LunixiConfigurationException>(call)).Message;

    [Fact]
    public void TheNewRoutesAndValuesAreOnTheTable()
    {
        var expected = new Dictionary<string, (string Method, string Path)>
        {
            ["registerAgentConfirmationKey"] = ("POST", Keys),
            ["listAgentConfirmationKeys"] = ("POST", Keys + "/query"),
            ["revokeAgentConfirmationKey"] = ("POST", Keys + "/:keyId/revoke"),
            ["createAgentMandateConfirmationChallenge"] = ("POST", Mandates + "/confirmation-challenges"),
            ["listAgentMandateReservations"] = ("GET", Mandates + "/:mandateId/reservations"),
            ["createAgentReservationConfirmationChallenge"] = ("POST", Agents + "/reservations/:reservationId/confirmation-challenge"),
            ["listAgentVerifications"] = ("GET", Agents + "/verifications"),
            ["getAgentVerification"] = ("GET", Agents + "/verifications/:verificationId"),
            ["getAgentPolicy"] = ("GET", Agents + "/policy"),
        };
        foreach (var (name, (method, path)) in expected)
        {
            Assert.Equal(method, IdentityRoutes.All[name].Method);
            Assert.Equal(path, IdentityRoutes.All[name].Path);
        }
        Assert.Contains("confirmation", IdentityRoutes.AgentMandateCreateFields);
        Assert.Equal(
            new[] { "amount", "argumentsDigest", "idempotencyKey", "confirmation", "currency", "action", "recipientRef", "agentKeyId" },
            IdentityRoutes.AgentReservationCommitFields);
        Assert.DoesNotContain("confirmation", IdentityRoutes.All["createAgentMandateConfirmationChallenge"].Optional);
        Assert.Equal(new[] { "allow", "deny", "require_confirmation" }, IdentityAgentValues.RecommendationDecisions);
        Assert.Equal(new[] { "strict", "balanced", "observe" }, IdentityAgentValues.PolicyPresets);
        Assert.Equal(new[] { "ES256", "RS256", "EdDSA" }, IdentityAgentValues.ConfirmationAlgorithms);
        Assert.Equal(new[] { "active", "revoked" }, IdentityAgentValues.ConfirmationKeyStatuses);
        Assert.Equal(new[] { "sha-256", "sha-512" }, IdentityAgentValues.ContentDigestAlgorithms);
        Assert.Equal(17, IdentityAgentValues.ConfirmationReasonCodes.Count);
        Assert.Equal(9, IdentityAgentValues.RecommendationReasonCodes.Count);
        Assert.Equal(7, IdentityAgentValues.ContentDigestReasonCodes.Count);
        Assert.Contains("confirmation_required", IdentityAgentValues.ReservationOutcomes);
        Assert.Contains("confirmation_invalid", IdentityAgentValues.ReservationOutcomes);
        Assert.Contains("confirmation_required", IdentityAgentValues.MandateReasonCodes);
        Assert.Equal(49, IdentityAgentErrorCodes.All.Count);
    }

    [Fact]
    public async Task RegisterListAndRevokeConfirmationKeys()
    {
        var (client, requests) = RecordingClient.Create(request => request.RequestUri!.AbsolutePath switch
        {
            Keys + "/query" => FakeHandler.Json("{\"success\":true,\"data\":[" + Key + "],\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"cur_test_2\",\"totalCount\":null}}"),
            _ => FakeHandler.Json("{\"success\":true,\"data\":" + Key + "}"),
        });
        using (client)
        {
            var keys = client.Identity.AgentConfirmationKeys;
            var registered = await keys.RegisterAsync(KeyRequest());
            Assert.Equal(KeyId, registered.GetProperty("id").GetString());
            Assert.Equal("POST", requests[0].Method);
            Assert.Equal(Keys, requests[0].PathAndQuery);
            Assert.Equal("{\"subject\":{\"type\":\"account\",\"id\":\"customer-test-42\"},\"credentialId\":\"Y3JlZC10ZXN0LTAx\"," +
                "\"publicKey\":{\"kty\":\"EC\",\"crv\":\"P-256\",\"x\":\"eC1jb29yZGluYXRlLXRlc3Q\",\"y\":\"eS1jb29yZGluYXRlLXRlc3Q\"}," +
                "\"algorithm\":\"ES256\",\"rpId\":\"shop.example.com\"}", requests[0].Body);

            var page = await keys.ListAsync(new IdentityAgentConfirmationKeyListRequest
            {
                Subject = new IdentityAgentMandateSubject { Id = "customer-test-42" },
                Status = "active",
                Limit = 20,
                Cursor = "cur_test_1",
            });
            Assert.Single(page.Items);
            Assert.Equal("cur_test_2", page.NextCursor);
            Assert.Equal("POST", requests[1].Method);
            Assert.Equal(Keys + "/query", requests[1].PathAndQuery);
            Assert.Equal("{\"subject\":{\"type\":\"account\",\"id\":\"customer-test-42\"},\"status\":\"active\",\"limit\":20,\"cursor\":\"cur_test_1\"}",
                requests[1].Body);

            await keys.RevokeAsync(KeyId);
            Assert.Equal("POST", requests[2].Method);
            Assert.Equal(Keys + "/" + KeyId + "/revoke", requests[2].PathAndQuery);
        }
    }

    [Fact]
    public async Task ConfirmationKeysRefuseWhatTheGatewayRefusesBeforeSending()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{}}"));
        using (client)
        {
            var keys = client.Identity.AgentConfirmationKeys;
            Assert.Contains("must be an object", await Refused(() => keys.RegisterAsync(null!)));
            Assert.Contains("subject.id", await Refused(() => keys.RegisterAsync(KeyRequest(subjectId: " "))));
            Assert.Contains("credentialId has an invalid format", await Refused(() => keys.RegisterAsync(KeyRequest(credentialId: "not base64url!"))));
            Assert.Contains("credentialId is longer than 1364", await Refused(() => keys.RegisterAsync(KeyRequest(credentialId: new string('A', 1365)))));
            Assert.Contains("algorithm must be one of", await Refused(() => keys.RegisterAsync(KeyRequest(algorithm: "PS256"))));
            Assert.Contains("rpId is longer than 253", await Refused(() => keys.RegisterAsync(KeyRequest(rpId: new string('a', 254)))));
            Assert.Contains("publicKey is required", await Refused(() => keys.RegisterAsync(KeyRequest(new Dictionary<string, string?>()))));
            var privateKey = Jwk();
            privateKey["d"] = "cHJpdmF0ZS1tZW1iZXI";
            var message = await Refused(() => keys.RegisterAsync(KeyRequest(privateKey)));
            Assert.Contains("publicKey.d is not accepted", message);
            Assert.DoesNotContain("cHJpdmF0ZS1tZW1iZXI", message);
            var badType = Jwk();
            badType["kty"] = "oct";
            Assert.Contains("publicKey.kty must be one of", await Refused(() => keys.RegisterAsync(KeyRequest(badType))));
            var badCurve = Jwk();
            badCurve["crv"] = "P-384";
            Assert.Contains("publicKey.crv must be one of", await Refused(() => keys.RegisterAsync(KeyRequest(badCurve))));
            var longMember = Jwk();
            longMember["x"] = new string('A', 701);
            Assert.Contains("publicKey.x is longer than 700", await Refused(() => keys.RegisterAsync(KeyRequest(longMember))));
            var rsaForEs256 = new Dictionary<string, string?> { ["kty"] = "RSA", ["n"] = "bi1tb2R1bHVz", ["e"] = "AQAB" };
            Assert.Contains("publicKey does not match algorithm", await Refused(() => keys.RegisterAsync(KeyRequest(rsaForEs256))));
            var noY = Jwk();
            noY.Remove("y");
            Assert.Contains("publicKey.y is required for ES256", await Refused(() => keys.RegisterAsync(KeyRequest(noY))));
            var badUse = Jwk();
            badUse["use"] = "enc";
            Assert.Contains("publicKey.use must be one of", await Refused(() => keys.RegisterAsync(KeyRequest(badUse))));
            var subject = new IdentityAgentMandateSubject { Id = "customer-test-42" };
            Assert.Contains("must be an object", await Refused(() => keys.ListAsync(null!)));
            Assert.Contains("status must be one of", await Refused(() => keys.ListAsync(new IdentityAgentConfirmationKeyListRequest { Subject = subject, Status = "deleted" })));
            Assert.Contains("limit must be an integer", await Refused(() => keys.ListAsync(new IdentityAgentConfirmationKeyListRequest { Subject = subject, Limit = 101 })));
            Assert.Contains("cursor is longer than 512", await Refused(() => keys.ListAsync(new IdentityAgentConfirmationKeyListRequest { Subject = subject, Cursor = new string('c', 513) })));
            Assert.Contains("subject must be an object", await Refused(() => keys.ListAsync(new IdentityAgentConfirmationKeyListRequest())));
            Assert.Contains("keyId must be a UUID", await Refused(() => keys.RevokeAsync("42")));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task AMandateChallengeIsTheCreateBodyAndCreateCarriesTheConfirmation()
    {
        var (client, requests) = RecordingClient.Create(request => request.RequestUri!.AbsolutePath.EndsWith("/confirmation-challenges", StringComparison.Ordinal)
            ? FakeHandler.Json("{\"success\":true,\"data\":" + Challenge + "}")
            : FakeHandler.Json("{\"success\":true,\"data\":{\"id\":\"" + MandateId + "\",\"subject\":{\"type\":\"account\",\"hash\":null}," +
                "\"subjectErasedAt\":\"2026-12-09T00:00:00.000Z\",\"userConfirmation\":{\"method\":\"passkey\",\"confirmed\":true," +
                "\"confirmedAt\":\"2026-12-08T10:01:00.000Z\",\"credentialIdHash\":\"c_0b0b0b\"},\"futureField\":1}}"));
        using (client)
        {
            var challenge = await client.Identity.AgentMandates.CreateConfirmationChallengeAsync(Mandate(Assertion()));
            Assert.Equal(ChallengeId, challenge.GetProperty("challengeId").GetString());
            Assert.Equal("POST", requests[0].Method);
            Assert.Equal(Mandates + "/confirmation-challenges", requests[0].PathAndQuery);
            Assert.DoesNotContain("confirmation\":", requests[0].Body!.Replace("confirmationAbove\":", ""));

            var created = await client.Identity.AgentMandates.CreateAsync(Mandate(Assertion()));
            Assert.Equal("passkey", created.GetProperty("userConfirmation").GetProperty("method").GetString());
            Assert.Equal(JsonValueKind.Null, created.GetProperty("subject").GetProperty("hash").ValueKind);
            Assert.Equal(1, created.GetProperty("futureField").GetInt32());
            var challengeBody = requests[0].Body!;
            Assert.Equal(challengeBody[..^1] + ",\"confirmation\":{\"type\":\"webauthn\",\"challengeId\":\"" + ChallengeId + "\"," +
                "\"credentialId\":\"Y3JlZC10ZXN0LTAx\",\"clientDataJSON\":\"eyJ0eXBlIjoid2ViYXV0aG4uZ2V0In0\"," +
                "\"authenticatorData\":\"AAAAAAAAAAAAAAAAAAAA\",\"signature\":\"c2lnbmF0dXJlLXRlc3Q\"}}", requests[1].Body);
        }
    }

    [Fact]
    public async Task ConfirmationRefusesBadShapesNamingTheField()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{}}"));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            Assert.Contains("confirmation.challengeId must be a UUID", await Refused(() => mandates.CreateAsync(Mandate(Assertion(challengeId: "42")))));
            Assert.Contains("confirmation.credentialId has an invalid format",
                await Refused(() => mandates.CreateAsync(Mandate(Assertion(credentialId: "Y3JlZA==")))));
            Assert.Contains("confirmation.clientDataJSON is longer than 4096",
                await Refused(() => mandates.CreateAsync(Mandate(Assertion(clientData: new string('A', 4097))))));
            Assert.Contains("confirmation.authenticatorData is longer than 2048",
                await Refused(() => mandates.CreateAsync(Mandate(Assertion(authenticatorData: new string('A', 2049))))));
            var message = await Refused(() => mandates.CreateAsync(Mandate(Assertion(signature: "sig+value/"))));
            Assert.Contains("confirmation.signature has an invalid format", message);
            Assert.DoesNotContain("sig+value/", message);
            Assert.Contains("confirmation.signature is longer than 1024",
                await Refused(() => mandates.CreateAsync(Mandate(Assertion(signature: new string('A', 1025))))));
            Assert.Contains("confirmation.credentialId is required", await Refused(() => client.Identity.Agents.CommitReservationAsync(ReservationId,
                new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0001", Confirmation = Assertion(credentialId: null) })));
            Assert.Contains("must be an object", await Refused(() => mandates.CreateConfirmationChallengeAsync(null!)));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task AReservationChallengeAndACommitWithConfirmation()
    {
        var invalid = Step.Replace("\"outcome\":\"committed\",\"applied\":true", "\"outcome\":\"confirmation_invalid\",\"applied\":false," +
            "\"confirmationReason\":\"challenge_expired\"").Replace("\"reservationStatus\":\"committed\"", "\"reservationStatus\":\"reserved\"");
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":" + Challenge.Replace("mandate_create", "reservation_commit") + "}",
            "{\"success\":true,\"data\":" + Step + "}",
            "{\"success\":true,\"code\":\"identity.agent_mandate.commit_rejected\",\"data\":" + invalid + "}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var challenge = await client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId);
            Assert.Equal("reservation_commit", challenge.GetProperty("purpose").GetString());
            Assert.Equal("POST", requests[0].Method);
            Assert.Equal(Agents + "/reservations/" + ReservationId + "/confirmation-challenge", requests[0].PathAndQuery);

            var committed = await client.Identity.Agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest
            {
                Amount = "12500",
                ArgumentsDigest = Digest,
                IdempotencyKey = "commit-test-0001",
                Confirmation = Assertion(),
            });
            Assert.True(committed.GetProperty("userConfirmed").GetBoolean());
            using (var body = JsonDocument.Parse(requests[1].Body!))
                Assert.Equal(new[] { "amount", "argumentsDigest", "idempotencyKey", "confirmation" },
                    body.RootElement.EnumerateObject().Select(member => member.Name).ToArray());

            var refused = await client.Identity.Agents.CommitReservationAsync(ReservationId,
                new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0002", Confirmation = Assertion() });
            Assert.Equal("confirmation_invalid", refused.GetProperty("outcome").GetString());
            Assert.Equal("challenge_expired", refused.GetProperty("confirmationReason").GetString());

            Assert.Contains("reservationId must be a UUID", await Refused(() => client.Identity.Agents.CreateReservationConfirmationChallengeAsync("42")));
            Assert.Equal(3, requests.Count);
        }
    }

    [Fact]
    public async Task ListReservationsOfAMandate()
    {
        const string hold = "{\"id\":\"" + ReservationId + "\",\"status\":\"reserved\",\"releaseReason\":null,\"action\":\"transfer.fast\"," +
            "\"toolName\":\"create_transfer\",\"amount\":\"12500\",\"currency\":\"TRY\",\"confirmationRequired\":true,\"userConfirmed\":false," +
            "\"createdAt\":\"2026-12-08T10:00:00.000Z\",\"expiresAt\":\"2026-12-08T10:05:00.000Z\",\"committedAt\":null,\"releasedAt\":null}";
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":true,\"data\":[" + hold + "],\"pageInfo\":{\"hasMore\":false,\"nextCursor\":null,\"totalCount\":null}}"));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var page = await mandates.ListReservationsAsync(MandateId,
                new IdentityAgentReservationListFilters { Status = "reserved", Limit = 10, Cursor = "cur_test_1" });
            Assert.Equal("reserved", page.Items[0].GetProperty("status").GetString());
            Assert.Equal("GET", requests[0].Method);
            Assert.Equal(Mandates + "/" + MandateId + "/reservations?limit=10&cursor=cur_test_1&status=reserved", requests[0].PathAndQuery);
            await mandates.ListReservationsAsync(MandateId);
            Assert.Equal(Mandates + "/" + MandateId + "/reservations", requests[1].PathAndQuery);

            Assert.Contains("mandateId must be a UUID", await Refused(() => mandates.ListReservationsAsync("42")));
            Assert.Contains("status must be one of", await Refused(() =>
                mandates.ListReservationsAsync(MandateId, new IdentityAgentReservationListFilters { Status = "rejected" })));
            Assert.Contains("limit must be an integer", await Refused(() =>
                mandates.ListReservationsAsync(MandateId, new IdentityAgentReservationListFilters { Limit = 0 })));
            Assert.Equal(2, requests.Count);
        }
    }

    [Fact]
    public async Task ListAndGetVerificationsAndThePolicy()
    {
        const string record = "{\"verificationId\":\"" + VerificationId + "\",\"classification\":\"verified_agent\",\"bodyBound\":true," +
            "\"bodyDigestAlgorithm\":\"sha-256\",\"recommendation\":{\"decision\":\"deny\",\"reasonCodes\":[\"mandate_refused\",\"total_limit\"]," +
            "\"policy\":\"strict\",\"policyVersion\":2,\"wouldDecide\":null,\"wouldDecideReasonCodes\":null},\"subjectErased\":false}";
        var (client, requests) = RecordingClient.Create(request => request.RequestUri!.AbsolutePath switch
        {
            Agents + "/verifications" => FakeHandler.Json("{\"success\":true,\"data\":[" + record + "],\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"cur_test_2\",\"totalCount\":null}}"),
            Agents + "/policy" => FakeHandler.Json("{\"success\":true,\"data\":{\"policy\":{\"preset\":\"observe\",\"version\":3," +
                "\"changedBy\":\"user-test\",\"changedAt\":\"2026-12-08T09:00:00.000Z\"},\"history\":[]}}"),
            _ => FakeHandler.Json("{\"success\":true,\"data\":" + record + "}"),
        });
        using (client)
        {
            var agents = client.Identity.Agents;
            var page = await agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters
            {
                Limit = 5,
                Classification = "verified_agent",
                MandateId = MandateId,
                Action = "transfer.fast",
                Recommendation = "deny",
                CreatedFrom = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
                CreatedTo = new DateTimeOffset(2026, 12, 8, 23, 59, 59, TimeSpan.Zero),
            });
            Assert.Equal(VerificationId, page.Items[0].GetProperty("verificationId").GetString());
            Assert.Equal("GET", requests[0].Method);
            Assert.StartsWith(Agents + "/verifications?limit=5&classification=verified_agent&mandateId=" + MandateId +
                "&action=transfer.fast&recommendation=deny&createdFrom=2026-12-01T00", requests[0].PathAndQuery);

            var one = await agents.GetVerificationAsync(VerificationId);
            Assert.True(one.GetProperty("bodyBound").GetBoolean());
            Assert.Equal(Agents + "/verifications/" + VerificationId, requests[1].PathAndQuery);

            var policy = await agents.GetPolicyAsync();
            Assert.Equal("observe", policy.GetProperty("policy").GetProperty("preset").GetString());
            Assert.Equal("GET", requests[2].Method);
            Assert.Equal(Agents + "/policy", requests[2].PathAndQuery);

            Assert.Contains("verificationId has an invalid format", await Refused(() => agents.GetVerificationAsync("agv_XYZ")));
            Assert.Contains("classification must be one of", await Refused(() =>
                agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { Classification = "human" })));
            Assert.Contains("recommendation must be one of", await Refused(() =>
                agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { Recommendation = "review" })));
            Assert.Contains("mandateId must be a UUID", await Refused(() =>
                agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { MandateId = "42" })));
            Assert.Contains("action has an invalid format", await Refused(() =>
                agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { Action = "Transfer" })));
            Assert.Contains("limit must be an integer", await Refused(() =>
                agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { Limit = 101 })));
            Assert.Contains("createdFrom cannot be after createdTo", await Refused(() => agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters
            {
                CreatedFrom = new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero),
                CreatedTo = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
            })));
            Assert.Equal(3, requests.Count);
        }
    }

    [Fact]
    public async Task NotFoundIsAnApiErrorWhetherTheStatusIs404OrTheEnvelopeSaysSo()
    {
        var calls = new (string Code, Func<LunixiClient, Task> Call)[]
        {
            (IdentityAgentErrorCodes.ConfirmationKeyNotFound, client => client.Identity.AgentConfirmationKeys.RevokeAsync(KeyId)),
            (IdentityAgentErrorCodes.MandateNotFound, client => client.Identity.AgentMandates.ListReservationsAsync(MandateId)),
            (IdentityAgentErrorCodes.ReservationNotFound, client => client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId)),
            (IdentityAgentErrorCodes.VerificationNotFound, client => client.Identity.Agents.GetVerificationAsync(VerificationId)),
        };
        foreach (var (code, call) in calls)
        {
            foreach (var status in new[] { HttpStatusCode.NotFound, HttpStatusCode.OK })
            {
                var (client, _) = RecordingClient.Create(_ => FakeHandler.Json(
                    "{\"success\":false,\"code\":\"" + code + "\",\"message\":\"Not found.\",\"meta\":{\"statusCode\":404}}", status));
                using (client)
                {
                    var error = await Assert.ThrowsAsync<LunixiApiException>(() => call(client));
                    Assert.Equal(404, error.StatusCode);
                    Assert.Equal(code, error.Code);
                }
            }
        }
    }

    [Fact]
    public async Task VerifySendsTheBodyDigestsAndPassesTheNewAnswerFieldsThrough()
    {
        const string answer = "{\"verificationId\":\"" + VerificationId + "\",\"snapshotId\":\"idsnp_test\",\"surface\":\"mcp\"," +
            "\"agent\":{\"classification\":\"verified_agent\"},\"bodyBound\":true,\"bodyDigestAlgorithm\":\"sha-256\"," +
            "\"recommendation\":{\"decision\":\"require_confirmation\",\"reasonCodes\":[\"confirmation_required\"],\"policy\":\"balanced\"," +
            "\"policyVersion\":1},\"futureBlock\":{\"nested\":[1,2]},\"replayed\":false}";
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":" + answer + "}"));
        using (client)
        {
            var digest = IdentityAgentsClient.ContentDigest("{\"hello\":\"world\"}");
            var result = await client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                Surface = "mcp",
                IdempotencyKey = "agk_test-0003",
                AgentProof = new IdentityAgentProof
                {
                    HttpSignature = new IdentityAgentHttpSignature
                    {
                        Method = "POST",
                        Authority = "shop.example.com",
                        Path = "/mcp",
                        Signature = "sig1=:ZmFrZQ==:",
                        SignatureInput = "sig1=(\"@method\" \"content-digest\")",
                        ContentDigest = digest,
                        BodyDigest = digest,
                    },
                },
            });
            Assert.True(result.GetProperty("bodyBound").GetBoolean());
            Assert.Equal("sha-256", result.GetProperty("bodyDigestAlgorithm").GetString());
            Assert.Equal("require_confirmation", result.GetProperty("recommendation").GetProperty("decision").GetString());
            Assert.Equal(2, result.GetProperty("futureBlock").GetProperty("nested").GetArrayLength());
            using var body = JsonDocument.Parse(Assert.Single(requests).Body!);
            var signature = body.RootElement.GetProperty("agentProof").GetProperty("httpSignature");
            Assert.Equal(digest, signature.GetProperty("contentDigest").GetString());
            Assert.Equal(digest, signature.GetProperty("bodyDigest").GetString());
        }
    }

    [Fact]
    public async Task VerifyRefusesBadBodyDigestsNamingTheField()
    {
        static IdentityAgentVerifyRequest WithDigests(string? content, string? bodyDigest) => new()
        {
            Surface = "mcp",
            IdempotencyKey = "agk_test-0004",
            AgentProof = new IdentityAgentProof
            {
                HttpSignature = new IdentityAgentHttpSignature
                {
                    Method = "POST",
                    Authority = "shop.example.com",
                    Path = "/mcp",
                    ContentDigest = content,
                    BodyDigest = bodyDigest,
                },
            },
        };
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{}}"));
        using (client)
        {
            var agents = client.Identity.Agents;
            var message = await Refused(() => agents.VerifyAsync(WithDigests(null, "sha=:ZmFrZQ==:")));
            Assert.Contains("agentProof.httpSignature.bodyDigest has an invalid format", message);
            Assert.DoesNotContain("ZmFrZQ", message);
            Assert.Contains("agentProof.httpSignature.bodyDigest is longer than 160",
                await Refused(() => agents.VerifyAsync(WithDigests(null, "sha-256=:" + new string('A', 160) + ":"))));
            Assert.Contains("bodyDigest has an invalid format",
                await Refused(() => agents.VerifyAsync(WithDigests(null, "sha-256=:k6I5cakU5erL8KjSUVTNownDwccvu5kU1Hxg88toFYg:extra"))));
            Assert.Contains("agentProof.httpSignature.contentDigest is longer",
                await Refused(() => agents.VerifyAsync(WithDigests(new string('c', 8193), null))));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public void ContentDigestIsSha256OverTheBodyBytesInStandardBase64()
    {
        Assert.Equal("sha-256=:47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=:", IdentityAgentsClient.ContentDigest(""));
        Assert.Equal("sha-256=:47DEQpj8HBSa+/TImW+5JCeuQeRkm5NMpJWZG3hSuFU=:", IdentityAgentsClient.ContentDigest(Array.Empty<byte>()));
        Assert.Equal("sha-256=:k6I5cakU5erL8KjSUVTNownDwccvu5kU1Hxg88toFYg=:", IdentityAgentsClient.ContentDigest("{\"hello\":\"world\"}"));
        Assert.Equal(IdentityAgentsClient.ContentDigest("{\"hello\":\"world\"}"),
            IdentityAgentsClient.ContentDigest(Encoding.UTF8.GetBytes("{\"hello\":\"world\"}")));
        Assert.Equal(IdentityAgentsClient.ContentDigest("ğ"), IdentityAgentsClient.ContentDigest(new byte[] { 0xc4, 0x9f }));
        Assert.Throws<LunixiConfigurationException>(() => IdentityAgentsClient.ContentDigest((string)null!));
        Assert.Throws<LunixiConfigurationException>(() => IdentityAgentsClient.ContentDigest((byte[])null!));
    }

    [Fact]
    public async Task ConfirmReservationRecordsTheAssertionAndTheHoldStaysOpen()
    {
        Assert.Equal("POST", IdentityRoutes.All["confirmAgentReservation"].Method);
        Assert.Equal(Agents + "/reservations/:reservationId/confirm", IdentityRoutes.All["confirmAgentReservation"].Path);
        Assert.Equal(new[] { "confirmation", "idempotencyKey" }, IdentityRoutes.All["confirmAgentReservation"].Required);
        Assert.Equal(new[] { "confirmation", "idempotencyKey" }, IdentityRoutes.AgentReservationConfirmFields);
        var names = IdentityRoutes.All.Keys.ToList();
        Assert.Equal(names.IndexOf("commitAgentReservation") + 1, names.IndexOf("confirmAgentReservation"));
        Assert.Equal(names.IndexOf("confirmAgentReservation") + 1, names.IndexOf("releaseAgentReservation"));
        Assert.Equal("confirmed", IdentityAgentValues.ReservationOutcomes[9]);

        var confirmed = Step.Replace("\"outcome\":\"committed\",\"applied\":true", "\"outcome\":\"confirmed\",\"applied\":true")
            .Replace("\"reservationStatus\":\"committed\"", "\"reservationStatus\":\"reserved\"")
            .Replace("\"userConfirmed\":true}", "\"userConfirmed\":true,\"futureField\":{\"x\":1}}");
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":" + confirmed + "}",
            "{\"success\":true,\"data\":" + confirmed.Replace("\"applied\":true", "\"applied\":false") + "}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            var first = await agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(), IdempotencyKey = "confirm-test-0001" });
            Assert.Equal("confirmed", first.GetProperty("outcome").GetString());
            Assert.Equal("reserved", first.GetProperty("reservationStatus").GetString());
            Assert.True(first.GetProperty("userConfirmed").GetBoolean());
            Assert.Equal(1, first.GetProperty("futureField").GetProperty("x").GetInt32());
            var again = await agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(), IdempotencyKey = "confirm-test-0002" });
            Assert.Equal("confirmed", again.GetProperty("outcome").GetString());
            Assert.False(again.GetProperty("applied").GetBoolean());

            Assert.Equal("POST", requests[0].Method);
            Assert.Equal(Agents + "/reservations/" + ReservationId + "/confirm", requests[0].PathAndQuery);
            Assert.Null(requests[0].IdempotencyKey);
            using var body = JsonDocument.Parse(requests[0].Body!);
            Assert.Equal(new[] { "confirmation", "idempotencyKey" }, body.RootElement.EnumerateObject().Select(member => member.Name).ToArray());
            Assert.Equal("webauthn", body.RootElement.GetProperty("confirmation").GetProperty("type").GetString());
            Assert.Equal("confirm-test-0001", body.RootElement.GetProperty("idempotencyKey").GetString());
        }
    }

    [Fact]
    public async Task ConfirmReservationRefusesBadInputNamingTheField()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{}}"));
        using (client)
        {
            var agents = client.Identity.Agents;
            var valid = new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(), IdempotencyKey = "confirm-test-0001" };
            Assert.Contains("reservationId must be a UUID", await Refused(() => agents.ConfirmReservationAsync("42", valid)));
            Assert.Contains("must be an object", await Refused(() => agents.ConfirmReservationAsync(ReservationId, null!)));
            Assert.Contains("confirmation is required", await Refused(() => agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { IdempotencyKey = "confirm-test-0001" })));
            Assert.Contains("idempotencyKey is required", await Refused(() => agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { Confirmation = Assertion() })));
            Assert.Contains("idempotencyKey has an invalid format", await Refused(() => agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(), IdempotencyKey = "short" })));
            var message = await Refused(() => agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(signature: "sig+value/"), IdempotencyKey = "confirm-test-0001" }));
            Assert.Contains("confirmation.signature has an invalid format", message);
            Assert.DoesNotContain("sig+value/", message);
            Assert.Contains("confirmation.challengeId must be a UUID", await Refused(() => agents.ConfirmReservationAsync(ReservationId,
                new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(challengeId: "42"), IdempotencyKey = "confirm-test-0001" })));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task ConfirmReservationNotFoundIsAnApiErrorWhetherTheStatusIs404OrTheEnvelopeSaysSo()
    {
        foreach (var status in new[] { HttpStatusCode.NotFound, HttpStatusCode.OK })
        {
            var (client, _) = RecordingClient.Create(_ => FakeHandler.Json(
                "{\"success\":false,\"code\":\"identity.agent_mandate.reservation_not_found\",\"message\":\"Not found.\",\"meta\":{\"statusCode\":404}}", status));
            using (client)
            {
                var error = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.Agents.ConfirmReservationAsync(ReservationId,
                    new IdentityAgentReservationConfirmRequest { Confirmation = Assertion(), IdempotencyKey = "confirm-test-0001" }));
                Assert.Equal(404, error.StatusCode);
                Assert.Equal(IdentityAgentErrorCodes.ReservationNotFound, error.Code);
            }
        }
    }
}
