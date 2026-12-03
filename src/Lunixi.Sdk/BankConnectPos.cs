using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// POS accounts (<c>/api/v1/bank-connect/pos-accounts</c>): your merchant (acquiring) records at a connected bank — merchant
/// accounts, terminals, POS transactions, the value date calendar and the end-of-day summary. These are the bank's records:
/// every terminal of yours at the bank is included (other devices, virtual POS, e-commerce). They are read only on a
/// connection whose <c>capabilities</c> include <c>POS_ACQUIRING</c> (<see cref="BankCapabilities.PosAcquiring"/>). Card
/// numbers are masked; amounts are minor-unit strings; a field without a value is null.
/// <para>
/// Scopes: <c>bank-connect:view</c> for accounts, terminals and <see cref="RequestSyncAsync"/>;
/// <c>bank-connect:transactions:view</c> for transactions, the statement and the day summary. Every call is signed, reads
/// included. 404 <c>bank_connect.acquiring_account.not_found</c> for an unknown POS account; 400
/// <c>bank_connect.acquiring.range_invalid</c> for a range the service rejects.
/// </para>
/// <para>
/// Filters are checked before anything is sent (<see cref="BankPosFilters"/>): an unknown filter, a value outside its set,
/// <c>limit</c> outside 1–100, a non-canonical or negative amount, <c>minAmountMinor</c> above <c>maxAmountMinor</c>, <c>from</c>
/// after <c>to</c> or a transaction window wider than 92 days is a <see cref="LunixiConfigurationException"/>. Methods return the
/// envelope's <c>data</c>; lists return <see cref="LunixiPage"/>.
/// </para>
/// </summary>
public sealed class BankPosClient
{
    internal const string BasePath = BankConnectClient.BasePath + "/pos-accounts";
    private readonly LunixiClient client;

    internal BankPosClient(LunixiClient client) => this.client = client;

    /// <summary>Your POS accounts; filters <c>limit</c>, <c>cursor</c>, <c>connectionId</c> (narrows to one connection).</summary>
    public Task<LunixiPage> ListAccountsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => PageAsync("", BankPosQuery.Build(filters, "listPosAccounts"), cancellationToken);

    /// <summary>Every POS account of <see cref="ListAccountsAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateAccountsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListAccountsAsync, filters, cancellationToken);

    /// <summary>One POS account; 404 <c>bank_connect.acquiring_account.not_found</c> for an unknown one.</summary>
    public Task<JsonElement> GetAccountAsync(string posAccountId, CancellationToken cancellationToken = default)
        => ReadAsync(AccountPath(posAccountId), cancellationToken);

    /// <summary>The terminals of a POS account; filters <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListTerminalsAsync(string posAccountId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => PageAsync(AccountPath(posAccountId) + "/terminals", BankPosQuery.Build(filters, "listPosTerminals"), cancellationToken);

    /// <summary>Every terminal of <see cref="ListTerminalsAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateTerminalsAsync(string posAccountId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync((page, token) => ListTerminalsAsync(posAccountId, page, token), filters, cancellationToken);

