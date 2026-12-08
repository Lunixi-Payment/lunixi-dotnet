using System.Numerics;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// <see cref="IdentityAgentsClient.ArgumentsDigest"/> against the shared vectors (<c>Fixtures/identity-arguments-digest.json</c>, a
/// byte-for-byte copy of <c>contracts/vectors/identity-arguments-digest.json</c>). Every value here is made up.
/// </summary>
public class IdentityAgentArgumentsDigestTests
{
    private static JsonDocument Vectors()
        => JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures/identity-arguments-digest.json")));

    private static string Refused(object? value)
        => Assert.Throws<LunixiConfigurationException>(() => IdentityAgentsClient.ArgumentsDigest(value)).Message;

    [Fact]
    public void EverySharedVectorMatchesAsJsonElementAndAsJsonNode()
    {
        using var vectors = Vectors();
        var all = vectors.RootElement.GetProperty("vectors").EnumerateArray().ToList();
        Assert.NotEmpty(all);
        foreach (var vector in all)
        {
            var expected = vector.GetProperty("digest").GetString();
            var value = vector.GetProperty("value");
            Assert.Equal(expected, IdentityAgentsClient.ArgumentsDigest(value));
            Assert.Equal(expected, IdentityAgentsClient.ArgumentsDigest(JsonNode.Parse(value.GetRawText())));
        }
    }

    [Fact]
    public void EveryRejectedInputFailsWithoutNamingTheValue()
    {
        using var vectors = Vectors();
        var rejected = vectors.RootElement.GetProperty("rejected").EnumerateArray().ToList();
        Assert.NotEmpty(rejected);
        foreach (var vector in rejected)
        {
            var json = vector.GetProperty("json").GetString()!;
            using var parsed = JsonDocument.Parse(json);
            var message = Refused(parsed.RootElement);
            Assert.Contains("pass amounts and decimals as strings", message);
            Assert.DoesNotContain("12.5", message);
            Assert.DoesNotContain("9007199254740993", message);
            Refused(JsonNode.Parse(json));
        }
    }

    [Fact]
    public void WholeValuedNumbersAreIntegers()
    {
        const string json = "{\"n\":1.0,\"m\":-0.0,\"k\":1e3}";
        const string digest = "sha256:32bf1dbb47e6334a2af3d7753a9e73ecd26c7982d79969fb9fe220fa19854427";
        using var parsed = JsonDocument.Parse(json);
        Assert.Equal(digest, IdentityAgentsClient.ArgumentsDigest(parsed.RootElement));
        Assert.Equal(digest, IdentityAgentsClient.ArgumentsDigest(JsonNode.Parse(json)));
        Assert.Equal(digest, IdentityAgentsClient.ArgumentsDigest(new Dictionary<string, object?> { ["n"] = 1.0, ["m"] = -0.0, ["k"] = 1000m }));
        using var vectors = Vectors();
        if (!vectors.RootElement.TryGetProperty("equivalent", out var equivalent)) return;
        foreach (var vector in equivalent.EnumerateArray())
        {
            using var value = JsonDocument.Parse(vector.GetProperty("json").GetString()!);
            Assert.Equal(vector.GetProperty("digest").GetString(), IdentityAgentsClient.ArgumentsDigest(value.RootElement));
        }
    }

    [Fact]
    public void DictionariesListsAndClrNumbersMatchTheJsonForm()
    {
        var fromDictionary = IdentityAgentsClient.ArgumentsDigest(new Dictionary<string, object?>
        {
            ["recipient"] = new Dictionary<string, object?> { ["name"] = "Örnek Alıcı", ["iban"] = "TR000000000000000000000001" },
            ["note"] = null,
            ["instant"] = true,
            ["currency"] = "TRY",
            ["amount"] = "12500",
        });
        Assert.Equal("sha256:f75a53b46eb6bfa9075d76a10ba6f7133bcb3ea78245c51e2bf54eedc8ef17e0", fromDictionary);
        var numbers = IdentityAgentsClient.ArgumentsDigest(new object?[] { 1, "two", new Dictionary<string, object> { ["three"] = 3L } });
        Assert.Equal("sha256:5638683081b5aceda62f960bcb919a2c773077b6fdcb2e434beba64c36d0f8d9", numbers);
        Assert.Equal(numbers, IdentityAgentsClient.ArgumentsDigest(new List<object?> { (byte)1, "two", new JsonObject { ["three"] = 3.0m } }));
        Assert.Equal(numbers, IdentityAgentsClient.ArgumentsDigest(JsonNode.Parse("[1.0,\"two\",{\"three\":3}]")));
        Assert.Matches("^sha256:[0-9a-f]{64}$", IdentityAgentsClient.ArgumentsDigest(new BigInteger(9_007_199_254_740_991L)));
    }

    [Fact]
    public void Utf16KeyOrderIsOrdinalNotCultural()
    {
        var keys = new Dictionary<string, object?> { ["דּ"] = 1, ["\U0001F600"] = 2, ["z"] = 3, ["é"] = 4, ["A"] = 5 };
        Assert.Equal("sha256:cfe52c2abea67e10dbb735856d53b4e8780cc54c4aedcbfa010383f083380b95", IdentityAgentsClient.ArgumentsDigest(keys));
    }

    [Fact]
    public void UnsupportedValuesFail()
    {
        Assert.Contains("pass amounts and decimals as strings", Refused(12.5));
        Refused(0.1m);
        Refused(double.NaN);
        Refused(double.PositiveInfinity);
        Refused(float.NegativeInfinity);
        Refused(9_007_199_254_740_992L);
        Refused(-9_007_199_254_740_992L);
        Refused(ulong.MaxValue);
        Refused(new object());
        Refused(new Dictionary<int, string> { [1] = "numeric key" });
        Refused("\uD83D");
        var loop = new List<object?>();
        loop.Add(loop);
        Refused(loop);
        using var duplicate = JsonDocument.Parse("{\"a\":1,\"a\":2}");
        Refused(duplicate.RootElement);
    }
}
