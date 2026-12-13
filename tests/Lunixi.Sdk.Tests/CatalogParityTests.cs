using System.Reflection;
using System.Text.Json;

namespace Lunixi.Sdk.Tests;

/// <summary>
/// Checks the SDK surface against the shared operation catalog of the SDK monorepo (<c>contracts/products/*.json</c>).
/// Every <c>required</c> operation of the products below must exist as a public method; names that differ on purpose come
/// from <c>contracts/sdk-names.json</c> (<c>dotnet</c>, without the <c>Async</c> suffix; null means not offered). The route
/// tables (<c>WALLET_ROUTES</c>, <c>SANCTION_ROUTES</c>, <c>BANK_TRANSFER_ROUTES</c>, <c>SUBSCRIPTION_ROUTES</c>, <c>KYC_ROUTES</c>,
/// <c>IDENTITY_ROUTES</c>, <c>MARKETPLACE_ROUTES</c>), the value lists, the enum groups and the patterns are compared field by field. Outside the monorepo (the published SDK repository) the catalog is absent and the tests have
/// nothing to check.
/// </summary>
public class CatalogParityTests
{
    private static readonly string[] Products =
    [
        "payments", "fraud", "payment-links", "reference", "physical-pos", "wallet", "bank-connect", "sanction", "insurance",
        "subscriptions", "kyc", "identity", "marketplace",
    ];

    [Fact]
    public void EveryRequiredCatalogOperationExists()
    {
        var contracts = FindContracts();
        if (contracts is null) return;
        var names = ReadNames(Path.Combine(contracts, "sdk-names.json"));
        var missing = new List<string>();
        var checkedOperations = 0;
        foreach (var product in Products)
        {
            using var catalog = Catalog(contracts, product);
            foreach (var operation in catalog.RootElement.GetProperty("operations").EnumerateObject())
            {
                if (operation.Value.GetProperty("status").GetString() != "required") continue;
                checkedOperations++;
                if (!Exists(operation.Name, names)) missing.Add(operation.Name);
            }
        }
        Assert.True(checkedOperations > 0, "The catalog lists no required operations.");
        Assert.True(missing.Count == 0, "Missing .NET operations: " + string.Join(", ", missing));
    }

    /// <summary>
    /// Each route table matches the catalog's <c>routes</c> group row for row: the same route names in the same order, and per
    /// route the method, the path, the key rule, the step-up, screening, binary, free-body, optional-body and any-query flags,
    /// and the body / query field lists in order.
    /// </summary>
    [Fact]
    public void RouteTablesMatchTheCatalog()
    {
        var contracts = FindContracts();
        if (contracts is null) return;
        AssertRoutes(contracts, "wallet", "WALLET_ROUTES", WalletRoutes.All);
        AssertRoutes(contracts, "sanction", "SANCTION_ROUTES", SanctionRoutes.All);
        AssertRoutes(contracts, "bank-connect", "BANK_TRANSFER_ROUTES", BankTransferRoutes.All);
        AssertRoutes(contracts, "subscriptions", "SUBSCRIPTION_ROUTES", SubscriptionRoutes.All);
        AssertRoutes(contracts, "kyc", "KYC_ROUTES", KycRoutes.All);
        AssertRoutes(contracts, "identity", "IDENTITY_ROUTES", IdentityRoutes.All);
        AssertRoutes(contracts, "marketplace", "MARKETPLACE_ROUTES", MarketplaceRoutes.All);
    }