    /// <summary>
    /// POS transactions (scope <c>bank-connect:transactions:view</c>). Filters <c>limit</c>, <c>cursor</c>, <c>terminalId</c>,
    /// <c>from</c> (inclusive) / <c>to</c> (exclusive) on the transaction time as a <see cref="DateTimeOffset"/> or ISO-8601 text
    /// with a time zone at most 92 days apart (without them the last 30 days), <c>type</c> (one value or a list of
    /// <see cref="BankPosTransactionTypes"/>), <c>cardBrand</c>, inclusive <c>minAmountMinor</c> / <c>maxAmountMinor</c>
    /// (minor-unit strings) and <c>provisional</c> (<c>true</c>: only intraday rows, <c>false</c>: only final ones; an intraday
    /// row is updated in place by the bank's end-of-day record).
    /// </summary>
    public Task<LunixiPage> ListTransactionsAsync(string posAccountId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
    {
        var query = BankPosQuery.Build(filters, "listPosTransactions");
        BankPosQuery.CheckTransactionRules(filters);
        return PageAsync(AccountPath(posAccountId) + "/transactions", query, cancellationToken);
    }

    /// <summary>Every transaction of <see cref="ListTransactionsAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateTransactionsAsync(string posAccountId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync((page, token) => ListTransactionsAsync(posAccountId, page, token), filters, cancellationToken);

    /// <summary>
    /// The value date calendar (scope <c>bank-connect:transactions:view</c>): amounts to be credited per value date (gross,
    /// commission, service fee, net), oldest value date first. Filters <c>limit</c>, <c>cursor</c>, <c>terminalId</c>,
    /// <c>from</c> / <c>to</c> as value dates (<c>YYYY-MM-DD</c> text or a <see cref="DateOnly"/>), both inclusive; without
    /// <c>from</c> today, without <c>to</c> 60 days after today.
    /// </summary>
    public Task<LunixiPage> ListStatementAsync(string posAccountId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => PageAsync(AccountPath(posAccountId) + "/statement", BankPosQuery.Build(filters, "listPosStatement"), cancellationToken);

    /// <summary>Every value date line of <see cref="ListStatementAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateStatementAsync(string posAccountId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync((page, token) => ListStatementAsync(posAccountId, page, token), filters, cancellationToken);

    /// <summary>
    /// End-of-day status (<see cref="BankPosDayStatuses"/>) and totals of one day (scope <c>bank-connect:transactions:view</c>);
    /// <paramref name="businessDate"/> is <c>YYYY-MM-DD</c>, Turkey time.
    /// </summary>
    public Task<JsonElement> GetDaySummaryAsync(string posAccountId, string businessDate, CancellationToken cancellationToken = default)
    {
        var day = BankPosQuery.Day("businessDate", businessDate);
        return ReadAsync(AccountPath(posAccountId) + "/days/" + day, cancellationToken);
    }

    /// <summary>End-of-day status and totals of one day (Turkey time); see <see cref="GetDaySummaryAsync(string, string, CancellationToken)"/>.</summary>
    public Task<JsonElement> GetDaySummaryAsync(string posAccountId, DateOnly businessDate, CancellationToken cancellationToken = default)
        => GetDaySummaryAsync(posAccountId, BankPosQuery.DayText(businessDate), cancellationToken);

    /// <summary>
    /// Brings the intraday read forward (HTTP 202; no body and no <c>Idempotency-Key</c> is sent). <c>SCHEDULED</c> with
    /// <c>scheduledAt</c> when the bank's read interval has not passed; a request while one is waiting joins it
    /// (<c>coalesced: true</c>).
    /// </summary>
    public async Task<JsonElement> RequestSyncAsync(string posAccountId, CancellationToken cancellationToken = default)
        => (await client.SendCoreAsync(HttpMethod.Post, BasePath + AccountPath(posAccountId) + "/sync", null, null, true,
            Validation.MaxIdempotencyKeyLength, cancellationToken).ConfigureAwait(false)).Data;

    private static string AccountPath(string posAccountId) => "/" + RouteRequest.PathId(posAccountId, "posAccountId");

    private async Task<LunixiPage> PageAsync(string path, string query, CancellationToken cancellationToken)
        => new(await client.SendCoreAsync(HttpMethod.Get, BasePath + path + query, null, null, true, Validation.MaxIdempotencyKeyLength, cancellationToken)
            .ConfigureAwait(false));

    private async Task<JsonElement> ReadAsync(string path, CancellationToken cancellationToken)
        => (await client.SendCoreAsync(HttpMethod.Get, BasePath + path, null, null, true, Validation.MaxIdempotencyKeyLength, cancellationToken)
            .ConfigureAwait(false)).Data;
}

/// <summary>The POS account list filters: names from <see cref="BankPosFilters.All"/>, values checked one by one.</summary>
internal static class BankPosQuery
{
    private static readonly Regex DayPattern = new(@"\A[0-9]{4}-[0-9]{2}-[0-9]{2}\z", RegexOptions.CultureInvariant);
    private static readonly Regex CardBrand = new(BankPosFilters.CardBrandPattern, RegexOptions.CultureInvariant);

    internal static string Build(IReadOnlyDictionary<string, object?>? filters, string route)
        => RouteRequest.Query(filters, BankPosFilters.All[route], "POS account " + route, (key, value) => Value(key, value, route));

    private static string Value(string key, object value, string route) => key switch
    {
        "limit" => BankConnectQuery.Limit(value),
        "cursor" => BankConnectQuery.Cursor(value),
        "connectionId" or "terminalId" => RouteRequest.Id(value as string, key),
        "from" or "to" when route == "listPosStatement" => value is DateOnly date ? DayText(date) : Day(key, value as string),
        "from" or "to" => RouteRequest.Time(key, value),
        "type" => string.Join(',', RouteRequest.Values(key, value, BankPosTransactionTypes.All)),
        "cardBrand" => Brand(value),
        "minAmountMinor" or "maxAmountMinor" => Amount(key, value),
        "provisional" => value is bool flag ? (flag ? "true" : "false") : throw new LunixiConfigurationException("'provisional' must be true or false."),
        _ => throw new LunixiConfigurationException($"Unknown POS account filter '{key}'."),
    };

    /// <summary>A <c>YYYY-MM-DD</c> date, trimmed.</summary>
    internal static string Day(string field, string? value)
    {
        var text = value?.Trim();
        if (text is null || !DayPattern.IsMatch(text)) throw new LunixiConfigurationException($"'{field}' must be a date in YYYY-MM-DD form.");
        return text;
    }

    internal static string DayText(DateOnly date) => date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Brand(object value)
    {
        var brand = (value as string)?.Trim();
        if (brand is null || !CardBrand.IsMatch(brand))
            throw new LunixiConfigurationException("'cardBrand' must be a card brand such as VISA, MASTERCARD, TROY or AMEX.");
        return brand;
    }

    private static string Amount(string key, object value)
    {
        if (value is string text)
        {
            if (text.StartsWith('-')) throw new LunixiConfigurationException($"'{key}' must not be negative.");
            try { Money.Parse(text); return text; }
            catch (LunixiConfigurationException) { }
        }
        throw new LunixiConfigurationException($"'{key}' must be a canonical minor-unit string (for example \"10000\").");
    }

    /// <summary>
    /// The gateway's window and amount rules of the POS transaction list, checked locally when both ends are readable:
    /// <c>from</c> ≤ <c>to</c>, at most 92 days apart, <c>minAmountMinor</c> ≤ <c>maxAmountMinor</c>.
    /// </summary>
    internal static void CheckTransactionRules(IReadOnlyDictionary<string, object?>? filters)
    {
        if (filters is null) return;
        if (RouteRequest.ReadTime(Given(filters, "from")) is { } start && RouteRequest.ReadTime(Given(filters, "to")) is { } end)
        {
            if (start > end) throw new LunixiConfigurationException("'from' must not be after 'to'.");
            if (end - start > TimeSpan.FromDays(BankPosFilters.TransactionRangeMaxDays))
                throw new LunixiConfigurationException($"'from' and 'to' may be at most {BankPosFilters.TransactionRangeMaxDays} days apart.");
        }
        if (Given(filters, "minAmountMinor") is string min && Given(filters, "maxAmountMinor") is string max && Money.Parse(min) > Money.Parse(max))
            throw new LunixiConfigurationException("'minAmountMinor' must not be greater than 'maxAmountMinor'.");
    }

    private static object? Given(IReadOnlyDictionary<string, object?> filters, string key)
        => filters.TryGetValue(key, out var value) && value is not null && value is not "" ? value : null;
}
