using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using NSec.Cryptography;

namespace Lunixi.Sdk.Tests;

/// <summary>One request seen by <see cref="SessionGateway"/>; <see cref="SignatureOk"/> is a SignatureGuard-style verdict.</summary>
internal sealed record SessionCall(string Method, string PathAndQuery, string AbsolutePath, string? Body, string? Authorization, string? IdempotencyKey,
    string? EndUserIp, bool SignatureOk)
{
    public string Bearer => Authorization?.Replace("Bearer ", "", StringComparison.Ordinal) ?? "";
}

/// <summary>
/// A client on a fake gateway that answers the token call itself, verifies every other request the way the gateway's
/// SignatureGuard does (canonical string with the path and query as sent, X-Date, X-Nonce and Digest when a body is present)
/// and records it.
/// </summary>
internal sealed class SessionGateway : IDisposable
{
    private static readonly PublicKey PublicKey = NSec.Cryptography.PublicKey.Import(SignatureAlgorithm.Ed25519,
        Encoding.UTF8.GetBytes(TestOptions.Keys.PublicKeyPem), KeyBlobFormat.PkixPublicKeyText);
    private readonly List<SessionCall> calls = [];
    private int tokenCalls;

    public SessionGateway(Func<SessionCall, Task<HttpResponseMessage>>? respond = null, int retries = 0)
    {
        Client = new LunixiClient(TestOptions.Create(retries: retries), new FakeHandler(async (request, ct) =>
        {
            if (request.RequestUri!.AbsolutePath == "/api/v1/auth/token")
            {
                Interlocked.Increment(ref tokenCalls);
                return FakeHandler.Json("{\"access_token\":\"at_live_merchant\",\"expires_in\":1800}");
            }
            var bytes = request.Content is null ? null : await request.Content.ReadAsByteArrayAsync(ct);
            var call = new SessionCall(request.Method.Method, request.RequestUri.PathAndQuery, request.RequestUri.AbsolutePath,
                bytes is null ? null : Encoding.UTF8.GetString(bytes), request.Headers.Authorization?.ToString(), Header(request, "Idempotency-Key"),
                Header(request, "X-Lunixi-End-User-Ip"), Verify(request, bytes));
            lock (calls) calls.Add(call);
            return respond is null ? FakeHandler.Json() : await respond(call);
        }));
    }

    public LunixiClient Client { get; }
    public int TokenCalls => Volatile.Read(ref tokenCalls);
    public IReadOnlyList<SessionCall> Calls { get { lock (calls) return calls.ToArray(); } }
    public void Dispose() => Client.Dispose();

    private static string? Header(HttpRequestMessage request, string name)
        => request.Headers.TryGetValues(name, out var values) ? values.FirstOrDefault() : null;

    private static bool Verify(HttpRequestMessage request, byte[]? body)
    {
        var date = Header(request, "X-Date"); var nonce = Header(request, "X-Nonce"); var signature = Header(request, "X-Signature");
        if (Header(request, "X-Key-Id") != "mk_test_synthetic" || date is null || nonce is null || signature is null) return false;
        string? digest = null;
        if (body is { Length: > 0 })
        {
            digest = "SHA-256=" + Convert.ToBase64String(SHA256.HashData(body));
            if (Header(request, "Digest") != digest) return false;
        }
        var canonical = LunixiClient.CanonicalRequest(request.Method.Method, request.RequestUri!.PathAndQuery, date, nonce, digest);
        return SignatureAlgorithm.Ed25519.Verify(PublicKey, Encoding.UTF8.GetBytes(canonical), Convert.FromBase64String(signature));
    }
}

public class WalletCustomerSessionTests
{
    private const string Program = "10000000-0000-4000-8000-000000000001";
    private const string Challenge = "b0000000-0000-4000-8000-00000000000b";
    private const string Operation = "50000000-0000-4000-8000-000000000005";
    private const string Account = "40000000-0000-4000-8000-000000000004";
    private const string Qr = "70000000-0000-4000-8000-000000000007";
    private const string Loyalty = "c0000000-0000-4000-8000-00000000000c";
    private const string Change = "e0000000-0000-4000-8000-00000000000e";
    private const string Instance = "wp-7f3c9a1e2b4d";
    private const string CustomerKey = Program + ":cust-1";
    private const string RefreshPath = "/api/v1/wallet/customer-sessions/refresh";

    private static long Now => DateTimeOffset.UtcNow.ToUnixTimeSeconds();

    private static JsonObject Start(Action<JsonObject>? change = null)
    {
        var body = new JsonObject
        {
            ["programId"] = Program,
            ["externalCustomerId"] = "cust-1",
            ["clientInstanceId"] = Instance,
            ["clientLabel"] = "Mağaza: example.com",
            ["locale"] = "tr",
        };
        change?.Invoke(body);
        return body;
    }

    private static JsonObject Target(params (string Name, JsonNode? Value)[] extra)
    {
        var body = new JsonObject { ["programId"] = Program, ["externalCustomerId"] = "cust-1", ["clientInstanceId"] = Instance };
        foreach (var (name, value) in extra) body[name] = value;
        return body;
    }

    private static string Issued(int n, long expiresIn = 900)
        => $"{{\"tokenType\":\"Bearer\",\"accessToken\":\"at_cust_access_{n}\",\"refreshToken\":\"at_custr_refresh_{n}\",\"sessionId\":\"cs_session_1\",\"expiresIn\":{expiresIn},\"refreshExpiresAt\":{Now + 30 * 86400}}}";

    private static JsonElement IssuedElement(int n, long expiresIn = 900) => JsonDocument.Parse(Issued(n, expiresIn)).RootElement.Clone();

    private static WalletCustomerTokenRecord Record(int n, long expiresAt, long? refreshExpiresAt = null)
        => new($"at_cust_access_{n}", $"at_custr_refresh_{n}", "cs_session_1", expiresAt, refreshExpiresAt ?? Now + 30 * 86400);

    private static HttpResponseMessage Data(string data) => FakeHandler.Json("{\"status\":\"success\",\"data\":" + data + "}");
    private static HttpResponseMessage Failure(HttpStatusCode status, string code) => FakeHandler.Json("{\"code\":\"" + code + "\"}", status);
    private static Task<HttpResponseMessage> Answer(HttpResponseMessage response) => Task.FromResult(response);

    private static async Task<InMemoryWalletCustomerTokenStore> StoreWith(WalletCustomerTokenRecord? record)
    {
        var store = new InMemoryWalletCustomerTokenStore();
        if (record is not null) await store.SetAsync(CustomerKey, record, default);
        return store;
    }

    // ── Route tables ─────────────────────────────────────────────────────

