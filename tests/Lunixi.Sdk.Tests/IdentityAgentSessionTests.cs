using System.Net;
using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// Agent sessions. Contract source: api-gateway <c>identity-agent.controller.ts</c> (the five session routes),
/// <c>identity-agent-mandate.controller.ts</c> (<c>GET :id/sessions</c>), <c>dtos/agent-session.dto.ts</c>,
/// <c>dtos/verify-agent.dto.ts</c> (<c>sessionToken</c>), <c>dtos/query-agent-verification.dto.ts</c> (<c>sessionId</c>);
/// identity-service <c>interfaces/agent-session.interface.ts</c>. Every id, token and reference here is made up.
/// </summary>
public class IdentityAgentSessionTests
{
    private const string MandateId = "3b2e8f4a-1c5d-4e7f-9a0b-c1d2e3f4a5b6";
    private const string SessionId = "5d6e7f80-9a1b-4c2d-8e3f-405162738495";
    private const string Sessions = "/api/v1/identity/agents/sessions";
    private const string Mandates = "/api/v1/identity/agent-mandates";
    private const string Token = "ags_TESTtokenTESTtokenTESTtokenTESTtokenTESTtok";

    private static string View(string status) =>
        "{\"id\":\"" + SessionId + "\",\"mandateId\":\"" + MandateId + "\",\"status\":\"" + status + "\",\"endReason\":" +
        (status == "ended" ? "\"logout\"" : "null") + ",\"agent\":{\"issuerId\":\"agent.example\",\"keyId\":\"kid-test\"}," +
        "\"createdAt\":\"2026-12-08T10:00:00.000Z\",\"expiresAt\":\"2026-12-08T10:15:00.000Z\",\"idleExpiresAt\":null," +
        "\"lastSeenAt\":null,\"endedAt\":null,\"endedBy\":null,\"verificationId\":\"agv_0123456789abcdef0123456789abcdef\"," +
        "\"subjectErased\":false}";

    private static IdentityAgentProof Proof() => new()
    {
        HttpSignature = new IdentityAgentHttpSignature
        {
            Signature = "sig1=:ZmFrZS1zaWduYXR1cmU=:",
            SignatureInput = "sig1=(\"@method\" \"@authority\" \"@path\");created=1765180800;nonce=\"n-test-1\"",
            SignatureAgent = "\"https://agent.example\"",
            Method = "post",
            Authority = "shop.example.com",
            Path = "/mcp",
        },
    };

    private static IdentityAgentSessionOpenRequest Login(int? ttl = null, int? idle = null, string? toolName = null, string? surface = "mcp",
        string? mandateId = MandateId, string? subjectRef = "customer-test-42", string? key = "login-test-0001") => new()
        {
            AgentProof = Proof(),
            Surface = surface,
            MandateId = mandateId,
            SubjectRef = subjectRef,
            IdempotencyKey = key,
            TtlSeconds = ttl,
            IdleTimeoutSeconds = idle,
            Context = toolName is null ? null : new IdentityAgentSessionContext { ToolName = toolName },
        };

    private static async Task<string> Refused(Func<Task> call)
        => (await Assert.ThrowsAsync<LunixiConfigurationException>(call)).Message;

