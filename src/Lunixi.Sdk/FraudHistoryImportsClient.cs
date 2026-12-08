using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// History import: past events, outcome labels, list entries and declared customer profiles, uploaded in batches to a job
/// (<c>/api/v1/fraud/history-imports</c>). Open a job, upload batches, then <see cref="SealAsync"/> it: counters are built from the
/// imported rows in the background. Imported rows are not billed and raise no alerts. Writes need the <c>fraud:override</c>
/// permission and an <c>actorId</c> (sent as <c>X-Actor-Id</c>); reads need <c>fraud:view_decisions</c>. A batch is identified by
/// kind + <c>batchSeq</c>: sending the same batch again returns the stored result (<c>replayed: true</c>). A bad row is rejected
/// with a code (<c>rejections</c>); the rest of the batch is kept.
/// </summary>
public sealed class FraudHistoryImportsClient
{
    private const string Path = "/api/v1/fraud/history-imports";
    private const string Actor = "the person in your organization running the import";
    private static readonly Regex Uuid = new("^[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex Timestamp = new(FraudHistoryImportValues.TimestampPattern.Replace("$", "\\z").Replace("\\d", "[0-9]"),
        RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex NonNegativeMinor = new("^(0|[1-9][0-9]*)\\z", RegexOptions.CultureInvariant);
    private static readonly Regex RejectionsCursor = new("^[0-9]{1,19}\\z", RegexOptions.CultureInvariant);
    private static readonly Dictionary<string, (string Path, string Key, int Max, IReadOnlyList<string>? Fields)> BatchKinds = new()
    {
        ["events"] = ("events", "events", FraudHistoryImportValues.MaxEventsPerBatch, null),
        ["labels"] = ("labels", "labels", FraudHistoryImportValues.MaxLabelsPerBatch, FraudHistoryImportValues.LabelFields),
        ["list_entries"] = ("list-entries", "entries", FraudHistoryImportValues.MaxListEntriesPerBatch, FraudHistoryImportValues.ListEntryFields),
        ["customer_profiles"] = ("customer-profiles", "profiles", FraudHistoryImportValues.MaxCustomerProfilesPerBatch,
            FraudHistoryImportValues.CustomerProfileFields),
    };
    private static readonly string[] SummaryCounters = ["received", "inserted", "deduplicated", "rejected"];
    private readonly LunixiClient client;
    internal FraudHistoryImportsClient(LunixiClient client) => this.client = client;

    /// <summary>Opens a job (<c>rangeFrom</c>, optional <c>cutoverAt</c>, <c>kinds</c>, <c>label</c>). <c>rangeFrom</c> is at most 13
    /// months before <c>cutoverAt</c> (default: now). Timestamps need an explicit offset.</summary>
    public Task<LunixiResponse> CreateAsync(object job, string actorId, string? idempotencyKey = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(job);
        var actor = Validation.ActorId(actorId, Actor);
        var body = CanonicalJson.Element(job);
        if (body.ValueKind != JsonValueKind.Object) throw new LunixiConfigurationException("History import job must be an object.");
        RejectUnknown(body, FraudHistoryImportValues.CreateFields, "history import job");
        RequireTimestamp(body, "rangeFrom", required: true);
        RequireTimestamp(body, "cutoverAt", required: false);
        if (body.TryGetProperty("kinds", out var kinds) && !ValidKinds(kinds))
            throw new LunixiConfigurationException($"kinds must be a non-empty array of: {string.Join(", ", FraudHistoryImportValues.Kinds)}.");
        if (body.TryGetProperty("label", out var label) && !(label.ValueKind == JsonValueKind.String &&
                                                             label.GetString()!.Length <= FraudHistoryImportValues.MaxLabelLength))
            throw new LunixiConfigurationException($"label must be a string of at most {FraudHistoryImportValues.MaxLabelLength} characters.");
        return Send(HttpMethod.Post, Path, body, actor, idempotencyKey, cancellationToken);
    }

    /// <summary>Job status, per-kind counters, imported time range and field coverage.</summary>
    public Task<LunixiResponse> GetAsync(string jobId, CancellationToken cancellationToken = default)
        => Send(HttpMethod.Get, JobPath(jobId), null, null, null, cancellationToken);

    /// <summary>Your jobs, newest first; <c>Data</c> is the job array, the envelope's <c>pageInfo</c> carries <c>hasMore</c>,
    /// <c>nextCursor</c> and <c>totalCount</c>.</summary>
    public Task<LunixiResponse> ListAsync(int? limit = null, string? cursor = null, string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = new List<string>();
        if (limit is { } size) query.Add("limit=" + Limit(size, FraudHistoryImportValues.MaxListPageSize));
        if (!string.IsNullOrEmpty(cursor)) query.Add("cursor=" + Uri.EscapeDataString(cursor));
        if (status is not null)
        {
            if (!FraudHistoryImportValues.Statuses.Contains(status))
                throw new LunixiConfigurationException($"status must be one of: {string.Join(", ", FraudHistoryImportValues.Statuses)}.");
            query.Add("status=" + Uri.EscapeDataString(status));
        }
        return Send(HttpMethod.Get, WithQuery(Path, query), null, null, null, cancellationToken);
    }

    /// <summary>Rejected rows of a job (your <c>eventId</c> / <c>ref</c> and a code; values are not stored); paged like
    /// <see cref="ListAsync"/>.</summary>
    public Task<LunixiResponse> ListRejectionsAsync(string jobId, int? limit = null, string? cursor = null,
        CancellationToken cancellationToken = default)
    {
        var path = JobPath(jobId) + "/rejections";
        var query = new List<string>();
        if (limit is { } size) query.Add("limit=" + Limit(size, FraudHistoryImportValues.MaxRejectionsPageSize));
        if (!string.IsNullOrEmpty(cursor))
        {
            if (!RejectionsCursor.IsMatch(cursor))
                throw new LunixiConfigurationException("cursor must be the nextCursor string of the previous page.");
            query.Add("cursor=" + cursor);
        }
        return Send(HttpMethod.Get, WithQuery(path, query), null, null, null, cancellationToken);
    }

    /// <summary>Uploads up to 500 past events in the live event format. Events must be before the job's <c>cutoverAt</c> and not
    /// before <c>rangeFrom</c>.</summary>
    public Task<LunixiResponse> RecordEventsAsync(string jobId, int batchSeq, IReadOnlyList<object> events, string actorId,
        string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => RecordBatch("events", jobId, batchSeq, events, actorId, idempotencyKey, cancellationToken);

    /// <summary>Uploads up to 1,000 outcome labels (<see cref="FraudHistoryImportValues.LabelOutcomes"/>), each bound to one of your
    /// events by <c>eventId</c> (or the <c>paymentId</c> of an imported event). Needs the <c>labels</c> kind on the job.</summary>
    public Task<LunixiResponse> RecordLabelsAsync(string jobId, int batchSeq, IReadOnlyList<object> labels, string actorId,
        string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => RecordBatch("labels", jobId, batchSeq, labels, actorId, idempotencyKey, cancellationToken);

    /// <summary>Uploads up to 1,000 block / trusted list entries. They take effect on live decisions as soon as they are written.
    /// Needs the <c>list_entries</c> kind.</summary>
    public Task<LunixiResponse> RecordListEntriesAsync(string jobId, int batchSeq, IReadOnlyList<object> entries, string actorId,
        string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => RecordBatch("list_entries", jobId, batchSeq, entries, actorId, idempotencyKey, cancellationToken);

    /// <summary>Uploads up to 1,000 declared customer profiles (monthly income and/or expected monthly volume as
    /// <c>{ amount, currency }</c> with a minor-unit string amount). For each customer the latest <c>declaredAt</c> wins. Needs the
    /// <c>customer_profiles</c> kind.</summary>
    public Task<LunixiResponse> RecordCustomerProfilesAsync(string jobId, int batchSeq, IReadOnlyList<object> profiles,
        string actorId, string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => RecordBatch("customer_profiles", jobId, batchSeq, profiles, actorId, idempotencyKey, cancellationToken);

    /// <summary>
    /// Splits <paramref name="rows"/> of one <paramref name="kind"/> (<see cref="FraudHistoryImportValues.Kinds"/>) into batches of
    /// the largest allowed size and uploads them one after another, numbering them from <paramref name="startBatchSeq"/>. To resume
    /// after an error, call again with the remaining rows and the next <c>batchSeq</c>; an already uploaded batch with the same
    /// content is returned as stored, not written twice. Returns the totals and every rejected row with its <c>batchSeq</c>.
    /// </summary>
    public Task<FraudHistoryImportUploadSummary> UploadAsync(string jobId, string kind, IReadOnlyList<object> rows, string actorId,
        int startBatchSeq = 1, CancellationToken cancellationToken = default)
    {
        var spec = Kind(kind);
        if (rows is null || rows.Count == 0) throw new LunixiConfigurationException("rows must be a non-empty array.");
        var actor = Validation.ActorId(actorId, Actor);
        JobPath(jobId);
        BatchSeq(startBatchSeq);
        if ((long)startBatchSeq + (rows.Count - 1) / spec.Max > FraudHistoryImportValues.MaxBatchSeq)
            throw new LunixiConfigurationException($"batchSeq must be an integer from 1 to {FraudHistoryImportValues.MaxBatchSeq}.");
        return UploadBatchesAsync(jobId, kind, spec.Max, rows, actor, startBatchSeq, cancellationToken);
    }

    /// <summary>Marks the upload as finished; counters are built in the background.</summary>
    public Task<LunixiResponse> SealAsync(string jobId, string actorId, CancellationToken cancellationToken = default)
        => JobAction(jobId, "seal", actorId, cancellationToken);

    /// <summary>Stops an open job. Imported rows are kept; use <see cref="RollbackAsync"/> to remove them.</summary>
    public Task<LunixiResponse> CancelAsync(string jobId, string actorId, CancellationToken cancellationToken = default)
        => JobAction(jobId, "cancel", actorId, cancellationToken);

    /// <summary>Removes the rows written by this job (live data is never touched). Allowed before counters are built. Large jobs are
    /// removed in parts: call again while <c>Data.completed</c> is false.</summary>
    public Task<LunixiResponse> RollbackAsync(string jobId, string actorId, CancellationToken cancellationToken = default)
        => JobAction(jobId, "rollback", actorId, cancellationToken);

    /// <summary>Queues a failed job again; building continues from the last completed step.</summary>
    public Task<LunixiResponse> RetryRebuildAsync(string jobId, string actorId, CancellationToken cancellationToken = default)
        => JobAction(jobId, "retry-rebuild", actorId, cancellationToken);

    private async Task<FraudHistoryImportUploadSummary> UploadBatchesAsync(string jobId, string kind, int max, IReadOnlyList<object> rows,
        string actor, int batchSeq, CancellationToken cancellationToken)
    {
        var totals = new long[SummaryCounters.Length];
        var rejections = new List<JsonElement>();
        var batches = 0;
        int? lastBatchSeq = null;
        for (var offset = 0; offset < rows.Count; offset += max)
        {
            var chunk = rows.Skip(offset).Take(max).ToList();
            var response = await RecordBatch(kind, jobId, batchSeq, chunk, actor, null, cancellationToken).ConfigureAwait(false);
            var result = response.Data;
            batches++;
            lastBatchSeq = batchSeq;
            if (result.ValueKind == JsonValueKind.Object)
            {
                for (var index = 0; index < SummaryCounters.Length; index++)
                    if (result.TryGetProperty(SummaryCounters[index], out var count) && count.ValueKind == JsonValueKind.Number &&
                        count.TryGetInt64(out var value))
                        totals[index] += value;
                if (result.TryGetProperty("rejections", out var rejected) && rejected.ValueKind == JsonValueKind.Array)
                    foreach (var rejection in rejected.EnumerateArray())
                        rejections.Add(WithBatchSeq(rejection, batchSeq));
            }
            batchSeq++;
        }
        return new FraudHistoryImportUploadSummary(batches, lastBatchSeq, totals[0], totals[1], totals[2], totals[3], rejections);
    }

    private static JsonElement WithBatchSeq(JsonElement rejection, int batchSeq)
    {
        var row = new Dictionary<string, object>();
        if (rejection.ValueKind == JsonValueKind.Object)
            foreach (var property in rejection.EnumerateObject())
                row[property.Name] = property.Value;
        row["batchSeq"] = batchSeq;
        return CanonicalJson.Element(row);
    }

    private Task<LunixiResponse> RecordBatch(string kind, string jobId, int batchSeq, IReadOnlyList<object> rows, string actorId,
        string? idempotencyKey, CancellationToken cancellationToken)
    {
        var path = JobPath(jobId);
        ArgumentNullException.ThrowIfNull(rows);
        var actor = Validation.ActorId(actorId, Actor);
        var spec = Kind(kind);
        if (rows.Count == 0 || rows.Count > spec.Max) throw new LunixiConfigurationException($"A {kind} batch must hold 1-{spec.Max} rows.");
        var checkedRows = new List<JsonElement>(rows.Count);
        for (var index = 0; index < rows.Count; index++)
        {
            var row = rows[index] is null ? default : CanonicalJson.Element(rows[index]);
            if (row.ValueKind != JsonValueKind.Object)
                throw new LunixiConfigurationException($"Row {index} of the {kind} batch must be an object.");
            if (spec.Fields is not null) RejectUnknown(row, spec.Fields, $"{kind} row {index}");
            if (kind == "customer_profiles")
            {
                CheckMoney(row, "declaredMonthlyIncome", index);
                CheckMoney(row, "expectedMonthlyVolume", index);
            }
            checkedRows.Add(row);
        }
        var body = new Dictionary<string, object> { ["batchSeq"] = BatchSeq(batchSeq), [spec.Key] = checkedRows };
        return Send(HttpMethod.Post, path + "/" + spec.Path, body, actor, idempotencyKey, cancellationToken);
    }

    private Task<LunixiResponse> JobAction(string jobId, string action, string actorId, CancellationToken cancellationToken)
    {
        var path = JobPath(jobId);
        var actor = Validation.ActorId(actorId, Actor);
        return Send(HttpMethod.Post, path + "/" + action, null, actor, null, cancellationToken);
    }

    private Task<LunixiResponse> Send(HttpMethod method, string path, object? body, string? actor, string? idempotencyKey,
        CancellationToken cancellationToken)
        => client.SendCoreAsync(method, path, body, idempotencyKey, false, Validation.MaxIdempotencyKeyLength, cancellationToken,
            actorId: actor);

    private static (string Path, string Key, int Max, IReadOnlyList<string>? Fields) Kind(string kind)
    {
        if (kind is null || !BatchKinds.TryGetValue(kind, out var spec))
            throw new LunixiConfigurationException($"kind must be one of: {string.Join(", ", FraudHistoryImportValues.Kinds)}.");
        return spec;
    }

    private static string JobPath(string jobId)
    {
        if (jobId is null || !Uuid.IsMatch(jobId)) throw new LunixiConfigurationException("jobId must be the history import job's UUID.");
        return Path + "/" + Uri.EscapeDataString(jobId);
    }

    private static int BatchSeq(int batchSeq)
    {
        if (batchSeq < 1)
            throw new LunixiConfigurationException($"batchSeq must be an integer from 1 to {FraudHistoryImportValues.MaxBatchSeq}.");
        return batchSeq;
    }

    private static string Limit(int limit, int max)
    {
        if (limit < 1 || limit > max) throw new LunixiConfigurationException($"limit must be an integer from 1 to {max}.");
        return limit.ToString(CultureInfo.InvariantCulture);
    }

    private static string WithQuery(string path, List<string> query) => query.Count == 0 ? path : path + "?" + string.Join("&", query);

    private static bool ValidKinds(JsonElement kinds)
    {
        if (kinds.ValueKind != JsonValueKind.Array) return false;
        var count = kinds.GetArrayLength();
        return count > 0 && count <= FraudHistoryImportValues.Kinds.Count && kinds.EnumerateArray().All(kind =>
            kind.ValueKind == JsonValueKind.String && FraudHistoryImportValues.Kinds.Contains(kind.GetString()!));
    }

    private static void RequireTimestamp(JsonElement value, string name, bool required)
    {
        if (!value.TryGetProperty(name, out var item))
        {
            if (!required) return;
        }
        else if (item.ValueKind == JsonValueKind.String && Timestamp.IsMatch(item.GetString()!))
        {
            return;
        }
        throw new LunixiConfigurationException($"{name} must be an ISO-8601 timestamp with an explicit offset (Z or ±hh:mm).");
    }

    private static void CheckMoney(JsonElement row, string field, int index)
    {
        if (!row.TryGetProperty(field, out var money)) return;
        if (!(money.ValueKind == JsonValueKind.Object &&
              money.TryGetProperty("amount", out var amount) && amount.ValueKind == JsonValueKind.String &&
              NonNegativeMinor.IsMatch(amount.GetString()!) &&
              money.TryGetProperty("currency", out var currency) && currency.ValueKind == JsonValueKind.String &&
              currency.GetString()!.Length > 0))
            throw new LunixiConfigurationException(
                $"Row {index}: {field} must be {{ amount, currency }} with a minor-unit integer string amount (e.g. \"2500000\"), not a number.");
    }

    private static void RejectUnknown(JsonElement value, IReadOnlyList<string> allowed, string where)
    {
        foreach (var property in value.EnumerateObject())
            if (!allowed.Contains(property.Name))
                throw new LunixiConfigurationException($"Unknown {where} field \"{property.Name}\"; the gateway rejects it with 400.");
    }
}

/// <summary>Result of <see cref="FraudHistoryImportsClient.UploadAsync"/>: the totals of every batch sent.</summary>
public sealed class FraudHistoryImportUploadSummary
{
    internal FraudHistoryImportUploadSummary(int batches, int? lastBatchSeq, long received, long inserted, long deduplicated,
        long rejected, IReadOnlyList<JsonElement> rejections)
    {
        Batches = batches;
        LastBatchSeq = lastBatchSeq;
        Received = received;
        Inserted = inserted;
        Deduplicated = deduplicated;
        Rejected = rejected;
        Rejections = rejections;
    }

    /// <summary>Batches sent.</summary>
    public int Batches { get; }
    /// <summary><c>batchSeq</c> of the last batch sent; continue from the next one.</summary>
    public int? LastBatchSeq { get; }
    /// <summary>Rows received by the server.</summary>
    public long Received { get; }
    /// <summary>Rows written.</summary>
    public long Inserted { get; }
    /// <summary>Rows already imported earlier.</summary>
    public long Deduplicated { get; }
    /// <summary>Rows rejected with a code.</summary>
    public long Rejected { get; }
    /// <summary>Every rejected row (your <c>eventId</c> / <c>ref</c>, <c>code</c>) with the <c>batchSeq</c> it was sent in.</summary>
    public IReadOnlyList<JsonElement> Rejections { get; }
}