    [Fact]
    public void ValueListsMatchTheCatalog()
    {
        var contracts = FindContracts();
        if (contracts is null) return;
        var expected = new Dictionary<string, Dictionary<string, IReadOnlyList<string>>>
        {
            ["wallet"] = new()
            {
                ["WALLET_AMOUNT_FIELDS"] = WalletRoutes.AmountFields,
                ["WalletAccountType.ALL"] = WalletAccountTypes.All,
                ["WalletEndUserStatus.ALL"] = WalletEndUserStatuses.All,
                ["WalletKycLevel.ALL"] = WalletKycLevels.All,
                ["WalletOtpChannel.ALL"] = WalletOtpChannels.All,
                ["WalletQrType.ALL"] = WalletQrTypes.All,
                ["WalletQrImageFormat.ALL"] = WalletQrImageFormats.All,
                ["WalletBulkTargetType.ALL"] = WalletBulkTargetTypes.All,
                ["WalletCorporateAccountStatus.ALL"] = WalletCorporateAccountStatuses.All,
                ["WalletFeeOperationType.ALL"] = WalletFeeOperationTypes.All,
                ["WalletOperationType.ALL"] = WalletOperationTypes.All,
                ["WalletFeeResultKind.ALL"] = WalletFeeResultKinds.All,
                ["WalletFeeReason.ALL"] = WalletFeeReasons.All,
                ["WalletFeeRail.ALL"] = WalletFeeRails.All,
                ["WalletFeeRecipientType.ALL"] = WalletFeeRecipientTypes.All,
                ["WalletFeeSpendRegion.ALL"] = WalletFeeSpendRegions.All,
                ["WalletFeeCardEntryMode.ALL"] = WalletFeeCardEntryModes.All,
                ["WalletFeeClamp.ALL"] = WalletFeeClamps.All,
                ["WalletFeeAllowanceUnit.ALL"] = WalletFeeAllowanceUnits.All,
                ["WalletFeeAllowancePeriod.ALL"] = WalletFeeAllowancePeriods.All,
                ["WalletInitiationChannel.ALL"] = WalletInitiationChannels.All,
                ["WalletCardFeeStatus.ALL"] = WalletCardFeeStatuses.All,
                ["WALLET_BULK_INSUFFICIENT_FUNDS_DETAIL_FIELDS"] = WalletFeeErrorCodes.BulkInsufficientFundsDetailFields,
            },
            ["bank-connect"] = new()
            {
                ["BANK_CONNECT_EVENT_TYPES"] = BankConnectEvents.All,
                ["BANK_TRANSFER_EVENT_TYPES"] = BankTransferEvents.All,
                ["BankConnectionStatus.ALL"] = BankConnectionStatuses.All,
                ["BankAccountStatus.ALL"] = BankAccountStatuses.All,
                ["BankTransactionDirection.ALL"] = BankTransactionDirections.All,
                ["BankTransactionType.ALL"] = BankTransactionTypes.All,
                ["BankAvailability.ALL"] = BankAvailabilities.All,
                ["BankCapability.ALL"] = BankCapabilities.All,
                ["BankSyncStatus.ALL"] = BankSyncStatuses.All,
                ["BankTransferStatus.ALL"] = BankTransferStatuses.All,
                ["BankTransferRail.ALL"] = BankTransferRails.All,
                ["BankTransferInitiatedVia.ALL"] = BankTransferInitiatedVia.All,
                ["BankFxOrderStatus.ALL"] = BankFxOrderStatuses.All,
                ["BankFxRequestedSide.ALL"] = BankFxRequestedSides.All,
                ["BankTransferArrival.ALL"] = BankTransferArrivals.All,
                ["BankFastStatus.ALL"] = BankFastStatuses.All,
                ["BankTransferPreviewNote.ALL"] = BankTransferPreviewNotes.All,
                ["BANK_TRANSFER_RECEIVER_FIELDS"] = BankTransferRoutes.ReceiverFields,
                ["BankTransferRoutes.RECEIVER_FIELDS"] = BankTransferRoutes.ReceiverFields,
                ["BankPosTransactionType.ALL"] = BankPosTransactionTypes.All,
                ["BankPosRecordStatus.ALL"] = BankPosRecordStatuses.All,
                ["BankPosEvents.ALL"] = BankPosEvents.All,
                ["BANK_POS_EVENT_TYPES"] = BankPosEvents.All,
                ["BankProviderKind.ALL"] = BankProviderKinds.All,
                ["BankOnboardingMode.ALL"] = BankOnboardingModes.All,
                ["BankCapabilityStatus.ALL"] = BankCapabilityStatuses.All,
                ["BankCapabilityStatusReason.ALL"] = BankCapabilityStatusReasons.All,
                ["BankConnectionEvents.ALL"] = BankConnectionEvents.All,
                ["BANK_CONNECTION_EVENT_TYPES"] = BankConnectionEvents.All,
            },
            ["sanction"] = new()
            {
                ["RiskDomain.ALL"] = SanctionRiskDomains.All,
                ["ScreenMode.ALL"] = SanctionScreenModes.All,
                ["WalletScreenMode.ALL"] = SanctionWalletScreenModes.All,
                ["SubjectType.ALL"] = SanctionSubjectTypes.All,
                ["CoverageStatus.ALL"] = SanctionCoverageStatuses.All,
                ["HitType.ALL"] = SanctionHitTypes.All,
            },
            ["insurance"] = new()
            {
                ["INSURANCE_QUOTE_FIELDS"] = InsuranceFields.Quote,
                ["INSURANCE_LEAD_FIELDS"] = InsuranceFields.Lead,
                ["INSURANCE_PRODUCT_SEARCH_FIELDS"] = InsuranceFields.ProductSearch,
                ["INSURANCE_ORDER_FIELDS"] = InsuranceFields.Order,
                ["INSURANCE_CONSENT_FIELDS"] = InsuranceFields.Consent,
                ["INSURANCE_EXTERNAL_PAYMENT_FIELDS"] = InsuranceFields.ExternalPayment,
                ["INSURANCE_EXTERNAL_REFUND_FIELDS"] = InsuranceFields.ExternalRefund,
                ["INSURANCE_EVENT_TYPES"] = InsuranceEvents.All,
                ["InsuranceEvents.ORDER_EVENTS"] = InsuranceEvents.OrderEvents,
                ["InsuranceEvents.LEAD_EVENTS"] = InsuranceEvents.LeadEvents,
                ["InsurancePremiumCollectedBy.ALL"] = InsurancePremiumCollectedBy.All,
                ["InsuranceQuoteStatus.ALL"] = InsuranceQuoteStatuses.All,
                ["InsuranceOrderStatus.ALL"] = InsuranceOrderStatuses.All,
                ["InsuranceCollectionStatus.ALL"] = InsuranceCollectionStatuses.All,
                ["InsurancePolicyStatus.ALL"] = InsurancePolicyStatuses.All,
                ["InsuranceRefundStatus.ALL"] = InsuranceRefundStatuses.All,
                ["InsuranceDocumentStatus.ALL"] = InsuranceDocumentStatuses.All,
                ["InsurancePaymentMode.ALL"] = InsurancePaymentModes.All,
                ["InsuranceOrderSurface.ALL"] = InsuranceOrderSurfaces.All,
                ["InsuranceLeadStatus.ALL"] = InsuranceLeadStatuses.All,
                ["InsuranceReferenceKind.ALL"] = InsuranceReferenceKinds.All,
            },
            ["subscriptions"] = new()
            {
                ["CollectionMethod.ALL"] = SubscriptionCollectionMethods.All,
                ["SUBSCRIPTION_ACTIVE_STATES"] = SubscriptionStatuses.ActiveStates,
                ["SUBSCRIPTION_TERMINAL_STATES"] = SubscriptionStatuses.TerminalStates,
                ["SubscriptionStatus.ACTIVE_STATES"] = SubscriptionStatuses.ActiveStates,
                ["SubscriptionStatus.TERMINAL_STATES"] = SubscriptionStatuses.TerminalStates,
                ["SUBSCRIPTION_BILLING_RULE_FIELDS"] = SubscriptionRoutes.BillingRuleFields,
                ["SUBSCRIPTION_EVENT_TYPES"] = SubscriptionEvents.All,
                ["SUBSCRIPTION_ROUTING_FIELDS"] = SubscriptionRoutes.RoutingFields,
                ["SUBSCRIPTION_ROUTING_BLOCK_FIELDS"] = SubscriptionRoutes.RoutingBlockFields,
                ["SUBSCRIPTION_ROUTING_PIN_BLOCKED_FIELDS"] = SubscriptionRoutes.RoutingPinBlockedFields,
                ["SubscriptionRouting.FIELDS"] = SubscriptionRoutes.RoutingFields,
                ["SubscriptionRouting.BLOCK_FIELDS"] = SubscriptionRoutes.RoutingBlockFields,
                ["SubscriptionRoutingPinBlocked.FIELDS"] = SubscriptionRoutes.RoutingPinBlockedFields,
            },
            ["kyc"] = new()
            {
                ["AchievedAssurance.DOMAINS"] = KycAssuranceDomains.All,
                ["EvidencePurpose.ALL"] = KycEvidencePurposes.All,
                ["KYC_EVENT_TYPES"] = KycEvents.All,
                ["KYC_SESSION_TERMINAL_STATES"] = KycSessionStatuses.TerminalStates,
                ["SessionStatus.TERMINAL_STATES"] = KycSessionStatuses.TerminalStates,
                ["SessionType.ALL"] = KycSessionTypes.All,
            },
            ["identity"] = new()
            {
                ["IDENTITY_ANALYZE_FIELDS"] = IdentityRoutes.AnalyzeFields,
                ["IDENTITY_AGENT_VERIFY_FIELDS"] = IdentityRoutes.AgentVerifyFields,
                ["IDENTITY_AGENT_MANDATE_CREATE_FIELDS"] = IdentityRoutes.AgentMandateCreateFields,
                ["IDENTITY_AGENT_SURFACES"] = IdentityAgentValues.Surfaces,
                ["IDENTITY_AGENT_PRODUCT_CONTEXTS"] = IdentityAgentValues.ProductContexts,
                ["IDENTITY_AGENT_CLASSIFICATIONS"] = IdentityAgentValues.Classifications,
                ["IDENTITY_AGENT_MANDATE_EVIDENCE_STATUSES"] = IdentityAgentValues.MandateEvidenceStatuses,
                ["IDENTITY_AGENT_MANDATE_STATUSES"] = IdentityAgentValues.MandateStatuses,
                ["IDENTITY_AGENT_MANDATE_REASON_CODES"] = IdentityAgentValues.MandateReasonCodes,
                ["IDENTITY_AGENT_CONSUMPTION_SKIP_REASONS"] = IdentityAgentValues.ConsumptionSkipReasons,
                ["IDENTITY_AGENT_ACTION_FAMILIES"] = IdentityAgentValues.ActionFamilies,
                ["IDENTITY_AGENT_ACTIONS"] = IdentityAgentValues.Actions,
                ["IDENTITY_AGENT_ACTION_NATURES"] = IdentityAgentValues.ActionNatures,
                ["IDENTITY_AGENT_ACTION_LIMIT_FORMS"] = IdentityAgentValues.ActionLimitForms,
                ["IDENTITY_AGENT_ACTION_RISKS"] = IdentityAgentValues.ActionRisks,
                ["IDENTITY_AGENT_RESERVATION_OUTCOMES"] = IdentityAgentValues.ReservationOutcomes,
                ["IDENTITY_AGENT_RESERVATION_STATUSES"] = IdentityAgentValues.ReservationStatuses,
                ["IDENTITY_AGENT_VERIFY_CONTEXT_FIELDS"] = IdentityRoutes.AgentVerifyContextFields,
                ["IDENTITY_AGENT_RESERVATION_COMMIT_FIELDS"] = IdentityRoutes.AgentReservationCommitFields,
                ["IDENTITY_AGENT_RESERVATION_RELEASE_FIELDS"] = IdentityRoutes.AgentReservationReleaseFields,
                ["IDENTITY_AGENT_RESERVATION_CONFIRM_FIELDS"] = IdentityRoutes.AgentReservationConfirmFields,
                ["IDENTITY_AGENT_RESERVATION_CHALLENGE_FIELDS"] = IdentityRoutes.AgentReservationChallengeFields,
                ["IDENTITY_AGENT_MANDATE_INTEGRITY_FIELDS"] = IdentityRoutes.AgentMandateIntegrityFields,
                ["IDENTITY_AGENT_MANDATE_ACTION_FIELDS"] = IdentityRoutes.AgentMandateActionFields,
                ["IDENTITY_AGENT_CONFIRMATION_CONTEXT_FIELDS"] = IdentityRoutes.AgentConfirmationContextFields,
                ["IDENTITY_AGENT_CONFIRMATION_STATEMENT_FIELDS"] = IdentityRoutes.AgentConfirmationStatementFields,
                ["IDENTITY_AGENT_CONFIRMATION_FIELDS"] = IdentityRoutes.AgentConfirmationFields,
                ["IDENTITY_AGENT_CONFIRMATION_KEY_REGISTER_FIELDS"] = IdentityRoutes.AgentConfirmationKeyRegisterFields,
                ["IDENTITY_AGENT_CONFIRMATION_KEY_PUBLIC_KEY_FIELDS"] = IdentityRoutes.AgentConfirmationKeyPublicKeyFields,
                ["IDENTITY_AGENT_HTTP_SIGNATURE_FIELDS"] = IdentityRoutes.AgentHttpSignatureFields,
                ["IDENTITY_AGENT_RECOMMENDATION_DECISIONS"] = IdentityAgentValues.RecommendationDecisions,
                ["IDENTITY_AGENT_POLICY_PRESETS"] = IdentityAgentValues.PolicyPresets,
                ["IDENTITY_AGENT_RECOMMENDATION_REASON_CODES"] = IdentityAgentValues.RecommendationReasonCodes,
                ["IDENTITY_AGENT_SESSION_OPEN_FIELDS"] = IdentityRoutes.AgentSessionOpenFields,
                ["IDENTITY_AGENT_SESSION_OPEN_CONTEXT_FIELDS"] = IdentityRoutes.AgentSessionOpenContextFields,
                ["IDENTITY_AGENT_SESSION_INTROSPECT_FIELDS"] = IdentityRoutes.AgentSessionIntrospectFields,
                ["IDENTITY_AGENT_SESSION_REFRESH_FIELDS"] = IdentityRoutes.AgentSessionRefreshFields,
                ["IDENTITY_AGENT_SESSION_END_FIELDS"] = IdentityRoutes.AgentSessionEndFields,
                ["IDENTITY_AGENT_SESSION_STATUSES"] = IdentityAgentValues.SessionStatuses,
                ["IDENTITY_AGENT_SESSION_LOOKUP_STATUSES"] = IdentityAgentValues.SessionLookupStatuses,
                ["IDENTITY_AGENT_SESSION_END_REASONS"] = IdentityAgentValues.SessionEndReasons,
                ["IDENTITY_AGENT_SESSION_REQUESTED_END_REASONS"] = IdentityAgentValues.SessionRequestedEndReasons,
                ["IDENTITY_AGENT_SESSION_BINDINGS"] = IdentityAgentValues.SessionBindings,
                ["IDENTITY_AGENT_CONFIRMATION_REASON_CODES"] = IdentityAgentValues.ConfirmationReasonCodes,
                ["IDENTITY_AGENT_CONFIRMATION_ALGORITHMS"] = IdentityAgentValues.ConfirmationAlgorithms,
                ["IDENTITY_AGENT_CONFIRMATION_KEY_STATUSES"] = IdentityAgentValues.ConfirmationKeyStatuses,
                ["IDENTITY_AGENT_CONTENT_DIGEST_ALGORITHMS"] = IdentityAgentValues.ContentDigestAlgorithms,
                ["IDENTITY_AGENT_CONTENT_DIGEST_REASON_CODES"] = IdentityAgentValues.ContentDigestReasonCodes,
                ["IDENTITY_AGENT_VERIFY_INCLUDE_VALUES"] = IdentityAgentValues.VerifyIncludeValues,
                ["IDENTITY_AGENT_TRUST_PUBLISHER_STATES"] = IdentityAgentValues.TrustPublisherStates,
                ["IDENTITY_AGENT_REVOKE_ALL_FIELDS"] = IdentityRoutes.AgentRevokeAllFields,
                ["IDENTITY_AGENT_MANDATE_SEARCH_FIELDS"] = IdentityRoutes.AgentMandateSearchFields,
                ["IDENTITY_AGENT_REVOKE_ALL_SELECTORS"] = IdentityAgentValues.RevokeAllSelectors,
                ["IDENTITY_AGENT_MANDATE_DELEGATION_FIELDS"] = IdentityRoutes.AgentMandateDelegationFields,
                ["IDENTITY_AGENT_DELEGATION_CREATE_FIELDS"] = IdentityRoutes.AgentDelegationCreateFields,
                ["IDENTITY_AGENT_DELEGATION_REFUSAL_REASONS"] = IdentityAgentValues.DelegationRefusalReasons,
                ["IDENTITY_AGENT_EMERGENCY_STOP_FIELDS"] = IdentityRoutes.AgentEmergencyStopFields,
                ["IDENTITY_AGENT_ENDPOINT_DOMAIN_FIELDS"] = IdentityRoutes.AgentEndpointDomainFields,
                ["IDENTITY_AGENT_ENDPOINT_DOMAIN_REJECTIONS"] = IdentityAgentValues.EndpointDomainRejections,
                ["IDENTITY_AGENT_PUBLISHER_DIRECTORY_STATUSES"] = IdentityAgentValues.PublisherDirectoryStatuses,
                ["IDENTITY_AGENT_RESERVATION_RELEASE_REASONS"] = IdentityAgentValues.ReservationReleaseReasons,
                ["IDENTITY_AGENT_TRUST_FIELDS"] = IdentityRoutes.AgentTrustFields,
                ["IDENTITY_AGENT_TRUST_SESSION_STATUSES"] = IdentityAgentValues.TrustSessionStatuses,
                ["IDENTITY_AGENT_HISTORY_FIELDS"] = IdentityRoutes.AgentHistoryFields,
                ["IDENTITY_AGENT_ISSUER_HISTORY_FIELDS"] = IdentityRoutes.AgentIssuerHistoryFields,
                ["IDENTITY_AGENT_MANDATE_LIMITS_FIELDS"] = IdentityRoutes.AgentMandateLimitsFields,
                ["IDENTITY_AGENT_MANDATE_CHAIN_LINK_FIELDS"] = IdentityRoutes.AgentMandateChainLinkFields,
                ["IDENTITY_AGENT_REVOKE_ALL_RESULT_FIELDS"] = IdentityRoutes.AgentRevokeAllResultFields,
                ["IDENTITY_AGENT_PUBLISHER_DIRECTORY_ENTRY_FIELDS"] = IdentityRoutes.AgentPublisherDirectoryEntryFields,
            },
            ["fraud"] = new()
            {
                ["FRAUD_EVENT_TYPES"] = FraudEvents.All,
                ["UK_CLAIM_FIELDS"] = FraudUkClaimValues.Fields,
                ["UK_CLAIM_PAYMENT_FIELDS"] = FraudUkClaimValues.PaymentFields,
                ["UK_CLAIM_ROLES"] = FraudUkClaimValues.Roles,
                ["UK_CLAIM_PAYER_TYPES"] = FraudUkClaimValues.PayerTypes,
                ["UK_CLAIM_REPORTED_BY"] = FraudUkClaimValues.ReportedBy,
                ["UK_CLAIM_SCAM_TYPES"] = FraudUkClaimValues.ScamTypes,
                ["UK_CLAIM_SCHEMES"] = FraudUkClaimValues.Schemes,
                ["UK_CLAIM_DEADLINE_KINDS"] = FraudUkClaimValues.DeadlineKinds,
                ["NAMED_LIST_VALUE_KINDS"] = FraudNamedListValues.ValueKinds,
                ["NAMED_LIST_PERSONAL_DATA_KINDS"] = FraudNamedListValues.PersonalDataKinds,
                ["NAMED_LIST_ITEM_VERDICTS"] = FraudNamedListValues.ItemVerdicts,
                ["NAMED_LIST_ITEM_REASONS"] = FraudNamedListValues.ItemReasons,
                ["NAMED_LIST_SCOPES"] = FraudNamedListValues.Scopes,
                ["NAMED_LIST_STATUSES"] = FraudNamedListValues.Statuses,
                ["NAMED_LIST_CREATE_FIELDS"] = FraudNamedListValues.CreateFields,
                ["NAMED_LIST_UPDATE_FIELDS"] = FraudNamedListValues.UpdateFields,
                ["NAMED_LIST_ITEM_FIELDS"] = FraudNamedListValues.ItemFields,
                ["NAMED_LIST_REMOVE_FIELDS"] = FraudNamedListValues.RemoveFields,
                ["HISTORY_IMPORT_KINDS"] = FraudHistoryImportValues.Kinds,
                ["HISTORY_IMPORT_STATUSES"] = FraudHistoryImportValues.Statuses,
                ["HISTORY_IMPORT_LABEL_OUTCOMES"] = FraudHistoryImportValues.LabelOutcomes,
                ["HISTORY_IMPORT_LIST_TYPES"] = FraudHistoryImportValues.ListTypes,
                ["HISTORY_IMPORT_CREATE_FIELDS"] = FraudHistoryImportValues.CreateFields,
                ["HISTORY_IMPORT_LABEL_FIELDS"] = FraudHistoryImportValues.LabelFields,
                ["HISTORY_IMPORT_LIST_ENTRY_FIELDS"] = FraudHistoryImportValues.ListEntryFields,
                ["HISTORY_IMPORT_CUSTOMER_PROFILE_FIELDS"] = FraudHistoryImportValues.CustomerProfileFields,
                ["FRAUD_DECISION_WARNING_CODES"] = FraudDecisionWarningValues.Codes,
                ["FRAUD_DECISION_WARNING_AFFECTS"] = FraudDecisionWarningValues.Affects,
            },
            ["payments"] = new()
            {
                ["ORDER_DETAILS_REQUIRED_FIELDS"] = OrderDetails.RequiredFields,
                ["BUYER_REQUIRED_FIELDS"] = OrderDetails.BuyerRequiredFields,
                ["CHECKOUT_INTENT_BUYER_OPTIONAL_FIELDS"] = OrderDetails.CheckoutIntentBuyerOptionalFields,
                ["ADDRESS_REQUIRED_FIELDS"] = OrderDetails.AddressRequiredFields,
                ["BASKET_ITEM_REQUIRED_FIELDS"] = OrderDetails.BasketItemRequiredFields,
                ["SPLIT_PAYMENT_FIELDS"] = SplitPaymentFields.Payment,
            },
            ["marketplace"] = new()
            {
                ["MARKETPLACE_CHARGE_REQUIRED_FIELDS"] = MarketplaceRoutes.ChargeRequiredFields,
                ["MARKETPLACE_SELLER_FIELDS"] = MarketplaceRoutes.SellerFields,
            },
        };
        foreach (var (route, filters) in BankConnectFilters.All) expected["bank-connect"]["BANK_CONNECT_FILTERS." + route] = filters;
        foreach (var (route, filters) in BankPosFilters.All) expected["bank-connect"]["BANK_POS_FILTERS." + route] = filters;
        foreach (var (field, values) in SanctionRoutes.ValueSets) expected["sanction"]["SANCTION_VALUE_SETS." + field] = values;
        foreach (var (route, filters) in InsuranceFields.Filters) expected["insurance"]["INSURANCE_FILTERS." + route] = filters;

        var compared = 0;
        foreach (var (product, lists) in expected)
        {
            using var catalog = Catalog(contracts, product);
            var groups = catalog.RootElement.GetProperty("groups");
            foreach (var (name, values) in lists)
            {
                if (!groups.TryGetProperty(name, out var group)) continue;
                Assert.Equal(Strings(group.GetProperty("values")), values);
                compared++;
            }
        }
        Assert.True(compared > 0, "No catalog list was compared.");
    }

