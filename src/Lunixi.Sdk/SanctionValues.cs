namespace Lunixi;

/// <summary>Risk domains a screening can be narrowed to (<c>riskDomains</c>). Left out: every domain.</summary>
public static class SanctionRiskDomains
{
    /// <summary><c>sanctions</c></summary>
    public const string Sanctions = "sanctions";
    /// <summary><c>pep</c>: politically exposed persons.</summary>
    public const string Pep = "pep";
    /// <summary><c>rca</c>: relatives and close associates.</summary>
    public const string Rca = "rca";
    /// <summary><c>wanted</c></summary>
    public const string Wanted = "wanted";
    /// <summary><c>regulatory</c></summary>
    public const string Regulatory = "regulatory";
    /// <summary><c>debarment</c></summary>
    public const string Debarment = "debarment";
    /// <summary><c>ownership</c></summary>
    public const string Ownership = "ownership";
    /// <summary><c>vessel</c></summary>
    public const string Vessel = "vessel";
    /// <summary><c>securities</c></summary>
    public const string Securities = "securities";
    /// <summary>Every risk domain.</summary>
    public static IReadOnlyList<string> All { get; } = [Sanctions, Pep, Rca, Wanted, Regulatory, Debarment, Ownership, Vessel, Securities];
}

/// <summary>Name-screening presets (<c>mode</c>). Sent with <c>riskDomains</c>, their intersection is screened.</summary>
public static class SanctionScreenModes
{
    /// <summary><c>sanctions_only</c></summary>
    public const string SanctionsOnly = "sanctions_only";
    /// <summary><c>sanctions_pep</c></summary>
    public const string SanctionsPep = "sanctions_pep";
    /// <summary><c>full_risk</c></summary>
    public const string FullRisk = "full_risk";
    /// <summary>Every name-screening mode.</summary>
    public static IReadOnlyList<string> All { get; } = [SanctionsOnly, SanctionsPep, FullRisk];
}

/// <summary>Wallet-screening depth (<c>mode</c>); the wider modes add exposure and crypto-intelligence hits.</summary>
public static class SanctionWalletScreenModes
{
    /// <summary><c>wallet_sanctions</c></summary>
    public const string WalletSanctions = "wallet_sanctions";
    /// <summary><c>wallet_risk</c></summary>
    public const string WalletRisk = "wallet_risk";
    /// <summary><c>wallet_full_aml</c></summary>
    public const string WalletFullAml = "wallet_full_aml";
    /// <summary>Every wallet-screening mode.</summary>
    public static IReadOnlyList<string> All { get; } = [WalletSanctions, WalletRisk, WalletFullAml];
}

/// <summary>The subject of a name screening or a monitoring registration (<c>subjectType</c>).</summary>
public static class SanctionSubjectTypes
{
    /// <summary><c>person</c></summary>
    public const string Person = "person";
    /// <summary><c>organization</c></summary>
    public const string Organization = "organization";
    /// <summary>Every subject type.</summary>
    public static IReadOnlyList<string> All { get; } = [Person, Organization];
}

/// <summary>
/// How much of the requested scope a screening covered (<c>coverageStatus</c>). <c>COMPLETE</c>: every requested risk domain
/// was screened. <c>PARTIAL</c>: some requested domain has no list (<c>uncoveredRiskDomains</c>, <c>uncoveredSources</c>); no
/// match is clear only for what was screened. <c>DEGRADED</c>: the candidate search was limited; screen again.
/// </summary>
public static class SanctionCoverageStatuses
{
    /// <summary><c>COMPLETE</c></summary>
    public const string Complete = "COMPLETE";
    /// <summary><c>PARTIAL</c></summary>
    public const string Partial = "PARTIAL";
    /// <summary><c>DEGRADED</c></summary>
    public const string Degraded = "DEGRADED";
    /// <summary>Every coverage status.</summary>
    public static IReadOnlyList<string> All { get; } = [Complete, Partial, Degraded];
}

/// <summary>Strength of a screening hit.</summary>
public static class SanctionHitTypes
{
    /// <summary><c>exact</c></summary>
    public const string Exact = "exact";
    /// <summary><c>probable</c></summary>
    public const string Probable = "probable";
    /// <summary><c>possible</c></summary>
    public const string Possible = "possible";
    /// <summary>Every hit type.</summary>
    public static IReadOnlyList<string> All { get; } = [Exact, Probable, Possible];
}