    [Fact]
    public void TheSessionRoutesAndValuesAreOnTheTable()
    {
        Assert.Matches(@"\Aags_[A-Za-z0-9_-]{43}\z", Token);
        foreach (var (name, method, path) in new[]
        {
            ("openAgentSession", "POST", Sessions),
            ("introspectAgentSession", "POST", Sessions + "/introspect"),
            ("refreshAgentSession", "POST", Sessions + "/:sessionId/refresh"),
            ("endAgentSession", "POST", Sessions + "/:sessionId/end"),
            ("listAgentMandateSessions", "GET", Mandates + "/:mandateId/sessions"),
        })
        {
            Assert.Equal(method, IdentityRoutes.All[name].Method);
            Assert.Equal(path, IdentityRoutes.All[name].Path);
        }
        Assert.Equal(new[] { "agentProof", "surface", "mandateId", "subjectRef", "idempotencyKey" }, IdentityRoutes.All["openAgentSession"].Required);
        Assert.Equal(new[] { "ttlSeconds", "idleTimeoutSeconds", "context" }, IdentityRoutes.All["openAgentSession"].Optional);
        Assert.Equal(new[] { "sessionToken" }, IdentityRoutes.All["introspectAgentSession"].Required);
        Assert.Equal(new[] { "ttlSeconds" }, IdentityRoutes.All["refreshAgentSession"].Optional);
        Assert.Equal(new[] { "endReason" }, IdentityRoutes.All["endAgentSession"].Optional);
        Assert.Contains("sessionToken", IdentityRoutes.All["verifyAgent"].Optional);
        Assert.Contains("sessionId", IdentityRoutes.All["listAgentVerifications"].Query);
        Assert.Equal("sessionToken", IdentityRoutes.AgentVerifyFields[13]);
        Assert.Equal(new[] { "agentProof", "surface", "mandateId", "subjectRef", "idempotencyKey", "ttlSeconds", "idleTimeoutSeconds", "context" },
            IdentityRoutes.AgentSessionOpenFields);
        Assert.Equal(new[] { "sessionToken", "agentProof" }, IdentityRoutes.AgentSessionIntrospectFields);
        Assert.Equal(new[] { "toolName" }, IdentityRoutes.AgentSessionOpenContextFields);
        Assert.Equal(new[]
        {
            "identity.agent_session.invalid_input", "identity.agent_session.invalid_payload", "identity.agent_session.invalid_token",
            "identity.agent_session.not_found", "identity.agent_session.unavailable", "identity.agent_session.invalid_cursor",
            "identity.agent_session.invalid_status_filter",
        }, IdentityAgentErrorCodes.All.Skip(29).Take(7));
        Assert.Equal(new[] { "idempotencyKey", "ttlSeconds" }, IdentityRoutes.AgentSessionRefreshFields);
        Assert.Equal(new[] { "endReason" }, IdentityRoutes.AgentSessionEndFields);
        Assert.Equal(new[] { "active", "ended", "expired" }, IdentityAgentValues.SessionStatuses);
        Assert.Equal(new[] { "active", "ended", "expired", "not_found" }, IdentityAgentValues.SessionLookupStatuses);
        Assert.Equal(new[] { "logout", "mandate_revoked", "subject_erased", "expired", "idle_timeout", "ended_by_merchant" },
            IdentityAgentValues.SessionEndReasons);
        Assert.Equal(new[] { "logout", "ended_by_merchant" }, IdentityAgentValues.SessionRequestedEndReasons);
        Assert.Equal(new[] { "matched", "issuer_mismatch", "key_mismatch", "proof_failed", "proof_missing" }, IdentityAgentValues.SessionBindings);
        Assert.Equal(new[] { "session_not_active", "session_binding_mismatch", "session_limit", "catalog_version_unsupported" },
            IdentityAgentValues.ConsumptionSkipReasons.Skip(5).Take(4));
        Assert.Equal(new[] { "session_not_active", "session_binding_mismatch" }, IdentityAgentValues.RecommendationReasonCodes.Skip(5).Take(2));
        Assert.Equal(2, IdentityAgentValues.ActionCatalogVersion);
        Assert.Equal("auth", IdentityAgentValues.ActionFamilies[13]);
        Assert.Equal(new[] { "auth.login", "auth.token_refresh", "auth.logout", "auth.signup", "auth.password_reset", "auth.session_list" },
            IdentityAgentValues.Actions.Skip(70));
        Assert.Equal("access", IdentityAgentValues.ActionNatures[4]);
    }

