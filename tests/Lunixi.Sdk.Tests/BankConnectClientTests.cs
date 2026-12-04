using System.Net;
using System.Text.Json.Nodes;
using static Lunixi.Sdk.Tests.PhysicalPosTestSupport;

namespace Lunixi.Sdk.Tests;

public class BankConnectClientTests
{
    private const string TransferAnswer = "{\"data\":{\"transfer\":{\"id\":\"tr_1\",\"status\":\"SUBMITTED\",\"amountMinor\":\"150075\"},\"stepUp\":null,\"replayed\":false}}";

    private static object Transfer() => new
    {
        accountId = "acc_1",
        receiverIban = "TR330006100519786457841326",
        receiverName = " Ayşe Yılmaz ",
        amountMinor = "150075",
        currency = "try",
        paymentPurpose = "",
        description = "Invoice 1001",
    };

    [Fact]
    public async Task ReadsAreSignedAndFiltersAreEncoded()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"data\":{\"items\":[{\"transactionId\":\"t1\",\"amountMinor\":\"500\"}]},\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"c2\",\"totalCount\":null}}"));
        using (client)
        {
            var bank = client.BankConnect;
            var page = await bank.ListTransactionsAsync(new Dictionary<string, object?>
            {
                ["accountId"] = new[] { "acc_1", "acc_2" },
                ["bookedFrom"] = DateTimeOffset.Parse("2026-11-01T00:00:00+03:00"),
                ["bookedTo"] = "2026-11-15T00:00:00Z",
                ["direction"] = BankTransactionDirections.Credit,
                ["minAmountMinor"] = "0",
                ["maxAmountMinor"] = "100000",
                ["canonicalType"] = new[] { BankTransactionTypes.TransferIn, BankTransactionTypes.PosSettlement },
                ["limit"] = 50,
            });
            await bank.ListConnectionsAsync(new Dictionary<string, object?> { ["status"] = new[] { BankConnectionStatuses.Active, BankConnectionStatuses.Degraded } });
            await bank.ListAccountsAsync(new Dictionary<string, object?> { ["currency"] = "eur", ["status"] = BankAccountStatuses.Active });
            await bank.GetAccountAsync("acc_1");
            await bank.RequestSyncAsync("acc_1");

            Assert.Equal(("t1", true, "c2"), (page.Items[0].GetProperty("transactionId").GetString(), page.HasMore, page.NextCursor));
            Assert.Null(page.TotalCount);
            Assert.Equal(new[]
            {
                "GET /api/v1/bank-connect/transactions?limit=50&accountId=acc_1%2Cacc_2&bookedFrom=2026-10-31T21%3A00%3A00.000Z&bookedTo=2026-11-15T00%3A00%3A00Z&direction=CREDIT&minAmountMinor=0&maxAmountMinor=100000&canonicalType=TRANSFER_IN%2CPOS_SETTLEMENT",
                "GET /api/v1/bank-connect/connections?status=ACTIVE%2CDEGRADED",
                "GET /api/v1/bank-connect/accounts?currency=EUR&status=ACTIVE",
                "GET /api/v1/bank-connect/accounts/acc_1",
                "POST /api/v1/bank-connect/accounts/acc_1/sync",
            }, requests.Select(r => r.Method + " " + r.PathAndQuery));
            Assert.All(requests, request => Assert.True(request.Signed));
            Assert.Null(requests[4].Body);
            Assert.Null(requests[4].IdempotencyKey);
        }
    }

    [Fact]
    public async Task FilterRulesFailBeforeSending()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json());
        using (client)
        {
            var bank = client.BankConnect;
            Task Transactions(Dictionary<string, object?> filters) => bank.ListTransactionsAsync(filters);
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => bank.ListBanksAsync(new Dictionary<string, object?> { ["limit"] = 101 }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => bank.ListBanksAsync(new Dictionary<string, object?> { ["includeTotal"] = true }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => bank.ListBalancesAsync(new Dictionary<string, object?> { ["accountId"] = Enumerable.Range(0, 101).Select(i => "acc_" + i).ToArray() }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => bank.ListBalancesAsync(new Dictionary<string, object?> { ["accountId"] = "acc_1,acc_2" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => bank.ListAccountsAsync(new Dictionary<string, object?> { ["status"] = BankConnectionStatuses.Degraded }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["minAmountMinor"] = 100 }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["minAmountMinor"] = "10.5" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["minAmountMinor"] = "500", ["maxAmountMinor"] = "100" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["bookedTo"] = "2026-11-15T00:00:00Z" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["bookedFrom"] = "2026-11-15T00:00:00Z", ["bookedTo"] = "2026-11-01T00:00:00Z" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["bookedFrom"] = "2026-01-01T00:00:00Z", ["bookedTo"] = "2026-04-04T00:00:00Z" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["canonicalType"] = "SALARY" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["environment"] = "LIVE" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => bank.GetTransactionAsync(""));
            Assert.Empty(requests);

            await Transactions(new() { ["bookedFrom"] = "2026-01-01T00:00:00Z", ["bookedTo"] = "2026-04-03T00:00:00Z", ["limit"] = null });
            Assert.Single(requests);
        }
    }

    [Fact]
    public async Task TransferCreateGeneratesAKeyAndChecksTheBody()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json(TransferAnswer, HttpStatusCode.Created));
        using (client)
        {
            var created = await client.BankConnect.Transfers.CreateAsync(Transfer());
            var own = await client.BankConnect.Transfers.CreateAsync(Transfer(), "payout-1001-attempt");

            Assert.True(Guid.TryParse(created.IdempotencyKey, out _));
            Assert.Equal(created.IdempotencyKey, requests[0].IdempotencyKey);
            Assert.Equal(("payout-1001-attempt", "payout-1001-attempt"), (own.IdempotencyKey, requests[1].IdempotencyKey));
            Assert.Equal((201, false, "tr_1"), (created.StatusCode, created.Replayed, created.Entity!.Value.GetProperty("id").GetString()));
            Assert.Equal(("POST", "/api/v1/bank-connect/transfers"), (requests[0].Method, requests[0].PathAndQuery));
            Assert.True(requests[0].Signed);
            Assert.Equal(
                "{\"accountId\":\"acc_1\",\"receiverIban\":\"TR330006100519786457841326\",\"receiverName\":\"Ayşe Yılmaz\",\"amountMinor\":\"150075\",\"currency\":\"TRY\",\"description\":\"Invoice 1001\"}",
                requests[0].Body);

            var transfers = client.BankConnect.Transfers;
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(Transfer(), "short"));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(Transfer(), "has a space in it"));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", receiverName = "Ayşe", amountMinor = 150075 }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", receiverName = "Ayşe", amountMinor = "0" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", receiverName = "A", amountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", receiverName = "Ayşe", amountMinor = "1", paymentPurpose = "has space" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", receiverName = "Ayşe", amountMinor = "1", description = new string('x', 141) }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", receiverName = "Ayşe", amountMinor = "1", environment = "LIVE" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { receiverIban = "TR33", receiverName = "Ayşe", amountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.ListAsync(new Dictionary<string, object?> { ["status"] = "DONE" }));
            Assert.Equal(2, requests.Count);
        }
    }

    [Fact]
    public async Task TransferCreateRetriesA5xxWithTheSameKey()
    {
        var (client, requests) = Scripted(2,
            () => Error(HttpStatusCode.ServiceUnavailable, "bank_connect.auth.ip_allowlist_unavailable"),
            NetworkFailure,
            () => FakeHandler.Json(TransferAnswer, HttpStatusCode.Created));
        using (client)
        {
            var created = await client.BankConnect.Transfers.CreateAsync(Transfer());
            Assert.Equal(3, requests.Count);
            Assert.All(requests, request => Assert.Equal(created.IdempotencyKey, request.IdempotencyKey));
            Assert.Single(requests.Select(request => request.Body).Distinct());
        }
    }

    [Fact]
    public async Task FxQuoteTakesExactlyOneAmountAndOrdersAreKeyed()
    {
        var (client, requests) = RecordingClient.Create(request => request.RequestUri!.AbsolutePath.EndsWith("/orders", StringComparison.Ordinal)
            ? FakeHandler.Json("{\"data\":{\"order\":{\"id\":\"fx_1\",\"status\":\"SUBMITTED\"},\"replayed\":true}}", HttpStatusCode.Created)
            : FakeHandler.Json("{\"data\":{\"id\":\"q_1\",\"sourceAmountMinor\":\"10000\",\"targetAmountMinor\":\"290\"}}", HttpStatusCode.Created));
        using (client)
        {
            var fx = client.BankConnect.Fx;
            await fx.CreateQuoteAsync(new { sourceAccountId = "acc_try", targetAccountId = "acc_eur", sourceAmountMinor = "10000" });
            var order = await fx.CreateOrderAsync(new { quoteId = "q_1" }, "fx-order-0000001");
            await fx.ListOrdersAsync(new Dictionary<string, object?> { ["status"] = new[] { BankFxOrderStatuses.Completed, BankFxOrderStatuses.Failed } });
            await fx.ListRatesAsync("con_1");

            Assert.True(order.Replayed);
            Assert.Equal("fx_1", order.Entity!.Value.GetProperty("id").GetString());
            Assert.Equal(new[]
            {
                "POST /api/v1/bank-connect/fx/quotes",
                "POST /api/v1/bank-connect/fx/orders",
                "GET /api/v1/bank-connect/fx/orders?status=COMPLETED%2CFAILED",
                "GET /api/v1/bank-connect/fx/rates?connectionId=con_1",
            }, requests.Select(r => r.Method + " " + r.PathAndQuery));
            Assert.Null(requests[0].IdempotencyKey);
            Assert.Equal("fx-order-0000001", requests[1].IdempotencyKey);

            await Assert.ThrowsAsync<LunixiConfigurationException>(() => fx.CreateQuoteAsync(new { sourceAccountId = "a", targetAccountId = "b" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => fx.CreateQuoteAsync(new { sourceAccountId = "a", targetAccountId = "b", sourceAmountMinor = "1", targetAmountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => fx.CreateQuoteAsync(new { sourceAccountId = "a", targetAccountId = "a", sourceAmountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => fx.CreateOrderAsync(new { quoteId = "q_1", fxSessionId = "s" }));
            Assert.Equal(4, requests.Count);
        }
    }

    [Fact]
    public void TransactionWebhookIsRead()
    {
        var data = new JsonObject
        {
            ["transactionId"] = "t1",
            ["accountId"] = "acc_1",
            ["connectionId"] = "con_1",
            ["bankEftCode"] = "0062",
            ["bankName"] = "Bank",
            ["direction"] = "CREDIT",
            ["amountMinor"] = "150075",
            ["currency"] = "TRY",
            ["bookedAt"] = "2026-11-15T07:00:00Z",
            ["valueAt"] = null,
            ["receivedAt"] = "2026-11-15T07:01:00Z",
            ["canonicalType"] = "TRANSFER_IN",
            ["description"] = "Invoice",
            ["counterpartyNameMasked"] = "A*** Y***",
            ["counterpartyIbanMasked"] = null,
            ["receiptNo"] = null,
        };
        var received = BankAccountTransactionReceivedData.FromWebhook(Verify(BankConnectEvents.TransactionReceived, data));
        Assert.Equal(("evt_1", "t1", "150075", "CREDIT", "LIVE"), (received.EventId, received.TransactionId, received.AmountMinor, received.Direction, received.Environment));
        Assert.Null(received.ValueAt);
        Assert.Equal("A*** Y***", received.CounterpartyNameMasked);

        data["amountMinor"] = 150075;
        Assert.Throws<LunixiWebhookException>(() => BankAccountTransactionReceivedData.FromWebhook(Verify(BankConnectEvents.TransactionReceived, data)));
        Assert.Throws<LunixiWebhookException>(() => BankAccountTransactionReceivedData.FromWebhook(Verify(BankTransferEvents.Completed, data)));
    }

    [Fact]
    public void TransferWebhookIsReadAndPaymentTransferEventsAreRefused()
    {
        var data = new JsonObject
        {
            ["transferId"] = "tr_1",
            ["connectionId"] = "con_1",
            ["accountId"] = "acc_1",
            ["status"] = BankTransferStatuses.Failed,
            ["rail"] = null,
            ["amountMinor"] = "150075",
            ["currency"] = "TRY",
            ["failureCode"] = "bank_connect.transfer.insufficient_balance",
            ["idempotencyKey"] = "payout-1001-attempt",
            ["createdAt"] = "2026-11-15T07:00:00Z",
            ["failedAt"] = "2026-11-15T07:02:00Z",
        };
        var failed = BankTransferWebhookData.FromWebhook(Verify(BankTransferEvents.Failed, data));
        Assert.Equal((BankTransferEvents.Failed, "tr_1", BankTransferStatuses.Failed, "payout-1001-attempt"), (failed.Type, failed.TransferId, failed.Status, failed.IdempotencyKey));
        Assert.Null(failed.Rail);
        Assert.Equal("bank_connect.transfer.insufficient_balance", failed.FailureCode);
        Assert.Throws<LunixiWebhookException>(() => BankTransferWebhookData.FromWebhook(Verify(PaymentBankTransferEvents.Underpaid, data)));
    }

    [Fact]
    public async Task PosAccountReadsAreSignedAndFiltersAreEncoded()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json("{\"data\":{\"items\":[{\"acquiringAccountId\":\"pa_1\",\"status\":\"ACTIVE\"}]},\"pageInfo\":{\"hasMore\":false,\"nextCursor\":null}}"));
        using (client)
        {
            var pos = client.BankConnect.PosAccounts;
            var page = await pos.ListAccountsAsync(new Dictionary<string, object?> { ["connectionId"] = " con_1 ", ["limit"] = 10 });
            await pos.GetAccountAsync("pa_1");
            await pos.ListTerminalsAsync("pa_1", new Dictionary<string, object?> { ["cursor"] = "c2" });
            await pos.ListTransactionsAsync("pa_1", new Dictionary<string, object?>
            {
                ["terminalId"] = "term_1",
                ["from"] = DateTimeOffset.Parse("2026-11-01T00:00:00+03:00"),
                ["to"] = "2026-11-15T00:00:00Z",
                ["type"] = new[] { BankPosTransactionTypes.Sale, BankPosTransactionTypes.InstallmentSale },
                ["cardBrand"] = " visa ",
                ["minAmountMinor"] = "0",
                ["maxAmountMinor"] = "100000",
                ["provisional"] = false,
            });
            await pos.ListStatementAsync("pa_1", new Dictionary<string, object?> { ["from"] = new DateOnly(2026, 11, 1), ["to"] = " 2026-12-31 " });
            await pos.GetDaySummaryAsync("pa_1", "2026-11-14");
            await pos.GetDaySummaryAsync("pa_1", new DateOnly(2026, 11, 15));
            await pos.RequestSyncAsync("pa_1");

            Assert.Equal(("pa_1", BankPosRecordStatuses.Active, false), (page.Items[0].GetProperty("acquiringAccountId").GetString(), page.Items[0].GetProperty("status").GetString(), page.HasMore));
            Assert.Equal(new[]
            {
                "GET /api/v1/bank-connect/pos-accounts?limit=10&connectionId=con_1",
                "GET /api/v1/bank-connect/pos-accounts/pa_1",
                "GET /api/v1/bank-connect/pos-accounts/pa_1/terminals?cursor=c2",
                "GET /api/v1/bank-connect/pos-accounts/pa_1/transactions?terminalId=term_1&from=2026-10-31T21%3A00%3A00.000Z&to=2026-11-15T00%3A00%3A00Z&type=SALE%2CINSTALLMENT_SALE&cardBrand=visa&minAmountMinor=0&maxAmountMinor=100000&provisional=false",
                "GET /api/v1/bank-connect/pos-accounts/pa_1/statement?from=2026-11-01&to=2026-12-31",
                "GET /api/v1/bank-connect/pos-accounts/pa_1/days/2026-11-14",
                "GET /api/v1/bank-connect/pos-accounts/pa_1/days/2026-11-15",
                "POST /api/v1/bank-connect/pos-accounts/pa_1/sync",
            }, requests.Select(r => r.Method + " " + r.PathAndQuery));
            Assert.All(requests, request => Assert.True(request.Signed));
            Assert.Null(requests[7].Body);
            Assert.Null(requests[7].IdempotencyKey);
        }
    }

    [Fact]
    public async Task PosFilterRulesFailBeforeSending()
    {
        var (client, requests) = RecordingClient.Create(_ => FakeHandler.Json());
        using (client)
        {
            var pos = client.BankConnect.PosAccounts;
            Task Transactions(Dictionary<string, object?> filters) => pos.ListTransactionsAsync("pa_1", filters);
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.ListAccountsAsync(new Dictionary<string, object?> { ["terminalId"] = "term_1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.ListAccountsAsync(new Dictionary<string, object?> { ["limit"] = 101 }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.ListTerminalsAsync(" "));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.GetAccountAsync(""));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["type"] = "PURCHASE" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["cardBrand"] = "VISA-1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["minAmountMinor"] = "-1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["minAmountMinor"] = 100 }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["minAmountMinor"] = "500", ["maxAmountMinor"] = "100" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["from"] = "2026-11-15T00:00:00Z", ["to"] = "2026-11-01T00:00:00Z" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["from"] = "2026-01-01T00:00:00Z", ["to"] = "2026-04-04T00:00:00Z" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["provisional"] = "true" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => Transactions(new() { ["bookedFrom"] = "2026-11-01T00:00:00Z" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.ListStatementAsync("pa_1", new Dictionary<string, object?> { ["from"] = "2026/11/01" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.ListStatementAsync("pa_1", new Dictionary<string, object?> { ["type"] = BankPosTransactionTypes.Sale }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => pos.GetDaySummaryAsync("pa_1", "14.11.2026"));
            Assert.Empty(requests);

            await Transactions(new() { ["from"] = "2026-01-01T00:00:00Z", ["to"] = "2026-04-03T00:00:00Z", ["provisional"] = true, ["limit"] = null });
            Assert.Single(requests);
        }
    }

    [Fact]
    public async Task TransferPreviewAndReceiverVariantsAreChecked()
    {
        var (client, requests) = RecordingClient.Create(request => request.RequestUri!.AbsolutePath.EndsWith("/preview", StringComparison.Ordinal)
            ? FakeHandler.Json("{\"data\":{\"rail\":\"FAST\",\"arrival\":\"INSTANT\",\"receiverBank\":{\"code\":\"0134\",\"name\":\"Bank\",\"logoUrl\":null},\"receiverIbanMasked\":\"TR33 **** 1326\",\"ownAccount\":null,\"fastStatus\":\"ACTIVE\",\"notes\":[\"fast_participants_unknown\"]}}")
            : FakeHandler.Json(TransferAnswer, HttpStatusCode.Created));
        using (client)
        {
            var transfers = client.BankConnect.Transfers;
            var preview = await transfers.PreviewAsync(new { accountId = "acc_1", amountMinor = "150075", receiverIban = " TR330006100519786457841326 ", currency = "try" });
            await transfers.CreateAsync(new { accountId = "acc_1", recipientId = " rcp_1 ", amountMinor = "150075" }, "payout-1002-attempt");
            await transfers.CreateAsync(new { accountId = "acc_1", receiverAccountId = "acc_2", amountMinor = "100", saveRecipient = new { nickname = "" } }, "payout-1003-attempt");
            await transfers.CreateAsync(new
            {
                accountId = "acc_1",
                receiverIban = "TR330006100519786457841326",
                receiverName = "Ayşe Yılmaz",
                amountMinor = "100",
                saveRecipient = new { nickname = " Ayşe " },
            }, "payout-1004-attempt");

            Assert.Equal((BankTransferRails.Fast, BankTransferArrivals.Instant, BankFastStatuses.Active),
                (preview.GetProperty("rail").GetString(), preview.GetProperty("arrival").GetString(), preview.GetProperty("fastStatus").GetString()));
            Assert.Equal(BankTransferPreviewNotes.FastParticipantsUnknown, preview.GetProperty("notes")[0].GetString());
            Assert.Equal(("POST", "/api/v1/bank-connect/transfers/preview"), (requests[0].Method, requests[0].PathAndQuery));
            Assert.All(requests, request => Assert.True(request.Signed));
            Assert.Null(requests[0].IdempotencyKey);
            Assert.Equal("payout-1002-attempt", requests[1].IdempotencyKey);
            Assert.Equal("{\"accountId\":\"acc_1\",\"amountMinor\":\"150075\",\"receiverIban\":\"TR330006100519786457841326\",\"currency\":\"TRY\"}", requests[0].Body);
            Assert.Equal("{\"accountId\":\"acc_1\",\"recipientId\":\"rcp_1\",\"amountMinor\":\"150075\"}", requests[1].Body);
            Assert.Equal("{\"accountId\":\"acc_1\",\"receiverAccountId\":\"acc_2\",\"amountMinor\":\"100\",\"saveRecipient\":{}}", requests[2].Body);
            Assert.Equal(
                "{\"accountId\":\"acc_1\",\"receiverIban\":\"TR330006100519786457841326\",\"receiverName\":\"Ayşe Yılmaz\",\"amountMinor\":\"100\",\"saveRecipient\":{\"nickname\":\"Ayşe\"}}",
                requests[3].Body);

            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.PreviewAsync(new { accountId = "acc_1", amountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.PreviewAsync(new { accountId = "acc_1", amountMinor = "1", receiverIban = "TR33", recipientId = "rcp_1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.PreviewAsync(new { accountId = "acc_1", amountMinor = "1", recipientId = "rcp_1", receiverName = "Ayşe" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.PreviewAsync(new { accountId = "acc_1", amountMinor = "1", recipientId = "rcp_1", currency = "TL" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = "TR33", amountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", recipientId = "rcp_1", receiverAccountId = "acc_2", amountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", receiverIban = new string('T', 43), receiverName = "Ayşe", amountMinor = "1" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", recipientId = "rcp_1", amountMinor = "1", saveRecipient = "yes" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", recipientId = "rcp_1", amountMinor = "1", saveRecipient = new { nickname = "n", label = "l" } }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => transfers.CreateAsync(new { accountId = "acc_1", recipientId = "rcp_1", amountMinor = "1", saveRecipient = new { nickname = new string('n', 65) } }));
            Assert.Equal(4, requests.Count);
        }
    }

    [Fact]
    public async Task TransferRecipientsAreListedCreatedUpdatedAndDeleted()
    {
        const string Recipient = "{\"recipientId\":\"rcp_1\",\"ibanMasked\":\"TR33 **** 1326\",\"name\":\"Ayşe Yılmaz\",\"nickname\":null,\"useCount\":0}";
        var (client, requests) = RecordingClient.Create(request => request.Method == HttpMethod.Get
            ? FakeHandler.Json("{\"data\":{\"items\":[" + Recipient + "]},\"pageInfo\":{\"hasMore\":true,\"nextCursor\":\"c2\"}}")
            : request.Method == HttpMethod.Delete
                ? FakeHandler.Json("{\"data\":{\"deleted\":true}}")
                : FakeHandler.Json("{\"data\":" + Recipient + "}", request.Method == HttpMethod.Post ? HttpStatusCode.Created : HttpStatusCode.OK));
        using (client)
        {
            var recipients = client.BankConnect.TransferRecipients;
            var page = await recipients.ListAsync(new Dictionary<string, object?> { ["q"] = " Ayse ", ["limit"] = 20 });
            var created = await recipients.CreateAsync(new { iban = " TR330006100519786457841326 ", name = " Ayşe Yılmaz ", nickname = " Ayşe " });
            await recipients.UpdateAsync("rcp_1", new { nickname = "" });
            await recipients.UpdateAsync("rcp_1", new { name = "Ayşe Yılmaz Kaya" });
            var deleted = await recipients.DeleteAsync("rcp_1");

            Assert.Equal(("rcp_1", true, "c2"), (page.Items[0].GetProperty("recipientId").GetString(), page.HasMore, page.NextCursor));
            Assert.Equal("rcp_1", created.GetProperty("recipientId").GetString());
            Assert.True(deleted.GetProperty("deleted").GetBoolean());
            Assert.Equal(new[]
            {
                "GET /api/v1/bank-connect/transfer-recipients?limit=20&q=Ayse",
                "POST /api/v1/bank-connect/transfer-recipients",
                "PATCH /api/v1/bank-connect/transfer-recipients/rcp_1",
                "PATCH /api/v1/bank-connect/transfer-recipients/rcp_1",
                "DELETE /api/v1/bank-connect/transfer-recipients/rcp_1",
            }, requests.Select(r => r.Method + " " + r.PathAndQuery));
            Assert.All(requests, request => Assert.True(request.Signed));
            Assert.All(requests, request => Assert.Null(request.IdempotencyKey));
            Assert.Equal("{\"iban\":\"TR330006100519786457841326\",\"name\":\"Ayşe Yılmaz\",\"nickname\":\"Ayşe\"}", requests[1].Body);
            Assert.Equal("{\"nickname\":\"\"}", requests[2].Body);
            Assert.Equal("{\"name\":\"Ayşe Yılmaz Kaya\"}", requests[3].Body);
            Assert.Null(requests[4].Body);

            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.CreateAsync(new { iban = "TR33" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.CreateAsync(new { iban = "TR33", name = "A" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.CreateAsync(new { iban = "TR33", name = "Ayşe", nickname = new string('n', 65) }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.CreateAsync(new { iban = "TR33", name = "Ayşe", bankCode = "0134" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.UpdateAsync("rcp_1", new { }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.UpdateAsync("rcp_1", new { iban = "TR33" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.UpdateAsync("rcp_1", new { name = "A" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.UpdateAsync("", new { name = "Ayşe" }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.DeleteAsync(" "));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.ListAsync(new Dictionary<string, object?> { ["q"] = new string('q', 65) }));
            await Assert.ThrowsAsync<LunixiConfigurationException>(() => recipients.ListAsync(new Dictionary<string, object?> { ["status"] = "ACTIVE" }));
            Assert.Equal(5, requests.Count);
        }
    }

    [Fact]
    public void PosDayClosedWebhookIsRead()
    {
        var data = new JsonObject
        {
            ["acquiringAccountId"] = "pa_1",
            ["connectionId"] = "con_1",
            ["bankEftCode"] = "0134",
            ["bankName"] = "Bank",
            ["merchantNumber"] = "000123",
            ["businessDate"] = "2026-11-14",
            ["saleCount"] = 12,
            ["saleAmountMinor"] = "150075",
            ["refundCount"] = 1,
            ["refundAmountMinor"] = "2500",
            ["netAmountMinor"] = "147575",
            ["commissionAmountMinor"] = "3000",
            ["currency"] = "TRY",
        };
        var day = BankPosDayClosedData.FromWebhook(Verify(BankPosEvents.DayClosed, data));
        Assert.Equal(("evt_1", "pa_1", "2026-11-14", 12L, "147575", "LIVE"), (day.EventId, day.PosAccountId, day.BusinessDate, day.SaleCount, day.NetAmountMinor, day.Environment));
        Assert.Equal((1L, "2500", "3000", "000123"), (day.RefundCount, day.RefundAmountMinor, day.CommissionAmountMinor, day.MerchantNumber));

        data["netAmountMinor"] = 147575;
        Assert.Throws<LunixiWebhookException>(() => BankPosDayClosedData.FromWebhook(Verify(BankPosEvents.DayClosed, data)));
        data["netAmountMinor"] = "147575";
        data.Remove("saleCount");
        Assert.Throws<LunixiWebhookException>(() => BankPosDayClosedData.FromWebhook(Verify(BankPosEvents.DayClosed, data)));
        Assert.Throws<LunixiWebhookException>(() => BankPosDayClosedData.FromWebhook(Verify(BankTransferEvents.Completed, data)));
    }

    [Fact]
    public void ProviderChangedWebhookIsRead()
    {
        var data = new JsonObject
        {
            ["previousConnectionId"] = "con_old",
            ["connectionId"] = "con_new",
            ["bankEftCode"] = "0134",
            ["bankName"] = "Bank",
            ["previousProviderCode"] = "AGGREGATOR_A",
            ["providerCode"] = "BANK_B",
            ["providerDisplayName"] = "Bank B",
            ["status"] = "ACTIVE",
            ["accountLinks"] = new JsonArray
            {
                new JsonObject { ["fromAccountId"] = "acc_old", ["toAccountId"] = "acc_new", ["matchedBy"] = "IBAN" },
                new JsonObject { ["fromAccountId"] = "acc_old2", ["toAccountId"] = "acc_new2", ["matchedBy"] = "ACCOUNT_NUMBER" },
            },
            ["changedAt"] = "2026-12-04T10:00:00.000Z",
        };
        var changed = BankConnectionProviderChangedData.FromWebhook(Verify(BankConnectionEvents.ProviderChanged, data));
        Assert.Equal(("evt_1", "con_old", "con_new", "AGGREGATOR_A", "BANK_B", "Bank B"),
            (changed.EventId, changed.PreviousConnectionId, changed.ConnectionId, changed.PreviousProviderCode, changed.ProviderCode, changed.ProviderDisplayName));
        Assert.Equal(("0134", "Bank", BankConnectionStatuses.Active, "2026-12-04T10:00:00.000Z", "LIVE"),
            (changed.BankEftCode, changed.BankName, changed.Status, changed.ChangedAt, changed.Environment));
        Assert.Equal(
            new[] { new BankConnectionAccountLink("acc_old", "acc_new", BankAccountLinkMatchedBy.Iban), new BankConnectionAccountLink("acc_old2", "acc_new2", BankAccountLinkMatchedBy.AccountNumber) },
            changed.AccountLinks);
        Assert.DoesNotContain("acc_old", changed.ToString(), StringComparison.Ordinal);

        data["providerDisplayName"] = null;
        data["accountLinks"] = new JsonArray();
        changed = BankConnectionProviderChangedData.FromWebhook(Verify(BankConnectionEvents.ProviderChanged, data));
        Assert.Null(changed.ProviderDisplayName);
        Assert.Empty(changed.AccountLinks);

        data.Remove("connectionId");
        Assert.Throws<LunixiWebhookException>(() => BankConnectionProviderChangedData.FromWebhook(Verify(BankConnectionEvents.ProviderChanged, data)));
        Assert.Throws<LunixiWebhookException>(() => BankConnectionProviderChangedData.FromWebhook(Verify(BankPosEvents.DayClosed, data)));
    }

    [Fact]
    public void ProviderChoiceValuesAreTheGatewayValues()
    {
        Assert.Equal(new[] { "BANK_DIRECT", "AGGREGATOR", "SIMULATOR" }, BankProviderKinds.All);
        Assert.Equal(new[] { "MANUAL", "API" }, BankOnboardingModes.All);
        Assert.Equal(new[] { "ENABLED", "DISABLED", "SETUP_REQUIRED", "BANK_DENIED", "UNAVAILABLE" }, BankCapabilityStatuses.All);
        Assert.Equal(new[] { "merchant_disabled", "credential_fields", "signing_certificate", "provider_denied", "not_supported_by_provider" }, BankCapabilityStatusReasons.All);
        Assert.Equal("provider_migrated", BankConnectionStatusReasons.ProviderMigrated);
        Assert.Equal(new[] { "IBAN", "ACCOUNT_NUMBER" }, BankAccountLinkMatchedBy.All);
        Assert.Equal(("bank_connection.provider_changed", "bank_connection.*"), (BankConnectionEvents.ProviderChanged, BankConnectionEvents.AllEvents));
        Assert.Equal(new[] { "bank_connection.provider_changed" }, BankConnectionEvents.All);
        Assert.Equal(
            new[] { "bank_connect.capability.disabled", "bank_connect.capability.in_use_by_collection", "bank_connect.connection.provider_not_available" },
            BankConnectErrorCodes.All);
    }

    [Fact]
    public void PendingActionCodesAreTheGatewayCodes()
        => Assert.Equal(new[]
        {
            "payment.pending_action.cancelled", "payment.pending_action.already_completed", "payment.pending_action.not_cancellable",
            "payment.pending_action.cancel_unconfirmed", "payment.pending_action.not_open", "payment.pending_action.busy",
        }, PaymentPendingActionCodes.All);

    private static LunixiWebhook Verify(string type, JsonObject data)
    {
        var (raw, headers) = Webhook(type, (JsonObject)data.DeepClone());
        return new WebhookVerifier(WebhookSecret, new TestClock(Now)).Verify(raw, headers);
    }
}