    [Fact]
    public void TheCustomerSessionRoutesMatchTheContract()
    {
        var routes = WalletRoutes.All;
        Assert.Equal(151, routes.Count);
        Assert.Equal("revokeCustomerSession", routes.Keys.Last());
        var start = routes["startCustomerSession"];
        Assert.Equal("POST /api/v1/wallet/customer-sessions", start.ToString());
        Assert.Equal(LunixiRoute.KeyRequired, start.IdempotencyKeyRule);
        Assert.Equal(new[] { "programId", "externalCustomerId", "clientInstanceId", "clientLabel", "locale" }, start.Required);
        Assert.Equal(new[] { "password" }, start.Optional);
        var resend = routes["resendCustomerSession"];
        Assert.Equal("/api/v1/wallet/customer-sessions/resend", resend.Path);
        Assert.Equal(LunixiRoute.KeyOptional, resend.IdempotencyKeyRule);
        Assert.Equal(new[] { "programId", "externalCustomerId", "clientInstanceId", "challengeId" }, resend.Required);
        Assert.Equal(new[] { "locale" }, resend.Optional);
        var complete = routes["completeCustomerSession"];
        Assert.Equal(LunixiRoute.KeyOptional, complete.IdempotencyKeyRule);
        Assert.Equal(new[] { "programId", "externalCustomerId", "clientInstanceId", "challengeId", "code" }, complete.Required);
        Assert.Equal(new[] { "newPassword", "locale" }, complete.Optional);
        var refresh = routes["refreshCustomerSession"];
        Assert.Equal(LunixiRoute.KeyNone, refresh.IdempotencyKeyRule);
        Assert.Equal(new[] { "refreshToken" }, refresh.Required);
        var revoke = routes["revokeCustomerSession"];
        Assert.Equal("DELETE /api/v1/wallet/customer-sessions", revoke.ToString());
        Assert.False(revoke.HasBody);
        Assert.Equal(new[] { "programId", "externalCustomerId", "clientInstanceId", "reason" }, revoke.Query);
        Assert.Equal(new[] { "programId", "externalCustomerId", "clientInstanceId" }, revoke.RequiredQuery);
        Assert.Contains("customerContact", routes["createEndUser"].Optional);
        Assert.Equal(new[] { "USER_DELETED", "WALLET_DETACHED", "CREDENTIALS_CHANGED" }, WalletCustomerSessionRevokeReasons.All);
        foreach (var name in new[] { "startCustomerSession", "resendCustomerSession", "completeCustomerSession" })
            foreach (var forbidden in new[] { "otpChannel", "channel", "endUserId", "customerIdentityId", "tenantId", "storeDisplayName" })
                Assert.DoesNotContain(forbidden, routes[name].Required.Concat(routes[name].Optional));
    }

    [Fact]
    public void ThePortalRoutesNeverTakeAnEndUserOrAChannel()
    {
        var routes = WalletPortalRoutes.All;
        Assert.Equal(32, routes.Count);
        foreach (var (name, route) in routes)
        {
            Assert.StartsWith("/api/portal/v1/wallet/", route.Path);
            foreach (var forbidden in new[] { "endUserId", "otpChannel", "otpDestination", "customerIdentityId" })
                Assert.DoesNotContain(forbidden, route.Required.Concat(route.Optional).Concat(route.Query));
            Assert.NotNull(name);
        }
        Assert.Equal("/api/portal/v1/wallet/me/operations/:operationId/step-up", routes["startOperationStepUp"].Path);
        Assert.Equal("/api/portal/v1/wallet/me/operations/:operationId/step-up/verify", routes["verifyOperationStepUp"].Path);
        Assert.Equal("/api/portal/v1/wallet/me/qr/pay/:qrId/complete", routes["completeQrPay"].Path);
        Assert.Equal("DELETE", routes["revokePaymentCode"].Method);
        Assert.Equal(LunixiRoute.KeyOptional, routes["startPhoneVerification"].IdempotencyKeyRule);
        Assert.Equal(LunixiRoute.KeyNone, routes["redeemLoyaltyPoints"].IdempotencyKeyRule);
        Assert.Equal(new[] { "loyaltyProgramId" }, routes["getLoyaltyBalance"].RequiredQuery);
        Assert.Equal("POST /api/portal/v1/wallet/auth/email-change", routes["startEmailChange"].ToString());
        Assert.Equal(LunixiRoute.KeyRequired, routes["startEmailChange"].IdempotencyKeyRule);
        Assert.Equal(new[] { "newEmail", "password" }, routes["startEmailChange"].Required);
        Assert.Equal("/api/portal/v1/wallet/auth/email-change/:changeId", routes["getEmailChange"].Path);
        Assert.Equal("/api/portal/v1/wallet/auth/email-change/:changeId/resend", routes["resendEmailChange"].Path);
        Assert.Equal("/api/portal/v1/wallet/auth/email-change/:changeId/current", routes["verifyCurrentEmailChange"].Path);
        Assert.Equal("/api/portal/v1/wallet/auth/email-change/:changeId/complete", routes["completeEmailChange"].Path);
        foreach (var name in new[] { "getEmailChange", "resendEmailChange", "verifyCurrentEmailChange", "completeEmailChange" })
            Assert.Equal(LunixiRoute.KeyNone, routes[name].IdempotencyKeyRule);
    }

