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
        Assert.Equal(11, IdentityAgentErrorCodes.All.Count);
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
                Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example", ActorId = "assistant-01" },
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
            Assert.Contains("limits must be an object", await Refused(new IdentityAgentMandateCreateRequest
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
}
