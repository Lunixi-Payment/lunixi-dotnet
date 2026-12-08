using System.Text.Json;

namespace Lunixi.Sdk.Tests;

public class FraudHistoryImportsTests
{
    private const string JobId = "6c1f0e2a-8b4d-4f3e-9a7c-1d2e3f4a5b6c";
    private const string Base = "/api/v1/fraud/history-imports";
    private const string Actor = "ops.jane";
    private const string BatchResult = "{\"success\":true,\"data\":{\"kind\":\"labels\",\"received\":2,\"inserted\":1,\"deduplicated\":0," +
        "\"rejected\":1,\"rejections\":[{\"index\":1,\"ref\":\"e-2\",\"code\":\"FRAUD_HISTORY_IMPORT_LABEL_REFERENCE_NOT_FOUND\"}],\"replayed\":false}}";

    private static Dictionary<string, object?> Job(string? name = null, object? value = null)
    {
        var job = new Dictionary<string, object?> { ["rangeFrom"] = "2025-12-01T00:00:00Z" };
        if (name is not null) job[name] = value;
        return job;
    }

    private static Dictionary<string, object?> Label(string? name = null, object? value = null)
    {
        var label = new Dictionary<string, object?> { ["eventId"] = "e-1", ["label"] = "fraud" };
        if (name is not null) label[name] = value;
        return label;
    }

    private static List<object> Rows(int count)
        => Enumerable.Range(0, count).Select(i => (object)new Dictionary<string, object?> { ["eventId"] = "e-" + i, ["label"] = "legit" }).ToList();

