using System.Text.Json;

namespace Lunixi.Sdk.Tests;

public class FraudUkClaimsTests
{
    private static Dictionary<string, object?> Payment() => new()
    {
        ["executedAt"] = "2026-11-23T16:02:00Z",
        ["amountMinor"] = "250000",
        ["scheme"] = "faster_payments",
        ["receivingPspCode"] = "040004",
    };

    private static Dictionary<string, object?> Claim() => new()
    {
        ["role"] = "sending",
        ["reportedAt"] = "2026-11-24T09:15:00Z",
        ["externalClaimRef"] = "RCMS-2026-000123",
        ["payerType"] = "individual",
        ["scamType"] = "impersonation_bank_police",
        ["payments"] = new object[] { Payment() },
    };

    private static Dictionary<string, object?> With(string name, object? value)
    {
        var claim = Claim(); claim[name] = value; return claim;
    }

    [Fact]
    public async Task UkClaimOpenPostsTheClaimWithActorHeader()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":true,\"data\":{\"id\":\"claim_1\",\"caseId\":\"case_1\",\"regime\":\"UK_APP_FPS\",\"claimState\":\"open\",\"channel\":\"api\",\"deadlineAlerts\":[]}}",
            System.Net.HttpStatusCode.Created));
        using (client)
        {
            var response = await client.Fraud.UkClaims.OpenAsync(Claim(), "analyst.7");
            Assert.Equal(201, response.StatusCode);
            Assert.Equal("claim_1", response.Data.GetProperty("id").GetString());
            Assert.Equal("api", response.Data.GetProperty("channel").GetString());
            var request = Assert.Single(requests);
            Assert.Equal("POST", request.Method);
            Assert.Equal("/api/v1/fraud/uk-claims", request.PathAndQuery);
            Assert.Equal("analyst.7", request.Headers["X-Actor-Id"]);
            using var body = JsonDocument.Parse(request.Body!);
            Assert.Equal("250000", body.RootElement.GetProperty("payments")[0].GetProperty("amountMinor").GetString());
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a:b")]
    [InlineData("a b")]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
    public async Task UkClaimOpenRejectsAnInvalidActorBeforeAnyRequest(string? actorId)
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.Fraud.UkClaims.OpenAsync(Claim(), actorId!));
            Assert.Contains("X-Actor-Id", error.Message);
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task UkClaimOpenRejectsInvalidBodiesLocally()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            async Task Rejects(object claim, string message)
            {
                var error = await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.Fraud.UkClaims.OpenAsync(claim, "analyst.7"));
                Assert.Contains(message, error.Message);
            }
            await Rejects(With("merchantId", "other"), "merchantId");
            await Rejects(With("tenantId", "other"), "tenantId");
            var numeric = Payment(); numeric["amountMinor"] = 250000;
            await Rejects(With("payments", new object[] { numeric }), "minor-unit");
            await Rejects(With("payerAnnualIncomeGbpMinor", 4_000_000), "minor-unit");
            await Rejects(With("payerTurnoverOrBalanceEurMinor", 1.5), "minor-unit");
            await Rejects(With("payerStaffCount", "3"), "payerStaffCount");
            await Rejects(With("currency", "EUR"), "GBP");
            await Rejects(With("payments", Array.Empty<object>()), "1 to 200");
            await Rejects(With("payments", Enumerable.Range(0, FraudUkClaimsClient.PaymentLimit + 1).Select(_ => (object)Payment()).ToArray()), "1 to 200");
            await Rejects(With("role", "payer"), "role");
            var noRole = Claim(); noRole.Remove("role");
            await Rejects(noRole, "role is required");
            var noReportedAt = Claim(); noReportedAt.Remove("reportedAt");
            await Rejects(noReportedAt, "reportedAt");
            var noExecutedAt = Payment(); noExecutedAt.Remove("executedAt");
            await Rejects(With("payments", new object[] { noExecutedAt }), "payments[0].executedAt");
            var noAmount = Payment(); noAmount.Remove("amountMinor");
            await Rejects(With("payments", new object[] { noAmount }), "payments[0].amountMinor is required");
            var unknown = Payment(); unknown["merchantId"] = "other";
            await Rejects(With("payments", new object[] { unknown }), "payments[0]");
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task UkClaimOpenAcceptsTheFullClaimShape()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var claim = Claim();
            claim["currency"] = "GBP";
            claim["payerStaffCount"] = 4;
            claim["payerTurnoverOrBalanceEurMinor"] = "0";
            claim["payerAnnualIncomeGbpMinor"] = "4000000";
            claim["reportedBy"] = "agent";
            claim["linkedClaimIds"] = new[] { "claim_0" };
            claim["payments"] = Enumerable.Range(0, FraudUkClaimsClient.PaymentLimit).Select(_ => (object)Payment()).ToArray();
            await client.Fraud.UkClaims.OpenAsync(claim, " analyst@example.com ");
            Assert.Equal("analyst@example.com", Assert.Single(requests).Headers["X-Actor-Id"]);
        }
    }

    [Fact]
    public async Task ActorHeaderIsNotSentOnOtherFraudCalls()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"data\":[],\"pageInfo\":{}}"));
        using (client)
        {
            await client.Fraud.ListDecisionsAsync();
            Assert.False(Assert.Single(requests).Headers.ContainsKey("X-Actor-Id"));
        }
    }

    [Fact]
    public void FraudEventTypesIncludeTheUkClaimDeadline()
    {
        Assert.Equal("fraud.uk_claim.deadline", FraudEvents.UkClaimDeadline);
        Assert.Equal(FraudEvents.UkClaimDeadline, FraudEvents.All[^1]);
        Assert.Equal(["receiving_notify", "reimburse", "hard_close"], FraudUkClaimValues.DeadlineKinds);
    }
}
