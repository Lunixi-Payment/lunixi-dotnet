using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Lunixi;

/// <summary>
/// A sanction answer that is not <c>status: "success"</c> although its HTTP status was 2xx. A screening that did not run is
/// never an empty result: treat the subject as not screened and screen again. (When no list publication can be pinned the
/// gateway answers 503, which is a plain <see cref="LunixiApiException"/>.)
/// </summary>
public sealed class SanctionScreeningException : LunixiApiException
{
    internal SanctionScreeningException(LunixiResponse response)
        : base("The sanction screening did not complete; it is not a clear result. Screen again.", response.StatusCode,
            LunixiClient.Property(response.Envelope, "code"), response.RequestId, response.Envelope, null, null)
    { }
}

/// <summary>
/// Sanctions screening (<c>/api/v1/sanction/*</c>). Calls carry the access token minted from your API key (no per-request
/// signature); the key needs the <c>SANCTION_SERVICE</c> product and the <c>sanction:view_results</c> permission.
/// <para>
/// Screening returns matches, not verdicts: the decision is yours. Read a result with <see cref="IsClearScreening"/>: an empty
/// match list is clear only when <c>coverageStatus</c> is <c>COMPLETE</c>. When the screening cannot run the gateway answers
/// 503 and the call throws; a 2xx answer that is not <c>status: "success"</c> throws <see cref="SanctionScreeningException"/>.
/// </para>
/// <para>
/// Calls are checked against <see cref="SanctionRoutes"/> before sending: an unknown body field or filter, a missing required
/// field, an empty <c>anyOf</c> group, a nested element outside its field list or a value outside its set
/// (<see cref="SanctionRoutes.ValueSets"/>) is a <see cref="LunixiConfigurationException"/>. Methods return the envelope's
/// <c>data</c>; the envelope's request id is the HTTP request's id, the screening's own id is <c>screeningRequestId</c>.
/// </para>
/// </summary>
public sealed class SanctionClient
{
    private static readonly string[] BlockingDecisions = ["block", "blocked", "reject", "rejected", "review", "hit", "escalate"];
    private static readonly Regex MinorPattern = new("^(0|[1-9][0-9]*)$", RegexOptions.CultureInvariant);
    private const int ScreeningKeyMaxLength = 120;
    private static readonly Regex ScreeningKeyPattern = new("^[\\x21-\\x7E]{8,120}$", RegexOptions.CultureInvariant);
    private static readonly Dictionary<string, string> BatchFileTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".csv"] = "text/csv",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
    };
    private readonly LunixiClient client;
    internal SanctionClient(LunixiClient client) => this.client = client;

    /// <summary>
    /// Whether a screening answer can be read as "nothing found": true only when it has no match or hit of any kind and, when
    /// it reports coverage, its <c>coverageStatus</c> is <c>COMPLETE</c>. A <c>PARTIAL</c> or <c>DEGRADED</c> screening, a
    /// replay without coverage (<c>null</c>), a wallet held by a listed party, a matched procurement ban, a transaction that
    /// needs a case or a blocking decision is never clear. Account and adverse-media screening report no coverage; for them the
    /// hits and flags decide.
    /// </summary>
    /// <param name="result">The <c>data</c> a screening method returned.</param>
    public static bool IsClearScreening(JsonElement result)
    {
        if (result.ValueKind != JsonValueKind.Object) return false;
        foreach (var name in new[] { "matches", "hits", "publicationHits" })
            if (result.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0) return false;
        foreach (var flag in new[] { "isSanctioned", "isBlacklisted", "matched", "caseRequired" })
            if (result.TryGetProperty(flag, out var value) && value.ValueKind == JsonValueKind.True) return false;
        if (LunixiClient.Property(result, "decision") is { } decision && BlockingDecisions.Contains(decision.ToLowerInvariant())) return false;
        if (result.TryGetProperty("coverageStatus", out var coverage))
            return coverage.ValueKind == JsonValueKind.String && coverage.GetString() == SanctionCoverageStatuses.Complete;
        return true;
    }

    // Screening

    /// <summary>
    /// Screens a person or organization: <c>{ name, subjectType?, country?, dateOfBirth?, identifiers? ([{ type, value }]),
    /// riskDomains?, mode?, threshold?, customerReference?, nationality?, residenceCountry?, registrationCountry? }</c>.
    /// <c>nationality</c> and <c>residenceCountry</c> (a person) and <c>registrationCountry</c> (an organization) are ISO 3166-1
    /// alpha-2 codes read only by the country risk lists, never by name matching; the answer's <c>jurisdictionRisk</c> reports
    /// them. A field that does not apply to the subject type is refused with 400 <c>sanction.screen_name.failed</c>, details.issues[].code <c>FIELD_NOT_APPLICABLE_FOR_SUBJECT_TYPE</c>. A country on
    /// the FATF call-for-action list turns an allow into a review (<c>REVIEW_HIGH_RISK_JURISDICTION</c>); a country never blocks.
    /// </summary>
    public Task<JsonElement> ScreenNameAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenName", request, cancellationToken);

    /// <summary>
    /// <see cref="ScreenNameAsync(object, CancellationToken)"/> with an <c>Idempotency-Key</c> header (8–120 printable ASCII
    /// characters without spaces; <see langword="null"/> sends none).
    /// </summary>
    public Task<JsonElement> ScreenNameAsync(object request, string? idempotencyKey, CancellationToken cancellationToken = default)
        => KeyedScreeningAsync("screenName", request, idempotencyKey, cancellationToken);

    /// <summary>Screens a crypto wallet address (exact match against listed addresses): <c>{ walletAddress, chain?, mode?, customerReference? }</c>.</summary>
    public Task<JsonElement> ScreenWalletAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenWallet", request, cancellationToken);

    /// <summary>
    /// <see cref="ScreenWalletAsync(object, CancellationToken)"/> with an <c>Idempotency-Key</c> header (8–120 printable ASCII
    /// characters without spaces; <see langword="null"/> sends none).
    /// </summary>
    public Task<JsonElement> ScreenWalletAsync(object request, string? idempotencyKey, CancellationToken cancellationToken = default)
        => KeyedScreeningAsync("screenWallet", request, idempotencyKey, cancellationToken);

    /// <summary>
    /// Screens a website or host against the websites of the active list publication: <c>{ website, customerReference? }</c>
    /// (<c>website</c>: a URL or host, at most 2048 characters). The host is compared in canonical form (lower case, punycode,
    /// no <c>www.</c>, port or path): a hit is the listed host itself (<c>EXACT_HOST</c>) or a subdomain of it
    /// (<c>PARENT_DOMAIN</c>). The answer carries <c>screeningRequestId, website, domain, matched, riskScore, decision</c>
    /// (<c>review</c> or <c>allow</c>, never a block), <c>hits</c> and the publication evidence.
    /// </summary>
    public Task<JsonElement> ScreenWebsiteAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenWebsite", request, cancellationToken);

    /// <summary>
    /// <see cref="ScreenWebsiteAsync(object, CancellationToken)"/> with an <c>Idempotency-Key</c> header (8–120 printable ASCII
    /// characters without spaces; <see langword="null"/> sends none).
    /// </summary>
    public Task<JsonElement> ScreenWebsiteAsync(object request, string? idempotencyKey, CancellationToken cancellationToken = default)
        => KeyedScreeningAsync("screenWebsite", request, idempotencyKey, cancellationToken);

    /// <summary>
    /// Screens a bank account or IBAN against your own deny list and account risk data (no list publication):
    /// <c>{ accountValue, accountScheme, providerCode?, productChannel?, customerReference? }</c>.
    /// </summary>
    public Task<JsonElement> ScreenAccountAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenAccount", request, cancellationToken);

    /// <summary>
    /// <see cref="ScreenAccountAsync(object, CancellationToken)"/> with an <c>Idempotency-Key</c> header (8–120 printable ASCII
    /// characters without spaces; <see langword="null"/> sends none).
    /// </summary>
    public Task<JsonElement> ScreenAccountAsync(object request, string? idempotencyKey, CancellationToken cancellationToken = default)
        => KeyedScreeningAsync("screenAccount", request, idempotencyKey, cancellationToken);

    /// <summary>
    /// Screens every party and account of a transaction against one list publication: <c>{ transactionType?, direction?,
    /// amount?, currency?, channel?, occurredAt?, parties?, accounts?, metadataJson? }</c> with at least one party or account.
    /// </summary>
    public Task<JsonElement> ScreenTransactionAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenTransaction", request, cancellationToken);

    /// <summary>
    /// <see cref="ScreenTransactionAsync(object, CancellationToken)"/> with an <c>Idempotency-Key</c> header (8–120 printable
    /// ASCII characters without spaces; <see langword="null"/> sends none).
    /// </summary>
    public Task<JsonElement> ScreenTransactionAsync(object request, string? idempotencyKey, CancellationToken cancellationToken = default)
        => KeyedScreeningAsync("screenTransaction", request, idempotencyKey, cancellationToken);

    /// <summary>
    /// Screens public procurement debarment lists by name and TCKN/VKN (at least one of <c>entityName</c>, <c>tckn</c>,
    /// <c>vkn</c>). A source that is not published makes <c>coverageStatus</c> <c>PARTIAL</c> and is named in
    /// <c>uncoveredSources</c>: no match is not a clean result for it.
    /// </summary>
    public Task<JsonElement> ScreenPublicProcurementBanAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenPublicProcurementBan", request, cancellationToken);

    /// <summary>
    /// <see cref="ScreenPublicProcurementBanAsync(object, CancellationToken)"/> with an <c>Idempotency-Key</c> header (8–120 printable ASCII
    /// characters without spaces; <see langword="null"/> sends none).
    /// </summary>
    public Task<JsonElement> ScreenPublicProcurementBanAsync(object request, string? idempotencyKey, CancellationToken cancellationToken = default)
        => KeyedScreeningAsync("screenPublicProcurementBan", request, idempotencyKey, cancellationToken);

    /// <summary>Screens adverse media; it runs only when your adverse-media policy is enabled.</summary>
    public Task<JsonElement> ScreenAdverseMediaAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("screenAdverseMedia", request, cancellationToken);

    /// <summary>Evaluates behavioural risk signals.</summary>
    public Task<JsonElement> EvaluateBehavioralAlertAsync(object request, CancellationToken cancellationToken = default)
        => ScreeningAsync("evaluateBehavioralAlert", request, cancellationToken);

    /// <summary>Earlier screenings (audit trail), newest first; filters <c>limit</c>, <c>cursor</c>. List-level fields such as <c>runsToday</c> are in <see cref="LunixiPage.Data"/>.</summary>
    public Task<LunixiPage> ListScreeningHistoryAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => PageAsync("listScreeningHistory", filters, cancellationToken);

    /// <summary>Every screening of <see cref="ListScreeningHistoryAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateScreeningHistoryAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListScreeningHistoryAsync, filters, cancellationToken);

    // Ongoing monitoring

    /// <summary>
    /// Registers a subject for ongoing monitoring: <c>{ externalCustomerId, subjectType?, profileJson?, frequency?,
    /// riskDomainScope? }</c>; returns <c>{ monitoredEntityId }</c>. A <c>profile</c> object (name, dateOfBirth, country,
    /// identifiers …) is sent as <c>profileJson</c> text; pass one of the two.
    /// </summary>
    public async Task<JsonElement> RegisterMonitoringAsync(object request, CancellationToken cancellationToken = default)
    {
        var body = RouteRequest.ObjectOf(request, "registerMonitoring body");
        if (body["profile"] is { } profile)
        {
            if (body.ContainsKey("profileJson")) throw new LunixiConfigurationException("registerMonitoring takes profile or profileJson, not both.");
            body.Remove("profile");
            body["profileJson"] = System.Text.Encoding.UTF8.GetString(CanonicalJson.Serialize(profile));
        }
        return (await SendAsync("registerMonitoring", null, body, null, cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>New-match alerts raised by monitoring; filters <c>status</c> (for example <c>open</c>), <c>limit</c>, <c>cursor</c>, <c>includeTotal</c>.</summary>
    public Task<LunixiPage> ListMonitoringAlertsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => PageAsync("listMonitoringAlerts", filters, cancellationToken);

    /// <summary>Every alert of <see cref="ListMonitoringAlertsAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateMonitoringAlertsAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListMonitoringAlertsAsync, filters, cancellationToken);

    /// <summary>Monitored subjects; filters <c>activeOnly</c> (the gateway defaults to true), <c>limit</c>, <c>cursor</c>, <c>includeTotal</c>.</summary>
    public Task<LunixiPage> ListMonitoredEntitiesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => PageAsync("listMonitoredEntities", filters, cancellationToken);

    /// <summary>Every subject of <see cref="ListMonitoredEntitiesAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateMonitoredEntitiesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListMonitoredEntitiesAsync, filters, cancellationToken);

    /// <summary>Matches raised by monitoring; filters <c>status</c>, <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListMonitoringMatchesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => PageAsync("listMonitoringMatches", filters, cancellationToken);

    /// <summary>Every match of <see cref="ListMonitoringMatchesAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateMonitoringMatchesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListMonitoringMatchesAsync, filters, cancellationToken);

    /// <summary>Freshness of the source lists: <c>{ manifest }</c>. A manifest that could not be produced throws <see cref="SanctionScreeningException"/>.</summary>
    public async Task<JsonElement> GetDatasetFreshnessAsync(CancellationToken cancellationToken = default)
        => Screened(await SendAsync("getDatasetFreshness", null, null, null, cancellationToken).ConfigureAwait(false));

    // Entity intelligence

    /// <summary>Entity search by name.</summary>
    public async Task<JsonElement> SearchEntitiesAsync(string q, int? limit = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(q)) throw new LunixiConfigurationException("searchEntities requires q.");
        return (await SendAsync("searchEntities", null, null, Filters(("q", q), ("limit", limit)), cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>An entity's risk profile; pass <paramref name="screeningRequestId"/> to read it on that screening's list publication.</summary>
    public async Task<JsonElement> GetEntityProfileAsync(string entityId, string? screeningRequestId = null, CancellationToken cancellationToken = default)
        => (await SendAsync("getEntityProfile", entityId, null, Filters(("screeningRequestId", screeningRequestId)), cancellationToken).ConfigureAwait(false)).Data;

    /// <summary>An entity's relationship graph, <paramref name="depth"/> 1–3.</summary>
    public async Task<JsonElement> GetEntityGraphAsync(string entityId, int? depth = null, CancellationToken cancellationToken = default)
        => (await SendAsync("getEntityGraph", entityId, null, Filters(("depth", depth)), cancellationToken).ConfigureAwait(false)).Data;

    /// <summary>Indirect exposure paths; <paramref name="entityIds"/> are the records of a merged match (sent comma-separated).</summary>
    public async Task<JsonElement> GetIndirectExposureAsync(string entityId, int? maxDepth = null, IReadOnlyList<string>? entityIds = null,
        CancellationToken cancellationToken = default)
        => (await SendAsync("getIndirectExposure", entityId, null, Filters(("maxDepth", maxDepth), ("entityIds", IdList(entityIds))), cancellationToken)
            .ConfigureAwait(false)).Data;

    /// <summary>Ownership aggregation (50% rule); <paramref name="entityIds"/> are the records of a merged match (sent comma-separated).</summary>
    public async Task<JsonElement> GetOwnershipAggregationAsync(string entityId, int? depth = null, IReadOnlyList<string>? entityIds = null,
        CancellationToken cancellationToken = default)
        => (await SendAsync("getOwnershipAggregation", entityId, null, Filters(("depth", depth), ("entityIds", IdList(entityIds))), cancellationToken)
            .ConfigureAwait(false)).Data;

    // Deny list

    /// <summary>Your own deny-list entries (read only with an API key); filters <c>limit</c>, <c>cursor</c>.</summary>
    public Task<LunixiPage> ListBlacklistEntriesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => PageAsync("listBlacklistEntries", filters, cancellationToken);

    /// <summary>Every entry of <see cref="ListBlacklistEntriesAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateBlacklistEntriesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListBlacklistEntriesAsync, filters, cancellationToken);

    // Bulk screening: writes need sanction:batch_screen and an actor id, sent as X-Actor-Id (the person in your organization
    // acting; required with an API key). Reads need sanction:batch_view. Heavy writes may answer 503
    // sanction.batch.capacity_busy with Retry-After.

    /// <summary>The lists a bulk screening job can cover: <c>{lists}</c>.</summary>
    public async Task<JsonElement> ListCatalogAsync(string? riskDomain = null, CancellationToken cancellationToken = default)
        => (await BatchAsync("listCatalog", null, null, Filters(("riskDomain", riskDomain)), null, null, cancellationToken).ConfigureAwait(false)).Data;

    /// <summary>
    /// Opens a job (<c>DRAFT</c>): <c>name</c>, optional <c>retentionDays</c> (1–90, default 30), <c>defaultSubjectType</c>,
    /// <c>listScope</c>, <c>headlineGroups</c>. Returns <c>{batch}</c>. <paramref name="idempotencyKey"/> (8–128 printable
    /// characters) makes a retry return the same job; when null a random key is sent.
    /// </summary>
    public async Task<JsonElement> CreateBatchAsync(object request, string actorId, string? idempotencyKey = null, CancellationToken cancellationToken = default)
        => (await BatchAsync("createBatch", null, request, null, actorId, idempotencyKey ?? "sanction-batch-" + Guid.NewGuid().ToString("D"),
            cancellationToken).ConfigureAwait(false)).Data;

    /// <summary>Adds API rows to a <c>DRAFT</c> job: <c>chunkNo</c> (0–99) and <c>rows</c> (at most 5000).</summary>
    public Task<JsonElement> AppendBatchRowsAsync(string batchId, object request, string actorId, CancellationToken cancellationToken = default)
        => WriteAsync("appendBatchRows", batchId, request, actorId, cancellationToken);

    /// <summary>File upload, step 1: <c>fileName</c>, <c>contentType</c>, <c>bytes</c>, <c>sha256</c> → <c>uploadId</c>, <c>parts</c>.</summary>
    public Task<JsonElement> CreateBatchUploadSessionAsync(string batchId, object request, string actorId, CancellationToken cancellationToken = default)
        => WriteAsync("createBatchUploadSession", batchId, request, actorId, cancellationToken);

    /// <summary>File upload, last step: <c>uploadId</c> and <c>parts</c> (<c>[{partNo, etag}]</c>).</summary>
    public Task<JsonElement> CompleteBatchUploadAsync(string batchId, object request, string actorId, CancellationToken cancellationToken = default)
        => WriteAsync("completeBatchUpload", batchId, request, actorId, cancellationToken);

    /// <summary>
    /// Uploads a <c>.csv</c> or <c>.xlsx</c> file in one call: its sha256, the upload session, a PUT of every part to its signed
    /// URL and the completion. The PUTs go straight to the storage host with only the body, never the access token. A failed
    /// PUT is not retried and the upload is not completed; upload again (a new session replaces the open one).
    /// </summary>
    public async Task<JsonElement> UploadBatchFileAsync(string batchId, string path, string actorId, CancellationToken cancellationToken = default)
    {
        var actor = Actor(actorId);
        var name = Path.GetFileName(path);
        if (!BatchFileTypes.TryGetValue(Path.GetExtension(name), out var type))
            throw new LunixiConfigurationException("The batch file must end in .csv or .xlsx.");
        byte[] content;
        try { content = await File.ReadAllBytesAsync(path, cancellationToken).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { throw new LunixiConfigurationException("The batch file cannot be read."); }
        if (content.Length == 0) throw new LunixiConfigurationException("The batch file is empty.");
        var session = await CreateBatchUploadSessionAsync(batchId, new Dictionary<string, object?>
        {
            ["fileName"] = name,
            ["contentType"] = type,
            ["bytes"] = content.LongLength,
            ["sha256"] = Convert.ToHexString(SHA256.HashData(content)).ToLowerInvariant(),
        }, actor, cancellationToken).ConfigureAwait(false);
        var parts = UploadParts(session, content.LongLength);
        var uploaded = new List<Dictionary<string, object?>>();
        var offset = 0;
        foreach (var (partNo, url, bytes) in parts)
        {
            var etag = await client.PutBatchPartAsync(url, content.AsMemory(offset, bytes), cancellationToken).ConfigureAwait(false);
            uploaded.Add(new Dictionary<string, object?> { ["partNo"] = partNo, ["etag"] = etag });
            offset += bytes;
        }
        var uploadId = session.GetProperty("uploadId").GetString();
        return await CompleteBatchUploadAsync(batchId, new Dictionary<string, object?> { ["uploadId"] = uploadId, ["parts"] = uploaded },
            actor, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Confirms which file column is which field: <c>mapping</c> and optional <c>defaultSubjectType</c>. Returns <c>{batch}</c>.</summary>
    public Task<JsonElement> SetBatchColumnMappingAsync(string batchId, object request, string actorId, CancellationToken cancellationToken = default)
        => WriteAsync("setBatchColumnMapping", batchId, request, actorId, cancellationToken);

    /// <summary>Validation summary: <c>status</c>, <c>counts</c>, <c>invalidByReason</c>, <c>samples</c>.</summary>
    public Task<JsonElement> GetBatchValidationAsync(string batchId, CancellationToken cancellationToken = default)
        => ReadAsync("getBatchValidation", batchId, cancellationToken);

    /// <summary>What the job will cost: <c>estimateRows</c>, <c>estimateAmountMinor</c>, <c>unitFeeMinor</c>, <c>currency</c>, <c>pricingSource</c>.</summary>
    public Task<JsonElement> GetBatchEstimateAsync(string batchId, CancellationToken cancellationToken = default)
        => ReadAsync("getBatchEstimate", batchId, cancellationToken);

    /// <summary>Queues the job, confirming the shown <c>estimateAmountMinor</c> (409 <c>sanction.batch.estimate_mismatch</c> when it changed).</summary>
    public Task<JsonElement> SubmitBatchAsync(string batchId, string estimateAmountMinor, string actorId, CancellationToken cancellationToken = default)
    {
        if (estimateAmountMinor is null || !MinorPattern.IsMatch(estimateAmountMinor))
            throw new LunixiConfigurationException("estimateAmountMinor must be the estimate's integer string in minor units.");
        return WriteAsync("submitBatch", batchId, new Dictionary<string, object?> { ["confirmEstimate"] = true, ["estimateAmountMinor"] = estimateAmountMinor },
            actorId, cancellationToken);
    }

    /// <summary>Cancels the job; rows screened before stay billed. Returns <c>{batch, note}</c>.</summary>
    public Task<JsonElement> CancelBatchAsync(string batchId, string actorId, string? reason = null, CancellationToken cancellationToken = default)
        => WriteAsync("cancelBatch", batchId, Reason(reason), actorId, cancellationToken);

    /// <summary>Your jobs, newest first; filters <c>limit</c>, <c>cursor</c>, <c>status</c> (one or a list).</summary>
    public async Task<LunixiPage> ListBatchesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => new(await BatchAsync("listBatches", null, null, filters, null, null, cancellationToken).ConfigureAwait(false));

    /// <summary>Every job of <see cref="ListBatchesAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateBatchesAsync(IReadOnlyDictionary<string, object?>? filters = null, CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync(ListBatchesAsync, filters, cancellationToken);

    /// <summary>One job: <c>{batch}</c>.</summary>
    public Task<JsonElement> GetBatchAsync(string batchId, CancellationToken cancellationToken = default)
        => ReadAsync("getBatch", batchId, cancellationToken);

    /// <summary>
    /// Result rows without hits; filters <c>limit</c>, <c>cursor</c>, <c>decision</c>, <c>tier</c>, <c>group</c>, <c>listId</c>,
    /// <c>basis</c>, <c>customerReference</c>, <c>status</c> (<c>decision</c> and <c>status</c>: one or a list).
    /// </summary>
    public async Task<LunixiPage> ListBatchResultsAsync(string batchId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => new(await BatchAsync("listBatchResults", Ids(("batchId", batchId)), null, filters, null, null, cancellationToken).ConfigureAwait(false));

    /// <summary>Every row of <see cref="ListBatchResultsAsync"/>, page by page.</summary>
    public IAsyncEnumerable<JsonElement> IterateBatchResultsAsync(string batchId, IReadOnlyDictionary<string, object?>? filters = null,
        CancellationToken cancellationToken = default)
        => RouteRequest.IterateAsync((page, token) => ListBatchResultsAsync(batchId, page, token), filters, cancellationToken);

    /// <summary>One result row with its hits: <c>{row}</c>; <paramref name="rowNo"/> starts at 1.</summary>
    public async Task<JsonElement> GetBatchResultRowAsync(string batchId, int rowNo, CancellationToken cancellationToken = default)
    {
        if (rowNo < 1) throw new LunixiConfigurationException("rowNo must be a positive integer.");
        var ids = Ids(("batchId", batchId), ("rowNo", rowNo.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        return (await BatchAsync("getBatchResultRow", ids, null, null, null, null, cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>
    /// A signed report URL (300 s): <c>url</c>, <c>expiresAt</c>, <c>sha256</c>, <c>bytes</c>, <c>fileName</c>.
    /// <paramref name="format"/> is one of <see cref="SanctionBatchReportFormats"/>; <paramref name="lang"/> (<c>tr</c>, <c>en</c>) picks the pdf language.
    /// </summary>
    public async Task<JsonElement> GetBatchReportUrlAsync(string batchId, string format, string? lang = null, CancellationToken cancellationToken = default)
    {
        if (!SanctionBatchReportFormats.All.Contains(format))
            throw new LunixiConfigurationException("format must be one of " + string.Join(", ", SanctionBatchReportFormats.All) + ".");
        if (lang is not null && lang is not ("tr" or "en")) throw new LunixiConfigurationException("lang must be tr or en.");
        var ids = Ids(("batchId", batchId), ("format", format));
        return (await BatchAsync("getBatchReportUrl", ids, null, Filters(("lang", lang)), null, null, cancellationToken).ConfigureAwait(false)).Data;
    }

    /// <summary>Erases the job's rows, results and reports now. Returns <c>{certificate}</c>.</summary>
    public Task<JsonElement> EraseBatchAsync(string batchId, string actorId, string? reason = null, CancellationToken cancellationToken = default)
        => WriteAsync("eraseBatch", batchId, Reason(reason), actorId, cancellationToken);

    /// <summary>The erasure certificate of an erased job: <c>{certificate}</c>.</summary>
    public Task<JsonElement> GetBatchErasureCertificateAsync(string batchId, CancellationToken cancellationToken = default)
        => ReadAsync("getBatchErasureCertificate", batchId, cancellationToken);

    // Requests

    private async Task<JsonElement> WriteAsync(string routeName, string batchId, object request, string actorId, CancellationToken cancellationToken)
        => (await BatchAsync(routeName, Ids(("batchId", batchId)), request, null, actorId, null, cancellationToken).ConfigureAwait(false)).Data;

    private async Task<JsonElement> ReadAsync(string routeName, string batchId, CancellationToken cancellationToken)
        => (await BatchAsync(routeName, Ids(("batchId", batchId)), null, null, null, null, cancellationToken).ConfigureAwait(false)).Data;

    /// <summary>Sends one bulk screening route: X-Actor-Id and Idempotency-Key only where the route takes them.</summary>
    private Task<LunixiResponse> BatchAsync(string routeName, IReadOnlyDictionary<string, string?>? ids, object? body,
        IReadOnlyDictionary<string, object?>? query, string? actorId, string? idempotencyKey, CancellationToken cancellationToken)
    {
        var route = SanctionRoutes.All[routeName];
        var actor = route.ActorId ? Actor(actorId) : null;
        var key = route.IdempotencyKey ? idempotencyKey : null;
        var path = RouteRequest.FillPath(route, ids) + RouteRequest.Query(query, route.Query, routeName, ListText);
        var payload = route.Method == "GET" ? null : Body(routeName, route, body ?? new Dictionary<string, object?>());
        return client.SendCoreAsync(route.HttpMethod, path, payload, key, false, Validation.MaxIdempotencyKeyLength, cancellationToken,
            actorId: actor);
    }

    private static string Actor(string? actorId) => Validation.ActorId(actorId, "the person in your organization acting");

    private static Dictionary<string, object?> Reason(string? reason)
        => reason is null ? new Dictionary<string, object?>() : new Dictionary<string, object?> { ["reason"] = reason };

    private static IReadOnlyDictionary<string, string?> Ids(params (string Name, string? Value)[] values)
        => values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);

    /// <summary>One value or a list of strings, sent comma-separated (the gateway splits it).</summary>
    private static string ListText(string key, object value)
        => value is IEnumerable<string> list ? string.Join(',', list.Select(entry => entry.Trim()).Where(entry => entry.Length > 0))
            : RouteRequest.ScalarText("sanction", key, value);

    /// <summary>The session's parts, used only if they are 1..n with http(s) URLs adding up to the file.</summary>
    private static List<(long PartNo, Uri Url, int Bytes)> UploadParts(JsonElement session, long size)
    {
        var parts = new List<(long, Uri, int)>();
        var usable = session.ValueKind == JsonValueKind.Object && LunixiClient.Property(session, "uploadId") is { Length: > 0 }
            && session.TryGetProperty("parts", out var list) && list.ValueKind == JsonValueKind.Array && list.GetArrayLength() > 0;
        long total = 0;
        if (usable)
        {
            var expected = 1L;
            foreach (var part in session.GetProperty("parts").EnumerateArray())
            {
                if (part.ValueKind != JsonValueKind.Object || !part.TryGetProperty("partNo", out var partNo) || !partNo.TryGetInt64(out var number)
                    || number != expected++ || LunixiClient.Property(part, "url") is not { } url
                    || !Uri.TryCreate(url, UriKind.Absolute, out var uri) || (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp)
                    || !part.TryGetProperty("bytes", out var bytes) || !bytes.TryGetInt32(out var length) || length < 1)
                { usable = false; break; }
                parts.Add((number, uri, length));
                total += length;
            }
        }
        if (!usable || total != size) throw new LunixiConfigurationException("The batch upload session did not return usable upload parts.");
        return parts;
    }

    private async Task<JsonElement> ScreeningAsync(string routeName, object request, CancellationToken cancellationToken)
        => Screened(await SendAsync(routeName, null, request, null, cancellationToken).ConfigureAwait(false));

    /// <summary>
    /// A screening with the optional <c>Idempotency-Key</c> of the name, wallet, website, account, transaction and public procurement ban
    /// screenings: 8–120 printable ASCII characters (the gateway answers 400 <c>sanction.idempotency_key.invalid</c> otherwise).
    /// </summary>
    private async Task<JsonElement> KeyedScreeningAsync(string routeName, object request, string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (idempotencyKey is null) return await ScreeningAsync(routeName, request, cancellationToken).ConfigureAwait(false);
        if (!ScreeningKeyPattern.IsMatch(idempotencyKey))
            throw new LunixiConfigurationException("Idempotency-Key of a screening must be 8-120 printable ASCII characters without spaces.");
        var route = SanctionRoutes.All[routeName];
        var payload = Body(routeName, route, request);
        return Screened(await client.SendCoreAsync(route.HttpMethod, RouteRequest.FillPath(route, null), payload, idempotencyKey, false,
            ScreeningKeyMaxLength, cancellationToken).ConfigureAwait(false));
    }

    private async Task<LunixiPage> PageAsync(string routeName, IReadOnlyDictionary<string, object?>? filters, CancellationToken cancellationToken)
        => new(await SendAsync(routeName, null, null, filters, cancellationToken).ConfigureAwait(false));

    /// <summary>A 2xx answer that is not <c>status: "success"</c> is refused rather than read.</summary>
    private static JsonElement Screened(LunixiResponse response)
    {
        if (LunixiClient.Property(response.Envelope, "status") is { } status && status != "success") throw new SanctionScreeningException(response);
        return response.Data;
    }

    private static IReadOnlyDictionary<string, object?> Filters(params (string Name, object? Value)[] values)
        => values.ToDictionary(value => value.Name, value => value.Value, StringComparer.Ordinal);

    /// <summary>Member ids of a merged match, comma-separated (the gateway accepts both forms).</summary>
    private static string? IdList(IReadOnlyList<string>? entityIds)
    {
        if (entityIds is null) return null;
        var ids = entityIds.Select(id => id?.Trim()).Where(id => !string.IsNullOrEmpty(id)).ToArray();
        if (ids.Any(id => id!.Contains(','))) throw new LunixiConfigurationException("entityIds must be ids without commas.");
        return ids.Length == 0 ? null : string.Join(',', ids);
    }

    private Task<LunixiResponse> SendAsync(string routeName, string? entityId, object? body, IReadOnlyDictionary<string, object?>? query,
        CancellationToken cancellationToken)
    {
        var route = SanctionRoutes.All[routeName];
        var ids = new Dictionary<string, string?>(StringComparer.Ordinal) { ["entityId"] = entityId };
        var path = RouteRequest.FillPath(route, ids) + RouteRequest.Query(query, route.Query, routeName);
        var payload = route.Method == "GET" ? null : Body(routeName, route, body);
        return client.SendCoreAsync(route.HttpMethod, path, payload, null, false, Validation.MaxIdempotencyKeyLength, cancellationToken);
    }

    /// <summary>The route's fields, then the nested lists element by element and the value sets.</summary>
    private static JsonObject Body(string routeName, LunixiRoute route, object? request)
    {
        var plain = RouteRequest.Fields(RouteRequest.ObjectOf(request, routeName + " body"), route.Required, route.Optional, route.AnyOf, routeName);
        foreach (var name in plain.Select(property => property.Key).ToArray())
        {
            var key = routeName + "." + name;
            if (SanctionRoutes.NestedFields.TryGetValue(key, out var nested)) plain[name] = Rows(plain[name], nested, key);
            if (SanctionRoutes.ValueSets.TryGetValue(key, out var allowed)) Values(plain[name], allowed, key);
        }
        return plain;
    }

    private static JsonArray Rows(JsonNode? value, LunixiNestedFields spec, string label)
    {
        if (value is not JsonArray rows) throw new LunixiConfigurationException($"{label} must be an array.");
        var checkedRows = new JsonArray();
        for (var index = 0; index < rows.Count; index++)
        {
            var rowLabel = $"{label}[{index}]";
            if (rows[index] is not JsonObject row) throw new LunixiConfigurationException($"{rowLabel} must be an object.");
            checkedRows.Add(RouteRequest.Fields(RouteRequest.Compact((JsonObject)row.DeepClone()), spec.Required, spec.Optional, [], rowLabel));
        }
        return checkedRows;
    }

    private static void Values(JsonNode? value, IReadOnlyList<string> allowed, string label)
    {
        JsonNode?[] values = value is JsonArray list ? list.ToArray() : [value];
        if (values.Any(entry => RouteRequest.Text(entry) is not { } text || !allowed.Contains(text)))
            throw new LunixiConfigurationException($"{label} must be one of {string.Join(", ", allowed)}.");
    }
}
