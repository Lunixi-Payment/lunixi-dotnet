using System.Net;
using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// Agent controls: emergency stop and bulk revoke (P18), delegation chains (P20), trust layers and history (P19), endpoint
/// domains (K11), the shared publisher directory (P21) and mandates that move no money. Contract source: api-gateway
/// <c>identity-agent-mandate.controller.ts</c> (<c>revoke-all</c>, <c>:id/chain</c>, <c>:id/delegations</c>),
/// <c>identity-agent.controller.ts</c> (<c>policy/emergency-stop</c>, <c>issuers/:issuerId/history</c>, <c>endpoint-domains</c>,
/// <c>publisher-directory</c>), <c>dtos/create-agent-mandate.dto.ts</c>, <c>agent-policy.dto.ts</c>, <c>agent-registry.dto.ts</c>,
/// <c>verify-agent.dto.ts</c> (<c>include</c>); identity-service <c>agent-endpoint-domain.policy.ts</c>. Every id, reference and
/// domain here is made up.
/// </summary>
public class IdentityAgentControlsTests
{
    private const string MandateId = "3b2e8f4a-1c5d-4e7f-9a0b-c1d2e3f4a5b6";
    private const string ChildId = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";
    private const string DomainId = "1f2e3d4c-5b6a-4978-8a9b-0c1d2e3f4a5b";
    private const string Agents = "/api/v1/identity/agents";
    private const string Mandates = "/api/v1/identity/agent-mandates";

    private static string Ok(string data) => "{\"success\":true,\"data\":" + data + "}";

    private static async Task<string> Refused(Func<Task> call)
        => (await Assert.ThrowsAsync<LunixiConfigurationException>(call)).Message;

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

    private static IdentityAgentMandateCreateRequest Mandate(IdentityAgentMandateLimits? limits = null,
        IdentityAgentMandateDelegation? delegation = null, IReadOnlyList<IdentityAgentMandateAction>? actions = null,
        string issuer = "agent.example") => new()
        {
            Subject = new IdentityAgentMandateSubject { Id = "customer-test-42" },
            Agent = new IdentityAgentMandateAgent { IssuerId = issuer },
            Limits = limits,
            Actions = actions,
            Delegation = delegation,
            ValidUntil = new DateTimeOffset(2027, 1, 8, 0, 0, 0, TimeSpan.Zero),
        };

