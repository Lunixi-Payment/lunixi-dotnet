using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// The answer of a transfer or exchange-order create (HTTP 201): <c>{ transfer, stepUp, replayed }</c> or
/// <c>{ order, replayed }</c>. <see cref="IdempotencyKey"/> is the key that was sent (yours, or the UUID the SDK generated):
/// store it with your payout while the outcome is not known and call again with it to get the same record back.
/// </summary>
public sealed class BankConnectWriteResult
{
    private readonly string entityName;
    /// <summary>The response <c>data</c> object.</summary>
    public JsonElement Data { get; }
    /// <summary>True when the same key and body were already recorded (the existing record is returned).</summary>
    public bool Replayed { get; }
    /// <summary>The HTTP status: 201 for a new record, 200 or 201 for a replay.</summary>
    public int StatusCode { get; }
    /// <summary>The <c>Idempotency-Key</c> that was sent.</summary>
    public string IdempotencyKey { get; }
    /// <summary>The server request identifier, if present.</summary>
    public string? RequestId { get; }

    internal BankConnectWriteResult(LunixiResponse response, string entityName, string idempotencyKey)
    {
        this.entityName = entityName;
        Data = response.Data;
        Replayed = Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty("replayed", out var replayed) && replayed.ValueKind == JsonValueKind.True;
        StatusCode = response.StatusCode; IdempotencyKey = idempotencyKey; RequestId = response.RequestId;
    }

    /// <summary>The written record: <c>transfer</c> of a transfer, <c>order</c> of an exchange order; null when absent.</summary>
    public JsonElement? Entity => Data.ValueKind == JsonValueKind.Object && Data.TryGetProperty(entityName, out var value) && value.ValueKind != JsonValueKind.Null
        ? value : null;

    /// <summary>Returns no response data.</summary>
    public override string ToString() => $"BankConnectWriteResult {{ StatusCode = {StatusCode}, Replayed = {Replayed}, Data = [REDACTED] }}";
}

/// <summary>
/// Outgoing bank transfers (<c>/api/v1/bank-connect/transfers</c>), on a connection whose <c>capabilities</c> include
/// <c>OUTGOING_TRANSFER</c>. Every route, reads included, is signed and needs <c>bank-connect:transfer</c>; the key must have an
/// IP allowlist and the request must come from a listed IP. With an API key there is no e-mail code: <see cref="CreateAsync"/>
/// answers <c>SUBMITTED</c> and the transfer is queued for the bank. Follow it with <see cref="GetAsync"/> or the
/// <c>bank_transfer.*</c> webhooks (<see cref="BankTransferEvents"/>). The rail (own account, same bank, FAST or EFT) is set
/// when the transfer is created (<c>plannedRail</c>); <see cref="PreviewAsync"/> shows it beforehand. Lunixi does not check the
/// balance: the bank decides. When you turned <c>OUTGOING_TRANSFER</c> off for the connection the answer is 409
/// <see cref="BankConnectErrorCodes.CapabilityDisabled"/>.
/// <para>
/// The receiver is exactly one of <c>receiverIban</c> (a typed IBAN), <c>recipientId</c> (a saved recipient, see
/// <see cref="BankConnectClient.TransferRecipients"/>) or <c>receiverAccountId</c> (your own account on the same connection:
/// internal transfer). A transfer carries <c>plannedRail</c>, <c>railFallbackFrom</c> (<c>FAST</c> when FAST was definitively
/// rejected and the transfer was resent via EFT), <c>recipientId</c> and <c>receiverAccountId</c>.
/// </para>
/// </summary>
public sealed class BankTransferClient
{
    private readonly LunixiClient client;
    internal BankTransferClient(LunixiClient client) => this.client = client;

    /// <summary>
    /// Payment purpose codes the bank accepts on this connection: <c>{ items: [{ code, name, order }] }</c>. Pass one as
    /// <c>paymentPurpose</c> to <see cref="CreateAsync"/>; leave it out for the bank's default.
    /// </summary>
    public async Task<JsonElement> ListPurposesAsync(string connectionId, CancellationToken cancellationToken = default)
        => (await BankTransferRequest.SendAsync(client, "listTransferPurposes", null, BankTransferRequest.ConnectionQuery(connectionId), null, null, cancellationToken)
            .ConfigureAwait(false)).Data;