/// <summary>
/// Why a screening's coverage is not <c>COMPLETE</c> (<c>coverageReasons</c>). <c>JURISDICTION_LISTS_UNAVAILABLE</c> is
/// informational: the country risk lists could not be read, so the country was not assessed; the name result and
/// <c>coverageStatus</c> are unchanged.
/// </summary>
public static class SanctionCoverageReasons
{
    /// <summary><c>NO_APPLICABLE_DOMAIN</c></summary>
    public const string NoApplicableDomain = "NO_APPLICABLE_DOMAIN";
    /// <summary><c>DOMAIN_NOT_PUBLISHED</c></summary>
    public const string DomainNotPublished = "DOMAIN_NOT_PUBLISHED";
    /// <summary><c>DATASET_NOT_PUBLISHED</c></summary>
    public const string DatasetNotPublished = "DATASET_NOT_PUBLISHED";
    /// <summary><c>JURISDICTION_LISTS_UNAVAILABLE</c>: the country risk lists could not be read.</summary>
    public const string JurisdictionListsUnavailable = "JURISDICTION_LISTS_UNAVAILABLE";
    /// <summary>Every coverage reason.</summary>
    public static IReadOnlyList<string> All { get; } = [NoApplicableDomain, DomainNotPublished, DatasetNotPublished, JurisdictionListsUnavailable];
}

/// <summary>
/// Country risk lists of name screening (<c>jurisdictionRisk</c>). The subject's countries (<c>country</c>,
/// <c>nationality</c>, <c>residenceCountry</c>, <c>registrationCountry</c>) are compared with each list one by one.
/// <c>FATF_CALL_FOR_ACTION</c> (effect <c>REVIEW</c>) turns an allow into a review; <c>FATF_INCREASED_MONITORING</c> and
/// <c>EU_HIGH_RISK_THIRD_COUNTRIES</c> (EU Delegated Regulation 2016/1675) are information only (<c>INFO</c>). A country
/// never blocks on its own.
/// </summary>
public static class SanctionJurisdictionListCodes
{
    /// <summary><c>FATF_CALL_FOR_ACTION</c>: FATF high-risk jurisdictions subject to a call for action.</summary>
    public const string FatfCallForAction = "FATF_CALL_FOR_ACTION";
    /// <summary><c>FATF_INCREASED_MONITORING</c>: FATF jurisdictions under increased monitoring.</summary>
    public const string FatfIncreasedMonitoring = "FATF_INCREASED_MONITORING";
    /// <summary><c>EU_HIGH_RISK_THIRD_COUNTRIES</c>: EU high-risk third countries.</summary>
    public const string EuHighRiskThirdCountries = "EU_HIGH_RISK_THIRD_COUNTRIES";
    /// <summary>Every country risk list.</summary>
    public static IReadOnlyList<string> All { get; } = [FatfCallForAction, FatfIncreasedMonitoring, EuHighRiskThirdCountries];
}

/// <summary>Effect of a country risk match; <c>jurisdictionRisk.effect</c> is the strongest, <c>NONE</c> without a match.</summary>
public static class SanctionJurisdictionRiskEffects
{
    /// <summary><c>REVIEW</c>: turns an allow into a review.</summary>
    public const string Review = "REVIEW";
    /// <summary><c>INFO</c>: shown, decides nothing.</summary>
    public const string Info = "INFO";
    /// <summary><c>NONE</c>: no match.</summary>
    public const string None = "NONE";
    /// <summary>Every effect.</summary>
    public static IReadOnlyList<string> All { get; } = [Review, Info, None];
}

/// <summary><c>jurisdictionRisk.status</c>.</summary>
public static class SanctionJurisdictionRiskStatuses
{
    /// <summary><c>ASSESSED</c>: a country was compared with the lists.</summary>
    public const string Assessed = "ASSESSED";
    /// <summary><c>NO_COUNTRY</c>: the request gave no country.</summary>
    public const string NoCountry = "NO_COUNTRY";
    /// <summary><c>UNAVAILABLE</c>: the lists could not be read; the country was not assessed.</summary>
    public const string Unavailable = "UNAVAILABLE";
    /// <summary>Every status.</summary>
    public static IReadOnlyList<string> All { get; } = [Assessed, NoCountry, Unavailable];
}

/// <summary>Why a website hit matched (<c>hits[].matchType</c>).</summary>
public static class SanctionWebsiteMatchTypes
{
    /// <summary><c>EXACT_HOST</c>: the screened host is the listed host (score 100).</summary>
    public const string ExactHost = "EXACT_HOST";
    /// <summary><c>PARENT_DOMAIN</c>: the screened host is a subdomain of a listed host (score 80).</summary>
    public const string ParentDomain = "PARENT_DOMAIN";
    /// <summary>Every match type.</summary>
    public static IReadOnlyList<string> All { get; } = [ExactHost, ParentDomain];
}

