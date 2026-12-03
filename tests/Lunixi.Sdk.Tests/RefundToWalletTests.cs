using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>Refund to wallet and its read-only eligibility check. Mirrors <c>node/test/refund-to-wallet.test.js</c>.</summary>
public class RefundToWalletTests
{
    private const string Intent = "pi_01HZX";
    private const string Key = "refund-to-wallet:order-1";

    [Fact]
    public void TheFieldListsAndValuesMatchTheGateway()
    {
        Assert.Equal(new[] { "amount", "reason", "programId", "customerId" }, RefundToWallet.Fields);
        Assert.Equal(new[] { "customerId", "programId" }, RefundToWallet.EligibilityFields);
        Assert.Equal(new[] { "STRONG", "WEAK", "NONE" }, RefundToWalletMatchStrengths.All);
        Assert.Contains("WALLET_REQUIRES_LIVE_PAYMENT", RefundToWalletEligibilityReasons.All);
        Assert.Equal("payment.refund.wallet_partial_unsupported", RefundToWallet.WalletPartialRefundUnsupported);
    }

    [Fact]
    public async Task RefundToWalletIsSignedWithTheKeyAndTheGivenFields()
    {
        using var gateway = new SessionGateway();
        await gateway.Client.Payments.RefundToWalletAsync(Intent, new { amount = "1500", reason = "store credit", programId = "wp_1", customerId = "cust_10241" }, Key);
        await gateway.Client.Payments.RefundToWalletAsync(Intent, null, Key + "-2");
        var calls = gateway.Calls;
        Assert.Equal("POST", calls[0].Method);
        Assert.Equal($"/api/v1/payments/{Intent}/refund-to-wallet", calls[0].PathAndQuery);
        using (var body = JsonDocument.Parse(calls[0].Body!))
        {
            Assert.Equal(new[] { "amount", "reason", "programId", "customerId" }, body.RootElement.EnumerateObject().Select(p => p.Name));
            Assert.Equal("1500", body.RootElement.GetProperty("amount").GetString());
        }
        Assert.Equal(Key, calls[0].IdempotencyKey);
        Assert.Null(calls[1].Body);
        Assert.Equal(Key + "-2", calls[1].IdempotencyKey);
        Assert.All(calls, call => Assert.True(call.SignatureOk));
    }

    [Fact]
    public async Task EligibilityPostsTheCustomerIdWithoutAKey()
    {
        using var gateway = new SessionGateway(_ => Task.FromResult(FakeHandler.Json(
            "{\"status\":\"success\",\"data\":{\"eligible\":true,\"matchedBy\":\"CUSTOMER_ID\",\"matchStrength\":\"STRONG\",\"maskedTarget\":\"A*** L***\",\"defaultDestination\":\"CARD\",\"reason\":\"MATCHED\"}}")));
        var answer = await gateway.Client.Payments.RefundToWalletEligibilityAsync(Intent, new { customerId = "cust_10241" });
        Assert.Equal("CARD", answer.Data.GetProperty("defaultDestination").GetString());
        await gateway.Client.Payments.RefundToWalletEligibilityAsync(Intent);
        var calls = gateway.Calls;
        Assert.Equal($"/api/v1/payments/{Intent}/refund-to-wallet/eligibility", calls[0].PathAndQuery);
        Assert.Equal("{\"customerId\":\"cust_10241\"}", calls[0].Body);
        Assert.Null(calls[0].IdempotencyKey);
        Assert.Equal("{}", calls[1].Body);
        Assert.All(calls, call => Assert.True(call.SignatureOk));
    }

    [Fact]
    public async Task RefundToWalletCallsAreCheckedBeforeSending()
    {
        using var gateway = new SessionGateway();
        var payments = gateway.Client.Payments;
        var cases = new (Func<Task> Run, string Message)[]
        {
            (() => payments.RefundToWalletAsync(Intent, new { amount = "1500" }, ""), "Idempotency-Key"),
            (() => payments.RefundToWalletAsync(Intent, new { amount = 1500 }, Key), "positive canonical minor-unit"),
            (() => payments.RefundToWalletAsync(Intent, new { amount = "0" }, Key), "positive canonical minor-unit"),
            (() => payments.RefundToWalletAsync(Intent, new { amount = "15.00" }, Key), "positive canonical minor-unit"),
            (() => payments.RefundToWalletAsync(Intent, new { phone = "+905551112233" }, Key), "does not accept phone"),
            (() => payments.RefundToWalletAsync(Intent, new { paymentIntentId = Intent }, Key), "does not accept paymentIntentId"),
            (() => payments.RefundToWalletAsync(Intent, new { customerId = " " }, Key), "customerId must be a non-empty string"),
            (() => payments.RefundToWalletAsync(Intent, new { programId = 7 }, Key), "programId must be a non-empty string"),
            (() => payments.RefundToWalletAsync("", null, Key), "resource identifier"),
            (() => payments.RefundToWalletEligibilityAsync(Intent, new { amount = "1500" }), "does not accept amount"),
            (() => payments.RefundToWalletEligibilityAsync(Intent, new { customerId = "" }), "customerId must be a non-empty string"),
        };
        foreach (var (run, message) in cases)
        {
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(run);
            Assert.Contains(message, error.Message);
        }
        Assert.Empty(gateway.Calls);
    }
}
