using System.Text.Json;

namespace Lunixi.Sdk.Tests;

public class RoutingPinTests
{
    private const string ConnectionUuid = "8b1f2c3d-4e5f-4a6b-8c7d-9e0f1a2b3c4d";

    private static DirectMethodPaymentRequest Order() => new DirectMethodPaymentRequest("10000", "TRY", "ORDER-1")
        .WithBuyer(TestOrder.Buyer).WithBillingAddress(TestOrder.Address).WithBasketItems(TestOrder.Basket("10000"));

    [Fact]
    public void ValuesMatchTheContract()
    {
        Assert.Equal(new[] { "PREFER", "STRICT" }, RoutingPinModes.All);
        Assert.Equal(new[] { "APPLIED", "FALLBACK" }, RoutingPinOutcomes.All);
        Assert.Equal("payment.routing.pin_not_eligible", RoutingPinErrorCodes.PinNotEligible);
        Assert.Equal("installment.quote.pin_mismatch", RoutingPinErrorCodes.InstallmentQuotePinMismatch);
        Assert.Equal("payment.routing.pin_violation", RoutingPinErrorCodes.PinViolation);
        Assert.Equal(new[] { "PROVIDER_CREDENTIAL", "BLOCK_PROVIDER", "PAYMENT_METHOD", "ENVIRONMENT" }, RoutingPinMismatches.All);
        Assert.Equal("payment.connection.status_changed", PaymentConnectionEvents.StatusChanged);
        Assert.Equal(new[] { "ACTIVE", "MAINTENANCE", "INACTIVE", "DELETED" }, PaymentConnectionStatuses.All);
        Assert.Equal(new[] { "credentialId", "merchantId", "providerCode", "displayName", "environment", "status", "previousStatus" },
            PaymentConnectionStatusChanged.Fields);
        Assert.Equal("subscription.routing_pin_blocked", SubscriptionEvents.RoutingPinBlocked);
        Assert.Equal(new[] { "requested", "blocked" }, SubscriptionRoutes.RoutingFields);
        Assert.Equal(new[] { "code", "reason", "at" }, SubscriptionRoutes.RoutingBlockFields);
        Assert.Equal(new[] { "subscriptionId", "invoiceId", "routing", "code", "reason", "blockedAt" }, SubscriptionRoutes.RoutingPinBlockedFields);
        Assert.Equal(new[] { "providerCode", "credentialId", "mode" }, RoutingPin.Fields);
        Assert.Contains("routing", PaymentMethodFields.DirectMethodPayment);
        Assert.Contains("routing", SplitPaymentFields.Leg);
        Assert.Equal(new[] { "environment" }, PaymentLinkFields.CreateOnly);
    }

    [Fact]
    public void AnInvalidPinIsRefusedLocally()
    {
        Assert.Throws<LunixiConfigurationException>(() => Order().WithCard(new { cardToken = "t" }).WithRouting(new RoutingPin()));
        Assert.Throws<LunixiConfigurationException>(() => Order().WithCard(new { cardToken = "t" }).WithRouting(new RoutingPin(CredentialId: "x")));
        Assert.Throws<LunixiConfigurationException>(() => Order().WithCard(new { cardToken = "t" }).WithRouting(new RoutingPin("p", Mode: "ALWAYS")));
        var body = Order().WithCard(new { cardToken = "t" }).WithRouting(new RoutingPin(CredentialId: ConnectionUuid, Mode: RoutingPinModes.Strict)).ToPayload();
        Assert.Equal(ConnectionUuid, body.GetProperty("routing").GetProperty("credentialId").GetString());
        Assert.False(body.GetProperty("routing").TryGetProperty("providerCode", out _));
    }

    [Fact]
    public void MethodBlockAndBankTransferRules()
    {
        Assert.Throws<LunixiConfigurationException>(() =>
            Order().WithMethodFields(PaymentMethods.Wallet, "wallet_a").WithRouting(new RoutingPin("wallet_b")).ToPayload());
        Assert.Throws<LunixiConfigurationException>(() =>
            Order().WithMethodFields(PaymentMethods.BankTransfer, null, new { bankCode = "0062" }).WithRouting(new RoutingPin(CredentialId: ConnectionUuid)).ToPayload());
    }

    [Fact]
    public void SplitLegPinNamesItsPath()
    {
        var error = Assert.Throws<LunixiConfigurationException>(() => new SplitPaymentRequest(new
        {
            totalAmount = "100",
            currency = "TRY",
            ownerRef = "owner",
            buyer = TestOrder.Buyer,
            billingAddress = TestOrder.Address,
            basketItems = TestOrder.Basket("100"),
            legs = new object[] { new { paymentMethod = "WALLET", amount = "100", wallet = new { providerCode = "a" }, routing = new { providerCode = "b" } } },
        }));
        Assert.Contains("legs[0].routing", error.Message);
    }