/// <summary>Bulk screening job states: <c>DRAFT</c> … <c>COMPLETED</c>, or <c>FAILED</c> (<c>failureCode</c>), <c>CANCELLED</c>, <c>ERASED</c>.</summary>
public static class SanctionBatchStatuses
{
    /// <summary><c>DRAFT</c></summary>
    public const string Draft = "DRAFT";
    /// <summary><c>UPLOADED</c></summary>
    public const string Uploaded = "UPLOADED";
    /// <summary><c>VALIDATING</c></summary>
    public const string Validating = "VALIDATING";
    /// <summary><c>VALIDATED</c></summary>
    public const string Validated = "VALIDATED";
    /// <summary><c>QUEUED</c></summary>
    public const string Queued = "QUEUED";
    /// <summary><c>RUNNING</c></summary>
    public const string Running = "RUNNING";
    /// <summary><c>REPORTING</c></summary>
    public const string Reporting = "REPORTING";
    /// <summary><c>COMPLETED</c></summary>
    public const string Completed = "COMPLETED";
    /// <summary><c>FAILED</c></summary>
    public const string Failed = "FAILED";
    /// <summary><c>CANCELLED</c></summary>
    public const string Cancelled = "CANCELLED";
    /// <summary><c>ERASED</c></summary>
    public const string Erased = "ERASED";
    /// <summary>Every state, in wire order.</summary>
    public static IReadOnlyList<string> All { get; } = [Draft, Uploaded, Validating, Validated, Queued, Running, Reporting, Completed, Failed, Cancelled, Erased];
}

/// <summary>Bulk screening report formats; <c>pdf</c> takes the language from <c>lang</c>, then Turkish.</summary>
public static class SanctionBatchReportFormats
{
    /// <summary><c>pdf</c></summary>
    public const string Pdf = "pdf";
    /// <summary><c>pdf_tr</c></summary>
    public const string PdfTr = "pdf_tr";
    /// <summary><c>pdf_en</c></summary>
    public const string PdfEn = "pdf_en";
    /// <summary><c>xlsx</c></summary>
    public const string Xlsx = "xlsx";
    /// <summary><c>csv</c></summary>
    public const string Csv = "csv";
    /// <summary>Every format, in wire order.</summary>
    public static IReadOnlyList<string> All { get; } = [Pdf, PdfTr, PdfEn, Xlsx, Csv];
}

/// <summary>Sanction webhook event types. The bulk screening events carry <c>batchId</c>; their event id is <c>&lt;type&gt;:&lt;batchId&gt;</c>.</summary>
public static class SanctionEvents
{
    /// <summary><c>screening.match.detected</c></summary>
    public const string MatchDetected = "screening.match.detected";
    /// <summary><c>screening.false_positive.cleared</c></summary>
    public const string FalsePositiveCleared = "screening.false_positive.cleared";
    /// <summary><c>ongoing_monitoring.alert.created</c></summary>
    public const string MonitoringAlertCreated = "ongoing_monitoring.alert.created";
    /// <summary><c>ongoing_monitoring.clear</c></summary>
    public const string MonitoringClear = "ongoing_monitoring.clear";
    /// <summary><c>sanction.batch_screening.completed</c>: a bulk screening job finished.</summary>
    public const string BatchScreeningCompleted = "sanction.batch_screening.completed";
    /// <summary><c>sanction.batch_screening.failed</c>: a bulk screening job failed (<c>failureCode</c>).</summary>
    public const string BatchScreeningFailed = "sanction.batch_screening.failed";
    /// <summary><c>sanction.batch_screening.erased</c>: a bulk screening job was erased (<c>certificateSha256</c>).</summary>
    public const string BatchScreeningErased = "sanction.batch_screening.erased";
    /// <summary>
    /// <c>sanction.monitoring.jurisdiction_risk_found</c>: a monitored subject's country was added to the FATF call-for-action
    /// list (<c>monitoredEntityId, externalCustomerId, subjectName, fields, country, listCode, listName, listDate,
    /// listVersionId, screeningRequestId, detectedAt, caseId, severity</c>).
    /// </summary>
    public const string MonitoringJurisdictionRiskFound = "sanction.monitoring.jurisdiction_risk_found";
    /// <summary>Every event type, in catalog order.</summary>
    public static IReadOnlyList<string> All { get; } =
        [MatchDetected, FalsePositiveCleared, MonitoringAlertCreated, MonitoringClear, BatchScreeningCompleted, BatchScreeningFailed, BatchScreeningErased,
         MonitoringJurisdictionRiskFound];
}