    [Fact]
    public void TheErrorCodeTableCarriesOnlyTheGatewayCodes()
    {
        var codes = WalletCustomerSessionErrorCodes.All;
        foreach (var removed in new[] { "AUTH_PASSWORD_POLICY_VIOLATION", "AUTH_PASSWORD_SETUP_REQUIRED", "AUTH_PASSWORD_REQUIRED", "AUTH_PASSWORD_NOT_ALLOWED", "WALLET_INSUFFICIENT_SCOPE" })
        {
            Assert.DoesNotContain(removed, codes);
            Assert.DoesNotContain(removed, WalletCustomerPasswordPolicyCodes.All);
        }
        Assert.Equal("auth.permission.forbidden", WalletCustomerSessionErrorCodes.PermissionForbidden);
        foreach (var code in new[] { "AUTH_CREDENTIAL_BINDING_MISMATCH", "AUTH_INTERNAL_ERROR", "AUTH_UPSTREAM_ERROR", "WALLET_CUSTOMER_REVOKE_INCOMPLETE", "WALLET_STORE_NAME_UNAVAILABLE", "AUTH_MERCHANT_SESSION_RATE_LIMITED", "AUTH_CUSTOMER_PASSWORD_REQUIRED", "AUTH_MERCHANT_SESSION_PASSWORD_NOT_EXPECTED" })
            Assert.Contains(code, codes);
        Assert.All(WalletCustomerPasswordPolicyCodes.All, code => Assert.StartsWith("AUTH_CUSTOMER_PASSWORD_", code));
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    // ── Local validation ─────────────────────────────────────────────────

    [Fact]
    public async Task CustomerSessionFieldsAreCheckedBeforeSending()
    {
        using var gateway = new SessionGateway();
        var s = gateway.Client.Wallet.CustomerSessions;
        var cases = new (Func<Task> Run, string Message)[]
        {
            (() => s.StartAsync(Start(), ""), "Idempotency-Key is required"),
            (() => s.StartAsync(Start(b => b["clientLabel"] = "<script>"), "start-key-0001"), "clientLabel has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientLabel"] = "a"), "start-key-0001"), "clientLabel has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientLabel"] = "-shop"), "start-key-0001"), "clientLabel has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientLabel"] = "Shop\nexample"), "start-key-0001"), "clientLabel has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientLabel"] = "Shop \"x\""), "start-key-0001"), "clientLabel has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientLabel"] = new string('S', 65)), "start-key-0001"), "clientLabel has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientInstanceId"] = "short"), "start-key-0001"), "clientInstanceId has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientInstanceId"] = ".wp-7f3c9a1e"), "start-key-0001"), "clientInstanceId has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientInstanceId"] = "wp 7f3c9a1e2b"), "start-key-0001"), "clientInstanceId has an invalid format"),
            (() => s.StartAsync(Start(b => b["clientInstanceId"] = new string('w', 129)), "start-key-0001"), "clientInstanceId has an invalid format"),
            (() => s.StartAsync(Start(b => b["locale"] = "Turkish"), "start-key-0001"), "locale has an invalid format"),
            (() => s.StartAsync(Start(b => b["programId"] = "not-a-uuid"), "start-key-0001"), "programId has an invalid format"),
            (() => s.StartAsync(Start(b => b["externalCustomerId"] = new string('x', 129)), "start-key-0001"), "externalCustomerId must be at most 128"),
            (() => s.StartAsync(Start(b => b["password"] = new string('p', 257)), "start-key-0001"), "password must be at most 256"),
            (() => s.StartAsync(Start(b => b["otpChannel"] = "SMS"), "start-key-0001"), "does not accept otpChannel"),
            (() => s.StartAsync(Start(b => b["endUserId"] = Operation), "start-key-0001"), "does not accept endUserId"),
            (() => s.StartAsync(Start(b => b["storeDisplayName"] = "Shop"), "start-key-0001"), "does not accept storeDisplayName"),
            (() => s.StartAsync(Start(), "start-key-0001", "not-an-ip"), "endUserIp"),
            (() => s.StartAsync(Start(), "start-key-0001", "1"), "endUserIp"),
            (() => s.ResendAsync(Target(("challengeId", "abc"))), "challengeId has an invalid format"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge), ("code", "12a456"))), "code has an invalid format"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge), ("code", "123"))), "code has an invalid format"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge), ("code", "12345678901"))), "code has an invalid format"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge), ("code", "١٢٣٤٥٦"))), "code has an invalid format"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge), ("code", 123456))), "code must be a string"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge), ("code", "123456"), ("newPassword", "short"))), "newPassword must be at least 8"),
            (() => s.CompleteAsync(Target(("challengeId", Challenge))), "requires code"),
            (() => s.RefreshAsync("at_cust_access_not_refresh"), "refreshToken has an invalid format"),
            (() => s.RevokeAsync(Program, "cust-1", null!), "requires clientInstanceId"),
            (() => s.RevokeAsync(Program, "cust-1", Instance, "LOGOUT"), "reason must be one of USER_DELETED, WALLET_DETACHED, CREDENTIALS_CHANGED"),
        };
        foreach (var (run, message) in cases)
        {
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(run);
            Assert.Contains(message, error.Message);
            Assert.DoesNotContain("pppp", error.Message);
        }
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task KeysAreSentOnlyWhenGivenTrimmedFieldsAndTheIpHeaderTravelAndRevokeSignsItsQuery()
    {
        using var gateway = new SessionGateway();
        var s = gateway.Client.Wallet.CustomerSessions;
        await s.ResendAsync(Target(("challengeId", Challenge)), "resend-key-0001");
        await s.ResendAsync(Target(("challengeId", Challenge)));
        await s.CompleteAsync(Target(("challengeId", Challenge), ("code", "123456")), "complete-key-0001");
        await s.RefreshAsync("at_custr_refresh_1");
        await s.StartAsync(Start(b => { b["externalCustomerId"] = "  cust-1 "; b["clientLabel"] = " Mağaza: example.com "; }), "start-key-0001", "2001:db8::1");
        await s.RevokeAsync(Program, "cust-1", Instance, WalletCustomerSessionRevokeReasons.CredentialsChanged);
        var calls = gateway.Calls;
        Assert.Equal(new string?[] { "resend-key-0001", null, "complete-key-0001", null }, calls.Take(4).Select(c => c.IdempotencyKey));
        using var body = JsonDocument.Parse(calls[4].Body!);
        Assert.Equal("cust-1", body.RootElement.GetProperty("externalCustomerId").GetString());
        Assert.Equal("Mağaza: example.com", body.RootElement.GetProperty("clientLabel").GetString());
        Assert.Equal("2001:db8::1", calls[4].EndUserIp);
        Assert.Equal("start-key-0001", calls[4].IdempotencyKey);
        var revoke = calls[5];
        Assert.Equal("DELETE", revoke.Method);
        Assert.Null(revoke.Body);
        Assert.Equal($"/api/v1/wallet/customer-sessions?programId={Program}&externalCustomerId=cust-1&clientInstanceId={Instance}&reason=CREDENTIALS_CHANGED", revoke.PathAndQuery);
        Assert.All(calls, call =>
        {
            Assert.True(call.SignatureOk, call.PathAndQuery);
            Assert.Equal("Bearer at_live_merchant", call.Authorization);
        });
    }

    [Fact]
    public async Task CustomerContactTakesOnlyAnEmailWithExternalCustomerIdAndAPersonalAccount()
    {
        using var gateway = new SessionGateway();
        JsonObject Base(Action<JsonObject> change)
        {
            var body = new JsonObject { ["programId"] = Program, ["accountType"] = "PERSONAL", ["phone"] = "+905301234567", ["externalCustomerId"] = "cust-1" };
            change(body);
            return body;
        }
        var cases = new (JsonObject Request, string Message)[]
        {
            (Base(b => b["customerContact"] = new JsonObject { ["email"] = "ayse@example.com", ["phone"] = "+90" }), "customerContact does not accept phone"),
            (Base(b => b["customerContact"] = new JsonObject { ["email"] = "not-an-email" }), "customerContact.email"),
            (Base(b => b["customerContact"] = new JsonObject { ["email"] = new string('a', 150) + "@example.com" }), "customerContact.email"),
            (Base(b => b["customerContact"] = "ayse@example.com"), "customerContact must be an object"),
            (Base(b => { b.Remove("externalCustomerId"); b["customerContact"] = new JsonObject { ["email"] = "ayse@example.com" }; }), "requires externalCustomerId with customerContact"),
            (Base(b => { b["accountType"] = "BUSINESS"; b["customerContact"] = new JsonObject { ["email"] = "ayse@example.com" }; }), "only with accountType PERSONAL"),
        };
        foreach (var (request, message) in cases)
        {
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(() => gateway.Client.Wallet.EndUsers.CreateAsync(request, "end-user-key-0001"));
            Assert.Contains(message, error.Message);
        }
        Assert.Empty(gateway.Calls);
        await gateway.Client.Wallet.EndUsers.CreateAsync(Base(b => b["customerContact"] = new JsonObject { ["email"] = "  ayse@example.com " }), "end-user-key-0001");
        Assert.Contains("\"customerContact\":{\"email\":\"ayse@example.com\"}", gateway.Calls[0].Body);
    }

    // ── Typed errors and single sends ────────────────────────────────────

    [Fact]
    public async Task AllFiveCustomerSessionCallsAreSentOnce()
    {
        var calls = new Dictionary<string, Func<WalletCustomerSessionsClient, Task>>(StringComparer.Ordinal)
        {
            ["start"] = s => s.StartAsync(Start(), "start-key-0001"),
            ["resend"] = s => s.ResendAsync(Target(("challengeId", Challenge)), "resend-key-0001"),
            ["complete"] = s => s.CompleteAsync(Target(("challengeId", Challenge), ("code", "123456")), "complete-key-0001"),
            ["refresh"] = s => s.RefreshAsync("at_custr_refresh_1"),
            ["revoke"] = s => s.RevokeAsync(Program, "cust-1", Instance),
        };
        foreach (var (name, call) in calls)
        {
            using var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.ServiceUnavailable, "AUTH_SERVICE_UNAVAILABLE")), retries: 3);
            await Assert.ThrowsAsync<LunixiApiException>(() => call(gateway.Client.Wallet.CustomerSessions));
            Assert.True(gateway.Calls.Count == 1, name);
        }
    }

    [Fact]
    public async Task CompleteAndRefreshAreSentOnce()
    {
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.ServiceUnavailable, "WALLET_CUSTOMER_SESSION_NOT_ISSUED")), retries: 2))
        {
            var error = await Assert.ThrowsAsync<WalletCustomerSessionNotIssuedException>(() =>
                gateway.Client.Wallet.CustomerSessions.CompleteAsync(Target(("challengeId", Challenge), ("code", "123456")), "complete-key-0001"));
            Assert.Equal(503, error.StatusCode);
            Assert.Equal(WalletCustomerSessionErrorCodes.SessionNotIssued, error.Code);
            Assert.Single(gateway.Calls);
        }
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.Unauthorized, "AUTH_REFRESH_REUSED")), retries: 2))
        {
            var error = await Assert.ThrowsAsync<WalletCustomerRefreshReusedException>(() => gateway.Client.Wallet.CustomerSessions.RefreshAsync("at_custr_refresh_1"));
            Assert.True(error.SessionEnded);
            Assert.Single(gateway.Calls);
        }
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.Unauthorized, "AUTH_SESSION_BINDING_MISMATCH")), retries: 2))
        {
            var error = await Assert.ThrowsAsync<WalletCustomerSessionBindingException>(() => gateway.Client.Wallet.CustomerSessions.RefreshAsync("at_custr_refresh_1"));
            Assert.False(error.SessionEnded);
        }
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.ServiceUnavailable, "AUTH_SERVICE_UNAVAILABLE")), retries: 2))
        {
            await Assert.ThrowsAsync<LunixiApiException>(() => gateway.Client.Wallet.CustomerSessions.RefreshAsync("at_custr_refresh_1"));
            Assert.Single(gateway.Calls);
        }
        using (var gateway = new SessionGateway(_ => throw new HttpRequestException("socket hang up"), retries: 2))
        {
            await Assert.ThrowsAsync<LunixiTransportException>(() => gateway.Client.Wallet.CustomerSessions.RefreshAsync("at_custr_refresh_1"));
            Assert.Single(gateway.Calls);
        }
    }

    [Fact]
    public async Task A401IsNotAnsweredBySendingAgainAndAnUpstreamErrorIsNotRetried()
    {
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.Unauthorized, "AUTH_INVALID_CREDENTIALS")), retries: 2))
        {
            var error = await Assert.ThrowsAsync<LunixiApiException>(() =>
                gateway.Client.Wallet.CustomerSessions.StartAsync(Start(b => b["password"] = "wrong-pass"), "start-key-0001"));
            Assert.Equal(WalletCustomerSessionErrorCodes.InvalidCredentials, error.Code);
            Assert.Single(gateway.Calls);
            Assert.Equal(1, gateway.TokenCalls);
        }
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.BadGateway, "AUTH_UPSTREAM_ERROR")), retries: 2))
        {
            var error = await Assert.ThrowsAsync<WalletCustomerUpstreamException>(() => gateway.Client.Wallet.CustomerSessions.StartAsync(Start(), "start-key-0001"));
            Assert.Equal(502, error.StatusCode);
            Assert.Single(gateway.Calls);
        }
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.ServiceUnavailable, "WALLET_CUSTOMER_REVOKE_INCOMPLETE")), retries: 2))
        {
            var error = await Assert.ThrowsAsync<WalletCustomerRevokeIncompleteException>(() =>
                gateway.Client.Wallet.CustomerSessions.RevokeAsync(Program, "cust-1", Instance, WalletCustomerSessionRevokeReasons.UserDeleted));
            Assert.Equal(503, error.StatusCode);
            Assert.Single(gateway.Calls);
        }
    }

    // ── Portal: Bearer + signature ───────────────────────────────────────

    private static Dictionary<string, Func<WalletPortalClient, Task>> PortalInvocations()
    {
        var hash = new string('a', 64); var nonce = new string('b', 32);
        return new Dictionary<string, Func<WalletPortalClient, Task>>(StringComparer.Ordinal)
        {
            ["getMe"] = p => p.GetMeAsync(),
            ["getBalances"] = p => p.GetBalancesAsync(),
            ["listWallets"] = p => p.ListWalletsAsync(),
            ["getLimits"] = p => p.GetLimitsAsync("W2W", "TRY"),
            ["getKycLevel"] = p => p.GetKycLevelAsync(),
            ["listOperations"] = p => p.ListOperationsAsync(new Dictionary<string, object?> { ["statuses"] = new[] { "COMPLETED", "FAILED" }, ["limit"] = 20 }),
            ["getOperation"] = p => p.GetOperationAsync(Operation),
            ["getOperationReceipt"] = p => p.GetOperationReceiptAsync(Operation),
            ["startCardTopup"] = p => p.StartCardTopupAsync(new { creditWalletAccountId = Account, amount = "25000", currency = "TRY", returnUrl = "https://shop.example/return" }, "topup-key-0001"),
            ["getTopup"] = p => p.GetTopupAsync(Operation),
            ["quoteW2W"] = p => p.QuoteW2WAsync(new { sourceWalletAccountId = Account, destinationWalletNo = "5810763412", amount = "12550", currency = "TRY" }),
            ["initiateW2W"] = p => p.InitiateW2WAsync(new { sourceWalletAccountId = Account, destinationWalletNo = "5810763412", amount = "12550", currency = "TRY", locale = "tr" }, "w2w-init-key-0001"),
            ["completeW2W"] = p => p.CompleteW2WAsync(Operation, new { integrityHash = hash, nonce, trustedActionToken = "tat_1" }, "w2w-complete-key-01"),
            ["startOperationStepUp"] = p => p.StartOperationStepUpAsync(Operation, new { password = "wallet-pass-2026", locale = "tr" }, "stepup_req_0001"),
            ["verifyOperationStepUp"] = p => p.VerifyOperationStepUpAsync(Operation, new { challengeId = Challenge, code = "123456" }),
            ["payQr"] = p => p.PayQrAsync(new { payload = "LNX1|P2P_STATIC|TRY|sig", sourceWalletAccountId = Account, amount = "7500" }, "qr-pay-key-0001"),
            ["completeQrPay"] = p => p.CompleteQrPayAsync(Qr, new { operationId = Operation, integrityHash = hash, nonce, otpCode = "123456" }, "qr-complete-key-01"),
            ["mintPaymentCode"] = p => p.MintPaymentCodeAsync("TRY"),
            ["revokePaymentCode"] = p => p.RevokePaymentCodeAsync(),
            ["listLoyaltyPrograms"] = p => p.ListLoyaltyProgramsAsync(),
            ["getLoyaltyBalance"] = p => p.GetLoyaltyBalanceAsync(Loyalty, 10),
            ["getLoyaltyHistory"] = p => p.GetLoyaltyHistoryAsync(Loyalty, 50),
            ["redeemLoyaltyPoints"] = p => p.RedeemLoyaltyPointsAsync(Loyalty, Account, "500", "redeem-key-0001"),
            ["getCashback"] = p => p.GetCashbackAsync(10),
            ["getTier"] = p => p.GetTierAsync(),
            ["startPhoneVerification"] = p => p.StartPhoneVerificationAsync(new { locale = "tr" }),
            ["completePhoneVerification"] = p => p.CompletePhoneVerificationAsync(new { challengeId = Challenge, code = "483920" }),
            ["startEmailChange"] = p => p.StartEmailChangeAsync(new { newEmail = "new@example.com", password = "wallet-pass-2026", locale = "tr" }, "email-change-key-0001"),
            ["getEmailChange"] = p => p.GetEmailChangeAsync(Change),
            ["resendEmailChange"] = p => p.ResendEmailChangeAsync(Change, new { locale = "tr" }),
            ["verifyCurrentEmailChange"] = p => p.VerifyCurrentEmailChangeAsync(Change, new { code = "123456" }),
            ["completeEmailChange"] = p => p.CompleteEmailChangeAsync(Change, new { code = "654321", locale = "tr" }),
        };
    }

    [Fact]
    public async Task EveryPortalRouteCarriesTheCustomerBearerAndTheSignatureOfTheSameKey()
    {
        using var gateway = new SessionGateway();
        var portal = gateway.Client.Wallet.Portal(CustomerKey, new InMemoryWalletCustomerTokenStore());
        await portal.SaveSessionAsync(IssuedElement(1));
        var invocations = PortalInvocations();
        Assert.Equal(WalletPortalRoutes.All.Keys.OrderBy(k => k, StringComparer.Ordinal), invocations.Keys.OrderBy(k => k, StringComparer.Ordinal));
        foreach (var (name, invoke) in invocations)
        {
            var before = gateway.Calls.Count;
            await invoke(portal);
            Assert.Equal(before + 1, gateway.Calls.Count);
            var call = gateway.Calls[before];
            var route = WalletPortalRoutes.All[name];
            Assert.Equal(route.Method, call.Method);
            Assert.Matches("^" + Regex.Replace(route.Path, ":[A-Za-z]+", "[^/]+") + "$", call.AbsolutePath);
            Assert.Equal(route.IdempotencyKey, call.IdempotencyKey is not null);
            Assert.True(call.SignatureOk, name);
            Assert.Equal("Bearer at_cust_access_1", call.Authorization);
            if (call.Body is not null)
            {
                using var body = JsonDocument.Parse(call.Body);
                foreach (var property in body.RootElement.EnumerateObject())
                    Assert.Contains(property.Name, route.Required.Concat(route.Optional));
            }
        }
        Assert.Equal(0, gateway.TokenCalls);
        var calls = gateway.Calls;
        Assert.Contains(calls, c => c.PathAndQuery == "/api/portal/v1/wallet/me/operations?statuses=COMPLETED%2CFAILED&limit=20");
        Assert.Contains(calls, c => c.PathAndQuery == $"/api/portal/v1/wallet/me/loyalty/balance?loyaltyProgramId={Loyalty}&lotLimit=10");
        var redeem = calls.Single(c => c.AbsolutePath.EndsWith("/me/loyalty/redeem", StringComparison.Ordinal));
        Assert.Null(redeem.IdempotencyKey);
        Assert.Contains("\"idempotencyKey\":\"redeem-key-0001\"", redeem.Body);
    }

    [Fact]
    public async Task PhoneVerificationSendsTheOptionalKeyOnlyWhenGivenAndSignsAnEmptyBody()
    {
        using var gateway = new SessionGateway();
        var portal = gateway.Client.Wallet.Portal(CustomerKey, new InMemoryWalletCustomerTokenStore());
        await portal.SaveSessionAsync(IssuedElement(1));
        await portal.StartPhoneVerificationAsync(idempotencyKey: "phone-verify-key-0001");
        await portal.StartPhoneVerificationAsync();
        var calls = gateway.Calls;
        Assert.Equal("/api/portal/v1/wallet/me/phone-verification/start", calls[0].PathAndQuery);
        Assert.Equal("phone-verify-key-0001", calls[0].IdempotencyKey);
        Assert.Null(calls[1].IdempotencyKey);
        Assert.Equal("{}", calls[1].Body);
        Assert.All(calls, call => Assert.True(call.SignatureOk));
    }

    [Fact]
    public async Task PortalCallsAreCheckedBeforeSending()
    {
        using var gateway = new SessionGateway();
        var portal = gateway.Client.Wallet.Portal(CustomerKey, new InMemoryWalletCustomerTokenStore());
        await portal.SaveSessionAsync(IssuedElement(1));
        var cases = new (Func<Task> Run, string Message)[]
        {
            (() => portal.StartOperationStepUpAsync(Operation, new { password = "p" }, "short"), "Idempotency-Key"),
            (() => portal.StartOperationStepUpAsync(Operation, new { password = "p" }, "has_space 123"), "Idempotency-Key"),
            (() => portal.StartOperationStepUpAsync(Operation, new { password = "p" }, ""), "Idempotency-Key is required"),
            (() => portal.StartOperationStepUpAsync(Operation, new { password = "p", otpChannel = "SMS" }, "stepup_req_0001"), "does not accept otpChannel"),
            (() => portal.VerifyOperationStepUpAsync(Operation, new { challengeId = Challenge, code = "1234" }), "code has an invalid format"),
            (() => portal.VerifyOperationStepUpAsync(Operation, new { challengeId = Challenge, code = "123456" }, "verify-key-0001"), "does not take an Idempotency-Key"),
            (() => portal.InitiateW2WAsync(new { sourceWalletAccountId = Account, amount = "100", currency = "TRY", otpChannel = "SMS" }, "w2w-init-key-0001"), "does not accept otpChannel"),
            (() => portal.QuoteW2WAsync(new { sourceWalletAccountId = Account, amount = 125.5, currency = "TRY" }), "minor units"),
            (() => portal.QuoteW2WAsync(new { sourceWalletAccountId = Account, amount = "100", currency = "TRY", destinationWalletNo = "123" }), "destinationWalletNo has an invalid format"),
            (() => portal.InitiateW2WAsync(new { sourceWalletAccountId = Account, amount = "100", currency = "TRY" }, ""), "Idempotency-Key is required"),
            (() => portal.GetLoyaltyBalanceAsync(null!), "requires loyaltyProgramId"),
            (() => portal.GetLoyaltyHistoryAsync(Loyalty, 201), "limit must be an integer"),
            (() => portal.ListOperationsAsync(new Dictionary<string, object?> { ["endUserId"] = "x" }), "does not accept the filter"),
            (() => portal.RedeemLoyaltyPointsAsync(Loyalty, Account, "5", "short"), "idempotencyKey must be at least 8"),
            (() => portal.StartPhoneVerificationAsync(idempotencyKey: "too-short-key"), "Idempotency-Key"),
            (() => portal.StartPhoneVerificationAsync(new { locale = "Turkish" }), "locale has an invalid format"),
            (() => portal.StartPhoneVerificationAsync(new { locale = "tr", channel = "EMAIL" }), "does not accept channel"),
            (() => portal.CompletePhoneVerificationAsync(new { challengeId = Challenge, code = "12" }), "code has an invalid format"),
            (() => portal.CompletePhoneVerificationAsync(new { challengeId = Challenge, code = "123456" }, "phone-verify-key-0001"), "does not take an Idempotency-Key"),
            (() => portal.StartCardTopupAsync(new { creditWalletAccountId = Account, amount = "100", currency = "TRY", buyer = "x" }, "topup-key-0001"), "buyer must be an object"),
            (() => portal.StartEmailChangeAsync(new { newEmail = "new@example.com", password = "p" }, ""), "Idempotency-Key is required"),
            (() => portal.StartEmailChangeAsync(new { newEmail = "new@example.com", password = "p" }, "short-key"), "Idempotency-Key"),
            (() => portal.StartEmailChangeAsync(new { newEmail = "not-an-address", password = "p" }, "email-change-key-0001"), "newEmail has an invalid format"),
            (() => portal.StartEmailChangeAsync(new { newEmail = new string('a', 150) + "@example.com", password = "p" }, "email-change-key-0001"), "newEmail must be at most 160"),
            (() => portal.StartEmailChangeAsync(new { newEmail = "new@example.com" }, "email-change-key-0001"), "requires password"),
            (() => portal.StartEmailChangeAsync(new { newEmail = "new@example.com", password = "p", channel = "EMAIL" }, "email-change-key-0001"), "does not accept channel"),
            (() => portal.VerifyCurrentEmailChangeAsync(Change, new { code = "12345" }), "code has an invalid format"),
            (() => portal.CompleteEmailChangeAsync(Change, new { code = "1234567890a" }), "code has an invalid format"),
            (() => portal.ResendEmailChangeAsync(Change, new { locale = "tr", newEmail = "x@example.com" }), "does not accept newEmail"),
            (() => portal.GetEmailChangeAsync(""), "changeId is required"),
        };
        foreach (var (run, message) in cases)
        {
            var error = await Assert.ThrowsAsync<LunixiConfigurationException>(run);
            Assert.Contains(message, error.Message);
        }
        Assert.Empty(gateway.Calls);
    }

    [Fact]
    public async Task EmailChangeSendsTheKeyOnlyOnStartAndACompletionWithReauthForgetsTheSession()
    {
        using var gateway = new SessionGateway(call => Answer(Data(call.AbsolutePath.EndsWith("/complete", StringComparison.Ordinal)
            ? "{\"changeId\":\"" + Change + "\",\"phase\":\"COMPLETED\",\"reauthRequired\":true}"
            : "{\"changeId\":\"" + Change + "\",\"phase\":\"CURRENT\",\"reauthRequired\":false}")));
        var store = new InMemoryWalletCustomerTokenStore();
        var portal = gateway.Client.Wallet.Portal(CustomerKey, store);
        await portal.SaveSessionAsync(IssuedElement(1));
        await portal.StartEmailChangeAsync(new { newEmail = "new@example.com", password = "wallet-pass-2026" }, "email-change-key-0001");
        await portal.ResendEmailChangeAsync(Change);
        await portal.VerifyCurrentEmailChangeAsync(Change, new { code = "123456" });
        Assert.True(await portal.HasSessionAsync());
        var done = await portal.CompleteEmailChangeAsync(Change, new { code = "654321" });
        Assert.True(done.GetProperty("reauthRequired").GetBoolean());
        var calls = gateway.Calls;
        const string Base = "/api/portal/v1/wallet/auth/email-change";
        Assert.Equal(new[] { Base, $"{Base}/{Change}/resend", $"{Base}/{Change}/current", $"{Base}/{Change}/complete" }, calls.Select(c => c.AbsolutePath));
        Assert.Equal("email-change-key-0001", calls[0].IdempotencyKey);
        using (var startBody = JsonDocument.Parse(calls[0].Body!))
        {
            Assert.Equal(new[] { "newEmail", "password" }, startBody.RootElement.EnumerateObject().Select(p => p.Name));
            Assert.Equal("new@example.com", startBody.RootElement.GetProperty("newEmail").GetString());
        }
        Assert.Equal("{}", calls[1].Body);
        Assert.All(calls.Skip(1), call => Assert.Null(call.IdempotencyKey));
        Assert.All(calls, call => { Assert.True(call.SignatureOk); Assert.Equal("Bearer at_cust_access_1", call.Authorization); });
        Assert.Null(await store.GetAsync(CustomerKey, CancellationToken.None));
        Assert.False(await portal.HasSessionAsync());
    }

    [Fact]
    public async Task AnEmailChangeCompletionWithoutReauthKeepsTheSession()
    {
        using var gateway = new SessionGateway(_ => Answer(Data("{\"changeId\":\"" + Change + "\",\"phase\":\"NEW\",\"reauthRequired\":false}")));
        var portal = gateway.Client.Wallet.Portal(CustomerKey, new InMemoryWalletCustomerTokenStore());
        await portal.SaveSessionAsync(IssuedElement(1));
        await portal.CompleteEmailChangeAsync(Change, new { code = "654321" });
        Assert.True(await portal.HasSessionAsync());
    }

    [Fact]
    public async Task ThePortalEndUserIpIsCheckedOnceAndSentOnEveryPortalCall()
    {
        using var gateway = new SessionGateway();
        var store = new InMemoryWalletCustomerTokenStore();
        foreach (var bad in new[] { "not-an-ip", "300.1.1.1", "", "example.com" })
        {
            var error = Assert.Throws<LunixiConfigurationException>(() => gateway.Client.Wallet.Portal(CustomerKey, store, endUserIp: bad));
            Assert.Contains("endUserIp must be an IPv4 or IPv6 address", error.Message);
        }
        var portal = gateway.Client.Wallet.Portal(CustomerKey, store, endUserIp: " 203.0.113.7 ");
        Assert.Equal("203.0.113.7", portal.EndUserIp);
        await portal.SaveSessionAsync(IssuedElement(1));
        await portal.GetMeAsync();
        await portal.StartEmailChangeAsync(new { newEmail = "new@example.com", password = "wallet-pass-2026" }, "email-change-key-0001");
        var v6 = gateway.Client.Wallet.Portal(CustomerKey, store).WithEndUserIp("2001:db8::1");
        await v6.GetBalancesAsync();
        var without = v6.WithEndUserIp(null);
        Assert.Null(without.EndUserIp);
        await without.GetTierAsync();
        Assert.Equal(new[] { "203.0.113.7", "203.0.113.7", "2001:db8::1", null }, gateway.Calls.Select(c => c.EndUserIp));
        Assert.All(gateway.Calls, call => Assert.True(call.SignatureOk));
    }

    // ── Token store contract ─────────────────────────────────────────────

    private sealed class FuncStore(Func<WalletCustomerTokenRecord?> get) : IWalletCustomerTokenStore
    {
        public ValueTask<WalletCustomerTokenRecord?> GetAsync(string customerKey, CancellationToken cancellationToken) => ValueTask.FromResult(get());
        public ValueTask SetAsync(string customerKey, WalletCustomerTokenRecord record, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public ValueTask DeleteAsync(string customerKey, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task TheTokenStoreContractHolds()
    {
        using var gateway = new SessionGateway();
        var store = new InMemoryWalletCustomerTokenStore();
        Assert.Throws<LunixiConfigurationException>(() => gateway.Client.Wallet.Portal(" ", store));
        Assert.Throws<LunixiConfigurationException>(() => gateway.Client.Wallet.Portal(CustomerKey, null!));
        Assert.Throws<LunixiConfigurationException>(() => gateway.Client.Wallet.Portal(CustomerKey, store, -1));
        var portal = gateway.Client.Wallet.Portal(CustomerKey, store);

        Assert.False(await portal.HasSessionAsync());
        var missing = await Assert.ThrowsAsync<WalletCustomerSessionExpiredException>(() => portal.GetMeAsync());
        Assert.Equal(0, missing.StatusCode);
        Assert.True(missing.SessionEnded);
        Assert.Equal(CustomerKey, missing.CustomerKey);
        Assert.Empty(gateway.Calls);

        var before = Now;
        var saved = await portal.SaveSessionAsync(IssuedElement(1));
        Assert.Equal("cs_session_1", saved.SessionId);
        var record = await store.GetAsync(CustomerKey, default);
        Assert.NotNull(record);
        Assert.InRange(record!.ExpiresAt, before + 900, Now + 900);
        Assert.Equal("at_custr_refresh_1", record.RefreshToken);
        Assert.DoesNotContain("at_cust", record.ToString());
        Assert.True(await portal.HasSessionAsync());

        await Assert.ThrowsAsync<LunixiTransportException>(() => portal.SaveSessionAsync(JsonDocument.Parse("{\"accessToken\":\"at_live_x\",\"refreshToken\":\"at_custr_1\",\"expiresIn\":900,\"refreshExpiresAt\":1}").RootElement));
        await Assert.ThrowsAsync<LunixiTransportException>(() => portal.SaveSessionAsync(IssuedElement(2, expiresIn: 0)));

        await portal.ForgetSessionAsync();
        Assert.Null(await store.GetAsync(CustomerKey, default));

        var broken = gateway.Client.Wallet.Portal(CustomerKey, new FuncStore(() => new WalletCustomerTokenRecord("x", "", null, 0, 0)));
        await Assert.ThrowsAsync<LunixiConfigurationException>(() => broken.GetMeAsync());

        var json = JsonSerializer.Serialize(record);
        var restored = JsonSerializer.Deserialize<WalletCustomerTokenRecord>(json)!;
        Assert.Equal(record.AccessToken, restored.AccessToken);
        Assert.Equal(record.RefreshExpiresAt, restored.RefreshExpiresAt);
    }

    // ── Refresh: single flight, reuse, other processes ───────────────────

    private static Func<SessionCall, Task<HttpResponseMessage>> Refreshing(int delayMs = 30)
    {
        var rotation = 1;
        return async call =>
        {
            if (call.AbsolutePath == RefreshPath)
            {
                await Task.Delay(delayMs);
                return Data(Issued(Interlocked.Increment(ref rotation)));
            }
            return Data("{\"ok\":true}");
        };
    }

    [Fact]
    public async Task AnExpiringTokenIsRefreshedOnceForConcurrentCalls()
    {
        using var gateway = new SessionGateway(Refreshing());
        var store = await StoreWith(Record(1, Now + 5));
        var first = gateway.Client.Wallet.Portal(CustomerKey, store);
        var second = gateway.Client.Wallet.Portal(CustomerKey, store);
        await Task.WhenAll(first.GetMeAsync(), first.GetBalancesAsync(), first.GetTierAsync(), second.GetMeAsync(), second.ListWalletsAsync());
        var refreshes = gateway.Calls.Where(c => c.AbsolutePath == RefreshPath).ToArray();
        Assert.Single(refreshes);
        Assert.Equal("{\"refreshToken\":\"at_custr_refresh_1\"}", refreshes[0].Body);
        Assert.Equal("Bearer at_live_merchant", refreshes[0].Authorization);
        Assert.True(refreshes[0].SignatureOk);
        Assert.All(gateway.Calls.Where(c => c.AbsolutePath != RefreshPath), call => Assert.Equal("at_cust_access_2", call.Bearer));
        Assert.Equal("at_custr_refresh_2", (await store.GetAsync(CustomerKey, default))!.RefreshToken);
    }

    [Fact]
    public async Task ASessionInvalidRefreshesOnceAndSendsAgain()
    {
        var rotation = 1;
        using var gateway = new SessionGateway(call => Answer(
            call.AbsolutePath == RefreshPath ? Data(Issued(Interlocked.Increment(ref rotation)))
            : call.Bearer == "at_cust_access_1" ? Failure(HttpStatusCode.Unauthorized, "AUTH_CUSTOMER_SESSION_INVALID")
            : Data("{\"id\":\"me\"}")));
        var portal = gateway.Client.Wallet.Portal(CustomerKey, await StoreWith(Record(1, Now + 900)));
        var me = await portal.GetMeAsync();
        Assert.Equal("me", me.GetProperty("id").GetString());
        Assert.Equal(new[] { "at_cust_access_1", "refresh", "at_cust_access_2" },
            gateway.Calls.Select(c => c.AbsolutePath == RefreshPath ? "refresh" : c.Bearer));
    }

    [Fact]
    public async Task ATokenRefusedRightAfterARefreshEndsTheSession()
    {
        using var gateway = new SessionGateway(call => Answer(call.AbsolutePath == RefreshPath
            ? Data(Issued(2))
            : Failure(HttpStatusCode.Unauthorized, "AUTH_CUSTOMER_SESSION_INVALID")));
        var store = await StoreWith(Record(1, Now + 900));
        var error = await Assert.ThrowsAsync<WalletCustomerSessionExpiredException>(() => gateway.Client.Wallet.Portal(CustomerKey, store).GetMeAsync());
        Assert.True(error.SessionEnded);
        Assert.Single(gateway.Calls, c => c.AbsolutePath == RefreshPath);
        Assert.Null(await store.GetAsync(CustomerKey, default));
    }

    [Fact]
    public async Task RefreshReuseDeletesTheRecordAndABindingErrorKeepsIt()
    {
        using (var gateway = new SessionGateway(call => Answer(call.AbsolutePath == RefreshPath
            ? Failure(HttpStatusCode.Unauthorized, "AUTH_REFRESH_REUSED") : Data("{}"))))
        {
            var store = await StoreWith(Record(1, Now - 1));
            var error = await Assert.ThrowsAsync<WalletCustomerRefreshReusedException>(() => gateway.Client.Wallet.Portal(CustomerKey, store).GetMeAsync());
            Assert.Equal(CustomerKey, error.CustomerKey);
            Assert.Null(await store.GetAsync(CustomerKey, default));
            Assert.Single(gateway.Calls);
        }
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.Unauthorized, "AUTH_SESSION_BINDING_MISMATCH"))))
        {
            var store = await StoreWith(Record(1, Now + 900));
            var error = await Assert.ThrowsAsync<WalletCustomerSessionBindingException>(() => gateway.Client.Wallet.Portal(CustomerKey, store).GetMeAsync());
            Assert.False(error.SessionEnded);
            Assert.Equal("at_cust_access_1", (await store.GetAsync(CustomerKey, default))!.AccessToken);
        }
    }

    [Fact]
    public async Task AnExpiredRefreshTokenIsNotSentAndTheRecordIsDeleted()
    {
        using var gateway = new SessionGateway();
        var store = await StoreWith(Record(1, Now - 10, Now - 1));
        await Assert.ThrowsAsync<WalletCustomerSessionExpiredException>(() => gateway.Client.Wallet.Portal(CustomerKey, store).GetMeAsync());
        Assert.Empty(gateway.Calls);
        Assert.Null(await store.GetAsync(CustomerKey, default));
    }

    /// <summary>The first read sees the expired token 1; every later read sees token 2 that another process stored.</summary>
    private sealed class RotatedElsewhereStore : IWalletCustomerTokenStore
    {
        private int reads;
        public ValueTask<WalletCustomerTokenRecord?> GetAsync(string customerKey, CancellationToken cancellationToken)
            => ValueTask.FromResult<WalletCustomerTokenRecord?>(Interlocked.Increment(ref reads) == 1 ? Record(1, Now - 1) : Record(2, Now + 900));
        public ValueTask SetAsync(string customerKey, WalletCustomerTokenRecord record, CancellationToken cancellationToken) => ValueTask.CompletedTask;
        public ValueTask DeleteAsync(string customerKey, CancellationToken cancellationToken) => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task ARefreshMadeByAnotherProcessIsPickedUpInsteadOfRefreshingAgain()
    {
        using var gateway = new SessionGateway();
        await gateway.Client.Wallet.Portal(CustomerKey, new RotatedElsewhereStore()).GetMeAsync();
        Assert.Single(gateway.Calls);
        Assert.Equal("at_cust_access_2", gateway.Calls[0].Bearer);
    }

    [Fact]
    public async Task RefreshInProgressWaitsForTheOtherRefreshAndNeverResendsTheRefreshToken()
    {
        var store = await StoreWith(Record(1, Now - 1));
        using (var gateway = new SessionGateway(async call =>
        {
            if (call.AbsolutePath != RefreshPath) return Data("{}");
            await store.SetAsync(CustomerKey, Record(2, Now + 900), default); // the other process stores its rotation
            return Failure(HttpStatusCode.Conflict, "AUTH_REFRESH_IN_PROGRESS");
        }))
        {
            await gateway.Client.Wallet.Portal(CustomerKey, store).GetMeAsync();
            Assert.Single(gateway.Calls, c => c.AbsolutePath == RefreshPath);
            Assert.Equal("at_cust_access_2", gateway.Calls.Last().Bearer);
        }

        var stuck = await StoreWith(Record(3, Now - 1));
        using (var gateway = new SessionGateway(_ => Answer(Failure(HttpStatusCode.Conflict, "AUTH_REFRESH_IN_PROGRESS"))))
        {
            var error = await Assert.ThrowsAsync<WalletCustomerSessionException>(() => gateway.Client.Wallet.Portal(CustomerKey, stuck).GetMeAsync());
            Assert.Equal(WalletCustomerSessionErrorCodes.RefreshInProgress, error.Code);
            Assert.False(error.SessionEnded);
            Assert.Single(gateway.Calls);
            Assert.Equal("at_custr_refresh_3", (await stuck.GetAsync(CustomerKey, default))!.RefreshToken);
        }
    }

    private sealed class LockingStore : IWalletCustomerTokenStore, IWalletCustomerTokenLock
    {
        private readonly InMemoryWalletCustomerTokenStore inner = new();
        public List<string> Locks { get; } = [];
        public ValueTask<WalletCustomerTokenRecord?> GetAsync(string customerKey, CancellationToken cancellationToken) => inner.GetAsync(customerKey, cancellationToken);
        public ValueTask SetAsync(string customerKey, WalletCustomerTokenRecord record, CancellationToken cancellationToken) => inner.SetAsync(customerKey, record, cancellationToken);
        public ValueTask DeleteAsync(string customerKey, CancellationToken cancellationToken) => inner.DeleteAsync(customerKey, cancellationToken);
        public async Task<T> WithLockAsync<T>(string customerKey, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
        {
            lock (Locks) Locks.Add(customerKey);
            return await work(cancellationToken);
        }
    }

    [Fact]
    public async Task AStoreWithALockRunsEachRefreshInsideTheLock()
    {
        using var gateway = new SessionGateway(Refreshing(50));
        var store = new LockingStore();
        await store.SetAsync(CustomerKey, Record(1, Now - 1), default);
        var portal = gateway.Client.Wallet.Portal(CustomerKey, store);
        await Task.WhenAll(portal.GetMeAsync(), portal.GetTierAsync(), portal.GetBalancesAsync());
        Assert.Equal(new[] { CustomerKey }, store.Locks);
        Assert.Single(gateway.Calls, c => c.AbsolutePath == RefreshPath);
    }
}
