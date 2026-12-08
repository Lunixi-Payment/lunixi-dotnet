using System.Net;
using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// Contract source: api-gateway <c>identity-agent.controller.ts</c> / <c>dtos/verify-agent.dto.ts</c>
/// (POST /api/v1/identity/agents/verify) and <c>identity-agent-mandate.controller.ts</c> / <c>dtos/create-agent-mandate.dto.ts</c>
/// (/api/v1/identity/agent-mandates); the Node SDK's <c>identity-agent.test.js</c>. Every key, id, header and reference here is
/// made up.
/// </summary>
public class IdentityAgentTests
{
    private const string MandateId = "3b2e8f4a-1c5d-4e7f-9a0b-c1d2e3f4a5b6";
    private const string Mandates = "/api/v1/identity/agent-mandates";

    private static readonly IdentityAgentHttpSignature Signature = new()
    {
        Signature = "sig1=:ZmFrZS1zaWduYXR1cmUtZm9yLXRlc3Rz:",
        SignatureInput = "sig1=(\"@method\" \"@authority\" \"@path\" \"signature-agent\");created=1765180800;expires=1765181100;nonce=\"n-test-1\";keyid=\"kid-test\";tag=\"web-bot-auth\"",
        SignatureAgent = "\"https://agent.example\"",
        Method = "post",
        Authority = "shop.example.com",
        Path = "/mcp?session=abc",
    };

    private const string Verification =
        "{\"verificationId\":\"agv_0123456789abcdef0123456789abcdef\",\"snapshotId\":\"idsnp_agv_0123456789abcdef0123456789abcdef\"," +
        "\"surface\":\"mcp\",\"agent\":{\"classification\":\"verified_agent\",\"declaredBy\":\"signature\",\"inputModes\":[]," +
        "\"humanEvidence\":\"not_measured\",\"mandate\":{\"status\":\"valid\",\"userConfirmed\":false},\"evidence\":[],\"reasonCodes\":[]," +
        "\"observations\":[]},\"mandateConsumption\":{\"requested\":true,\"performed\":true,\"outcome\":\"allowed\",\"replayed\":false," +
        "\"status\":\"active\",\"remainingTotal\":\"187500\"},\"proof\":{\"verifiable\":true,\"token\":\"eyJhbGciOiJFUzI1NiJ9.e30.c2ln\"," +
        "\"alg\":\"ES256\",\"kid\":\"kid-es-1\"},\"computedAt\":\"2026-12-08T10:00:00.000Z\",\"expiresAt\":\"2026-12-08T10:05:00.000Z\",\"replayed\":false}";

    private const string Mandate =
        "{\"id\":\"" + MandateId + "\",\"status\":\"active\",\"subject\":{\"type\":\"account\",\"hash\":\"h_0f0f0f\"}," +
        "\"agent\":{\"issuerId\":\"agent.example\",\"actorId\":\"assistant-01\"},\"limits\":{\"perTransactionMax\":\"50000\"," +
        "\"totalMax\":\"200000\",\"currency\":\"TRY\",\"maxCount\":10},\"usage\":{\"consumedTotal\":\"0\",\"consumedCount\":0," +
        "\"remainingTotal\":\"200000\"},\"validUntil\":\"2027-01-08T00:00:00.000Z\",\"signingAlg\":\"HS256\",\"documentVerifiable\":false}";

    private static IdentityAgentVerifyRequest Base(string key = "agk_test-0002") => new() { Surface = "mcp", IdempotencyKey = key };