    private static IdentityAgentMandateLimits Money() => new() { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY" };

    private static string[] Names(string body)
    {
        using var document = JsonDocument.Parse(body);
        return document.RootElement.EnumerateObject().Select(member => member.Name).ToArray();
    }

    [Fact]
    public void TheControlRoutesAndValuesAreOnTheTable()
    {
        foreach (var (name, method, path) in new[]
        {
            ("revokeAllAgentMandates", "POST", Mandates + "/revoke-all"),
            ("searchAgentMandates", "POST", Mandates + "/search"),
            ("createAgentMandateDelegation", "POST", Mandates + "/:mandateId/delegations"),
            ("getAgentMandateChain", "GET", Mandates + "/:mandateId/chain"),
            ("getAgentEmergencyStop", "GET", Agents + "/policy/emergency-stop"),
            ("setAgentEmergencyStop", "PUT", Agents + "/policy/emergency-stop"),
            ("getAgentIssuerHistory", "GET", Agents + "/issuers/:issuerId/history"),
            ("listAgentEndpointDomains", "GET", Agents + "/endpoint-domains"),
            ("addAgentEndpointDomain", "POST", Agents + "/endpoint-domains"),
            ("removeAgentEndpointDomain", "DELETE", Agents + "/endpoint-domains/:domainId"),
            ("listAgentPublisherDirectory", "GET", Agents + "/publisher-directory"),
            ("enableAgentPublisherDirectoryEntry", "POST", Agents + "/publisher-directory/:directoryId/enable"),
            ("disableAgentPublisherDirectoryEntry", "DELETE", Agents + "/publisher-directory/:directoryId"),
        })
        {
            Assert.Equal(method, IdentityRoutes.All[name].Method);
            Assert.Equal(path, IdentityRoutes.All[name].Path);
        }
        Assert.DoesNotContain("limits", IdentityRoutes.All["createAgentMandate"].Required);
        Assert.Contains("delegation", IdentityRoutes.All["createAgentMandate"].Optional);
        Assert.Contains("parentMandateId", IdentityRoutes.All["listAgentMandates"].Query);
        Assert.Equal("include", IdentityRoutes.AgentVerifyFields[14]);
        Assert.Equal(new[] { "integrity", "delegation", "confirmation" }, IdentityRoutes.AgentMandateCreateFields.Skip(11));
        Assert.DoesNotContain("confirmation", IdentityRoutes.AgentDelegationCreateFields);
        Assert.Equal(new[] { "subjectRef", "issuerId", "reason" }, IdentityRoutes.AgentRevokeAllFields);
        Assert.Equal(new[] { "subjectRef", "status", "issuerId", "limit", "cursor" }, IdentityRoutes.AgentMandateSearchFields);
        Assert.Equal(new[] { "suspended", "reason" }, IdentityRoutes.AgentEmergencyStopFields);
        Assert.Equal(new[] { "agent_operations_suspended", "issuer_inactive", "parent_not_active", "amount_not_allowed" },
            IdentityAgentValues.MandateReasonCodes.Skip(27));
        Assert.Equal(new[] { "agent_operations_suspended", "issuer_inactive", "parent_not_active" },
            IdentityAgentValues.ReservationOutcomes.Skip(14));
        Assert.Equal("agent_operations_suspended", IdentityAgentValues.ConsumptionSkipReasons[9]);
        Assert.Equal("agent_operations_suspended", IdentityAgentValues.RecommendationReasonCodes[8]);
        Assert.Equal("mandate_revoked", IdentityAgentValues.ReservationReleaseReasons[3]);
        Assert.Equal(new[] { "trust", "agentHistory" }, IdentityAgentValues.VerifyIncludeValues);
        Assert.Equal(new[] { "verified", "unverified", "failed" }, IdentityAgentValues.TrustPublisherStates);
        Assert.Equal(10, IdentityAgentValues.EndpointDomainRejections.Count);
        Assert.Equal(new[]
        {
            "identity.agent_mandate.delegation_refused", "identity.agent_policy.invalid_input", "identity.agent_history.invalid_input",
            "identity.agent_history.issuer_not_found", "identity.agent_registry.invalid_input", "identity.agent_endpoint_domain.invalid_input",
            "identity.agent_endpoint_domain.limit_reached", "identity.agent_endpoint_domain.not_found",
            "identity.agent_publisher_directory.invalid_input", "identity.agent_publisher_directory.not_found",
            "identity.agent_publisher_directory.not_enabled", "identity.agent_publisher_directory.entry_suspended",
            "identity.agent_publisher_directory.issuer_conflict",
        }, IdentityAgentErrorCodes.All.Skip(36));
    }

    [Fact]
    public async Task RevokeAllRepeatsWhileHasMore()
    {
        var answers = new Queue<string>([
            Ok("{\"selector\":\"subject\",\"mandatesRevoked\":500,\"alreadyRevoked\":0,\"reservationsReleased\":3,\"sessionsEnded\":2," +
                "\"processed\":500,\"hasMore\":true,\"batchLimit\":500}"),
            Ok("{\"selector\":\"subject\",\"mandatesRevoked\":4,\"alreadyRevoked\":1,\"reservationsReleased\":0,\"sessionsEnded\":0," +
                "\"processed\":5,\"hasMore\":false,\"batchLimit\":500}"),
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var request = new IdentityAgentMandateRevokeAllRequest { SubjectRef = "customer-test-42", Reason = "customer_request" };
            var revoked = 0;
            JsonElement result;
            do
            {
                result = await mandates.RevokeAllAsync(request);
                revoked += result.GetProperty("mandatesRevoked").GetInt32();
            } while (result.GetProperty("hasMore").GetBoolean());
            Assert.Equal(504, revoked);
            Assert.Equal(2, requests.Count);
            Assert.Equal(Mandates + "/revoke-all", requests[0].PathAndQuery);
            Assert.Equal(new[] { "subjectRef", "reason" }, Names(requests[0].Body!));
            Assert.Equal(requests[0].Body, requests[1].Body);

            Assert.Contains("Exactly one of subjectRef and issuerId", await Refused(() => mandates.RevokeAllAsync(new IdentityAgentMandateRevokeAllRequest())));
            Assert.Contains("Exactly one", await Refused(() => mandates.RevokeAllAsync(
                new IdentityAgentMandateRevokeAllRequest { SubjectRef = "customer-test-42", IssuerId = "agent.example" })));
            var padded = await Refused(() => mandates.RevokeAllAsync(new IdentityAgentMandateRevokeAllRequest { SubjectRef = " customer-test-42" }));
            Assert.Contains("subjectRef has an invalid format", padded);
            Assert.DoesNotContain("customer-test-42", padded);
            await Refused(() => mandates.RevokeAllAsync(new IdentityAgentMandateRevokeAllRequest { IssuerId = "bad issuer" }));
            Assert.Equal(2, requests.Count);
        }
    }

    [Fact]
    public async Task SearchPostsTheCustomerIdInTheBodyAndReturnsAPage()
    {
        var answers = new Queue<string>([
            "{\"success\":true,\"data\":[{\"id\":\"" + MandateId + "\",\"status\":\"active\"}],\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"cur_test_2\"}}",
            "{\"success\":true,\"data\":[],\"pageInfo\":{\"hasMore\":false}}",
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var page = await mandates.SearchAsync(new IdentityAgentMandateSearchRequest
            {
                SubjectRef = "customer-test-42",
                Status = "active",
                IssuerId = "agent.example",
                Limit = 20,
                Cursor = "cur_test_1",
            });
            Assert.Equal(Mandates + "/search", requests[0].PathAndQuery);
            Assert.DoesNotContain("customer-test-42", requests[0].PathAndQuery);
            Assert.Equal(new[] { "subjectRef", "status", "issuerId", "limit", "cursor" }, Names(requests[0].Body!));
            using (var sent = JsonDocument.Parse(requests[0].Body!))
            {
                Assert.Equal("customer-test-42", sent.RootElement.GetProperty("subjectRef").GetString());
                Assert.Equal(20, sent.RootElement.GetProperty("limit").GetInt32());
            }
            Assert.Equal(MandateId, page.Items[0].GetProperty("id").GetString());
            Assert.True(page.HasMore);
            Assert.Equal("cur_test_2", page.NextCursor);
            await mandates.SearchAsync(new IdentityAgentMandateSearchRequest { SubjectRef = "customer-test-42" });
            Assert.Equal(new[] { "subjectRef" }, Names(requests[1].Body!));

            Assert.Contains("subjectRef is required", await Refused(() => mandates.SearchAsync(new IdentityAgentMandateSearchRequest())));
            var padded = await Refused(() => mandates.SearchAsync(new IdentityAgentMandateSearchRequest { SubjectRef = " customer-test-42" }));
            Assert.Contains("subjectRef has an invalid format", padded);
            Assert.DoesNotContain("customer-test-42", padded);
            Assert.Contains("status must be one of", await Refused(() => mandates.SearchAsync(
                new IdentityAgentMandateSearchRequest { SubjectRef = "customer-test-42", Status = "paused" })));
            Assert.Contains("issuerId has an invalid format", await Refused(() => mandates.SearchAsync(
                new IdentityAgentMandateSearchRequest { SubjectRef = "customer-test-42", IssuerId = "bad issuer" })));
            Assert.Contains("limit must be an integer from 1 to 100", await Refused(() => mandates.SearchAsync(
                new IdentityAgentMandateSearchRequest { SubjectRef = "customer-test-42", Limit = 101 })));
            Assert.Equal(2, requests.Count);
        }
    }

    [Fact]
    public async Task EmergencyStopNeedsAReasonToTurnOn()
    {
        var answers = new Queue<string>([
            Ok("{\"changed\":true,\"suspended\":true,\"version\":4,\"changedBy\":\"api_key:mk_test\",\"changedAt\":\"2026-12-08T10:00:00.000Z\"," +
                "\"reason\":\"suspected agent abuse\",\"history\":[]}"),
            Ok("{\"suspended\":false,\"version\":null,\"changedBy\":null,\"changedAt\":null,\"reason\":null,\"history\":[]}"),
            Ok("{\"changed\":true,\"suspended\":false,\"version\":5,\"history\":[]}"),
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            var set = await agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = true, Reason = "suspected agent abuse" });
            Assert.True(set.GetProperty("changed").GetBoolean());
            Assert.Equal(JsonValueKind.Null, (await agents.GetEmergencyStopAsync()).GetProperty("version").ValueKind);
            // A blank reason is dropped when turning the stop off.
            await agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = false, Reason = "   " });
            Assert.Equal("PUT", requests[0].Method);
            Assert.Equal(Agents + "/policy/emergency-stop", requests[0].PathAndQuery);
            Assert.Equal(new[] { "suspended", "reason" }, Names(requests[0].Body!));
            Assert.Equal("GET", requests[1].Method);
            Assert.Equal(new[] { "suspended" }, Names(requests[2].Body!));

            Assert.Contains("reason is required", await Refused(() => agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = true })));
            await Refused(() => agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = true, Reason = "   " }));
            await Refused(() => agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = true, Reason = new string('r', 257) }));
            Assert.Equal(3, requests.Count);
        }
    }

    [Fact]
    public async Task DelegationChainAndParentFilter()
    {
        var answers = new Queue<string>([
            Ok("{\"id\":\"" + MandateId + "\",\"delegation\":{\"allowed\":true,\"maxDepth\":2}}"),
            Ok("{\"id\":\"" + ChildId + "\",\"parentMandateId\":\"" + MandateId + "\",\"rootMandateId\":\"" + MandateId +
                "\",\"depth\":1,\"delegatedByIssuerId\":\"agent.example\",\"replayed\":false}"),
            Ok("{\"mandateId\":\"" + ChildId + "\",\"depth\":1,\"ancestors\":[{\"id\":\"" + MandateId + "\",\"depth\":0,\"status\":\"active\"," +
                "\"agentIssuerId\":\"agent.example\",\"delegatedByIssuerId\":null,\"validUntil\":\"2027-01-08T00:00:00.000Z\"}],\"children\":[]," +
                "\"childrenHasMore\":false}"),
            "{\"success\":true,\"data\":[],\"pageInfo\":{\"hasMore\":false,\"nextCursor\":null}}",
            Ok("{\"id\":\"" + ChildId + "\",\"replayed\":true}"),
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            await mandates.CreateAsync(Mandate(Money(), new IdentityAgentMandateDelegation { Allowed = true, MaxDepth = 2 }));
            var child = await mandates.CreateDelegationAsync(MandateId, new IdentityAgentMandateDelegationRequest
            {
                Mandate = Mandate(new IdentityAgentMandateLimits { PerTransactionMax = "10000", TotalMax = "50000", Currency = "TRY" },
                    issuer: "partner-agent.example"),
                AgentProof = Proof(),
                IdempotencyKey = "delegate-0001",
            });
            Assert.Equal(1, child.GetProperty("depth").GetInt32());
            Assert.Equal(1, (await mandates.GetChainAsync(ChildId)).GetProperty("ancestors").GetArrayLength());
            await mandates.ListAsync(new IdentityAgentMandateListFilters { ParentMandateId = MandateId });
            await mandates.CreateDelegationAsync(MandateId, new IdentityAgentMandateDelegationRequest
            {
                Mandate = Mandate(actions: [new IdentityAgentMandateAction { Code = "account.balance_read" }], issuer: "partner-agent.example"),
                AgentProof = Proof(),
                IdempotencyKey = "delegate-0002",
            });

            using (var parent = JsonDocument.Parse(requests[0].Body!))
            {
                Assert.Equal(2, parent.RootElement.GetProperty("delegation").GetProperty("maxDepth").GetInt32());
            }
            Assert.Equal(Mandates + "/" + MandateId + "/delegations", requests[1].PathAndQuery);
            var names = Names(requests[1].Body!);
            Assert.Contains("agentProof", names);
            Assert.Contains("idempotencyKey", names);
            Assert.DoesNotContain("confirmation", names);
            Assert.Equal(Mandates + "/" + ChildId + "/chain", requests[2].PathAndQuery);
            Assert.Equal(Mandates + "?parentMandateId=" + MandateId, requests[3].PathAndQuery);
            Assert.DoesNotContain("limits", Names(requests[4].Body!));

            Assert.Contains("agentProof is required", await Refused(() => mandates.CreateDelegationAsync(MandateId,
                new IdentityAgentMandateDelegationRequest { Mandate = Mandate(Money()), IdempotencyKey = "delegate-0003" })));
            Assert.Contains("agentProof.httpSignature is required", await Refused(() => mandates.CreateDelegationAsync(MandateId,
                new IdentityAgentMandateDelegationRequest
                {
                    Mandate = Mandate(Money()),
                    AgentProof = new IdentityAgentProof(),
                    IdempotencyKey = "delegate-0003",
                })));
            // The no-money rule applies to a delegation as to a create.
            Assert.Contains("a no-money mandate", await Refused(() => mandates.CreateDelegationAsync(MandateId,
                new IdentityAgentMandateDelegationRequest { Mandate = Mandate(), AgentProof = Proof(), IdempotencyKey = "delegate-0003" })));
            Assert.Contains("delegation.maxDepth must be an integer from 1 to 3", await Refused(() =>
                mandates.CreateAsync(Mandate(Money(), new IdentityAgentMandateDelegation { Allowed = true, MaxDepth = 4 }))));
            await Refused(() => mandates.CreateAsync(Mandate(Money(), new IdentityAgentMandateDelegation { Allowed = true })));
            await Refused(() => mandates.CreateAsync(Mandate(Money(), new IdentityAgentMandateDelegation { Allowed = false, MaxDepth = 1 })));
            Assert.Equal(5, requests.Count);
        }
    }

    [Fact]
    public async Task AMandateWithoutMoneyNeedsActions()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(Ok("{\"id\":\"" + MandateId + "\",\"limits\":{" +
            "\"perTransactionMax\":null,\"totalMax\":null,\"currency\":null,\"maxCount\":null}}")));
        using (client)
        {
            var mandates = client.Identity.AgentMandates;
            var answer = await mandates.CreateAsync(Mandate(actions: [new IdentityAgentMandateAction { Code = "account.balance_read" }]));
            Assert.Equal(JsonValueKind.Null, answer.GetProperty("limits").GetProperty("currency").ValueKind);
            Assert.DoesNotContain("limits", Names(requests[0].Body!));
            Assert.Contains("a no-money mandate", await Refused(() => mandates.CreateAsync(Mandate())));
            await Refused(() => mandates.CreateAsync(Mandate(new IdentityAgentMandateLimits { MaxCount = 5 })));
            await Refused(() => mandates.CreateAsync(Mandate(actions: [new IdentityAgentMandateAction { Code = "custom:read_points" }])));
            await Refused(() => mandates.CreateAsync(Mandate(actions: [new IdentityAgentMandateAction { Code = "account.unknown_read" }])));
            var reads = Mandate(actions: [new IdentityAgentMandateAction { Code = "account.balance_read" }]);
            Assert.Contains("confirmationAbove needs the money limits", await Refused(() => mandates.CreateAsync(new IdentityAgentMandateCreateRequest
            {
                Subject = reads.Subject,
                Agent = reads.Agent,
                Actions = reads.Actions,
                ValidUntil = reads.ValidUntil,
                ConfirmationAbove = "0",
            })));
            Assert.Contains("velocity[0].maxAmount needs the money limits", await Refused(() => mandates.CreateAsync(new IdentityAgentMandateCreateRequest
            {
                Subject = reads.Subject,
                Agent = reads.Agent,
                Actions = reads.Actions,
                ValidUntil = reads.ValidUntil,
                Velocity = [new IdentityAgentMandateVelocity { WindowSeconds = 3600, MaxAmount = "1000" }],
            })));
            Assert.Single(requests);
        }
    }

    [Fact]
    public async Task VerifyIncludeAndIssuerHistory()
    {
        var (client, requests) = RecordingClient.Create(request => request.RequestUri!.OriginalString.Contains("unknown.example")
            ? FakeHandler.Json("{\"success\":false,\"code\":\"identity.agent_history.issuer_not_found\",\"message\":\"Agent issuer not found.\"}",
                HttpStatusCode.NotFound)
            : FakeHandler.Json(Ok("{\"trust\":{\"publisher\":\"verified\",\"session\":{\"status\":\"not_presented\"},\"bodyBound\":false," +
                "\"userConfirmed\":false,\"history\":null},\"agentHistory\":null}")));
        using (client)
        {
            var agents = client.Identity.Agents;
            var evidence = await agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = Proof(),
                Surface = "mcp",
                IdempotencyKey = "verify-test-0001",
                Include = ["trust", "agentHistory"],
            });
            Assert.Equal("verified", evidence.GetProperty("trust").GetProperty("publisher").GetString());
            using (var body = JsonDocument.Parse(requests[0].Body!))
            {
                Assert.Equal(new[] { "trust", "agentHistory" },
                    body.RootElement.GetProperty("include").EnumerateArray().Select(value => value.GetString()));
            }
            await agents.GetIssuerHistoryAsync("agent.example/v1:bot@x", "kid-test");
            // The same bytes as Node's encodeURIComponent("agent.example/v1:bot@x").
            Assert.EndsWith(Agents + "/issuers/agent.example%2Fv1%3Abot%40x/history?keyId=kid-test", requests[1].Uri.OriginalString);
            var missing = await Assert.ThrowsAsync<LunixiApiException>(() => agents.GetIssuerHistoryAsync("unknown.example"));
            Assert.Equal(404, missing.StatusCode);
            Assert.Equal(IdentityAgentErrorCodes.HistoryIssuerNotFound, missing.Code);

            await Refused(() => agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = Proof(),
                Surface = "mcp",
                IdempotencyKey = "verify-test-0001",
                Include = ["score"],
            }));
            await Refused(() => agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = Proof(),
                Surface = "mcp",
                IdempotencyKey = "verify-test-0001",
                Include = ["trust", "agentHistory", "trust"],
            }));
            Assert.Contains("include[1] is listed twice", await Refused(() => agents.VerifyAsync(new IdentityAgentVerifyRequest
            {
                AgentProof = Proof(),
                Surface = "mcp",
                IdempotencyKey = "verify-test-0001",
                Include = ["trust", "trust"],
            })));
            await Refused(() => agents.GetIssuerHistoryAsync("bad issuer"));
            await Refused(() => agents.GetIssuerHistoryAsync("agent.example", "bad key"));
            Assert.Equal(3, requests.Count);
        }
    }

    [Fact]
    public async Task EndpointDomainsFollowTheServerRules()
    {
        var domain = "{\"id\":\"" + DomainId + "\",\"domain\":\"mcp.shop.example\",\"createdBy\":\"api_key:mk_test\"," +
            "\"createdAt\":\"2026-12-08T10:00:00.000Z\"}";
        var answers = new Queue<string>([
            Ok("{\"items\":[" + domain + "],\"maxItems\":50}"), Ok("{\"added\":true,\"domain\":" + domain + "}"),
            Ok("{\"removed\":true,\"domain\":" + domain + "}"),
        ]);
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answers.Dequeue()));
        using (client)
        {
            var agents = client.Identity.Agents;
            Assert.Equal(50, (await agents.ListEndpointDomainsAsync()).GetProperty("maxItems").GetInt32());
            Assert.True((await agents.AddEndpointDomainAsync(new IdentityAgentEndpointDomainRequest { Domain = "MCP.Shop.Example" }))
                .GetProperty("added").GetBoolean());
            Assert.True((await agents.RemoveEndpointDomainAsync(DomainId)).GetProperty("removed").GetBoolean());
            Assert.Contains("\"MCP.Shop.Example\"", requests[1].Body);
            Assert.Equal("DELETE", requests[2].Method);
            Assert.Equal(Agents + "/endpoint-domains/" + DomainId, requests[2].PathAndQuery);

            foreach (var (raw, reason) in new[]
            {
                ("", "required"), (new string('a', 261), "too_long"), ("https://mcp.shop.example", "scheme_not_allowed"),
                ("mcp.shop .example", "whitespace_not_allowed"), ("*.shop.example", "wildcard_not_allowed"),
                ("user@shop.example", "userinfo_not_allowed"), ("shop.example/mcp", "path_not_allowed"), ("[::1]", "ip_literal_not_allowed"),
                ("shop.example:0", "invalid_port"), ("shop.example:65536", "invalid_port"), ("10.0.0.1", "ip_literal_not_allowed"),
                ("::1", "ip_literal_not_allowed"), ("localhost", "invalid_hostname"), ("-shop.example", "invalid_hostname"),
                ("shop.123", "invalid_hostname"), ("sh_op.example", "invalid_hostname"),
            })
                Assert.Contains($"({reason})", await Refused(() => agents.AddEndpointDomainAsync(new IdentityAgentEndpointDomainRequest { Domain = raw })));
            await Refused(() => agents.RemoveEndpointDomainAsync("domain-1"));
            Assert.Equal(3, requests.Count);
        }
        var (accepting, sent) = RecordingClient.Create(_ => FakeHandler.Json(Ok("{\"added\":false}")));
        using (accepting)
        {
            foreach (var valid in new[] { "mcp.shop.example", "api.shop.example:8443", "shop.example.", " a-b.example:443 " })
                await accepting.Identity.Agents.AddEndpointDomainAsync(new IdentityAgentEndpointDomainRequest { Domain = valid });
            Assert.Equal(4, sent.Count);
        }
    }

    [Fact]
    public async Task PublisherDirectory()
    {
        var entry = "{\"directoryId\":\"example-agent\",\"displayName\":\"Example Agent\",\"issuerId\":\"agent.example\"," +
            "\"signatureAgent\":\"https://agent.example\",\"keyDirectoryUrl\":\"https://agent.example/keys\",\"status\":\"listed\"," +
            "\"enabled\":true,\"issuerStatus\":\"active\",\"updatedAt\":\"2026-12-08T10:00:00.000Z\"}";
        var answers = new Queue<HttpResponseMessage>([
            FakeHandler.Json(Ok("{\"items\":[" + entry + "]}")), FakeHandler.Json(Ok("{\"changed\":true,\"entry\":" + entry + "}")),
            FakeHandler.Json(Ok("{\"changed\":false,\"directoryId\":\"example-agent\"}")),
            FakeHandler.Json("{\"success\":false,\"code\":\"identity.agent_publisher_directory.entry_suspended\",\"message\":\"Suspended.\"}",
                HttpStatusCode.Conflict),
        ]);
        var (client, requests) = RecordingClient.Create(_ => answers.Dequeue());
        using (client)
        {
            var agents = client.Identity.Agents;
            Assert.Equal(1, (await agents.ListPublisherDirectoryAsync()).GetProperty("items").GetArrayLength());
            Assert.True((await agents.EnablePublisherDirectoryEntryAsync("example-agent")).GetProperty("changed").GetBoolean());
            Assert.False((await agents.DisablePublisherDirectoryEntryAsync("example-agent")).GetProperty("changed").GetBoolean());
            var suspended = await Assert.ThrowsAsync<LunixiApiException>(() => agents.EnablePublisherDirectoryEntryAsync("example-agent"));
            Assert.Equal(409, suspended.StatusCode);
            Assert.Equal("POST", requests[1].Method);
            Assert.Equal(Agents + "/publisher-directory/example-agent/enable", requests[1].PathAndQuery);
            Assert.Equal("DELETE", requests[2].Method);
            Assert.Equal(Agents + "/publisher-directory/example-agent", requests[2].PathAndQuery);
            foreach (var id in new[] { "Example", "-agent", new string('a', 65), "agent/x" })
                await Refused(() => agents.EnablePublisherDirectoryEntryAsync(id));
            Assert.Equal(4, requests.Count);
        }
    }
}