    [Fact]
    public async Task ConnectionsAreListedWithASignedGet()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"data\":{\"connections\":[{\"credentialId\":\"" + ConnectionUuid + "\",\"providerCode\":\"p\",\"status\":\"MAINTENANCE\",\"supports3DS\":true}]}}"));
        using (client)
        {
            var response = await client.Payments.Connections.ListAsync("QR");
            Assert.Equal("/api/v1/payments/connections?paymentMethod=QR_CODE", requests.Single().PathAndQuery);
            Assert.True(requests.Single().Signed);
            var row = Assert.Single(PaymentConnection.ListFrom(response));
            Assert.Equal(PaymentConnectionStatuses.Maintenance, row.Status);
            Assert.True(row.Supports3DS);
        }
    }

    [Fact]
    public void AnInstallmentQuoteTheStrictTargetDoesNotOfferKeepsRoutingWithoutAnOutcome()
    {
        using var document = JsonDocument.Parse("{\"binding\":false,\"routing\":{\"requested\":{\"providerCode\":null,\"credentialId\":\"" + ConnectionUuid
            + "\",\"mode\":\"STRICT\"},\"outcome\":null,\"reason\":\"MAINTENANCE\"}}");
        var result = RoutingPinResult.FromData(document.RootElement);
        Assert.NotNull(result);
        Assert.Equal("", result!.Outcome);
        Assert.Equal(RoutingPinReasons.Maintenance, result.Reason);
        Assert.Equal(ConnectionUuid, result.Requested.CredentialId);
    }

    [Fact]
    public async Task APaymentLinkPinIsCheckoutRouting()
    {
        var body = CreatePaymentLinkRequest.Fixed(PaymentLinkUsages.SingleUse, "1000", "TRY", "Order")
            .WithRouting(new RoutingPin(CredentialId: ConnectionUuid)).WithCheckout(requireThreeDs: true).ToPayload();
        Assert.False(body.TryGetProperty("routing", out _));
        Assert.Equal(ConnectionUuid, body.GetProperty("checkout").GetProperty("routing").GetProperty("credentialId").GetString());
        Assert.True(body.GetProperty("checkout").GetProperty("requireThreeDs").GetBoolean());
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"data\":{\"id\":\"link-1\"}}"));
        using (client)
        {
            await client.PaymentLinks.UpdateAsync("link-1", 1, new { checkout = new { paymentMethods = Array.Empty<string>(), routing = new { credentialId = ConnectionUuid } } });
            using var sent = JsonDocument.Parse(requests.Single().Body!);
            Assert.Equal(ConnectionUuid, sent.RootElement.GetProperty("checkout").GetProperty("routing").GetProperty("credentialId").GetString());
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.PaymentLinks.UpdateAsync("link-1", 1, new { routing = new { credentialId = ConnectionUuid } }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.PaymentLinks.UpdateAsync("link-1", 1, new { checkout = new { routing = new { mode = "STRICT" } } }));
        }
    }

    [Fact]
    public async Task SubscriptionUpdateRoutingSendsAPinOrNull()
    {
        var answer = "{\"data\":{\"id\":\"sub_1\",\"status\":\"PAST_DUE\",\"routing\":{\"requested\":{\"providerCode\":null,\"credentialId\":\"" + ConnectionUuid
            + "\",\"mode\":\"STRICT\"},\"blocked\":{\"code\":\"payment.routing.pin_not_eligible\",\"reason\":\"TWO_D_NOT_SUPPORTED\",\"at\":\"2026-11-25T10:00:00.000Z\"}}}}";
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(answer));
        using (client)
        {
            var subscription = await client.Subscriptions.UpdateRoutingAsync("sub_1", new RoutingPin(CredentialId: ConnectionUuid, Mode: RoutingPinModes.Strict), "new account");
            await client.Subscriptions.UpdateRoutingAsync("sub_1", null);
            Assert.Equal("POST", requests[0].Method);
            Assert.Equal("/api/v1/subscriptions/subscriptions/sub_1/routing", requests[0].PathAndQuery);
            Assert.Equal("{\"routing\":{\"credentialId\":\"" + ConnectionUuid + "\",\"mode\":\"STRICT\"},\"reason\":\"new account\"}", requests[0].Body);
            Assert.Equal("{\"routing\":null}", requests[1].Body);
            var routing = SubscriptionRouting.FromData(subscription);
            Assert.NotNull(routing);
            Assert.True(routing!.Blocked);
            Assert.Equal(RoutingPinErrorCodes.PinNotEligible, routing.BlockCode);
            Assert.Equal(ConnectionUuid, routing.Requested.CredentialId);
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.Subscriptions.UpdateRoutingAsync("sub_1", new RoutingPin(Mode: RoutingPinModes.Strict)));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => client.Subscriptions.UpdateRoutingAsync("sub_1", null, new string('x', 501)));
        }
    }

    [Fact]
    public void RoutingResultKeepsAnUnknownReason()
    {
        using var document = JsonDocument.Parse("{\"routing\":{\"requested\":{\"providerCode\":\"p\"},\"outcome\":\"FALLBACK\",\"reason\":\"NEW_REASON\"}}");
        var result = RoutingPinResult.FromData(document.RootElement);
        Assert.NotNull(result);
        Assert.Equal(RoutingPinOutcomes.Fallback, result!.Outcome);
        Assert.Equal("NEW_REASON", result.Reason);
        Assert.Equal("p", result.Requested.ProviderCode);
        using var none = JsonDocument.Parse("{\"paymentId\":\"p\"}");
        Assert.Null(RoutingPinResult.FromData(none.RootElement));
    }
}
