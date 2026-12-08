namespace Lunixi.Sdk.Tests;

public class FraudCardPresentTests
{
    private static Dictionary<string, object?> PointOfSale() => new()
    {
        ["terminalId"] = "T-0042",
        ["terminalLocation"] = new Dictionary<string, object?> { ["country"] = "TR", ["city"] = "Istanbul" },
        ["entryMode"] = "contactless",
        ["original"] = new Dictionary<string, object?> { ["paymentId"] = "pay_1", ["amount"] = "125000", ["currency"] = "TRY" },
    };

    [Fact]
    public void CardPresentRequestCarriesPointOfSale()
    {
        var request = new FraudEvaluateRequest(new Dictionary<string, object?>
        {
            ["channel"] = FraudCardPresentValues.CardPresentChannel,
            ["operationKind"] = "pos_refund",
            ["pointOfSale"] = PointOfSale(),
        });
        Assert.Equal("card_present", request.Payload.GetProperty("channel").GetString());
        Assert.Equal("T-0042", request.Payload.GetProperty("pointOfSale").GetProperty("terminalId").GetString());
        // A value outside a dictionary is left to the service, which drops it without failing the decision.
        _ = new FraudEvaluateRequest(new { pointOfSale = new { entryMode = "fallback_swipe" } });
    }

    [Fact]
    public void UnknownPointOfSaleKeysFailLocally()
    {
        Assert.Throws<LunixiConfigurationException>(() => new FraudEvaluateRequest(new { pointOfSale = new { cardNumber = "4111" } }));
        Assert.Throws<LunixiConfigurationException>(() => new FraudEvaluateRequest(new { pointOfSale = new { terminalLocation = new { street = "x" } } }));
        Assert.Throws<LunixiConfigurationException>(() => new FraudEvaluateRequest(new { pointOfSale = new { original = new { pan = "x" } } }));
        Assert.Throws<LunixiConfigurationException>(() => new FraudEvaluateRequest(new { pointOfSale = "T-1" }));
    }

    [Fact]
    public void CardPresentValuesMatchTheGateway()
    {
        Assert.Equal(11, FraudCardPresentValues.ContextEventTypes.Count);
        Assert.Equal("settlement_reported", FraudCardPresentValues.ContextEventTypes[^1]);
        Assert.Equal(["chip", "contactless", "swipe", "manual", "qr", "other"], FraudCardPresentValues.EntryModes);
        Assert.All(FraudCardPresentValues.OperationKinds, kind => Assert.StartsWith("pos_", kind));
    }
}