    /// <summary>
    /// Route preview: <c>{ rail, arrival, receiverBank, receiverIbanMasked, ownAccount, fastStatus, notes }</c>
    /// (<see cref="BankTransferRails"/>, <see cref="BankTransferArrivals"/>, <see cref="BankFastStatuses"/>,
    /// <see cref="BankTransferPreviewNotes"/>). Stores nothing and sends nothing to the bank. The request is
    /// <c>{ accountId, amountMinor, currency? }</c> with exactly one receiver field (<c>receiverIban</c> | <c>recipientId</c> |
    /// <c>receiverAccountId</c>). <c>rail</c> <c>UNKNOWN</c>: the bank offers no preview; the transfer can still be sent.
    /// <see cref="CreateAsync"/> applies the same rule (<c>transfer.plannedRail</c>).
    /// </summary>
    public async Task<JsonElement> PreviewAsync(object request, CancellationToken cancellationToken = default)
    {
        var body = BankTransferRequest.Body("previewTransfer", request);
        BankTransferRequest.CheckReceiver("previewTransfer", body);
        if (body.ContainsKey("currency")) body["currency"] = RouteRequest.Currency(body["currency"], "currency");
        return (await BankTransferRequest.SendAsync(client, "previewTransfer", null, null, body, null, cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>
    /// Creates an outgoing transfer (HTTP 201): <c>{ accountId, amountMinor, currency?, paymentPurpose?, description?,
    /// saveRecipient? }</c> with exactly one receiver — <c>receiverIban</c> (a TR IBAN, at most 42 characters), <c>recipientId</c>
    /// (a saved recipient) or <c>receiverAccountId</c> (your own account, internal transfer). <c>receiverName</c> (2–140
    /// characters) is required with <c>receiverIban</c>; otherwise the saved or account name is used when left out.
    /// <c>amountMinor</c> is a positive minor-unit string (<c>"150075"</c> = 1,500.75 TRY), <c>currency</c> defaults to TRY,
    /// <c>description</c> at most 140 characters. <c>saveRecipient</c> (<c>{ nickname? }</c>, at most 64 characters) adds or
    /// updates the receiver in your saved recipients once the bank accepts the transfer; it is ignored with
    /// <c>receiverAccountId</c>.
    /// <para>
    /// <paramref name="idempotencyKey"/> (8–200 printable ASCII characters) is generated as a UUID when left out, and the SDK
    /// retries a network error or a 5xx with the same key. Pass your own key (for example your payout id) to retry safely
    /// across processes: the same key with the same body returns the existing transfer with <c>replayed: true</c>; with another
    /// body it is 409 <c>bank_connect.transfer.idempotency_conflict</c>. The key used is <see cref="BankConnectWriteResult.IdempotencyKey"/>.
    /// </para>
    /// </summary>
    public async Task<BankConnectWriteResult> CreateAsync(object request, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        var body = BankTransferRequest.Body("createTransfer", request);
        BankTransferRequest.CheckTransfer(body);
        var key = RouteRequest.KeyOrNew(idempotencyKey);
        var response = await BankTransferRequest.SendAsync(client, "createTransfer", null, null, body, key, cancellationToken).ConfigureAwait(false);
        return new BankConnectWriteResult(response, "transfer", key);
    }

    /// <summary>
    /// Transfers, newest first; filters <c>accountId</c>, <c>status</c> (one or a list of <see cref="BankTransferStatuses"/>),
    /// <c>createdFrom</c> (inclusive) / <c>createdTo</c> (exclusive) as a <see cref="DateTimeOffset"/> or ISO-8601 text,
    /// <c>limit</c> 1–100, <c>cursor</c>.
    /// </summary>
    public async Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => new(await BankTransferRequest.SendAsync(client, "listTransfers", null, filters, null, null, cancellationToken).ConfigureAwait(false));

    /// <summary>Every transfer of <see cref="ListAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAsync, filters, cancellationToken);

    /// <summary>One transfer; 404 <c>bank_connect.transfer.not_found</c> for an unknown id.</summary>
    public async Task<JsonElement> GetAsync(string transferId, CancellationToken cancellationToken = default)
        => (await BankTransferRequest.SendAsync(client, "getTransfer", ("transferId", transferId), null, null, null, cancellationToken).ConfigureAwait(false)).Data;
}

/// <summary>
/// Saved transfer recipients (<c>/api/v1/bank-connect/transfer-recipients</c>). Same scope (<c>bank-connect:transfer</c>) and IP
/// allowlist rule as transfers. The full IBAN is never returned (only <c>ibanMasked</c>); send money to a saved recipient with
/// <see cref="BankTransferClient.CreateAsync"/> and its <c>recipientId</c>. One recipient per IBAN and environment: adding an
/// existing IBAN is 409 <c>bank_connect.transfer.recipient_exists</c> (<c>details.recipientId</c>).
/// </summary>
public sealed class BankTransferRecipientClient
{
    private readonly LunixiClient client;
    internal BankTransferRecipientClient(LunixiClient client) => this.client = client;

    /// <summary>
    /// Saved recipients, newest first; filters <c>q</c> (1–64 characters; name, nickname or bank name), <c>limit</c> 1–100,
    /// <c>cursor</c>.
    /// </summary>
    public async Task<LunixiPage> ListAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => new(await BankTransferRequest.SendAsync(client, "listTransferRecipients", null, filters, null, null, cancellationToken).ConfigureAwait(false));

    /// <summary>Every recipient of <see cref="ListAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAsync, filters, cancellationToken);

    /// <summary>Adds a recipient (HTTP 201): <c>{ iban, name, nickname? }</c>; <c>iban</c> is a TR IBAN, <c>name</c> 2–140 characters, <c>nickname</c> at most 64.</summary>
    public async Task<JsonElement> CreateAsync(object request, CancellationToken cancellationToken = default)
    {
        var body = BankTransferRequest.Body("createTransferRecipient", request);
        body["name"] = BankTransferRequest.Name("name", body["name"]);
        if (body.ContainsKey("nickname")) body["nickname"] = BankTransferRequest.Nickname(body["nickname"]);
        return (await BankTransferRequest.SendAsync(client, "createTransferRecipient", null, null, body, null, cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>
    /// Changes <c>name</c> and/or <c>nickname</c> (<c>{ name?, nickname? }</c>); the IBAN cannot change. <c>nickname: ""</c>
    /// removes the nickname (it is sent as is).
    /// </summary>
    public async Task<JsonElement> UpdateAsync(string recipientId, object changes, CancellationToken cancellationToken = default)
    {
        var input = RouteRequest.ObjectOf(changes, "updateTransferRecipient changes");
        var unknown = input.Select(property => property.Key).Where(name => name is not ("name" or "nickname")).ToArray();
        if (unknown.Length > 0) throw new LunixiConfigurationException($"updateTransferRecipient does not accept {string.Join(", ", unknown)}.");
        var body = new JsonObject();
        if (input.ContainsKey("name")) body["name"] = BankTransferRequest.Name("name", input["name"]);
        if (input.ContainsKey("nickname")) body["nickname"] = BankTransferRequest.Nickname(input["nickname"]);
        if (body.Count == 0) throw new LunixiConfigurationException("updateTransferRecipient needs name or nickname.");
        return (await BankTransferRequest.SendAsync(client, "updateTransferRecipient", ("recipientId", recipientId), null, body, null, cancellationToken)
            .ConfigureAwait(false)).Data;
    }

    /// <summary>Removes a recipient: <c>{ deleted: true }</c>. Past transfers are not affected and the IBAN can be added again.</summary>
    public async Task<JsonElement> DeleteAsync(string recipientId, CancellationToken cancellationToken = default)
        => (await BankTransferRequest.SendAsync(client, "deleteTransferRecipient", ("recipientId", recipientId), null, null, null, cancellationToken)
            .ConfigureAwait(false)).Data;
}

/// <summary>
/// Currency exchange between two of your accounts (<c>/api/v1/bank-connect/fx</c>), on a connection whose
/// <c>capabilities</c> include <c>FX_EXCHANGE</c>. The two accounts are active accounts of the same connection in different
/// currencies; same scope and IP allowlist rule as transfers. Flow: <see cref="ListRatesAsync"/> (optional) →
/// <see cref="CreateQuoteAsync"/> → <see cref="CreateOrderAsync"/> with the quote id before <c>quote.expiresAt</c> (the bank
/// sets the validity, see <c>validForSeconds</c>). The order is <c>SUBMITTED</c>; follow it with <see cref="GetOrderAsync"/>.
/// There is no webhook for exchange orders. When you turned <c>FX_EXCHANGE</c> off for the connection the answer is 409
/// <see cref="BankConnectErrorCodes.CapabilityDisabled"/>.
/// </summary>
public sealed class BankFxClient
{
    private readonly LunixiClient client;
    internal BankFxClient(LunixiClient client) => this.client = client;

    /// <summary>Current rates on the connection: <c>{ items, refreshSeconds, fetchedAt }</c>; rates are decimal strings.</summary>
    public async Task<JsonElement> ListRatesAsync(string connectionId, CancellationToken cancellationToken = default)
        => (await BankTransferRequest.SendAsync(client, "listFxRates", null, BankTransferRequest.ConnectionQuery(connectionId), null, null, cancellationToken)
            .ConfigureAwait(false)).Data;

    /// <summary>
    /// Quotes an exchange (HTTP 201): <c>{ sourceAccountId, targetAccountId }</c> (you sell from the source and buy into the
    /// target) and exactly one of <c>sourceAmountMinor</c> / <c>targetAmountMinor</c> (a positive minor-unit string of that
    /// account's currency). Nothing is booked; a quote is used by one order.
    /// </summary>
    public async Task<JsonElement> CreateQuoteAsync(object request, CancellationToken cancellationToken = default)
    {
        var body = BankTransferRequest.Body("createFxQuote", request);
        if (body.ContainsKey("sourceAmountMinor") == body.ContainsKey("targetAmountMinor"))
            throw new LunixiConfigurationException("createFxQuote takes exactly one of sourceAmountMinor and targetAmountMinor.");
        if (RouteRequest.Text(body["sourceAccountId"]) == RouteRequest.Text(body["targetAccountId"]))
            throw new LunixiConfigurationException("createFxQuote needs two different accounts.");
        return (await BankTransferRequest.SendAsync(client, "createFxQuote", null, null, body, null, cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>
    /// Executes a quote (HTTP 201): <c>{ quoteId, description? }</c> (at most 140 characters); the answer is <c>{ order,
    /// replayed }</c>. <paramref name="idempotencyKey"/> follows the rule of <see cref="BankTransferClient.CreateAsync"/> and is
    /// generated when left out. 409 <c>bank_connect.fx.quote_expired</c> / <c>bank_connect.fx.quote_used</c>: ask for a new quote.
    /// </summary>
    public async Task<BankConnectWriteResult> CreateOrderAsync(object request, string? idempotencyKey = null, CancellationToken cancellationToken = default)
    {
        var body = BankTransferRequest.Body("createFxOrder", request);
        BankTransferRequest.CheckDescription(body);
        var key = RouteRequest.KeyOrNew(idempotencyKey);
        var response = await BankTransferRequest.SendAsync(client, "createFxOrder", null, null, body, key, cancellationToken).ConfigureAwait(false);
        return new BankConnectWriteResult(response, "order", key);
    }

    /// <summary>Exchange orders, newest first; filters <c>status</c> (one or a list of <see cref="BankFxOrderStatuses"/>), <c>limit</c>, <c>cursor</c>.</summary>
    public async Task<LunixiPage> ListOrdersAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => new(await BankTransferRequest.SendAsync(client, "listFxOrders", null, filters, null, null, cancellationToken).ConfigureAwait(false));

    /// <summary>Every order of <see cref="ListOrdersAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateOrdersAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListOrdersAsync, filters, cancellationToken);

    /// <summary>One exchange order; 404 <c>bank_connect.fx.order_not_found</c> for an unknown id.</summary>
    public async Task<JsonElement> GetOrderAsync(string orderId, CancellationToken cancellationToken = default)
        => (await BankTransferRequest.SendAsync(client, "getFxOrder", ("orderId", orderId), null, null, null, cancellationToken).ConfigureAwait(false)).Data;
}

/// <summary>Sends one route of <see cref="BankTransferRoutes"/>, signed, after checking its body and filters.</summary>
internal static class BankTransferRequest
{
    private static readonly Regex PaymentPurpose = new(BankTransferRoutes.PaymentPurposePattern, RegexOptions.CultureInvariant);
    private static readonly string[] AmountFields = ["amountMinor", "sourceAmountMinor", "targetAmountMinor"];

    internal static Task<LunixiResponse> SendAsync(LunixiClient client, string routeName, (string Name, string Value)? id,
        IReadOnlyDictionary<string, object?>? filters, JsonObject? body, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var route = BankTransferRoutes.All[routeName];
        var ids = id is { } segment ? new Dictionary<string, string?>(StringComparer.Ordinal) { [segment.Name] = segment.Value } : null;
        var path = RouteRequest.FillPath(route, ids) + RouteRequest.Query(filters, route.Query, routeName, (key, value) => FilterValue(key, value, routeName));
        return client.SendCoreAsync(route.HttpMethod, path, body, idempotencyKey, true, 200, cancellationToken);
    }

    internal static IReadOnlyDictionary<string, object?> ConnectionQuery(string connectionId)
        => new Dictionary<string, object?>(StringComparer.Ordinal) { ["connectionId"] = RouteRequest.Id(connectionId, "connectionId") };

    /// <summary>The route's fields: empty strings are left out, unknown or missing fields fail, amounts are positive minor-unit strings.</summary>
    internal static JsonObject Body(string routeName, object request)
    {
        if (request is null) throw new LunixiConfigurationException($"{routeName} body must be an object.");
        var route = BankTransferRoutes.All[routeName];
        var body = RouteRequest.ObjectOf(request, routeName + " body");
        foreach (var name in body.Where(property => RouteRequest.Text(property.Value) == "").Select(property => property.Key).ToArray()) body.Remove(name);
        RouteRequest.Fields(body, route.Required, route.Optional, [], routeName);
        foreach (var name in AmountFields.Where(body.ContainsKey)) RouteRequest.PositiveMinor(body[name], name);
        foreach (var name in route.Required.Where(name => !AmountFields.Contains(name)))
        {
            var text = RouteRequest.Text(body[name])?.Trim();
            if (string.IsNullOrEmpty(text)) throw new LunixiConfigurationException($"'{name}' must be a non-empty string.");
            body[name] = text;
        }
        return body;
    }

    internal static void CheckTransfer(JsonObject body)
    {
        var receiver = CheckReceiver("createTransfer", body);
        if (receiver == "receiverIban" && !body.ContainsKey("receiverName"))
            throw new LunixiConfigurationException("createTransfer requires receiverName with receiverIban.");
        if (body.ContainsKey("receiverName")) body["receiverName"] = Name("receiverName", body["receiverName"]);
        if (body.ContainsKey("saveRecipient")) body["saveRecipient"] = SaveRecipient(body["saveRecipient"]);
        if (body.ContainsKey("currency")) body["currency"] = RouteRequest.Currency(body["currency"], "currency");
        if (body.ContainsKey("paymentPurpose") && (RouteRequest.Text(body["paymentPurpose"]) is not { } purpose || !PaymentPurpose.IsMatch(purpose)))
            throw new LunixiConfigurationException("'paymentPurpose' must be a code from ListPurposesAsync (letters, digits, underscore; at most 64).");
        CheckDescription(body);
    }

    /// <summary>
    /// Exactly one of <see cref="BankTransferRoutes.ReceiverFields"/> (the gateway answers 400
    /// <c>receiver.exactly_one_required</c>); the field is trimmed and its name returned.
    /// </summary>
    internal static string CheckReceiver(string routeName, JsonObject body)
    {
        var given = BankTransferRoutes.ReceiverFields.Where(body.ContainsKey).ToArray();
        if (given.Length != 1)
            throw new LunixiConfigurationException($"{routeName} takes exactly one of {string.Join(", ", BankTransferRoutes.ReceiverFields)}.");
        var field = given[0];
        var text = RouteRequest.Text(body[field])?.Trim();
        if (string.IsNullOrEmpty(text)) throw new LunixiConfigurationException($"'{field}' must be a non-empty string.");
        if (field == "receiverIban" && text.Length > BankTransferRoutes.IbanMaxLength)
            throw new LunixiConfigurationException($"'receiverIban' must be at most {BankTransferRoutes.IbanMaxLength} characters.");
        body[field] = text;
        return field;
    }

    /// <summary>A receiver or recipient name: trimmed, 2–140 characters.</summary>
    internal static string Name(string field, JsonNode? value)
    {
        var name = RouteRequest.Text(value)?.Trim();
        if (string.IsNullOrEmpty(name)) throw new LunixiConfigurationException($"'{field}' must be a non-empty string.");
        if (RouteRequest.CodePoints(name) is < BankTransferRoutes.ReceiverNameMinLength or > BankTransferRoutes.ReceiverNameMaxLength)
            throw new LunixiConfigurationException($"'{field}' must be {BankTransferRoutes.ReceiverNameMinLength}-{BankTransferRoutes.ReceiverNameMaxLength} characters.");
        return name;
    }

    /// <summary>A saved recipient nickname: a string of at most 64 characters, trimmed (empty is kept).</summary>
    internal static string Nickname(JsonNode? value)
    {
        var nickname = RouteRequest.Text(value)?.Trim();
        if (nickname is null || RouteRequest.CodePoints(nickname) > BankTransferRoutes.RecipientNicknameMaxLength)
            throw new LunixiConfigurationException($"'nickname' must be a string of at most {BankTransferRoutes.RecipientNicknameMaxLength} characters.");
        return nickname;
    }

    /// <summary><c>saveRecipient</c>: an object with an optional <c>nickname</c>; an empty nickname is left out.</summary>
    private static JsonObject SaveRecipient(JsonNode? value)
    {
        if (value is not JsonObject save || save.Any(property => property.Key != "nickname"))
            throw new LunixiConfigurationException("'saveRecipient' must be an object with an optional nickname.");
        var nickname = save["nickname"];
        return nickname is null || RouteRequest.Text(nickname) == "" ? new JsonObject() : new JsonObject { ["nickname"] = Nickname(nickname) };
    }

    internal static void CheckDescription(JsonObject body)
    {
        if (!body.ContainsKey("description")) return;
        if (RouteRequest.Text(body["description"]) is not { } description || RouteRequest.CodePoints(description) > BankTransferRoutes.DescriptionMaxLength)
            throw new LunixiConfigurationException($"'description' must be a string of at most {BankTransferRoutes.DescriptionMaxLength} characters.");
    }

    private static string FilterValue(string key, object value, string routeName) => key switch
    {
        "limit" => BankConnectQuery.Limit(value),
        "cursor" => BankConnectQuery.Cursor(value),
        "status" => string.Join(',', RouteRequest.Values(key, value, routeName == "listFxOrders" ? BankFxOrderStatuses.All : BankTransferStatuses.All)),
        "accountId" or "connectionId" => RouteRequest.Id(value as string, key),
        "q" => Search(value),
        "createdFrom" or "createdTo" => RouteRequest.Time(key, value),
        _ => throw new LunixiConfigurationException($"Unknown filter '{key}'."),
    };

    private static string Search(object value)
    {
        var text = (value as string)?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > BankTransferRoutes.RecipientSearchMaxLength)
            throw new LunixiConfigurationException($"'q' must be 1-{BankTransferRoutes.RecipientSearchMaxLength} characters.");
        return text;
    }
}