    /// <summary>The value constants (Node's frozen enums, the catalog's <c>enum</c> groups) carry the same values in the same order.</summary>
    [Fact]
    public void EnumGroupsMatchTheCatalog()
    {
        var contracts = FindContracts();
        if (contracts is null) return;
        var expected = new Dictionary<string, Dictionary<string, IReadOnlyList<string>>>
        {
            ["subscriptions"] = new()
            {
                ["SubscriptionStatus"] = SubscriptionStatuses.All,
                ["SubscriptionInvoiceStatus"] = SubscriptionInvoiceStatuses.All,
                ["SubscriptionCollectionMethod"] = SubscriptionCollectionMethods.All,
                ["SubscriptionBillingFrequency"] = SubscriptionBillingFrequencies.All,
                ["SubscriptionCardVerificationMode"] = SubscriptionCardVerificationModes.All,
                ["SubscriptionPlanChangeBehavior"] = SubscriptionPlanChangeBehaviors.All,
                ["SubscriptionPortalSdkMode"] = SubscriptionPortalSdkModes.All,
                ["SubscriptionEvents"] = SubscriptionEvents.All,
                ["SubscriptionCustomerErrorCode"] = [SubscriptionCustomerErrorCodes.FieldRequired, SubscriptionCustomerErrorCodes.FieldInvalid],
            },
            ["kyc"] = new()
            {
                ["KycSessionType"] = KycSessionTypes.All,
                ["KycSessionStatus"] = KycSessionStatuses.All,
                ["KycEvidencePurpose"] = KycEvidencePurposes.All,
                ["KycAssuranceLevel"] = KycAssuranceLevels.All,
                ["KycAssuranceDomain"] = KycAssuranceDomains.All,
                ["KycEvents"] = KycEvents.All,
            },
            ["payments"] = new()
            {
                ["OrderFieldErrorCode"] = [OrderFieldErrorCodes.FieldRequired, OrderFieldErrorCodes.FieldInvalid],
                ["OrderFieldReason"] =
                [
                    OrderFieldReasons.Required, OrderFieldReasons.RequiredWhenPhysical, OrderFieldReasons.InvalidType,
                    OrderFieldReasons.InvalidFormat, OrderFieldReasons.TooLong, OrderFieldReasons.TooFewItems,
                ],
            },
            ["payment-links"] = new() { ["BuyerFieldRequirement"] = BuyerFieldRequirements.All },
            ["bank-connect"] = new()
            {
                ["BankCapability"] = BankCapabilities.All,
                ["BankTransferArrival"] = BankTransferArrivals.All,
                ["BankFastStatus"] = BankFastStatuses.All,
                ["BankTransferPreviewNote"] = BankTransferPreviewNotes.All,
                ["BankPosTransactionType"] = BankPosTransactionTypes.All,
                ["BankPosChannel"] = BankPosChannels.All,
                ["BankPosTransactionSource"] = BankPosTransactionSources.All,
                ["BankPosRecordStatus"] = BankPosRecordStatuses.All,
                ["BankPosDayStatus"] = BankPosDayStatuses.All,
                ["BankProviderKind"] = BankProviderKinds.All,
                ["BankOnboardingMode"] = BankOnboardingModes.All,
                ["BankCapabilityStatus"] = BankCapabilityStatuses.All,
                ["BankCapabilityStatusReason"] = BankCapabilityStatusReasons.All,
            },
            ["fraud"] = new() { ["FraudEvents"] = FraudEvents.All },
            ["identity"] = new() { ["IdentityAgentErrorCode"] = IdentityAgentErrorCodes.All },
            ["marketplace"] = new()
            {
                ["MarketplaceDealerStatus"] = MarketplaceDealerStatuses.All,
                ["MarketplaceDealerType"] = MarketplaceDealerTypes.All,
                ["MarketplaceMultiSellerPolicy"] = MarketplaceSellerPolicies.All,
            },
        };
        var compared = 0;
        foreach (var (product, enums) in expected)
        {
            using var catalog = Catalog(contracts, product);
            var groups = catalog.RootElement.GetProperty("groups");
            foreach (var (name, values) in enums)
            {
                if (!groups.TryGetProperty(name, out var group)) continue;
                Assert.Equal("enum", group.GetProperty("kind").GetString());
                Assert.Equal(group.GetProperty("values").EnumerateObject().Select(entry => entry.Value.GetString()!).ToArray(), values);
                compared++;
            }
        }
        Assert.True(compared > 0, "No catalog enum was compared.");
    }

