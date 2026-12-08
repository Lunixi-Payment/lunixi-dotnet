using System.Net;
using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// Mandate integrity, commit binding fields, the confirmation statement and the transaction receipt (P16 / P17). Contract source:
/// api-gateway <c>dtos/create-agent-mandate.dto.ts</c>, <c>dtos/agent-mandate-reservation.dto.ts</c>,
/// <c>identity-agent.controller.ts</c> and identity-service <c>agent-confirmation.policy.ts</c> (<c>buildConfirmationContext</c>,
/// <c>confirmationContextDigest</c>, <c>deriveConfirmationChallenge</c>, <c>parseRecipientDisplay</c>). Every id, key, digest and
/// recipient here is made up.
/// </summary>
public class IdentityAgentBindingTests
{
    private const string MandateId = "3b2e8f4a-1c5d-4e7f-9a0b-c1d2e3f4a5b6";
    private const string ReservationId = "7c9e6679-7425-40de-944b-e07fc1f90ae7";
    private const string ChallengeId = "9a8b7c6d-5e4f-4a3b-8c2d-1e0f9a8b7c6d";
    private const string Agents = "/api/v1/identity/agents";

    /// <summary>
    /// Computed with a throw-away copy of the backend's <c>canonicalJson</c> / <c>confirmationContextDigest</c> /
    /// <c>deriveConfirmationChallenge</c>.
    /// </summary>
    private static readonly (string Name, string ServerNonce, string Context, string ContextDigest, string Challenge)[] Cases =
    [
        ("transfer with recipient", "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8",
            "{\"typ\":\"agent_confirmation_context\",\"v\":1,\"mandateId\":\"3f1c2a7e-0b4d-4e8a-9c21-5d6e7f8a9b01\"," +
            "\"reservationId\":\"7a2b9c4d-1e3f-4a5b-8c6d-0e1f2a3b4c5d\",\"action\":\"transfer.fast\",\"amount\":\"12500\",\"currency\":\"TRY\"," +
            "\"recipientHash\":\"a1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3d4e5f60718293a4b5c6d7e8f90\"," +
            "\"argumentsDigest\":\"sha256:9f2c0a7e5b1d4c3a8e6f0b2d4a6c8e0f1a3b5c7d9e1f3a5b7c9d1e3f5a7b9c1d\"," +
            "\"agentIssuerId\":\"agent.example.com\",\"agentKeyId\":\"agent-key-2026-01\",\"expiresAt\":\"2026-12-08T10:05:00.000Z\"}",
            "27af6174e22939b98abb0f4f21e974c9d0fde7d0cdb1c2e91611038e575a56c0", "9sfNyAp2QghhByu6twblVE2W3RYCHWX2ak7NwwZxg3g"),
        ("action without amount or recipient", "__________________________________________8",
            "{\"typ\":\"agent_confirmation_context\",\"v\":1,\"mandateId\":\"5e4d3c2b-1a09-4f8e-8d7c-6b5a4f3e2d1c\"," +
            "\"reservationId\":\"0c9d8e7f-6a5b-4c3d-9e2f-1a0b9c8d7e6f\",\"action\":\"account.balance_read\",\"amount\":null,\"currency\":null," +
            "\"argumentsDigest\":null,\"agentIssuerId\":\"assistant.example.org\",\"agentKeyId\":null,\"expiresAt\":\"2026-12-08T09:00:30.250Z\"}",
            "af96debbcd57b5fed51ae9e23680857227f73193bd6eba674e025efd039ad327", "NcwtoU1OVV_2o66LVAf9ylMP7OB1PmkZbdHfM600X60"),
    ];

    private static string Answer(string challenge, string serverNonce, string contextDigest, string context) =>
        "{\"challengeId\":\"" + ChallengeId + "\",\"challenge\":\"" + challenge + "\",\"purpose\":\"reservation_commit\"," +
        "\"expiresAt\":\"2026-12-08T10:05:00.000Z\",\"serverNonce\":\"" + serverNonce + "\",\"contextDigest\":\"" + contextDigest + "\"," +
        "\"context\":" + context + ",\"statement\":{\"action\":\"transfer.fast\",\"amount\":\"12500\",\"currency\":\"TRY\"," +
        "\"recipient\":\"TR** **** **** **** **** **26\",\"agentPublisher\":\"agent.example.com\"}}";