/// <summary>
/// The single description of every sanction route the SDK calls (<c>/api/v1/sanction/*</c>): method, path template, whether
/// the route is a screening (its answer must be <c>status: "success"</c>), the body fields the gateway forwards to the sanction
/// service and the query parameters it reads. The body is not validated by the gateway and a field outside the service's
/// contract is silently dropped there, so <see cref="SanctionClient"/> refuses it before sending. The table is the Node SDK's
/// <c>SANCTION_ROUTES</c>, row for row, and the shared catalog's group of the same name. Only routes an API key can reach are
/// listed (they need <c>sanction:view_results</c>).
/// </summary>
public static class SanctionRoutes
{
    private const string Base = "/api/v1/sanction";
    private static readonly string[] Page = ["limit", "cursor"];

    /// <summary>Fields of the nested lists, checked element by element, keyed by <c>route.field</c>.</summary>
    public static IReadOnlyDictionary<string, LunixiNestedFields> NestedFields { get; } = new Dictionary<string, LunixiNestedFields>(StringComparer.Ordinal)
    {
        ["screenName.identifiers"] = new("identifiers", ["type", "value"], []),
        ["screenTransaction.parties"] = new("parties", ["name"], ["role", "subjectType", "countryCode", "customerId", "dateOfBirth", "nationalId"]),
        ["screenTransaction.accounts"] = new("accounts", ["accountType", "value"], ["role", "providerCode", "chain"]),
        ["createBatch.headlineGroups"] = new("headlineGroups", ["id", "listIds"], ["labelTr", "labelEn"]),
        ["completeBatchUpload.parts"] = new("parts", ["partNo", "etag"], []),
        ["appendBatchRows.rows"] = new("rows", ["name"],
            ["subjectType", "dateOfBirth", "country", "identifiers", "customerReference", "nationality", "residenceCountry", "registrationCountry"]),
    };

    /// <summary>Value sets checked before sending, keyed by <c>route.field</c>; the sanction service refuses anything else with 400.</summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ValueSets { get; } = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal)
    {
        ["screenName.riskDomains"] = SanctionRiskDomains.All,
        ["screenName.mode"] = SanctionScreenModes.All,
        ["screenName.subjectType"] = SanctionSubjectTypes.All,
        ["screenWallet.mode"] = SanctionWalletScreenModes.All,
        ["registerMonitoring.subjectType"] = SanctionSubjectTypes.All,
        ["registerMonitoring.riskDomainScope"] = SanctionRiskDomains.All,
        ["createBatch.defaultSubjectType"] = SanctionSubjectTypes.All,
        // A row's subject type; the gateway checks it (listed for the catalog).
        ["appendBatchRows.rows.subjectType"] = SanctionSubjectTypes.All,
        ["setBatchColumnMapping.defaultSubjectType"] = SanctionSubjectTypes.All,
    };

    /// <summary>Every route by name, in the Node table's order.</summary>
    public static IReadOnlyDictionary<string, LunixiRoute> All { get; } = Build();

    private static LunixiRoute Screening(string path) => LunixiRoute.Post(Base + path).AsScreening();
    private static LunixiRoute Read(string path) => LunixiRoute.Get(Base + path);
    private static LunixiRoute Write(string path) => LunixiRoute.Post(Base + path).WithActor();