    [Fact]
    public void PatternsAndSubscriptionsMatchTheCatalog()
    {
        var contracts = FindContracts();
        if (contracts is null) return;
        var expected = new Dictionary<string, Dictionary<string, (string Key, string Value)>>
        {
            ["wallet"] = new() { ["AMOUNT_PATTERN"] = ("$pattern", WalletRoutes.AmountPattern) },
            ["fraud"] = new() { ["HISTORY_IMPORT_TIMESTAMP_PATTERN"] = ("$pattern", FraudHistoryImportValues.TimestampPattern) },
            ["bank-connect"] = new()
            {
                ["BANK_TRANSFER_IDEMPOTENCY_KEY_PATTERN"] = ("$pattern", BankTransferRoutes.IdempotencyKeyPattern),
                ["BANK_TRANSFER_PAYMENT_PURPOSE_PATTERN"] = ("$pattern", BankTransferRoutes.PaymentPurposePattern),
                ["BankConnectEvents"] = ("ALL_EVENTS", BankConnectEvents.AllEvents),
                ["BankTransferEvents"] = ("ALL_EVENTS", BankTransferEvents.AllEvents),
                ["BankPosEvents"] = ("ALL_EVENTS", BankPosEvents.AllEvents),
                ["BankConnectionEvents"] = ("ALL_EVENTS", BankConnectionEvents.AllEvents),
                ["BANK_POS_CARD_BRAND_PATTERN"] = ("$pattern", BankPosFilters.CardBrandPattern),
            },
            ["insurance"] = new()
            {
                ["INSURANCE_IDEMPOTENCY_KEY_PATTERN"] = ("$pattern", InsuranceFields.IdempotencyKeyPattern),
                ["InsuranceEvents"] = ("ALL_EVENTS", InsuranceEvents.AllEvents),
            },
            ["subscriptions"] = new() { ["PortalLink"] = ("DEFAULT_HOSTED_BASE", SubscriptionPortalLinks.HostedBase) },
            ["marketplace"] = new() { ["DealerOnboardingLink"] = ("DEFAULT_HOSTED_BASE", MarketplaceDealerOnboarding.HostedBase) },
        };
        var compared = 0;
        foreach (var (product, values) in expected)
        {
            using var catalog = Catalog(contracts, product);
            var groups = catalog.RootElement.GetProperty("groups");
            foreach (var (name, (key, value)) in values)
            {
                if (!groups.TryGetProperty(name, out var group) || !group.GetProperty("values").TryGetProperty(key, out var catalogValue)) continue;
                Assert.Equal(catalogValue.GetString(), value);
                compared++;
            }
        }
        Assert.True(compared > 0, "No catalog pattern was compared.");
    }

