using System.Text.Json;

namespace Lunixi.Sdk.Tests;

public class FraudNamedListsTests
{
    private const string ListId = "6c1f0e2a-8b4d-4f3e-9a7c-1d2e3f4a5b6c";
    private const string Base = "/api/v1/fraud/named-lists";
    private const string Actor = "ops.jane";

    private static Dictionary<string, object?> List(string? name = null, object? value = null)
    {
        var list = new Dictionary<string, object?> { ["slug"] = "vip_customers", ["label"] = "VIP", ["valueKind"] = "customer_id" };
        if (name is not null) list[name] = value;
        return list;
    }

    [Fact]
    public async Task ListSendsIncludeArchivedOnlyWhenTrue()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(
            "{\"success\":true,\"data\":{\"lists\":[{\"id\":\"" + ListId + "\",\"reference\":\"@list:vip_customers\"}]}}"));
        using (client)
        {
            var response = await client.Fraud.NamedLists.ListAsync();
            Assert.Equal("@list:vip_customers", response.Data.GetProperty("lists")[0].GetProperty("reference").GetString());
            await client.Fraud.NamedLists.ListAsync(includeArchived: true);
            Assert.Equal([Base, Base + "?includeArchived=true"], requests.Select(r => r.PathAndQuery).ToArray());
            Assert.All(requests, r => Assert.False(r.Headers.ContainsKey("X-Actor-Id")));
        }
    }

    [Fact]
    public async Task WritesUseTheDocumentedMethodPathAndActor()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"success\":true,\"data\":{\"id\":\"" + ListId + "\"}}"));
        using (client)
        {
            var lists = client.Fraud.NamedLists;
            await lists.CreateAsync(List(), Actor);
            await lists.UpdateAsync(ListId, new Dictionary<string, object?> { ["label"] = "VIP customers" }, Actor);
            await lists.ArchiveAsync(ListId, Actor);
            await lists.AddItemsAsync(ListId, [
                new Dictionary<string, object?> { ["value"] = "C-10045", ["note"] = "Corporate account" },
                new Dictionary<string, object?> { ["value"] = "C-10046", ["expiresAt"] = "2027-06-30T00:00:00+03:00" },
            ], Actor);
            await lists.AddItemsAsync(ListId, [new Dictionary<string, object?> { ["value"] = "TR" }], Actor, dryRun: true);
            await lists.RemoveItemsAsync(ListId, ["C-10046"], null, Actor);

            Assert.Equal(new[]
            {
                "POST " + Base,
                "PATCH " + Base + "/" + ListId,
                "DELETE " + Base + "/" + ListId,
                "POST " + Base + "/" + ListId + "/items",
                "POST " + Base + "/" + ListId + "/items",
                "POST " + Base + "/" + ListId + "/items/remove",
            }, requests.Select(r => r.Method + " " + r.PathAndQuery).ToArray());
            Assert.All(requests, r => Assert.Equal(Actor, r.Headers["X-Actor-Id"]));
            Assert.Null(requests[2].Body);
            using var add = JsonDocument.Parse(requests[3].Body!);
            Assert.False(add.RootElement.TryGetProperty("dryRun", out _));
            Assert.Equal(2, add.RootElement.GetProperty("items").GetArrayLength());
            using var preview = JsonDocument.Parse(requests[4].Body!);
            Assert.True(preview.RootElement.GetProperty("dryRun").GetBoolean());
            using var remove = JsonDocument.Parse(requests[5].Body!);
            Assert.Equal("{\"values\":[\"C-10046\"]}", remove.RootElement.GetRawText());
        }
    }

    [Fact]
    public async Task ListItemsSendsThePageQueryWithoutActor()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"data\":{\"items\":[],\"total\":0,\"limit\":100,\"offset\":200}}"));
        using (client)
        {
            var response = await client.Fraud.NamedLists.ListItemsAsync(ListId, limit: 100, offset: 200, search: "a@b.co");
            Assert.Equal(200, response.Data.GetProperty("offset").GetInt32());
            var request = Assert.Single(requests);
            Assert.Equal("GET", request.Method);
            Assert.Equal(Base + "/" + ListId + "/items?limit=100&offset=200&search=a%40b.co", request.PathAndQuery);
            Assert.False(request.Headers.ContainsKey("X-Actor-Id"));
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
            var lists = client.Fraud.NamedLists;
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(() => lists.CreateAsync(List(), actorId!));
            Assert.Contains("X-Actor-Id", error.Message);
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => lists.ArchiveAsync(ListId, actorId!));
            await Assert.ThrowsAsync<LunixiConfigurationException>(
                () => lists.AddItemsAsync(ListId, [new Dictionary<string, object?> { ["value"] = "x" }], actorId!));
            Assert.Empty(requests);
        }
    }

    [Fact]
    public async Task TheContractIsValidatedLocally()
    {
        var (client, requests) = RecordingClient.Create();
        using (client)
        {
            var lists = client.Fraud.NamedLists;
            object Item(string name, object? value) => new Dictionary<string, object?> { ["value"] = "x", [name] = value };
            var tooMany = Enumerable.Range(0, 5001).Select(i => (object)new Dictionary<string, object?> { ["value"] = i.ToString() }).ToList();
            var cases = new (string Match, Func<Task> Call)[]
            {
                ("slug", () => lists.CreateAsync(List("slug", "VIP"), Actor)),
                ("slug", () => lists.CreateAsync(List("slug", "1ab"), Actor)),
                ("valueKind", () => lists.CreateAsync(List("valueKind", "iban"), Actor)),
                ("label", () => lists.CreateAsync(List("label", new string('x', 121)), Actor)),
                ("merchantId", () => lists.CreateAsync(List("merchantId", "m"), Actor)),
                ("label and/or", () => lists.UpdateAsync(ListId, new Dictionary<string, object?>(), Actor)),
                ("valueKind", () => lists.UpdateAsync(ListId, new Dictionary<string, object?> { ["valueKind"] = "ip" }, Actor)),
                ("UUID", () => lists.UpdateAsync("not-a-uuid", new Dictionary<string, object?> { ["label"] = "A" }, Actor)),
                ("1 to 5000", () => lists.AddItemsAsync(ListId, [], Actor)),
                ("1 to 5000", () => lists.AddItemsAsync(ListId, tooMany, Actor)),
                ("note", () => lists.AddItemsAsync(ListId, [Item("note", new string('n', 201))], Actor)),
                ("expiresAt", () => lists.AddItemsAsync(ListId, [Item("expiresAt", "soon")], Actor)),
                ("merchantId", () => lists.AddItemsAsync(ListId, [Item("merchantId", "m")], Actor)),
                ("together", () => lists.RemoveItemsAsync(ListId, null, null, Actor)),
                ("UUIDs", () => lists.RemoveItemsAsync(ListId, null, ["x"], Actor)),
                ("limit", () => lists.ListItemsAsync(ListId, limit: 501)),
                ("offset", () => lists.ListItemsAsync(ListId, offset: -1)),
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
        Assert.Equal(13, FraudNamedListValues.ValueKinds.Count);
        Assert.Equal(["email", "phone", "tc_number", "card_fingerprint"], FraudNamedListValues.PersonalDataKinds);
        Assert.Equal(["new", "duplicate_in_request", "already_listed", "invalid"], FraudNamedListValues.ItemVerdicts);
        Assert.Equal(["invalid_value", "note_too_long", "invalid_expires_at"], FraudNamedListValues.ItemReasons);
        Assert.Equal((200, 100000, 5000), (FraudNamedListValues.MaxListsPerMerchant, FraudNamedListValues.MaxItemsPerList,
            FraudNamedListValues.MaxItemsPerCall));
        Assert.Equal("@list:", FraudNamedListValues.ReferencePrefix);
    }
}