    private static IReadOnlyDictionary<string, LunixiRoute> Build()
    {
        var routes = new OrderedRoutes
        {
            ["screenName"] = Screening("/screening/name").WithRequired("name")
                .WithOptional("subjectType", "country", "dateOfBirth", "identifiers", "riskDomains", "mode", "threshold", "customerReference",
                    "nationality", "residenceCountry", "registrationCountry"),
            ["screenWallet"] = Screening("/screening/wallet").WithRequired("walletAddress").WithOptional("chain", "mode", "customerReference"),
            ["screenWebsite"] = Screening("/screening/website").WithRequired("website").WithOptional("customerReference"),
            ["screenAccount"] = Screening("/screening/account").WithRequired("accountValue", "accountScheme")
                .WithOptional("providerCode", "productChannel", "customerReference"),
            // Neither parties nor accounts: the sanction service holds the transaction as not screenable.
            ["screenTransaction"] = Screening("/screening/transaction")
                .WithOptional("transactionType", "direction", "amount", "currency", "channel", "occurredAt", "parties", "accounts", "metadataJson")
                .WithAnyOf("parties", "accounts"),
            ["screenPublicProcurementBan"] = Screening("/intelligence/public-procurement-ban")
                .WithOptional("entityName", "tckn", "vkn", "entityType", "onlyActive", "limit", "customerReference", "productChannel")
                .WithAnyOf("entityName", "tckn", "vkn"),
            ["screenAdverseMedia"] = Screening("/intelligence/adverse-media")
                .WithOptional("entityName", "entityType", "tckn", "vkn", "countryCode", "limit", "onlyActive", "customerReference", "productChannel"),
            ["evaluateBehavioralAlert"] = Screening("/intelligence/behavioral-alert")
                .WithOptional("subjectReference", "customerReference", "productChannel", "velocityScore", "unusualPattern", "countryRiskLevel", "metadataJson"),
            ["listScreeningHistory"] = Read("/screening/history").WithQuery(Page),

            ["registerMonitoring"] = LunixiRoute.Post(Base + "/monitoring/register").WithRequired("externalCustomerId")
                .WithOptional("subjectType", "profileJson", "frequency", "riskDomainScope"),
            ["listMonitoringAlerts"] = Read("/monitoring/alerts").WithQuery("status", "limit", "cursor", "includeTotal"),
            ["listMonitoredEntities"] = Read("/monitoring/entities").WithQuery("activeOnly", "limit", "cursor", "includeTotal"),
            ["listMonitoringMatches"] = Read("/monitoring/matches").WithQuery("status", "limit", "cursor"),
            ["getDatasetFreshness"] = Read("/monitoring/dataset-freshness"),

            ["searchEntities"] = Read("/intelligence/entity-search").WithQuery("q", "limit"),
            ["getEntityProfile"] = Read("/intelligence/entity-profiles/:entityId").WithQuery("screeningRequestId"),
            ["getEntityGraph"] = Read("/intelligence/entity-graph/:entityId").WithQuery("depth"),
            ["getIndirectExposure"] = Read("/intelligence/indirect-exposure/:entityId").WithQuery("maxDepth", "entityIds"),
            ["getOwnershipAggregation"] = Read("/intelligence/ownership-aggregation/:entityId").WithQuery("depth", "entityIds"),

            ["listBlacklistEntries"] = Read("/blacklist").WithQuery(Page),

            // Bulk screening: writes need sanction:batch_screen and X-Actor-Id (WithActor), reads sanction:batch_view.
            ["listCatalog"] = Read("/lists").WithQuery("riskDomain"),
            ["createBatch"] = Write("/batches").Keyed().WithRequired("name")
                .WithOptional("retentionDays", "defaultSubjectType", "listScope", "headlineGroups"),
            ["createBatchUploadSession"] = Write("/batches/:batchId/upload-session").WithRequired("fileName", "contentType", "bytes", "sha256"),
            ["completeBatchUpload"] = Write("/batches/:batchId/upload-complete").WithRequired("uploadId", "parts"),
            ["appendBatchRows"] = Write("/batches/:batchId/rows").WithRequired("chunkNo", "rows"),
            ["setBatchColumnMapping"] = Write("/batches/:batchId/column-mapping").WithRequired("mapping").WithOptional("defaultSubjectType"),
            ["getBatchValidation"] = Read("/batches/:batchId/validation"),
            ["getBatchEstimate"] = Read("/batches/:batchId/estimate"),
            ["submitBatch"] = Write("/batches/:batchId/submit").WithRequired("confirmEstimate", "estimateAmountMinor"),
            ["cancelBatch"] = Write("/batches/:batchId/cancel").WithOptional("reason"),
            ["listBatches"] = Read("/batches").WithQuery("limit", "cursor", "status"),
            ["getBatch"] = Read("/batches/:batchId"),
            ["listBatchResults"] = Read("/batches/:batchId/results")
                .WithQuery("limit", "cursor", "decision", "tier", "group", "listId", "basis", "customerReference", "status"),
            ["getBatchResultRow"] = Read("/batches/:batchId/results/:rowNo"),
            ["getBatchReportUrl"] = Read("/batches/:batchId/reports/:format").WithQuery("lang"),
            ["eraseBatch"] = LunixiRoute.Delete(Base + "/batches/:batchId").WithActor().WithOptional("reason"),
            ["getBatchErasureCertificate"] = Read("/batches/:batchId/erasure-certificate"),
        };
        return routes.Freeze();
    }
}