    private static void AssertRoutes(string contracts, string product, string groupName, IReadOnlyDictionary<string, LunixiRoute> table)
    {
        using var catalog = Catalog(contracts, product);
        if (!catalog.RootElement.GetProperty("groups").TryGetProperty(groupName, out var group)) return;
        Assert.Equal("routes", group.GetProperty("kind").GetString());
        var rows = group.GetProperty("values").EnumerateObject().ToArray();
        Assert.Equal(rows.Select(row => row.Name).ToArray(), table.Keys.ToArray());
        foreach (var row in rows)
        {
            var route = table[row.Name];
            var label = groupName + "." + row.Name;
            Assert.True(row.Value.GetProperty("method").GetString() == route.Method, label + " method");
            Assert.True(row.Value.GetProperty("path").GetString() == route.Path, label + " path");
            Assert.True(KeyRule(row.Value) == route.IdempotencyKeyRule, label + " idempotencyKey");
            Assert.True(Flag(row.Value, "stepUp") == route.StepUp, label + " stepUp");
            Assert.True(Flag(row.Value, "screening") == route.Screening, label + " screening");
            Assert.True(Flag(row.Value, "binary") == route.Binary, label + " binary");
            Assert.True(Flag(row.Value, "free") == route.Free, label + " free");
            Assert.True(Flag(row.Value, "optionalBody") == route.OptionalBody, label + " optionalBody");
            Assert.True(Flag(row.Value, "anyQuery") == route.AnyQuery, label + " anyQuery");
            Assert.True(List(row.Value, "required").SequenceEqual(route.Required), label + " required");
            Assert.True(List(row.Value, "optional").SequenceEqual(route.Optional), label + " optional");
            Assert.True(List(row.Value, "anyOf").SequenceEqual(route.AnyOf), label + " anyOf");
            Assert.True(List(row.Value, "query").SequenceEqual(route.Query), label + " query");
        }
    }