    [Fact]
    public async Task OpenSessionSendsTheLoginAndReturnsTheTokenOnce()
    {
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":{\"verificationId\":\"agv_0123456789abcdef0123456789abcdef\",\"replayed\":false,\"session\":{" +
                "\"opened\":true,\"id\":\"" + SessionId + "\",\"mandateId\":\"" + MandateId + "\",\"token\":\"" + Token + "\"," +
                "\"tokenReturned\":true,\"expiresAt\":\"2026-12-08T10:15:00.000Z\",\"idleExpiresAt\":\"2026-12-08T10:05:00.000Z\"}}}",
            "{\"success\":true,\"data\":{\"replayed\":true,\"session\":{\"opened\":true,\"id\":\"" + SessionId + "\",\"mandateId\":\"" +
                MandateId + "\",\"tokenReturned\":false,\"expiresAt\":\"2026-12-08T10:15:00.000Z\",\"idleExpiresAt\":null}}}",
            "{\"success\":true,\"data\":{\"replayed\":false,\"session\":{\"opened\":false,\"reason\":\"session_limit\"}}}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            var first = await agents.OpenSessionAsync(Login(ttl: 900, idle: 300, toolName: "login"));
            Assert.True(first.GetProperty("session").GetProperty("opened").GetBoolean());
            Assert.Equal(Token, first.GetProperty("session").GetProperty("token").GetString());
            var replay = await agents.OpenSessionAsync(Login());
            Assert.True(replay.GetProperty("replayed").GetBoolean());
            Assert.False(replay.GetProperty("session").GetProperty("tokenReturned").GetBoolean());
            Assert.False(replay.GetProperty("session").TryGetProperty("token", out _));
            var refused = await agents.OpenSessionAsync(Login());
            Assert.False(refused.GetProperty("session").GetProperty("opened").GetBoolean());
            Assert.Equal("session_limit", refused.GetProperty("session").GetProperty("reason").GetString());

            Assert.Equal("POST", requests[0].Method);
            Assert.Equal(Sessions, requests[0].PathAndQuery);
            Assert.Null(requests[0].IdempotencyKey);
            using var body = JsonDocument.Parse(requests[0].Body!);
            var root = body.RootElement;
            Assert.Equal(IdentityRoutes.AgentSessionOpenFields, root.EnumerateObject().Select(member => member.Name).ToArray());
            Assert.Equal("POST", root.GetProperty("agentProof").GetProperty("httpSignature").GetProperty("method").GetString());
            Assert.Equal(MandateId, root.GetProperty("mandateId").GetString());
            Assert.Equal("customer-test-42", root.GetProperty("subjectRef").GetString());
            Assert.Equal(900, root.GetProperty("ttlSeconds").GetInt32());
            Assert.Equal(300, root.GetProperty("idleTimeoutSeconds").GetInt32());
            Assert.Equal("login", root.GetProperty("context").GetProperty("toolName").GetString());
            using var minimal = JsonDocument.Parse(requests[1].Body!);
            Assert.Equal(new[] { "agentProof", "surface", "mandateId", "subjectRef", "idempotencyKey" },
                minimal.RootElement.EnumerateObject().Select(member => member.Name).ToArray());
        }
    }

    [Fact]
    public async Task OpenSessionRefusesBadInputNamingTheField()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{}}"));
        using (client)
        {
            var agents = client.Identity.Agents;
            Assert.Contains("must be an object", await Refused(() => agents.OpenSessionAsync(null!)));
            Assert.Contains("surface must be one of", await Refused(() => agents.OpenSessionAsync(Login(surface: "web"))));
            Assert.Contains("mandateId must be a UUID", await Refused(() => agents.OpenSessionAsync(Login(mandateId: "42"))));
            Assert.Contains("subjectRef is required", await Refused(() => agents.OpenSessionAsync(Login(subjectRef: null))));
            var padded = await Refused(() => agents.OpenSessionAsync(Login(subjectRef: " customer-test-42")));
            Assert.Contains("subjectRef has an invalid format", padded);
            Assert.DoesNotContain("customer-test-42", padded);
            Assert.Contains("idempotencyKey has an invalid format", await Refused(() => agents.OpenSessionAsync(Login(key: "short"))));
            Assert.Contains("ttlSeconds must be an integer from 60 to 86400", await Refused(() => agents.OpenSessionAsync(Login(ttl: 59))));
            Assert.Contains("ttlSeconds must be an integer from 60 to 86400", await Refused(() => agents.OpenSessionAsync(Login(ttl: 86_401))));
            Assert.Contains("idleTimeoutSeconds must be an integer from 60 to 3600", await Refused(() => agents.OpenSessionAsync(Login(idle: 3_601))));
            Assert.Contains("context.toolName has an invalid format", await Refused(() => agents.OpenSessionAsync(Login(toolName: "log in"))));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task IntrospectSessionSendsTheTokenInTheBodyOnly()
    {
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":{\"session\":{\"status\":\"active\",\"id\":\"" + SessionId + "\",\"mandateId\":\"" + MandateId +
                "\",\"expiresAt\":\"2026-12-08T10:15:00.000Z\",\"idleExpiresAt\":null,\"binding\":\"matched\"},\"checkedAt\":\"2026-12-08T10:01:00.000Z\"}}",
            "{\"success\":true,\"data\":{\"session\":{\"status\":\"not_found\"},\"checkedAt\":\"2026-12-08T10:01:00.000Z\"}}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            var active = await agents.IntrospectSessionAsync(new IdentityAgentSessionIntrospectRequest { SessionToken = Token, AgentProof = Proof() });
            Assert.Equal("matched", active.GetProperty("session").GetProperty("binding").GetString());
            var unknown = await agents.IntrospectSessionAsync(new IdentityAgentSessionIntrospectRequest { SessionToken = Token });
            Assert.Equal("not_found", unknown.GetProperty("session").GetProperty("status").GetString());

            Assert.Equal(Sessions + "/introspect", requests[0].PathAndQuery);
            using var body = JsonDocument.Parse(requests[0].Body!);
            Assert.Equal(new[] { "sessionToken", "agentProof" }, body.RootElement.EnumerateObject().Select(member => member.Name).ToArray());
            Assert.Equal(Token, body.RootElement.GetProperty("sessionToken").GetString());
            using var bare = JsonDocument.Parse(requests[1].Body!);
            Assert.Equal(new[] { "sessionToken" }, bare.RootElement.EnumerateObject().Select(member => member.Name).ToArray());
            Assert.DoesNotContain(Token, new IdentityAgentSessionIntrospectRequest { SessionToken = Token }.ToString());

            foreach (var bad in new[] { "agt_" + Token[4..], Token[..46], Token + "A", Token[..46] + "=" })
            {
                var message = await Refused(() => agents.IntrospectSessionAsync(new IdentityAgentSessionIntrospectRequest { SessionToken = bad }));
                Assert.Contains("sessionToken has an invalid format", message);
                Assert.DoesNotContain(bad, message);
            }
            Assert.Contains("sessionToken is required", await Refused(() => agents.IntrospectSessionAsync(new IdentityAgentSessionIntrospectRequest())));
            Assert.Equal(2, requests.Count);
        }
    }

    [Fact]
    public async Task RefreshAndEndSession()
    {
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":{\"refreshed\":true,\"replayed\":false,\"session\":" + View("active") + "}}",
            "{\"success\":true,\"data\":{\"refreshed\":false,\"replayed\":false,\"reason\":\"session_not_active\",\"session\":" + View("expired") + "}}",
            "{\"success\":true,\"data\":{\"ended\":true,\"session\":" + View("ended") + "}}",
            "{\"success\":true,\"data\":{\"ended\":false,\"session\":" + View("ended") + "}}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            var refreshed = await agents.RefreshSessionAsync(SessionId,
                new IdentityAgentSessionRefreshRequest { IdempotencyKey = "refresh-test-0001", TtlSeconds = 1800 });
            Assert.True(refreshed.GetProperty("refreshed").GetBoolean());
            var notRefreshed = await agents.RefreshSessionAsync(SessionId, new IdentityAgentSessionRefreshRequest { IdempotencyKey = "refresh-test-0002" });
            Assert.Equal("session_not_active", notRefreshed.GetProperty("reason").GetString());
            var ended = await agents.EndSessionAsync(SessionId, new IdentityAgentSessionEndRequest { EndReason = "ended_by_merchant" });
            Assert.Equal("logout", ended.GetProperty("session").GetProperty("endReason").GetString());
            Assert.False((await agents.EndSessionAsync(SessionId)).GetProperty("ended").GetBoolean());

            Assert.Equal(Sessions + "/" + SessionId + "/refresh", requests[0].PathAndQuery);
            Assert.Equal(Sessions + "/" + SessionId + "/end", requests[2].PathAndQuery);
            Assert.Equal("{\"idempotencyKey\":\"refresh-test-0001\",\"ttlSeconds\":1800}", requests[0].Body);
            Assert.Equal("{\"idempotencyKey\":\"refresh-test-0002\"}", requests[1].Body);
            Assert.Equal("{\"endReason\":\"ended_by_merchant\"}", requests[2].Body);
            Assert.Equal("{}", requests[3].Body);

            Assert.Contains("sessionId must be a UUID", await Refused(() => agents.RefreshSessionAsync("42",
                new IdentityAgentSessionRefreshRequest { IdempotencyKey = "refresh-test-0003" })));
            Assert.Contains("idempotencyKey is required", await Refused(() => agents.RefreshSessionAsync(SessionId,
                new IdentityAgentSessionRefreshRequest())));
            Assert.Contains("ttlSeconds must be an integer from 60 to 86400", await Refused(() => agents.RefreshSessionAsync(SessionId,
                new IdentityAgentSessionRefreshRequest { IdempotencyKey = "refresh-test-0004", TtlSeconds = 30 })));
            Assert.Contains("sessionId must be a UUID", await Refused(() => agents.EndSessionAsync("42")));
            Assert.Contains("endReason must be one of", await Refused(() => agents.EndSessionAsync(SessionId,
                new IdentityAgentSessionEndRequest { EndReason = "expired" })));
            Assert.Equal(4, requests.Count);
        }

        var (missing, _) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":false,\"code\":\"identity.agent_session.not_found\",\"message\":\"Agent session not found.\"}", HttpStatusCode.NotFound));
        using (missing)
        {
            var error = await Assert.ThrowsAsync<LunixiApiException>(() => missing.Identity.Agents.EndSessionAsync(SessionId));
            Assert.Equal(404, error.StatusCode);
            Assert.Equal(IdentityAgentErrorCodes.SessionNotFound, error.Code);
        }
    }

    [Fact]
    public async Task ListSessionsOfAMandate()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":[" + View("active") + "]," +
            "\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"cur_test_9\",\"totalCount\":null}}"));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var page = await mandates.ListSessionsAsync(MandateId, new IdentityAgentSessionListFilters { Status = "active", Limit = 10 });
            Assert.Single(page.Items);
            Assert.Equal("cur_test_9", page.NextCursor);
            Assert.Equal(Mandates + "/" + MandateId + "/sessions?limit=10&status=active", requests[0].PathAndQuery);
            Assert.Contains("status must be one of", await Refused(() => mandates.ListSessionsAsync(MandateId,
                new IdentityAgentSessionListFilters { Status = "not_found" })));
            Assert.Contains("limit must be an integer from 1 to 100", await Refused(() => mandates.ListSessionsAsync(MandateId,
                new IdentityAgentSessionListFilters { Limit = 101 })));
            Assert.Contains("mandateId must be a UUID", await Refused(() => mandates.ListSessionsAsync("42")));
            Assert.Single(requests);
        }
    }

    [Fact]
    public async Task VerifyCarriesTheSessionTokenAndRecordsFilterBySession()
    {
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":{\"verificationId\":\"agv_0123456789abcdef0123456789abcdef\",\"replayed\":false," +
                "\"session\":{\"status\":\"active\",\"binding\":\"key_mismatch\"}}}",
            "{\"success\":true,\"data\":[{\"verificationId\":\"agv_0123456789abcdef0123456789abcdef\",\"sessionId\":\"" + SessionId + "\"}]," +
                "\"pageInfo\":{\"hasMore\":false,\"nextCursor\":null}}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            var answer = await agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = Proof(),
                Surface = "mcp",
                IdempotencyKey = "verify-session-0001",
                MandateId = MandateId,
                Action = "account.balance_read",
                SubjectRef = "customer-test-42",
                SessionToken = Token,
            });
            Assert.Equal("key_mismatch", answer.GetProperty("session").GetProperty("binding").GetString());
            using var body = JsonDocument.Parse(requests[0].Body!);
            Assert.Equal(Token, body.RootElement.GetProperty("sessionToken").GetString());
            var page = await agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { SessionId = SessionId });
            Assert.Equal(SessionId, page.Items[0].GetProperty("sessionId").GetString());
            Assert.Equal("/api/v1/identity/agents/verifications?sessionId=" + SessionId, requests[1].PathAndQuery);

            var message = await Refused(() => agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                Surface = "mcp",
                IdempotencyKey = "verify-session-0002",
                SessionToken = "ags_short",
            }));
            Assert.Contains("sessionToken has an invalid format", message);
            Assert.DoesNotContain("ags_short", message);
            Assert.Contains("sessionId must be a UUID", await Refused(() => agents.ListVerificationsAsync(
                new IdentityAgentVerificationListFilters { SessionId = "42" })));
            Assert.Equal(2, requests.Count);
        }
    }
}