    private static bool Verifies(string json)
    {
        using var document = JsonDocument.Parse(json);
        return IdentityAgentsClient.VerifyConfirmationChallenge(document.RootElement);
    }

    private static async Task<string> Refused(Func<Task> call)
        => (await Assert.ThrowsAsync<LunixiConfigurationException>(call)).Message;

    [Fact]
    public void DerivedChallengesVerify()
    {
        foreach (var row in Cases) Assert.True(Verifies(Answer(row.Challenge, row.ServerNonce, row.ContextDigest, row.Context)), row.Name);
        var first = Cases[0];
        var tampered = new Dictionary<string, string>
        {
            ["amount changed"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest, first.Context.Replace("\"12500\"", "\"12501\"")),
            ["recipient hash dropped"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest, first.Context.Replace(
                "\"recipientHash\":\"a1b2c3d4e5f60718293a4b5c6d7e8f90a1b2c3d4e5f60718293a4b5c6d7e8f90\",", "")),
            ["other nonce"] = Answer(first.Challenge, Cases[1].ServerNonce, first.ContextDigest, first.Context),
            ["other challenge"] = Answer(Cases[1].Challenge, first.ServerNonce, first.ContextDigest, first.Context),
            ["upper-case digest"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest.ToUpperInvariant(), first.Context),
            ["padded nonce"] = Answer(first.Challenge, first.ServerNonce + "=", first.ContextDigest, first.Context),
            ["short nonce"] = Answer(first.Challenge, "AAECAwQFBgcICQoLDA0ODw", first.ContextDigest, first.Context),
            ["context not an object"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest, "\"context\""),
            ["context version 2"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest, first.Context.Replace("\"v\":1", "\"v\":2")),
            ["context version text"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest,
                first.Context.Replace("\"v\":1", "\"v\":\"1\"")),
            ["number member"] = Answer(first.Challenge, first.ServerNonce, first.ContextDigest,
                first.Context.Replace("\"amount\":\"12500\"", "\"amount\":12500")),
            ["null context digest"] = "{\"challenge\":\"" + first.Challenge + "\",\"serverNonce\":\"" + first.ServerNonce +
                "\",\"contextDigest\":null,\"context\":" + first.Context + "}",
            ["mandate challenge"] = "{\"challengeId\":\"" + ChallengeId + "\",\"challenge\":\"Y2hhbGxlbmdl\",\"purpose\":\"mandate_create\"," +
                "\"expiresAt\":\"2026-12-08T10:05:00.000Z\"}",
        };
        foreach (var (name, json) in tampered) Assert.False(Verifies(json), name);
        Assert.Throws<LunixiConfigurationException>(() => Verifies("[]"));
        Assert.True(Verifies("{\"challenge\":\"" + first.Challenge + "\",\"serverNonce\":\"" + first.ServerNonce + "\",\"context\":" +
            first.Context + "}"), "contextDigest is optional");
        foreach (var row in Cases)
        {
            using var context = JsonDocument.Parse(row.Context);
            Assert.Equal(row.ContextDigest, IdentityAgentsClient.ConfirmationContextDigest(context.RootElement));
            Assert.Equal(row.Challenge, IdentityAgentsClient.DeriveConfirmationChallenge(row.ServerNonce, row.ContextDigest));
        }
        using (var list = JsonDocument.Parse("[]"))
            Assert.Throws<LunixiConfigurationException>(() => IdentityAgentsClient.ConfirmationContextDigest(list.RootElement));
        Assert.Throws<LunixiConfigurationException>(() => IdentityAgentsClient.DeriveConfirmationChallenge(first.ServerNonce[1..], first.ContextDigest));
        Assert.Throws<LunixiConfigurationException>(() =>
            IdentityAgentsClient.DeriveConfirmationChallenge(first.ServerNonce, first.ContextDigest.ToUpperInvariant()));
        var reordered = first.Context.Replace("{\"typ\":\"agent_confirmation_context\",\"v\":1,", "{ \"v\": 1, \"typ\": \"agent_confirmation_context\", ");
        Assert.True(Verifies(Answer(first.Challenge, first.ServerNonce, first.ContextDigest, reordered)));
    }