    [Fact]
    public async Task CreateSendsTheBodyActorAndIdempotencyKey()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{\"id\":\"" + JobId + "\",\"status\":\"OPEN\"}}"));
        using (client)
        {
            var job = Job("kinds", new[] { "events", "labels" });
            job["cutoverAt"] = "2026-12-01T00:00:00+03:00";
            job["label"] = "Legacy import";
            var response = await client.Fraud.HistoryImports.CreateAsync(job, Actor, "hist-import-job-0001");
            Assert.Equal(JobId, response.Data.GetProperty("id").GetString());
            var request = Assert.Single(requests);
            Assert.Equal("POST " + Base, request.Method + " " + request.PathAndQuery);
            Assert.Equal(Actor, request.Headers["X-Actor-Id"]);
            Assert.Equal("hist-import-job-0001", request.IdempotencyKey);
            using var body = JsonDocument.Parse(request.Body!);
            Assert.Equal(2, body.RootElement.GetProperty("kinds").GetArrayLength());
        }
    }

    [Fact]
    public async Task ReadsSendThePageQueryWithoutActor()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":true,\"data\":[],\"pageInfo\":{\"hasMore\":false,\"nextCursor\":null}}"));
        using (client)
        {
            var imports = client.Fraud.HistoryImports;
            await imports.GetAsync(JobId);
            await imports.ListAsync(limit: 20, cursor: "c1", status: "SEALED");
            await imports.ListRejectionsAsync(JobId, limit: 500, cursor: "120");
            Assert.Equal(new[]
            {
                Base + "/" + JobId,
                Base + "?limit=20&cursor=c1&status=SEALED",
                Base + "/" + JobId + "/rejections?limit=500&cursor=120",
            }, requests.Select(r => r.PathAndQuery).ToArray());
            Assert.All(requests, r => Assert.Equal("GET", r.Method));
            Assert.All(requests, r => Assert.False(r.Headers.ContainsKey("X-Actor-Id")));
        }
    }

    [Fact]
    public async Task BatchesAndActionsUseTheDocumentedPathAndActor()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(BatchResult));
        using (client)
        {
            var imports = client.Fraud.HistoryImports;
            await imports.RecordEventsAsync(JobId, 1, [new Dictionary<string, object?> { ["eventId"] = "e-1", ["anyLiveField"] = true }], Actor, "hist-import-batch-0001");
            await imports.RecordLabelsAsync(JobId, 2, [Label()], Actor);
            await imports.RecordListEntriesAsync(JobId, 3, [new Dictionary<string, object?> { ["ref"] = "r-1", ["listType"] = "block" }], Actor);
            await imports.RecordCustomerProfilesAsync(JobId, 4, [new Dictionary<string, object?>
            {
                ["ref"] = "p-1",
                ["customerId"] = "c-1",
                ["declaredMonthlyIncome"] = new Dictionary<string, object?> { ["amount"] = "2500000", ["currency"] = "TRY" },
            }], Actor);
            await imports.SealAsync(JobId, Actor);
            await imports.CancelAsync(JobId, Actor);
            await imports.RollbackAsync(JobId, Actor);
            await imports.RetryRebuildAsync(JobId, Actor);

            var job = Base + "/" + JobId;
            Assert.Equal(new[]
            {
                "POST " + job + "/events",
                "POST " + job + "/labels",
                "POST " + job + "/list-entries",
                "POST " + job + "/customer-profiles",
                "POST " + job + "/seal",
                "POST " + job + "/cancel",
                "POST " + job + "/rollback",
                "POST " + job + "/retry-rebuild",
            }, requests.Select(r => r.Method + " " + r.PathAndQuery).ToArray());
            Assert.All(requests, r => Assert.Equal(Actor, r.Headers["X-Actor-Id"]));
            Assert.Equal("hist-import-batch-0001", requests[0].IdempotencyKey);
            using var events = JsonDocument.Parse(requests[0].Body!);
            Assert.Equal(1, events.RootElement.GetProperty("batchSeq").GetInt32());
            Assert.Equal(1, events.RootElement.GetProperty("events").GetArrayLength());
            using var entries = JsonDocument.Parse(requests[2].Body!);
            Assert.True(entries.RootElement.TryGetProperty("entries", out _));
            using var profiles = JsonDocument.Parse(requests[3].Body!);
            Assert.True(profiles.RootElement.TryGetProperty("profiles", out _));
            Assert.Null(requests[4].Body);
        }
    }

    [Fact]
    public async Task UploadSplitsIntoBatchesAndSumsTheResults()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(BatchResult));
        using (client)
        {
            var summary = await client.Fraud.HistoryImports.UploadAsync(JobId, "labels", Rows(2001), Actor, startBatchSeq: 5);
            Assert.Equal((3, 7, 6L, 3L, 0L, 3L), (summary.Batches, summary.LastBatchSeq!.Value, summary.Received, summary.Inserted,
                summary.Deduplicated, summary.Rejected));
            Assert.Equal(3, summary.Rejections.Count);
            Assert.Equal(6, summary.Rejections[1].GetProperty("batchSeq").GetInt32());
            Assert.Equal("FRAUD_HISTORY_IMPORT_LABEL_REFERENCE_NOT_FOUND", summary.Rejections[1].GetProperty("code").GetString());
            Assert.Equal(3, requests.Count);
            var sizes = requests.Select(r =>
            {
                using var body = JsonDocument.Parse(r.Body!);
                return (body.RootElement.GetProperty("batchSeq").GetInt32(), body.RootElement.GetProperty("labels").GetArrayLength());
            }).ToArray();
            Assert.Equal(new[] { (5, 1000), (6, 1000), (7, 1) }, sizes);
            Assert.All(requests, r => Assert.Null(r.IdempotencyKey));
        }
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("a:b")]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
    public async Task WritesRejectAnInvalidActorBeforeAnyRequest(string? actorId)
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var imports = client.Fraud.HistoryImports;
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(() => imports.CreateAsync(Job(), actorId!));
            Assert.Contains("X-Actor-Id", error.Message);
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => imports.SealAsync(JobId, actorId!));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => imports.RecordLabelsAsync(JobId, 1, [Label()], actorId!));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => imports.UploadAsync(JobId, "labels", Rows(1), actorId!));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task TheContractIsValidatedLocally()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var imports = client.Fraud.HistoryImports;
            object Profile(string field, object amount) => new Dictionary<string, object?>
            {
                ["ref"] = "p-1",
                [field] = new Dictionary<string, object?> { ["amount"] = amount, ["currency"] = "TRY" },
            };
            var cases = new (string Match, Func<Task> Call)[]
            {
                ("rangeFrom", () => imports.CreateAsync(Job("rangeFrom", "2025-12-01T00:00:00"), Actor)),
                ("cutoverAt", () => imports.CreateAsync(Job("cutoverAt", "2026-12-01"), Actor)),
                ("kinds", () => imports.CreateAsync(Job("kinds", Array.Empty<string>()), Actor)),
                ("kinds", () => imports.CreateAsync(Job("kinds", new[] { "payments" }), Actor)),
                ("label", () => imports.CreateAsync(Job("label", new string('x', 121)), Actor)),
                ("merchantId", () => imports.CreateAsync(Job("merchantId", "m"), Actor)),
                ("jobId", () => imports.GetAsync("not-a-uuid")),
                ("jobId", () => imports.SealAsync("../x", Actor)),
                ("batchSeq", () => imports.RecordLabelsAsync(JobId, 0, [Label()], Actor)),
                ("1-1000", () => imports.RecordLabelsAsync(JobId, 1, [], Actor)),
                ("1-1000", () => imports.RecordLabelsAsync(JobId, 1, Rows(1001), Actor)),
                ("1-500", () => imports.RecordEventsAsync(JobId, 1, Rows(501), Actor)),
                ("score", () => imports.RecordLabelsAsync(JobId, 1, [Label("score", 1)], Actor)),
                ("declaredMonthlyIncome", () => imports.RecordCustomerProfilesAsync(JobId, 1, [Profile("declaredMonthlyIncome", 2500000)], Actor)),
                ("expectedMonthlyVolume", () => imports.RecordCustomerProfilesAsync(JobId, 1, [Profile("expectedMonthlyVolume", "01")], Actor)),
                ("kind", () => imports.UploadAsync(JobId, "payments", Rows(1), Actor)),
                ("rows", () => imports.UploadAsync(JobId, "labels", [], Actor)),
                ("limit", () => imports.ListAsync(limit: 101)),
                ("status", () => imports.ListAsync(status: "PENDING")),
                ("limit", () => imports.ListRejectionsAsync(JobId, limit: 501)),
                ("cursor", () => imports.ListRejectionsAsync(JobId, cursor: "abc")),
            };
            foreach (var (match, call) in cases)
            {
                var error = await Assert.ThrowsAsync<LunixiConfigurationException>(call);
                Assert.Contains(match, error.Message);
            }
            Assert.Empty(requests);
        }
    }

    [Fact]
    public void ValuesMatchTheGatewayContract()
    {
        Assert.Equal(["events", "labels", "list_entries", "customer_profiles"], FraudHistoryImportValues.Kinds);
        Assert.Equal(7, FraudHistoryImportValues.Statuses.Count);
        Assert.Equal(["fraud", "legit", "loss_non_fraud"], FraudHistoryImportValues.LabelOutcomes);
        Assert.Equal(["block", "trusted"], FraudHistoryImportValues.ListTypes);
        Assert.Equal((500, 1000, 13), (FraudHistoryImportValues.MaxEventsPerBatch, FraudHistoryImportValues.MaxLabelsPerBatch,
            FraudHistoryImportValues.MaxDepthMonths));
        Assert.Equal(["field_missing"], FraudDecisionWarningValues.Codes);
        Assert.Equal(7, FraudDecisionWarningValues.Affects.Count);
    }
}