    private static bool Flag(JsonElement row, string name) => row.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    /// <summary>The key rule of a catalog row: a string (<c>required</c> / <c>optional</c> / <c>none</c>) or the older boolean.</summary>
    private static string KeyRule(JsonElement row)
    {
        if (!row.TryGetProperty("idempotencyKey", out var value)) return LunixiRoute.KeyNone;
        if (value.ValueKind == JsonValueKind.String) return value.GetString()!;
        if (value.ValueKind == JsonValueKind.True) return LunixiRoute.KeyRequired;
        // Node: idempotencyKey false + idempotencyKeyOptional true = the key is accepted, not required.
        return Flag(row, "idempotencyKeyOptional") ? LunixiRoute.KeyOptional : LunixiRoute.KeyNone;
    }

    private static string[] List(JsonElement row, string name) => row.TryGetProperty(name, out var value) ? Strings(value) : [];

    private static string[] Strings(JsonElement list) => list.EnumerateArray().Select(entry => entry.GetString()!).ToArray();

    private static JsonDocument Catalog(string contracts, string product)
        => JsonDocument.Parse(File.ReadAllText(Path.Combine(contracts, "products", product + ".json")));

    /// <summary>
    /// <c>product.sub.leaf</c>: the product is a <see cref="LunixiClient"/> property, each sub-segment a property of the
    /// previous client and the leaf a public instance method (with or without <c>Async</c>). A renamed operation is looked
    /// up by its <c>sdk-names.json</c> name on the product client.
    /// </summary>
    private static bool Exists(string operation, IReadOnlyDictionary<string, string?> names)
    {
        var segments = operation.Split('.');
        var type = PropertyType(typeof(LunixiClient), segments[0]);
        if (type is null) return false;
        if (names.TryGetValue(operation, out var renamed))
            return renamed is null || HasMethod(type, renamed);
        foreach (var segment in segments[1..^1])
        {
            type = PropertyType(type, segment);
            if (type is null) return false;
        }
        return HasMethod(type, Pascal(segments[^1]));
    }

    private static Type? PropertyType(Type owner, string segment)
        => owner.GetProperty(Pascal(segment), BindingFlags.Public | BindingFlags.Instance)?.PropertyType;

    private static bool HasMethod(Type type, string name)
        => type.GetMethods(BindingFlags.Public | BindingFlags.Instance).Any(m => m.Name == name || m.Name == name + "Async");

    private static string Pascal(string name) => char.ToUpperInvariant(name[0]) + name[1..];

    private static Dictionary<string, string?> ReadNames(string path)
    {
        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        if (!File.Exists(path)) return names;
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        if (!document.RootElement.TryGetProperty("dotnet", out var dotnet)) return names;
        foreach (var entry in dotnet.EnumerateObject())
            names[entry.Name] = entry.Value.ValueKind == JsonValueKind.Null ? null : entry.Value.GetString();
        return names;
    }

    /// <summary>The monorepo's <c>contracts</c> folder above the test output, or null when this is not the monorepo.</summary>
    private static string? FindContracts()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var contracts = Path.Combine(directory.FullName, "contracts");
            if (Products.All(product => File.Exists(Path.Combine(contracts, "products", product + ".json")))) return contracts;
        }
        return null;
    }
}