    [Fact]
    public void EverySharedVectorVerifiesAndEveryRejectedAnswerDoesNot()
    {
        var path = SharedVectorPath();
        Assert.True(path is not null, "contracts/vectors/identity-confirmation-challenge.json was not found");
        using var document = JsonDocument.Parse(File.ReadAllText(path!));
        var vectors = document.RootElement.GetProperty("vectors");
        var rejected = document.RootElement.GetProperty("rejected");
        Assert.True(vectors.GetArrayLength() >= 3 && rejected.GetArrayLength() >= 3);
        foreach (var vector in vectors.EnumerateArray())
        {
            var name = vector.GetProperty("name").GetString();
            var context = vector.GetProperty("context");
            var canonical = vector.GetProperty("canonical").GetString()!;
            var canonicalDigest = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(canonical)))
                .ToLowerInvariant();
            Assert.Equal("sha256:" + canonicalDigest, IdentityAgentsClient.ArgumentsDigest(context)); // same canonical JSON
            Assert.Equal(vector.GetProperty("contextDigest").GetString(), IdentityAgentsClient.ConfirmationContextDigest(context));
            Assert.Equal(vector.GetProperty("challenge").GetString(), IdentityAgentsClient.DeriveConfirmationChallenge(
                vector.GetProperty("serverNonce").GetString()!, vector.GetProperty("contextDigest").GetString()!));
            Assert.True(IdentityAgentsClient.VerifyConfirmationChallenge(vector), name);
            var withoutDigest = System.Text.Json.Nodes.JsonNode.Parse(vector.GetRawText())!.AsObject();
            withoutDigest.Remove("contextDigest");
            using var copy = JsonDocument.Parse(withoutDigest.ToJsonString());
            Assert.True(IdentityAgentsClient.VerifyConfirmationChallenge(copy.RootElement), name + " without contextDigest");
        }
        foreach (var answer in rejected.EnumerateArray())
            Assert.False(IdentityAgentsClient.VerifyConfirmationChallenge(answer), answer.GetProperty("name").GetString());
    }

    private static string? SharedVectorPath()
    {
        var copy = Path.Combine(AppContext.BaseDirectory, "Fixtures/identity-confirmation-challenge.json");
        if (File.Exists(copy)) return copy;
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "contracts", "vectors", "identity-confirmation-challenge.json");
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    [Fact]
    public async Task AChallengeWithRecipientDisplayCarriesTheStatement()
    {
        var first = Cases[0];
        var data = "{\"success\":true,\"data\":" + Answer(first.Challenge, first.ServerNonce, first.ContextDigest, first.Context) + "}";
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(data));
        using (client)
        {
            var challenge = await client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId,
                new IdentityAgentReservationChallengeRequest { RecipientDisplay = " TR** **** **** **** **** **26 " });
            Assert.True(IdentityAgentsClient.VerifyConfirmationChallenge(challenge));
            Assert.Equal("TR** **** **** **** **** **26", challenge.GetProperty("statement").GetProperty("recipient").GetString());
            Assert.Equal(Agents + "/reservations/" + ReservationId + "/confirmation-challenge", requests[0].PathAndQuery);
            Assert.Equal("{\"recipientDisplay\":\" TR** **** **** **** **** **26 \"}", requests[0].Body);

            await client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId);
            Assert.True(string.IsNullOrEmpty(requests[1].Body), "no recipient sends no body");

            var bad = new Dictionary<string, string>
            {
                [" \t "] = "recipientDisplay must be 1 to 128 characters.",
                [""] = "recipientDisplay must be 1 to 128 characters.",
                [new string('*', 129)] = "recipientDisplay must be 1 to 128 characters.",
                [" " + new string('*', 128)] = "recipientDisplay must be 1 to 128 characters.",
                ["A***\u0007Y****"] = "recipientDisplay has an invalid format.",
                ["A***\u2028Y****"] = "recipientDisplay has an invalid format.",
                ["TR33 0006 1005 1978 6457 8413 26"] = "recipientDisplay must be masked: at most 6 digits.",
                ["**** **** \u0661\u0662\u0663\u0664\u0665\u0666\u0667"] = "recipientDisplay must be masked: at most 6 digits.",
            };
            foreach (var (display, message) in bad)
            {
                var refused = await Refused(() => client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId,
                    new IdentityAgentReservationChallengeRequest { RecipientDisplay = display }));
                Assert.Equal(message, refused);
                Assert.DoesNotContain("TR33", refused);
            }
            Assert.Equal(2, requests.Count);

            await client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId,
                new IdentityAgentReservationChallengeRequest { RecipientDisplay = new string('\u00e9', 128) });
            Assert.Equal(3, requests.Count);
            await Refused(() => client.Identity.Agents.CreateReservationConfirmationChallengeAsync(ReservationId,
                new IdentityAgentReservationChallengeRequest { RecipientDisplay = "ab" + string.Concat(Enumerable.Repeat("😀", 64)) }));
            Assert.Equal(3, requests.Count);
        }
    }

    [Fact]
    public async Task ACommitCarriesTheBindingFields()
    {
        const string step = "{\"mandateId\":\"" + MandateId + "\",\"reservationId\":\"" + ReservationId + "\",\"outcome\":\"recipient_mismatch\"," +
            "\"applied\":false,\"replayed\":false,\"reservationStatus\":\"reserved\",\"status\":\"active\",\"consumedTotal\":\"0\"," +
            "\"consumedCount\":0,\"availableTotal\":\"200000\",\"userConfirmed\":true}";
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":" + step + "}"));
        using (client)
        {
            var answer = await client.Identity.Agents.CommitReservationAsync(ReservationId, new IdentityAgentReservationCommitRequest
            {
                Amount = "12500",
                IdempotencyKey = "commit-test-0201",
                Currency = "TRY",
                Action = "transfer.fast",
                RecipientRef = "beneficiary-42",
                AgentKeyId = "agent-key-2026-01",
            });
            Assert.Equal("recipient_mismatch", answer.GetProperty("outcome").GetString());
            using (var body = JsonDocument.Parse(requests[0].Body!))
            {
                Assert.Equal(new[] { "amount", "idempotencyKey", "currency", "action", "recipientRef", "agentKeyId" },
                    body.RootElement.EnumerateObject().Select(member => member.Name).ToArray());
            }

            var bad = new Dictionary<string, IdentityAgentReservationCommitRequest>
            {
                ["currency has an invalid format"] = new() { IdempotencyKey = "commit-test-0202", Currency = "try" },
                ["action has an invalid format"] = new() { IdempotencyKey = "commit-test-0202", Action = "Transfer.Fast" },
                ["recipientRef has an invalid format"] = new() { IdempotencyKey = "commit-test-0202", RecipientRef = " beneficiary-42" },
                ["recipientRef is longer than 256"] = new() { IdempotencyKey = "commit-test-0202", RecipientRef = new string('r', 257) },
                ["agentKeyId has an invalid format"] = new() { IdempotencyKey = "commit-test-0202", AgentKeyId = "agent key" },
            };
            foreach (var (message, request) in bad)
            {
                var refused = await Refused(() => client.Identity.Agents.CommitReservationAsync(ReservationId, request));
                Assert.Contains(message, refused);
                Assert.DoesNotContain("beneficiary", refused);
            }
            Assert.Single(requests);
        }
    }

    [Fact]
    public async Task AMandateCarriesIntegrity()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{\"id\":\"" + MandateId +
            "\",\"integrity\":{\"requireBodyBound\":true}}}"));
        using (client)
        {
            var request = new IdentityAgentMandateCreateRequest
            {
                Subject = new IdentityAgentMandateSubject { Id = "customer-test-42" },
                Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },
                Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY" },
                ValidUntil = new DateTimeOffset(2027, 1, 8, 0, 0, 0, TimeSpan.Zero),
                Integrity = new IdentityAgentMandateIntegrity { RequireBodyBound = true },
                Actions =
                [
                    new IdentityAgentMandateAction { Code = "transfer.fast", RequireBodyBound = false },
                    new IdentityAgentMandateAction { Code = "payment.card", RequireBodyBound = true },
                    new IdentityAgentMandateAction { Code = "account.balance_read" },
                ],
            };
            var mandate = await client.Identity.AgentMandates.CreateAsync(request);
            Assert.True(mandate.GetProperty("integrity").GetProperty("requireBodyBound").GetBoolean());
            using (var body = JsonDocument.Parse(requests[0].Body!))
            {
                Assert.True(body.RootElement.GetProperty("integrity").GetProperty("requireBodyBound").GetBoolean());
                var actions = body.RootElement.GetProperty("actions");
                Assert.False(actions[0].GetProperty("requireBodyBound").GetBoolean());
                Assert.True(actions[1].GetProperty("requireBodyBound").GetBoolean());
                Assert.False(actions[2].TryGetProperty("requireBodyBound", out _));
            }
            Assert.Contains("integrity.requireBodyBound is required", await Refused(() => client.Identity.AgentMandates.CreateAsync(
                new IdentityAgentMandateCreateRequest
                {
                    Subject = request.Subject,
                    Agent = request.Agent,
                    Limits = request.Limits,
                    ValidUntil = request.ValidUntil,
                    Integrity = new IdentityAgentMandateIntegrity(),
                })));
            Assert.Single(requests);
        }
    }

    [Fact]
    public async Task TheReceiptOfACommittedHold()
    {
        var receipt = "{\"reservationId\":\"" + ReservationId + "\",\"mandateId\":\"" + MandateId + "\",\"receipt\":{\"typ\":\"agent_transaction_receipt\"," +
            "\"v\":1,\"merchantId\":\"merchant-test-1\",\"agentVerification\":{\"verificationId\":\"agv_0123456789abcdef0123456789abcdef\"," +
            "\"bodyBound\":true},\"confirmation\":null,\"committedAt\":\"2026-12-08T10:02:00.000Z\"},\"receiptDigest\":\"" +
            string.Concat(Enumerable.Repeat("ef", 32)) + "\",\"signingAlg\":\"ES256\",\"verifiable\":true," +
            "\"receiptJws\":\"eyJhbGciOiJFUzI1NiJ9.e30.c2ln\",\"signingKid\":\"kid-es-1\",\"createdAt\":\"2026-12-08T10:02:00.000Z\"}";
        var answers = new Queue<HttpResponseMessage>([
            FakeHandler.Json("{\"success\":true,\"data\":" + receipt + "}"),
            FakeHandler.Json("{\"success\":false,\"code\":\"" + IdentityAgentErrorCodes.ReceiptNotFound + "\",\"message\":\"Not found.\"}",
                HttpStatusCode.NotFound),
        ]);
        var (client, requests) = RecordingClient.Create(_ => answers.Dequeue());
        using (client)
        {
            var view = await client.Identity.Agents.GetReservationReceiptAsync(" " + ReservationId + " ");
            Assert.True(view.GetProperty("verifiable").GetBoolean());
            Assert.True(view.GetProperty("receipt").GetProperty("agentVerification").GetProperty("bodyBound").GetBoolean());
            Assert.Equal("GET", requests[0].Method);
            Assert.Equal(Agents + "/reservations/" + ReservationId + "/receipt", requests[0].PathAndQuery);

            var error = await Assert.ThrowsAsync<LunixiApiException>(() => client.Identity.Agents.GetReservationReceiptAsync(ReservationId));
            Assert.Equal(404, error.StatusCode);
            Assert.Equal(IdentityAgentErrorCodes.ReceiptNotFound, error.Code);
            Assert.Contains("reservationId", await Refused(() => client.Identity.Agents.GetReservationReceiptAsync("42")));
            Assert.Equal(2, requests.Count);
        }
    }

    [Fact]
    public void TheNewValuesAndRoutes()
    {
        var receipt = IdentityRoutes.All["getAgentReservationReceipt"];
        Assert.Equal("GET", receipt.Method);
        Assert.Equal("/api/v1/identity/agents/reservations/:reservationId/receipt", receipt.Path);
        Assert.True(IdentityRoutes.All["createAgentReservationConfirmationChallenge"].OptionalBody);
        Assert.Equal("body_not_bound", IdentityAgentValues.MandateReasonCodes[26]);
        Assert.Equal("body_not_bound", IdentityAgentValues.RecommendationReasonCodes[7]);
        Assert.Equal(new[] { "currency_mismatch", "action_mismatch", "recipient_mismatch", "agent_key_mismatch" },
            IdentityAgentValues.ReservationOutcomes.Skip(10).Take(4).ToArray());
        Assert.Equal(new[] { "currency", "action", "recipientRef", "agentKeyId" }, IdentityRoutes.AgentReservationCommitFields.TakeLast(4).ToArray());
        Assert.Equal(new[] { "recipientDisplay" }, IdentityRoutes.AgentReservationChallengeFields);
        Assert.Equal(new[] { "requireBodyBound" }, IdentityRoutes.AgentMandateIntegrityFields);
    }
}