    private static IdentityAgentMandateCreateRequest ValidMandate() => new()
    {
        Subject = new IdentityAgentMandateSubject { Id = "customer-test-42" },
        Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },
        Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY" },
        ValidUntil = new DateTimeOffset(2027, 1, 8, 0, 0, 0, TimeSpan.Zero),
    };

    [Fact]
    public void RoutesAndValuesMatchTheNodeTable()
    {
        Assert.Equal("/api/v1/identity/agents/verify", IdentityRoutes.All["verifyAgent"].Path);
        Assert.Equal(new[] { "agentProof", "surface", "idempotencyKey" }, IdentityRoutes.All["verifyAgent"].Required);
        Assert.Equal(Mandates, IdentityRoutes.All["createAgentMandate"].Path);
        Assert.Equal(Mandates + "/:mandateId/revoke", IdentityRoutes.All["revokeAgentMandate"].Path);
        Assert.Equal(LunixiRoute.KeyNone, IdentityRoutes.All["verifyAgent"].IdempotencyKeyRule);
        Assert.Equal(new[] { "api", "mcp" }, IdentityAgentValues.Surfaces);
        Assert.Equal(49, IdentityAgentErrorCodes.All.Count);
        Assert.Equal("/api/v1/identity/agents/reservations/:reservationId/commit", IdentityRoutes.All["commitAgentReservation"].Path);
        Assert.Equal(new[] { "idempotencyKey" }, IdentityRoutes.All["releaseAgentReservation"].Required);
        Assert.Equal(76, IdentityAgentValues.Actions.Count);
        Assert.Equal(14, IdentityAgentValues.ActionFamilies.Count);
        Assert.Equal(31, IdentityAgentValues.MandateReasonCodes.Count);
        Assert.Equal(new[] { "reserved", "committed", "released", "expired", "rejected" }, IdentityAgentValues.ReservationStatuses);
        Assert.All(IdentityAgentValues.Actions, code => Assert.Contains(code.Split('.')[0], IdentityAgentValues.ActionFamilies));
        Assert.True(IdentityAgentValues.IsActionCode("custom:gift_card_order"));
        Assert.False(IdentityAgentValues.IsActionCode("Transfer.Fast"));
    }

    [Fact]
    public async Task VerifySendsTheForwardedSignatureMandateAndContextWithoutAnIdempotencyHeader()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":true,\"code\":\"identity.agent_verify.verified\",\"data\":" + Verification + "}"));
        using (client)
        {
            var result = await client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = new IdentityAgentProof { HttpSignature = Signature },
                Surface = "mcp",
                IdempotencyKey = "agk_test-0001",
                MandateId = MandateId,
                Amount = "12500",
                Currency = "TRY",
                SubjectRef = "customer-test-42",
                Context = new IdentityAgentVerifyContext { ToolName = "start_payment", ProductContext = "direct_api", RecipientRef = "merchant-order-1" },
                Consume = true,
            });
            Assert.Equal("verified_agent", result.GetProperty("agent").GetProperty("classification").GetString());
            var request = Assert.Single(requests);
            Assert.Equal("POST", request.Method);
            Assert.Equal("/api/v1/identity/agents/verify", request.PathAndQuery);
            Assert.Null(request.IdempotencyKey);
            Assert.False(request.Signed);
            using var body = JsonDocument.Parse(request.Body!);
            var root = body.RootElement;
            Assert.Equal("agk_test-0001", root.GetProperty("idempotencyKey").GetString());
            Assert.Equal(JsonValueKind.String, root.GetProperty("amount").ValueKind);
            Assert.Equal("12500", root.GetProperty("amount").GetString());
            var signature = root.GetProperty("agentProof").GetProperty("httpSignature");
            Assert.Equal("POST", signature.GetProperty("method").GetString());
            Assert.Equal("/mcp?session=abc", signature.GetProperty("path").GetString());
            Assert.True(root.GetProperty("consume").GetBoolean());
            Assert.Equal("direct_api", root.GetProperty("context").GetProperty("productContext").GetString());
        }
    }

    [Fact]
    public async Task NoProofIsAnEmptyAgentProofAndVerificationFailedIsAnAnswer()
    {
        var failed = Verification.Replace("\"verified_agent\"", "\"verification_failed\"")
            .Replace("\"proof\":{\"verifiable\":true,\"token\":\"eyJhbGciOiJFUzI1NiJ9.e30.c2ln\",\"alg\":\"ES256\",\"kid\":\"kid-es-1\"}",
                "\"proof\":{\"verifiable\":false,\"alg\":\"HS256\"}");
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":" + failed + "}"));
        using (client)
        {
            var result = await client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest { Surface = "api", IdempotencyKey = "order-7f3a-0001" });
            Assert.Equal("verification_failed", result.GetProperty("agent").GetProperty("classification").GetString());
            Assert.False(result.GetProperty("proof").GetProperty("verifiable").GetBoolean());
            Assert.False(result.GetProperty("proof").TryGetProperty("token", out _));
            using var body = JsonDocument.Parse(Assert.Single(requests).Body!);
            Assert.Equal("{}", body.RootElement.GetProperty("agentProof").GetRawText());
        }
    }

    [Fact]
    public async Task VerifyRefusesWhatTheGatewayRefusesBeforeSending()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var agents = client.Identity.Agents;
            async Task<string> Refused(IdentityAgentVerifyRequest request)
                => (await Assert.ThrowsAsync<LunixiConfigurationException>(() => agents.VerifyAsync(request))).Message;

            Assert.Contains("surface must be one of api, mcp", await Refused(new IdentityAgentVerifyRequest { Surface = "browser", IdempotencyKey = "agk_test-0002" }));
            Assert.Contains("idempotencyKey has an invalid format", await Refused(Base("short")));
            Assert.Contains("idempotencyKey is required", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp" }));
            Assert.Contains("amount is required with mandateId", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", MandateId = MandateId }));
            Assert.Contains("amount and currency go together", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Amount = "100" }));
            Assert.Contains("canonical string in minor units", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Amount = "12.50", Currency = "TRY" }));
            Assert.Contains("canonical string in minor units", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Amount = "0", Currency = "TRY" }));
            Assert.Contains("canonical string in minor units", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Amount = "0125", Currency = "TRY" }));
            Assert.Contains("currency has an invalid format", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Amount = "125", Currency = "try" }));
            Assert.Contains("mandateId must be a UUID", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", MandateId = "not-a-uuid", Amount = "1", Currency = "TRY" }));
            Assert.Contains("context.toolName", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Context = new IdentityAgentVerifyContext { ToolName = "bad name" } }));
            Assert.Contains("context.productContext must be one of", await Refused(new IdentityAgentVerifyRequest { Surface = "mcp", IdempotencyKey = "agk_test-0002", Context = new IdentityAgentVerifyContext { ProductContext = "checkout" } }));
            Assert.Contains("must start with", await Refused(new IdentityAgentVerifyRequest
            {
                Surface = "mcp",
                IdempotencyKey = "agk_test-0002",
                AgentProof = new IdentityAgentProof { HttpSignature = new IdentityAgentHttpSignature { Method = "POST", Authority = "shop.example.com", Path = "mcp" } },
            }));
            Assert.Contains("agentProof.httpSignature.method is required", await Refused(new IdentityAgentVerifyRequest
            {
                Surface = "mcp",
                IdempotencyKey = "agk_test-0002",
                AgentProof = new IdentityAgentProof { HttpSignature = new IdentityAgentHttpSignature { Authority = "shop.example.com", Path = "/mcp" } },
            }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => agents.VerifyAsync(null!));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task ErrorsNameTheFieldNeverTheSignatureOrReferenceValue()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            const string secret = "sig1=:c2VjcmV0LXNpZ25hdHVyZQ==:";
            var oversized = await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                Surface = "mcp",
                IdempotencyKey = "agk_test-0003",
                AgentProof = new IdentityAgentProof
                {
                    HttpSignature = new IdentityAgentHttpSignature
                    {
                        Signature = string.Concat(Enumerable.Repeat(secret, 400)),
                        Method = "POST",
                        Authority = "shop.example.com",
                        Path = "/mcp",
                    },
                },
            }));
            Assert.Contains("agentProof.httpSignature.signature", oversized.Message);
            Assert.DoesNotContain(secret, oversized.Message);
            var spaced = await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                Surface = "mcp",
                IdempotencyKey = "agk_test-0004",
                SubjectRef = " customer-with-space ",
            }));
            Assert.Contains("subjectRef", spaced.Message);
            Assert.DoesNotContain("customer-with-space", spaced.Message);
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task GatewayErrorsPassThrough()
    {
        var (conflict, _) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"code\":\"identity.agent_verify.idempotency_conflict\",\"message\":\"Idempotency key was already used with a different request.\"}",
            HttpStatusCode.Conflict));
        using (conflict)
        {
            var error = await Assert.ThrowsAsync<LunixiApiException>(() => conflict.Identity.Agents.VerifyAsync(Base("agk_test-0005")));
            Assert.Equal(409, error.StatusCode);
            Assert.Equal(IdentityAgentErrorCodes.VerifyIdempotencyConflict, error.Code);
        }
        var (down, _) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"code\":\"identity.agent_verify.verification_unavailable\",\"message\":\"Agent verification is temporarily unavailable.\"}",
            HttpStatusCode.ServiceUnavailable));
        using (down)
        {
            var error = await Assert.ThrowsAsync<LunixiApiException>(() => down.Identity.Agents.VerifyAsync(Base("agk_test-0006")));
            Assert.Equal(503, error.StatusCode);
            Assert.Equal(IdentityAgentErrorCodes.VerifyVerificationUnavailable, error.Code);
        }
    }

    [Fact]
    public async Task CreateSendsTheMandateWithStringLimits()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":true,\"code\":\"identity.agent_mandate.created\",\"data\":" + Mandate + "}"));
        using (client)
        {
            var mandate = await client.Identity.AgentMandates.CreateAsync(new IdentityAgentMandateCreateRequest
            {
                Subject = new IdentityAgentMandateSubject { Type = "account", Id = "customer-test-42" },
                Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },
                Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY", MaxCount = 10 },
                Scope = new IdentityAgentMandateScope { ProductContexts = ["direct_api"] },
                ValidUntil = new DateTimeOffset(2027, 1, 8, 0, 0, 0, TimeSpan.Zero),
            });
            Assert.False(mandate.GetProperty("documentVerifiable").GetBoolean());
            Assert.False(mandate.TryGetProperty("documentJws", out _));
            var request = Assert.Single(requests);
            Assert.Equal(Mandates, request.PathAndQuery);
            Assert.Null(request.IdempotencyKey);
            using var body = JsonDocument.Parse(request.Body!);
            Assert.Equal("{\"perTransactionMax\":\"50000\",\"totalMax\":\"200000\",\"currency\":\"TRY\",\"maxCount\":10}",
                body.RootElement.GetProperty("limits").GetRawText());
            Assert.Equal("2027-01-08T00:00:00.000Z", body.RootElement.GetProperty("validUntil").GetString());
            Assert.Equal("{\"type\":\"account\",\"id\":\"customer-test-42\"}", body.RootElement.GetProperty("subject").GetRawText());
            Assert.Equal("[\"direct_api\"]", body.RootElement.GetProperty("scope").GetProperty("productContexts").GetRawText());
            // A mandate is granted to the publisher's agent: only issuerId is sent.
            Assert.Equal("{\"issuerId\":\"agent.example\"}", body.RootElement.GetProperty("agent").GetRawText());
            // A mandate created before actors were removed still shows agent.actorId in the view.
            Assert.Equal("assistant-01", mandate.GetProperty("agent").GetProperty("actorId").GetString());
            // The request type has no way to name an agent actor (the server refuses agent.actorId).
            Assert.Null(typeof(IdentityAgentMandateAgent).GetProperty("ActorId"));
        }
    }

    [Fact]
    public async Task CreateRefusesBadLimitsAndFieldsBeforeSending()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            async Task<string> Refused(IdentityAgentMandateCreateRequest request)
                => (await Assert.ThrowsAsync<LunixiConfigurationException>(() => mandates.CreateAsync(request))).Message;
            var valid = ValidMandate();
            var limits = valid.Limits!;

            Assert.Contains("cannot exceed", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                ValidUntil = valid.ValidUntil,
                Limits = new IdentityAgentMandateLimits { PerTransactionMax = "300000", TotalMax = limits.TotalMax, Currency = "TRY" },
            }));
            Assert.Contains("limits.totalMax must be a canonical string", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                ValidUntil = valid.ValidUntil,
                Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "2000.00", Currency = "TRY" },
            }));
            Assert.Contains("limits.maxCount", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                ValidUntil = valid.ValidUntil,
                Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY", MaxCount = 0 },
            }));
            Assert.Contains("subject.type must be account", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = new IdentityAgentMandateSubject { Type = "email", Id = "x" },
                Agent = valid.Agent,
                Limits = valid.Limits,
                ValidUntil = valid.ValidUntil,
            }));
            Assert.Contains("scope.productContexts[0]", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                Limits = valid.Limits,
                ValidUntil = valid.ValidUntil,
                Scope = new IdentityAgentMandateScope { ProductContexts = ["checkout"] },
            }));
            Assert.Contains("scope.recipientRefs[1]", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                Limits = valid.Limits,
                ValidUntil = valid.ValidUntil,
                Scope = new IdentityAgentMandateScope { RecipientRefs = ["order-1", ""] },
            }));
            Assert.Contains("agent.issuerId", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = new IdentityAgentMandateAgent { IssuerId = "bad issuer" },
                Limits = valid.Limits,
                ValidUntil = valid.ValidUntil,
            }));
            Assert.Contains("validUntil is required", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                Limits = valid.Limits,
            }));
            Assert.Contains("a no-money mandate", await Refused(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                ValidUntil = valid.ValidUntil,
            }));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task GetListAndRevoke()
    {
        var page = 0;
        var (client, requests) = RecordingClient.Create(request =>
        {
            if (request.Method == HttpMethod.Get && request.RequestUri!.PathAndQuery.StartsWith(Mandates + "?", StringComparison.Ordinal))
            {
                page++;
                return FakeHandler.Json(page == 1
                    ? "{\"success\":true,\"data\":[" + Mandate + "],\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"cur_test_2\",\"totalCount\":null}}"
                    : "{\"success\":true,\"data\":[],\"pageInfo\":{\"hasMore\":false,\"nextCursor\":null,\"totalCount\":null}}");
            }
            if (request.Method == HttpMethod.Post)
                return FakeHandler.Json("{\"success\":true,\"data\":" + Mandate.Replace("\"active\"", "\"revoked\"") + "}");
            return FakeHandler.Json("{\"success\":true,\"data\":" + Mandate + "}");
        });
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var one = await mandates.GetAsync(MandateId);
            Assert.Equal(MandateId, one.GetProperty("id").GetString());
            Assert.Equal(Mandates + "/" + MandateId, requests[0].PathAndQuery);

            var first = await mandates.ListAsync(new IdentityAgentMandateListFilters { Limit = 1, Status = "active" });
            Assert.Equal(Mandates + "?limit=1&status=active", requests[1].PathAndQuery);
            Assert.Single(first.Items);
            Assert.Equal("cur_test_2", first.NextCursor);
            Assert.True(first.HasMore);

            var second = await mandates.ListAsync(new IdentityAgentMandateListFilters { Limit = 1, Cursor = first.NextCursor });
            Assert.Equal(Mandates + "?limit=1&cursor=cur_test_2", requests[2].PathAndQuery);
            Assert.False(second.HasMore);

            var revoked = await mandates.RevokeAsync(MandateId, "user_request");
            Assert.Equal("revoked", revoked.GetProperty("status").GetString());
            Assert.Equal(Mandates + "/" + MandateId + "/revoke", requests[3].PathAndQuery);
            Assert.Equal("{\"reason\":\"user_request\"}", requests[3].Body);
            await mandates.RevokeAsync(MandateId);
            Assert.Equal("{}", requests[4].Body);

            Assert.Contains("mandateId must be a UUID", (await Assert.ThrowsAsync<LunixiConfigurationException>(() => mandates.GetAsync("42"))).Message);
            Assert.Contains("limit must be an integer", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                mandates.ListAsync(new IdentityAgentMandateListFilters { Limit = 101 }))).Message);
            Assert.Contains("status must be one of", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                mandates.ListAsync(new IdentityAgentMandateListFilters { Status = "deleted" }))).Message);
            Assert.Contains("reason is longer than 256", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                mandates.RevokeAsync(MandateId, new string('r', 257)))).Message);
            Assert.Equal(5, requests.Count);
        }
    }

    [Fact]
    public async Task AMandateThatIsNotFoundThrowsAnApiErrorWith404()
    {
        var (client, _) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":false,\"code\":\"identity.agent_mandate.not_found\",\"message\":\"Agent mandate not found.\",\"meta\":{\"statusCode\":404}}"));
        using (client)
        {
            var get = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.AgentMandates.GetAsync(MandateId));
            Assert.Equal(404, get.StatusCode);
            Assert.Equal(IdentityAgentErrorCodes.MandateNotFound, get.Code);
            var revoke = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.AgentMandates.RevokeAsync(MandateId));
            Assert.Equal(IdentityAgentErrorCodes.MandateNotFound, revoke.Code);
            var list = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.AgentMandates.ListAsync());
            Assert.Equal(404, list.StatusCode);
        }
    }

    private const string ReservationId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private static readonly string Digest = "sha256:" + string.Concat(Enumerable.Repeat("0f", 32));
    private const string Step =
        "{\"mandateId\":\"" + MandateId + "\",\"reservationId\":\"" + ReservationId + "\",\"outcome\":\"committed\",\"applied\":true," +
        "\"replayed\":false,\"reservationStatus\":\"committed\",\"status\":\"active\",\"consumedTotal\":\"12500\",\"consumedCount\":1," +
        "\"availableTotal\":\"187500\"}";

    [Fact]
    public async Task VerifySendsReserveActionDigestAndTheScopeContext()
    {
        var reserved = Verification.Replace("\"proof\":", "\"mandateReservation\":{\"requested\":true,\"performed\":true,\"outcome\":\"allowed\"," +
            "\"reservationId\":\"" + ReservationId + "\",\"expiresAt\":\"2026-12-08T10:02:00.000Z\",\"reservationStatus\":\"reserved\"," +
            "\"replayed\":false,\"status\":\"active\",\"availableTotal\":\"187500\",\"futureField\":1},\"proof\":");
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":" + reserved + "}"));
        using (client)
        {
            var result = await client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = new IdentityAgentProof { HttpSignature = Signature },
                Surface = "mcp",
                IdempotencyKey = "agk_test-0007",
                MandateId = MandateId,
                Amount = "12500",
                Currency = "TRY",
                SubjectRef = "customer-test-42",
                Action = "transfer.fast",
                ArgumentsDigest = Digest,
                Reserve = true,
                ReserveTtlSeconds = 120,
                Context = new IdentityAgentVerifyContext
                {
                    AccountRef = "account-001",
                    LookbackDays = 0,
                    InstrumentRef = "instrument-001",
                    InstitutionRef = "institution-001",
                },
            });
            Assert.Equal(ReservationId, result.GetProperty("mandateReservation").GetProperty("reservationId").GetString());
            using var body = JsonDocument.Parse(Assert.Single(requests).Body!);
            var root = body.RootElement;
            Assert.True(root.GetProperty("reserve").GetBoolean());
            Assert.Equal(120, root.GetProperty("reserveTtlSeconds").GetInt32());
            Assert.Equal("transfer.fast", root.GetProperty("action").GetString());
            Assert.Equal(Digest, root.GetProperty("argumentsDigest").GetString());
            Assert.False(root.TryGetProperty("consume", out _));
            Assert.Equal("{\"accountRef\":\"account-001\",\"lookbackDays\":0,\"instrumentRef\":\"instrument-001\",\"institutionRef\":\"institution-001\"}",
                root.GetProperty("context").GetRawText());
        }
    }

    [Fact]
    public async Task AnActionThatMovesNoMoneyNeedsNoAmountWithAMandate()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":" + Verification + "}"));
        using (client)
        {
            foreach (var action in new[] { "account.balance_read", "custom:loyalty-lookup", "unlisted.read_only" })
                await client.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
                {
                    Surface = "mcp",
                    IdempotencyKey = "agk_test-0008",
                    MandateId = MandateId,
                    Action = action,
                });
            Assert.Equal(3, requests.Count);
            using var body = JsonDocument.Parse(requests[0].Body!);
            Assert.False(body.RootElement.TryGetProperty("amount", out _));
            Assert.False(body.RootElement.TryGetProperty("currency", out _));
        }
    }

    [Fact]
    public async Task VerifyRefusesTheNewFieldsBeforeSending()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var agents = client.Identity.Agents;
            async Task<string> Refused(IdentityAgentVerifyRequest request)
                => (await Assert.ThrowsAsync<LunixiConfigurationException>(() => agents.VerifyAsync(request))).Message;

            Assert.Contains("reserve and consume cannot both be true", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Reserve = true, Consume = true }));
            Assert.Contains("reserveTtlSeconds is only accepted with Reserve = true", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", ReserveTtlSeconds = 120 }));
            Assert.Contains("reserveTtlSeconds is only accepted with Reserve = true", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Reserve = false, ReserveTtlSeconds = 120 }));
            Assert.Contains("reserveTtlSeconds must be an integer from 10 to 900", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Reserve = true, ReserveTtlSeconds = 9 }));
            Assert.Contains("reserveTtlSeconds must be an integer from 10 to 900", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Reserve = true, ReserveTtlSeconds = 901 }));
            foreach (var action in new[] { "Transfer.Fast", "transfer", "custom:", "a.b.c" })
                Assert.Contains("action has an invalid format", await Refused(new IdentityAgentVerifyRequest
                { Surface = "mcp", IdempotencyKey = "agk_test-0002", Action = action }));
            foreach (var digest in new[] { "sha256:" + string.Concat(Enumerable.Repeat("0F", 32)), string.Concat(Enumerable.Repeat("0f", 32)) })
                Assert.Contains("argumentsDigest has an invalid format", await Refused(new IdentityAgentVerifyRequest
                { Surface = "mcp", IdempotencyKey = "agk_test-0002", ArgumentsDigest = digest }));
            Assert.Contains("amount and currency go together", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Action = "transfer.fast", Amount = "100" }));
            foreach (var days in new[] { -1, 3661 })
                Assert.Contains("context.lookbackDays", await Refused(new IdentityAgentVerifyRequest
                { Surface = "mcp", IdempotencyKey = "agk_test-0002", Context = new IdentityAgentVerifyContext { LookbackDays = days } }));
            var spaced = await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Context = new IdentityAgentVerifyContext { AccountRef = " account-with-space " } });
            Assert.Contains("context.accountRef", spaced);
            Assert.DoesNotContain("account-with-space", spaced);
            Assert.Contains("context.instrumentRef", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Context = new IdentityAgentVerifyContext { InstrumentRef = new string('i', 257) } }));
            Assert.Contains("context.institutionRef", await Refused(new IdentityAgentVerifyRequest
            { Surface = "mcp", IdempotencyKey = "agk_test-0002", Context = new IdentityAgentVerifyContext { InstitutionRef = " " } }));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task CommitAndReleaseGoToTheReservationRoutes()
    {
        var (client, requests) = RecordingClient.Create(request => FakeHandler.Json(request.RequestUri!.AbsolutePath.EndsWith("/release", StringComparison.Ordinal)
            ? "{\"success\":true,\"code\":\"identity.agent_mandate.release_rejected\",\"data\":" +
              Step.Replace("\"outcome\":\"committed\",\"applied\":true", "\"outcome\":\"reservation_committed\",\"applied\":false") + "}"
            : "{\"success\":true,\"code\":\"identity.agent_mandate.reservation_committed\",\"data\":" + Step + "}"));
        using (client)
        {
            var committed = await client.Identity.Agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest
            {
                Amount = "12500",
                ArgumentsDigest = Digest,
                IdempotencyKey = "commit-test-0001",
            });
            Assert.Equal("committed", committed.GetProperty("outcome").GetString());
            Assert.Equal("POST", requests[0].Method);
            Assert.Equal("/api/v1/identity/agents/reservations/" + ReservationId + "/commit", requests[0].PathAndQuery);
            Assert.Null(requests[0].IdempotencyKey);
            Assert.Equal("{\"amount\":\"12500\",\"argumentsDigest\":\"" + Digest + "\",\"idempotencyKey\":\"commit-test-0001\"}", requests[0].Body);

            var released = await client.Identity.Agents.ReleaseReservationAsync(ReservationId,
                new IdentityAgentReservationReleaseRequest { IdempotencyKey = "release-test-0001" });
            Assert.False(released.GetProperty("applied").GetBoolean());
            Assert.Equal("/api/v1/identity/agents/reservations/" + ReservationId + "/release", requests[1].PathAndQuery);
            Assert.Equal("{\"idempotencyKey\":\"release-test-0001\"}", requests[1].Body);

            await client.Identity.Agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0002" });
            Assert.Equal("{\"idempotencyKey\":\"commit-test-0002\"}", requests[2].Body);
        }
    }

    [Fact]
    public async Task CommitAndReleaseRefuseBadInputBeforeSending()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var agents = client.Identity.Agents;
            var commit = new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0001" };
            Assert.Contains("reservationId must be a UUID", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.CommitReservationAsync("42", commit))).Message);
            Assert.Contains("reservationId must be a UUID", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.ReleaseReservationAsync(null!, new IdentityAgentReservationReleaseRequest { IdempotencyKey = "release-test-0001" }))).Message);
            Assert.Contains("must be an object", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.CommitReservationAsync(ReservationId, null!))).Message);
            Assert.Contains("idempotencyKey has an invalid format", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest { IdempotencyKey = "x" }))).Message);
            Assert.Contains("amount must be a canonical string", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0001", Amount = "125.00" }))).Message);
            Assert.Contains("argumentsDigest", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0001", ArgumentsDigest = "sha256:abc" }))).Message);
            Assert.Contains("idempotencyKey is required", (await Assert.ThrowsAsync<LunixiConfigurationException>(() =>
                agents.ReleaseReservationAsync(ReservationId, new IdentityAgentReservationReleaseRequest()))).Message);
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task AReservationThatIsNotFoundThrowsAnApiErrorWith404()
    {
        const string notFound = "{\"success\":false,\"code\":\"identity.agent_mandate.reservation_not_found\"," +
            "\"message\":\"Agent mandate reservation not found.\",\"meta\":{\"statusCode\":404}}";
        foreach (var status in new[] { HttpStatusCode.NotFound, HttpStatusCode.OK })
        {
            var (client, _) = RecordingClient.Create(_ => FakeHandler.Json(notFound, status));
            using (client)
            {
                var commit = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.Agents.CommitReservationAsync(ReservationId,
                    new IdentityAgentReservationCommitRequest { IdempotencyKey = "commit-test-0001" }));
                Assert.Equal(404, commit.StatusCode);
                Assert.Equal(IdentityAgentErrorCodes.ReservationNotFound, commit.Code);
                var release = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.Agents.ReleaseReservationAsync(ReservationId,
                    new IdentityAgentReservationReleaseRequest { IdempotencyKey = "release-test-0001" }));
                Assert.Equal(404, release.StatusCode);
            }
        }
    }

    [Fact]
    public async Task CreateSendsActionsToolsAudienceVelocityAndConfirmationAbove()
    {
        var scoped = Mandate.Replace("\"documentVerifiable\":false}", "\"documentVerifiable\":false,\"actions\":[{\"code\":\"account.transactions_read\"," +
            "\"limits\":{\"dataScope\":{\"accountHashes\":[\"h_0a0a0a\"],\"lookbackDays\":90}}}],\"tools\":[\"read_transactions\"]," +
            "\"audience\":\"mcp.example.com\",\"velocity\":[{\"windowSeconds\":86400,\"maxCount\":5}],\"confirmationAbove\":\"0\"," +
            "\"actionCatalogVersion\":1,\"actionUsage\":{\"transfer.fast\":{\"consumedTotal\":\"0\",\"consumedCount\":0}},\"futureField\":true}");
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":" + scoped + "}"));
        using (client)
        {
            var valid = ValidMandate();
            var mandate = await client.Identity.AgentMandates.CreateAsync(new IdentityAgentMandateCreateRequest
            {
                Subject = valid.Subject,
                Agent = valid.Agent,
                Limits = valid.Limits,
                ValidUntil = valid.ValidUntil,
                Actions =
                [
                    new IdentityAgentMandateAction
                    {
                        Code = "transfer.fast",
                        Limits = new IdentityAgentActionLimits
                        {
                            PerTransactionMax = "25000",
                            TotalMax = "100000",
                            MaxCount = 20,
                            AllowList = new IdentityAgentActionAllowList
                            {
                                RecipientRefs = ["payee-001"],
                                InstrumentRefs = ["instrument-001"],
                                InstitutionRefs = ["institution-001"],
                            },
                        },
                        RequiresConfirmation = true,
                    },
                    new IdentityAgentMandateAction
                    {
                        Code = "account.transactions_read",
                        Limits = new IdentityAgentActionLimits { DataScope = new IdentityAgentActionDataScope { AccountRefs = ["account-001"], LookbackDays = 90 } },
                    },
                    new IdentityAgentMandateAction
                    {
                        Code = "custom:gift_card_order",
                        Attributes = new IdentityAgentActionAttributes { Nature = "money_movement", LimitForms = ["amount", "count"], Risk = "medium", Reversible = false },
                    },
                ],
                Tools = ["create_transfer", "read_transactions"],
                Audience = "mcp.example.com",
                Velocity =
                [
                    new IdentityAgentMandateVelocity { WindowSeconds = 86_400, MaxAmount = "100000", MaxCount = 5 },
                    new IdentityAgentMandateVelocity { WindowSeconds = 3_600, MaxCount = 2 },
                ],
                ConfirmationAbove = "0",
            });
            Assert.Equal(1, mandate.GetProperty("actionCatalogVersion").GetInt32());
            using var body = JsonDocument.Parse(Assert.Single(requests).Body!);
            var root = body.RootElement;
            Assert.Equal("{\"code\":\"transfer.fast\",\"limits\":{\"perTransactionMax\":\"25000\",\"totalMax\":\"100000\",\"maxCount\":20," +
                "\"allowList\":{\"recipientRefs\":[\"payee-001\"],\"instrumentRefs\":[\"instrument-001\"],\"institutionRefs\":[\"institution-001\"]}}," +
                "\"requiresConfirmation\":true}", root.GetProperty("actions")[0].GetRawText());
            Assert.Equal("{\"code\":\"account.transactions_read\",\"limits\":{\"dataScope\":{\"accountRefs\":[\"account-001\"],\"lookbackDays\":90}}}",
                root.GetProperty("actions")[1].GetRawText());
            Assert.Equal("{\"code\":\"custom:gift_card_order\",\"attributes\":{\"nature\":\"money_movement\",\"limitForms\":[\"amount\",\"count\"]," +
                "\"risk\":\"medium\",\"reversible\":false}}", root.GetProperty("actions")[2].GetRawText());
            Assert.Equal("[\"create_transfer\",\"read_transactions\"]", root.GetProperty("tools").GetRawText());
            Assert.Equal("mcp.example.com", root.GetProperty("audience").GetString());
            Assert.Equal("[{\"windowSeconds\":86400,\"maxAmount\":\"100000\",\"maxCount\":5},{\"windowSeconds\":3600,\"maxCount\":2}]",
                root.GetProperty("velocity").GetRawText());
            Assert.Equal("0", root.GetProperty("confirmationAbove").GetString());
        }
    }

    [Fact]
    public async Task CreateRefusesBadActionsToolsAndVelocityBeforeSending()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var valid = ValidMandate();
            IdentityAgentMandateCreateRequest With(
                IReadOnlyList<IdentityAgentMandateAction>? actions = null,
                IReadOnlyList<string>? tools = null,
                string? audience = null,
                IReadOnlyList<IdentityAgentMandateVelocity>? velocity = null,
                string? confirmationAbove = null) => new()
                {
                    Subject = valid.Subject,
                    Agent = valid.Agent,
                    Limits = valid.Limits,
                    ValidUntil = valid.ValidUntil,
                    Actions = actions,
                    Tools = tools,
                    Audience = audience,
                    Velocity = velocity,
                    ConfirmationAbove = confirmationAbove,
                };
            async Task<string> Refused(IdentityAgentMandateCreateRequest request)
                => (await Assert.ThrowsAsync<LunixiConfigurationException>(() => mandates.CreateAsync(request))).Message;
            IdentityAgentMandateAction Action(string code, IdentityAgentActionLimits? limits = null, IdentityAgentActionAttributes? attributes = null)
                => new() { Code = code, Limits = limits, Attributes = attributes };

            Assert.Contains("actions must be a list of 1 to 50 entries", await Refused(With(actions: [])));
            Assert.Contains("actions must be a list of 1 to 50 entries", await Refused(With(actions:
                Enumerable.Range(0, 51).Select(index => Action("custom:action-" + index)).ToList())));
            Assert.Contains("actions[0].code has an invalid format", await Refused(With(actions: [Action("Transfer")])));
            Assert.Contains("actions[1].code is listed twice", await Refused(With(actions: [Action("transfer.fast"), Action("transfer.fast")])));
            Assert.Contains("actions[0].attributes.nature must be one of", await Refused(With(actions:
                [Action("custom:x", attributes: new IdentityAgentActionAttributes { Nature = "payment" })])));
            Assert.Contains("actions[0].attributes.limitForms must be a list of 1 to 4 entries", await Refused(With(actions:
                [Action("custom:x", attributes: new IdentityAgentActionAttributes { LimitForms = [] })])));
            Assert.Contains("actions[0].attributes.limitForms[1] must be one of", await Refused(With(actions:
                [Action("custom:x", attributes: new IdentityAgentActionAttributes { LimitForms = ["amount", "size"] })])));
            Assert.Contains("actions[0].attributes.risk must be one of", await Refused(With(actions:
                [Action("custom:x", attributes: new IdentityAgentActionAttributes { Risk = "critical" })])));
            Assert.Contains("actions[0].limits.perTransactionMax cannot exceed", await Refused(With(actions:
                [Action("transfer.fast", new IdentityAgentActionLimits { PerTransactionMax = "300", TotalMax = "200" })])));
            Assert.Contains("actions[0].limits.totalMax must be a canonical string", await Refused(With(actions:
                [Action("transfer.fast", new IdentityAgentActionLimits { TotalMax = "0" })])));
            Assert.Contains("actions[0].limits.maxCount", await Refused(With(actions:
                [Action("transfer.fast", new IdentityAgentActionLimits { MaxCount = 0 })])));
            Assert.Contains("actions[0].limits.dataScope.lookbackDays must be an integer from 1 to 3660", await Refused(With(actions:
                [Action("account.balance_read", new IdentityAgentActionLimits { DataScope = new IdentityAgentActionDataScope { LookbackDays = 0 } })])));
            Assert.Contains("actions[0].limits.dataScope.accountRefs must be a list of 1 to 50 entries", await Refused(With(actions:
                [Action("account.balance_read", new IdentityAgentActionLimits { DataScope = new IdentityAgentActionDataScope { AccountRefs = [] } })])));
            Assert.Contains("actions[0].limits.dataScope needs", await Refused(With(actions:
                [Action("account.balance_read", new IdentityAgentActionLimits { DataScope = new IdentityAgentActionDataScope() })])));
            Assert.Contains("actions[0].limits.allowList needs", await Refused(With(actions:
                [Action("transfer.fast", new IdentityAgentActionLimits { AllowList = new IdentityAgentActionAllowList() })])));
            var spaced = await Refused(With(actions:
                [Action("transfer.fast", new IdentityAgentActionLimits { AllowList = new IdentityAgentActionAllowList { RecipientRefs = [" payee-secret "] } })]));
            Assert.Contains("actions[0].limits.allowList.recipientRefs[0]", spaced);
            Assert.DoesNotContain("payee-secret", spaced);
            Assert.Contains("tools must be a list of 1 to 50 entries", await Refused(With(tools: [])));
            Assert.Contains("tools[1] has an invalid format", await Refused(With(tools: ["ok", "bad tool"])));
            Assert.Contains("audience is longer than 260", await Refused(With(audience: new string('a', 261))));
            Assert.Contains("velocity must be a list of 1 to 5 entries", await Refused(With(velocity: [])));
            Assert.Contains("velocity must be a list of 1 to 5 entries", await Refused(With(velocity:
                Enumerable.Range(0, 6).Select(index => new IdentityAgentMandateVelocity { WindowSeconds = 60 + index, MaxCount = 1 }).ToList())));
            Assert.Contains("velocity[0].windowSeconds", await Refused(With(velocity: [new IdentityAgentMandateVelocity { WindowSeconds = 59, MaxCount = 1 }])));
            Assert.Contains("velocity[0].windowSeconds", await Refused(With(velocity: [new IdentityAgentMandateVelocity { WindowSeconds = 2_678_401, MaxCount = 1 }])));
            Assert.Contains("velocity[0].windowSeconds is required", await Refused(With(velocity: [new IdentityAgentMandateVelocity { MaxCount = 1 }])));
            Assert.Contains("velocity[0] needs maxAmount or maxCount", await Refused(With(velocity: [new IdentityAgentMandateVelocity { WindowSeconds = 3_600 }])));
            Assert.Contains("listed twice", await Refused(With(velocity:
            [
                new IdentityAgentMandateVelocity { WindowSeconds = 3_600, MaxCount = 1 },
                new IdentityAgentMandateVelocity { WindowSeconds = 3_600, MaxAmount = "100" },
            ])));
            Assert.Contains("velocity[0].maxAmount", await Refused(With(velocity: [new IdentityAgentMandateVelocity { WindowSeconds = 3_600, MaxAmount = "1e3" }])));
            foreach (var threshold in new[] { "-1", "01", "1.5" })
                Assert.Contains("confirmationAbove must be a non-negative canonical string", await Refused(With(confirmationAbove: threshold)));
            Assert.Empty(requests);
        }
    }
}
