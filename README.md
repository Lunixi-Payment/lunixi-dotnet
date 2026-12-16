<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset=".github/assets/lunixi-logo-dark.svg">
    <img src=".github/assets/lunixi-logo.svg" alt="Lunixi" width="240">
  </picture>
</p>

# Lunixi .NET SDK

**Version 1.0.1 uses canonical minor-unit strings for money.** This is a breaking change from 0.x; update request and response handling together. See [migration](MIGRATION-1.0.md).

Historical release record: **[Lunixi.Sdk 0.1.1 is published on NuGet](https://www.nuget.org/packages/Lunixi.Sdk/0.1.1)**. The downloaded public package, source commit and NuGet catalog SHA-512 were verified on 31 October 2026.

Version 1.0.1 includes a concrete merchant-site presentation example. **Embedded checkout is the default**: load only the official Lunixi bundle and mount the existing form; methods and multi-card choices stay in the Lunixi panel. Optional hosted mode uses the backend `paymentPageUrl` after exact HTTPS `pay.lunixi.com/payment/` validation. Its token may differ from the embedded token. Missing URLs keep embedded available and hosted on hold/reconciliation with the original attempt/key. Never derive a URL from the browser token. Authorize the customer/order and native browser CSRF before rendering, send `Cache-Control: private, no-store`, preserve the merchant CSP nonce and keep tokens/HTML/redirect URLs out of logs. Generic response data preserves `paymentPageUrl`; no new typed product parity is claimed.

Server-side Lunixi integration for .NET 8 or newer: Ed25519 authentication, checkout-form intents, payment operations, split-payment DTOs, fraud and signed webhooks. Works with ASP.NET Core, worker services and other .NET applications. Version **1.0.1**, MIT licensed.

[Türkçe kullanım kılavuzu](docs/guide.tr.md) · [Documentation](https://docs.lunixi.com/en/sdks/dotnet) · [Lunixi](https://lunixi.com)

## Installation

Install the published [Lunixi.Sdk 1.0.1 package from NuGet](https://www.nuget.org/packages/Lunixi.Sdk/1.0.1):

```bash
dotnet add package Lunixi.Sdk --version 1.0.1 --source https://api.nuget.org/v3/index.json
```

For source development or a local package build, this repository also produces `Lunixi.Sdk.1.0.1.nupkg`:

```bash
dotnet pack src/Lunixi.Sdk/Lunixi.Sdk.csproj -c Release -o artifacts
dotnet add /path/to/YourApp.csproj package Lunixi.Sdk --version 1.0.1 --source /absolute/path/to/this/repo/artifacts
```

Alternatively reference `src/Lunixi.Sdk/Lunixi.Sdk.csproj` directly. Restore the generated package's dependencies from your normal NuGet feed. [NSec.Cryptography 25.4.0](https://www.nuget.org/packages/NSec.Cryptography/25.4.0) supplies Ed25519 via libsodium and supports .NET 8; compatible native runtime assets must be present when deploying. Browser/WASM is not supported.

## Create one client per application

```csharp
using System.Text.Json;
using Lunixi;

using var lunixi = new LunixiClient(new LunixiOptions
{
    BaseUri = new Uri("https://api-gateway.lunixi.com"),
    KeyId = Environment.GetEnvironmentVariable("LUNIXI_KEY_ID")!,
    PrivateKeyPem = Environment.GetEnvironmentVariable("LUNIXI_PRIVATE_KEY_PEM")!,
});
```

The merchant API key determines TEST/LIVE. Register the public Ed25519 key in the dashboard and keep the PKCS#8 PEM private key on your server. `Ed25519Signer.GenerateKeyPair()` produces both; register only `PublicKeyPem`. The SDK never logs credentials or bodies. Do not serialize gateway envelopes or customer DTOs into application logs.

| Option | Default | Behavior |
| --- | --- | --- |
| `BaseUri`, `KeyId`, `PrivateKeyPem` | Required | HTTPS origin, merchant SECRET key identifier and Ed25519 PKCS#8 PEM |
| `Timeout` | 30 seconds | Per HTTP attempt, including authentication and response body |
| `MaxRetries` | 2 | Network/5xx retries for reads and writes with an explicit stable key |
| `RetryDelay` | 100 milliseconds | Exponential delay capped at two seconds |
| `MaxResponseBytes` | 1 MiB | Bounded response reads |
| `TimeProvider` | System UTC | Injectable clock for signing/token cache |

The client sends signed **bodyless** token requests, caches tokens with a 30-second safety margin, and refreshes once after HTTP 401. Redirects are never followed. Requests cannot leave the configured origin. Supply a custom trusted `HttpMessageHandler` for instrumentation or tests; SDK validation rejects known handlers with automatic redirects enabled.

## Checkout: embedded by default, optional hosted mode

```csharp
// Order details every payment requires: take them from your checkout, never a placeholder.
var buyer = JsonSerializer.SerializeToElement(new
{
    name = "Ada", surname = "Yilmaz", identityNumber = "11111111111", email = "ada@example.com",
    gsmNumber = "+905350000000", city = "Istanbul", country = "Turkey", zipCode = "34000",
});
var billingAddress = JsonSerializer.SerializeToElement(new
{
    contactName = "Ada Yilmaz", address = "Example Street 1", city = "Istanbul", country = "Turkey", zipCode = "34000",
});

var request = new CreateIntentRequest("10050", "TRY", "ORDER-1001")
{
    CallbackUrl = new Uri("https://merchant.example/payments/return"),
    Buyer = buyer,
    BillingAddress = billingAddress,
    BasketItems = [new BasketItem("SKU-1", "Gift card", "10050", "VIRTUAL") { Category1 = "Digital" }],
    EnabledInstallments = [1, 2, 3], // optional: at most 3 installments
};

// Persist this key with the checkout attempt BEFORE the first gateway request.
var result = await lunixi.Payments.CreateIntentAsync(request, persistedAttemptKey);
var paymentId = result.Data.GetProperty("paymentId").GetString();
var checkoutToken = result.Data.GetProperty("token").GetString();
```

Use your server's order amount. `10050` means 100.50 TRY. All typed payment amounts are positive canonical minor-unit strings, capped at the signed 64-bit fiat limit. Basket item `Price` is the entire line total, and line totals must equal `Amount`. Root `price` / `paidPrice` fields are rejected, including through generic transport; basket `price` remains valid. Read the buyer, billing and shipping JSON from trusted server records. Optional `BasketItem.ProductCategory` (sent as `productCategory`) is the Lunixi product category, used by payment methods with legal installment limits (e.g. shopping loan) and other platform features; use a `ProductCategories` constant (`ProductCategories.All` lists the codes known to this version). Null omits the field and keeps today's behaviour; an unknown code is rejected by the API with HTTP 400. The dictionary only grows, so the property stays a string. No raw-card charge API is enabled by default.

Every payment body carries the order details (`OrderDetails`): `buyer` (`name`, `surname`, `identityNumber` — Turkish ID or passport number, `email` — ASCII, `gsmNumber`, `city`, `country`, `zipCode`, `ip` — the buyer's browser IP), `billingAddress` (`contactName`, `address`, `city`, `country`, `zipCode`) and at least one `basketItems` entry (`id`, `name`, `category1`, `itemType`, `price`; the prices add up to the amount); a `PHYSICAL` item also needs `shippingAddress`. On `CreateIntentRequest` and the marketplace intents `ip` may be left out: the Lunixi form takes it from the buyer's browser. `CreateIntentAsync`, `CreateMarketplaceIntentAsync`, `DirectMethodPaymentAsync`, `SplitPaymentRequest`, the marketplace `CreateCheckoutIntentAsync` and card charges, `StoreCardAsync` (buyer and billing address only) and `Wallet.Topups.StartCardAsync` (buyer and billing address) throw `LunixiConfigurationException` naming the missing paths before sending (`OrderDetails.MissingFields(body)` returns the same list, for example `buyer.email` or `basketItems.0.category1`). The gateway answers a missing field with HTTP 400 `payment.order.field_required` and an invalid one with `payment.order.field_invalid` (`OrderFieldErrorCodes`, `OrderFieldReasons`).

`EnabledInstallments` only narrows the installment counts the hosted form offers for this payment (`[1]` = single payment only); the form shows only the counts your panel settings, the card and the platform maximum also allow, and null means no restriction. Counts are 1–36, distinct and include 1, otherwise `CreateIntentAsync` throws `LunixiConfigurationException` before any request; the list is sent as `enabledInstallments` in ascending order.

Pass the token to the existing Lunixi Checkout Form integration according to the [checkout documentation](https://docs.lunixi.com/en/payments/checkout-form). The SDK does not recreate card fields or the shared form. Browser callbacks are informational; use verified webhooks and authenticated status reads to decide fulfillment.

## Payment operations

```csharp
var payment = await lunixi.Payments.GetAsync(paymentId);
var capture = await lunixi.Payments.CaptureAsync(paymentId, persistedCaptureKey, amount: "10050");
var refund = await lunixi.Payments.RefundAsync(paymentId, persistedRefundKey, amount: "1000", reason: "Customer request");
var released = await lunixi.Payments.VoidAsync(paymentId, persistedVoidKey);
var methods = await lunixi.Payments.ListMethodsAsync();
```

`RefundToWalletAsync(paymentId, new { amount = "1500", customerId = "cust_10241" }, persistedKey)` refunds a captured LIVE payment to the buyer's wallet in your wallet program instead of the card (`POST /api/v1/payments/{id}/refund-to-wallet`, permission `payment:refund-to-wallet`, signed, key required). Leave `amount` out to refund the remaining amount; `customerId` (your own id of the buyer) is a STRONG match, without it only the order's phone is tried (WEAK); `programId` when you run several programs. No wallet user found → the refund goes to the card; marketplace / split payments are refused. `RefundToWalletEligibilityAsync(paymentId, new { customerId })` (`…/eligibility`, read-only, no key) answers `eligible`, `matchedBy`, `matchStrength`, `maskedTarget`, `defaultDestination` (`CARD`) and `reason`. Other fields are refused before sending (`RefundToWallet.Fields`, `EligibilityFields`). A payment paid with the wallet is refunded with `RefundAsync` and only in full (`RefundToWallet.WalletPartialRefundUnsupported`).

`ListMethodsAsync("MOBILE_BILLING")` narrows the list to one method (`QR` is sent as `QR_CODE`). Each method lists its providers and the `inputFields` to send; always read the provider code from this response.

### Payments with any method

`DirectMethodPaymentAsync` starts a payment with any enabled method. Build the body with `DirectMethodPaymentRequest`; the idempotency key is required.

```csharp
var request = new DirectMethodPaymentRequest("10000", "TRY", "ORDER-1001")
    .WithMethodFields(PaymentMethods.MobileBilling, providerCode, new { gsmNumber = "+905321234567" })
    .WithCallbackUrl(new Uri("https://shop.example/payments/return"));
var started = await lunixi.Payments.DirectMethodPaymentAsync(request, persistedPaymentKey);
// HTTP 202 with data.action: OTP → ConfirmActionAsync(paymentId, actionId, new { otp = "123456" })
```

The SDK sends only the chosen method's block (`PaymentMethodFields.MethodBlocks`), keeps card fields (`card`, `installment`, `installmentQuoteToken`, `force3D`) for `WithCard`, checks the block structure (at most 32 fields; text, numbers, booleans, `ADDRESS` objects and `GROUP` lists) and throws `LunixiConfigurationException` before any request. A shopping loan needs 1–100 `BasketItems`. A raw JSON body can be passed to the `object` overload and goes through the same checks.

**Bank transfer.** `WithMethodFields(PaymentMethods.BankTransfer, null, new { bankCode = "0062" })` sends `bankTransfer: { bankCode }` and never a provider code; `BankTransferValues.OtherBanksCode` (`"9999"`) is the "Other banks" option. The response carries a `DISPLAY` action; `BankTransferInstruction.FromResponse(started)` returns the account, amount and payment code to show the buyer (null without such an action). The outcome arrives as `payment.captured` / `payment.failed`; `PaymentBankTransferEvents` lists the transfer events. Late, short and excess transfers are listed with `ListBankTransferExceptionsAsync(new BankTransferExceptionFilters { Status = BankTransferExceptionStatuses.PendingDecision })` and decided with `AcceptBankTransferExceptionAsync` or `MarkBankTransferExceptionRefundedAsync`.

**Promissory notes.** Give the plan with `WithPromissoryNoteSchedule([new("5000", "2027-01-15"), new("5000", "2027-02-15")])` (1–24 rows in due-date order adding up to the amount) or `WithPromissoryNoteCount(2)`, never both. Read the notes with `GetPromissoryNotesAsync`, cancel them with `CancelPromissoryNotesAsync` and download the printable PDF with `DownloadPromissoryNoteDocumentAsync(paymentId, PromissoryNoteDocumentLocales.Turkish)`, which returns `LunixiBinaryResponse` (`Content`, `ContentType`). `PromissoryNoteEvents` lists the note webhooks.

**Addresses.** `ADDRESS` fields take codes from `lunixi.Reference.ListProvincesAsync()`, `ListDistrictsAsync("06")` and `ListNeighborhoodsAsync(districtCode)`.

`LunixiResponse.StatusCode`, `.Envelope`, `.Data` and `.RequestId` preserve pending states and pagination metadata. A 202 or a pending status is not proof of payment. Preauthorization uses `CreateIntentRequest.Preauth = true`, then capture or void.

Split APIs: `CreateSplitAsync`, `GetSplitAsync`, `ListSplitsAsync`, `RefundSplitAsync`. `SplitPaymentRequest` accepts the documented JSON DTO (with `buyer`, `billingAddress`, `basketItems` and, for a `PHYSICAL` item, `shippingAddress`), validates the order details, 1–5 legs, exact `totalAmount`, distinct stored-card/provider references, allowed method fields, installment quotes and required 3DS callback. Use stored-card tokens; never raw card numbers. A non-card leg carries one of `SplitPaymentFields.LegBlocks` (`mobileBilling`, `wallet`, `promissoryNote`); meal card, open banking, shopping loan and bank transfer cannot be split legs. `SplitPaymentEvents` lists the split webhooks; add `SplitPaymentEvents.LegEventsSubscription` to an endpoint to also receive leg events. Action APIs are `ConfirmActionAsync` and `ResendActionAsync`. Documented in-progress HTTP 400 split responses are returned as `LunixiResponse`; failed/reconciliation states remain exceptions. **Split endpoint availability depends on gateway rollout and merchant capabilities. Source support does not assert live availability.** The same split request and operation key must be reused to continue the saga.

### Cards, installments and marketplace intents

```csharp
var bin = await lunixi.Payments.BinInfoAsync("45438712");
var table = await lunixi.Payments.InstallmentOptionsAsync(new InstallmentOptionsRequest("10000", "TRY")
{
    BinOrPan = "45438712", Installment = 3, EnabledInstallments = [1, 2, 3],
});
var taxonomy = await lunixi.Payments.CardTaxonomyAsync();
```

`InstallmentOptionsAsync` returns the table and, for an installment count above one with a BIN, the `quoteToken` that `DirectMethodPaymentRequest.WithInstallment(count, quoteToken)` needs. `EnabledInstallments` follows the intent rule (1–36, distinct, 1 included, sent ascending). A BIN or PAN prefix must be 6–19 digits and is never placed in an exception message.

Stored cards: `StoreCardAsync(new StoreCardRequest(card, cardUserKey, callbackUrl) { Buyer = buyer, BillingAddress = billingAddress }, persistedKey)` (signed, idempotency key required; buyer and billing address required) returns the `storedCardToken`; `ListStoredCardsAsync(cardUserKey)`, `GetStoredCardAsync(storedCardToken)` and `DeactivateStoredCardAsync(storedCardToken, persistedKey)` (signed, key required) manage them. `StoreCardRequest.ToString()` redacts the card.

`CreateMarketplaceIntentAsync(intent, [new MarketplaceSeller("dealer-a", "10000"), new MarketplaceSeller("dealer-b", "5000")], persistedKey, MarketplaceSellerPolicies.AllOrNothing)` adds `sellers[]` to the hosted intent body; the sellers' `amountMinor` values must add up exactly to the intent amount, otherwise the SDK throws before sending. Reports: `FailoverRecoveryAnalyticsAsync(filters)` and `ProviderCredentialAnalyticsAsync(credentialId, filters)`.

## Payment links

```csharp
var link = await lunixi.PaymentLinks.CreateAsync(
    CreatePaymentLinkRequest.Fixed(PaymentLinkUsages.SingleUse, "150000", "TRY", "Invoice 1001")
        .WithRecipient(new Dictionary<string, string> { ["email"] = "buyer@example.com" })
        .WithExpiresAt(DateTimeOffset.UtcNow.AddDays(7)),
    persistedLinkKey);
var linkId = link.Data.GetProperty("id").GetString()!;
await lunixi.PaymentLinks.SendAsync(linkId, PaymentLinkDeliveryChannels.Email, persistedSendKey);
```

Every payment-link call is signed, reads included; the signing key decides the environment. `CreateAsync` and `SendAsync` require an idempotency key (8–200 printable characters). `UpdateAsync(linkId, expectedRowVersion, changes)` sends `{ expectedRowVersion, ...changes }` and rejects `usage`, `amountMode`, `currency` and unknown fields before sending; pass a `JsonObject` to clear a field with null. `PauseAsync`, `ResumeAsync`, `DeactivateAsync` (or `ActionAsync`), `GetAsync`, `ListAsync`, `ListAttemptsAsync` and `ListPaymentsAsync` cover the rest; `QrAsync(linkId, PaymentLinkQrFormats.Png, 512)` returns the QR image as `LunixiBinaryResponse`. `CreatePaymentLinkRequest.Open` and `.Itemized` (with `PaymentLinkItem`) build the other amount modes; `PaymentLinkCustomField` adds questions to the payment page.

Link images take three steps, run together by `UploadImageAsync`:

```csharp
PaymentLinkImage image = await lunixi.PaymentLinks.UploadImageAsync("logo.png", PaymentLinkImageContentTypes.Png, bytes);
// use image.AssetId as WithImageAssetId(...) of a link or an item
```

`CreateImageUploadAsync` returns a presigned storage target, the SDK PUTs the bytes there with **only** the returned upload headers (never the access token, the key identifier or the request signature) and `ConfirmImageUploadAsync` publishes the image after the gateway checks the stored bytes (PNG, JPEG or WebP, at most 2 MiB). A refused PUT throws `LunixiStorageUploadException` (for example `Code = "AccessDenied"` after the URL expired) and is not retried; upload again for a new target. Treat `PaymentLinkImageUpload.UploadUrl` as a credential until it expires.

## Physical POS

```csharp
var key = PhysicalPosClient.NewIdempotencyKey();
await orders.SavePosKeyAsync(orderId, key);                       // store the key first
try
{
    PhysicalPosWriteResult started = await lunixi.PhysicalPos.CreatePaymentAsync(new
    {
        operation = PhysicalPosPaymentOperations.Sale,
        target = new { deviceId = "dev_1" },
        amountMinor = "4500",
        currency = "TRY",
        merchantReference = "ORDER-1001",
        allowDuplicateReference = false,
    }, key);
    var paymentId = started.Payment!.Value.GetProperty("paymentId").GetString();   // 202: accepted, not paid
}
catch (PhysicalPosOutcomeUnknownException unknown)
{
    // The payment may exist: call again later with unknown.IdempotencyKey, never with a new key.
}
```

`lunixi.PhysicalPos` starts payments on card terminals and reads them; `lunixi.PhysicalPosManagement` manages stores, registers, terminals, devices, device keys and the end-of-day policy. Every call is signed and the key decides the environment (a TEST key can only read). A payment write is asynchronous: follow the outcome with the `physical_pos.payment.*` webhooks or `GetPaymentAsync`. `CreatePaymentAsync` and `CreateReversalAsync` require your stored `Idempotency-Key` (8–200 printable ASCII characters, sent exactly as given) and return `PhysicalPosWriteResult`: 202 for a new payment, 200 with `Replayed` for the same key and body. The SDK retries a payment write itself with the same key and body; when any attempt got no answer, a 2xx without a payment or a 5xx that does not say "not started", the call throws `PhysicalPosOutcomeUnknownException`. Cancellation, end-of-day starts and keyed management creates accept your key or generate a UUID, returned as `IdempotencyKey`.

Bodies are anonymous objects, dictionaries or `JsonObject` values (use a `JsonObject` or a dictionary to send `null` and clear a nullable field); money fields are minor-unit strings and counts are numbers. Filters are dictionaries: `ListPaymentsAsync(new Dictionary<string, object?> { ["limit"] = 50, ["createdFrom"] = DateTimeOffset.UtcNow.AddDays(-1) })`; `dateFrom` / `dateTo` of the reports accept a `DateOnly`. Unknown fields or filters, wrong JSON types and non-canonical amounts throw `LunixiConfigurationException` before sending. Card data is never sent: the card is read on the device, and a card-data field name or a card number in `merchantReference`, an item name or tax group, or the `merchantReference` / `q` filter throws `PhysicalPosCardDataRejectedException` with only the field path. A 429 is `PhysicalPosRateLimitException`; a void after end-of-day is `PhysicalPosVoidAfterSettlementException` (use a `REFUND`). Lists return `PhysicalPosPage` (`Items`, `HasMore`, `NextCursor`, `TotalCount` with `includeTotal`), and `Iterate…Async` walks every page.

```csharp
PhysicalPosWebhookEvent pos = PhysicalPosClient.ParseWebhookEvent(rawRequestBytes, requestHeaders, webhookSecret);
// pos.Category: payment, fiscal_document, settlement or other; deduplicate by pos.Id and pos.HistorySeq per payment.
```

`ParseWebhookEvent` verifies the signature before reading the payload, checks its money fields, and exposes `Original` (a reversal's original payment and its origin), `Cashier` (set only for a payment started from a device cashier session), `IsDeviceSale` and `IsSettlementEvent`; end-of-day events carry no `HistorySeq`.

## Wallet

```csharp
var endUser = await lunixi.Wallet.EndUsers.CreateAsync(new
{
    programId, accountType = WalletAccountTypes.Personal, phone = "+905551112233", externalCustomerId = "customer-1",
}, persistedEndUserKey);

var started = await lunixi.Wallet.Transfers.InitiateW2WAsync(new
{
    endUserId, sourceWalletAccountId, amount = "12550", currency = "TRY", destinationWalletNo = "1002003004",
}, persistedTransferKey);
await lunixi.Wallet.Transfers.CompleteW2WAsync(started.GetProperty("operationId").GetString()!, new
{
    endUserId, integrityHash = started.GetProperty("integrityHash").GetString(), nonce = started.GetProperty("nonce").GetString(), otpCode,
}, persistedCompleteKey);
```

`lunixi.Wallet` covers the wallet's merchant routes through sub-clients: `Programs`, `EndUsers`, `Wallets`, `Deposits`, `Corporate`, `Fees`, `Transfers`, `Withdrawals`, `Operations`, `Topups`, `Payments`, `Qr` and `BulkPayouts`, plus `PingAsync`. Every call is signed, reads included. Each call is checked against `WalletRoutes` (method, path, key rule, body and query fields) before anything is sent: an unknown field or filter, a missing required field, an amount that is not a minor-unit digit string (`"12550"` is 125.50 TRY; numbers and decimals are refused, never rounded) or a missing `Idempotency-Key` on a route that requires one throws `LunixiConfigurationException`. Money moves in two steps: `Initiate…` reserves the limit and returns `operationId`, `integrityHash` and `nonce`; `Complete…` commits it and puts `operationId` into the body itself. Methods return the envelope's `data` as a `JsonElement`; lists return `LunixiPage` (`Items`, `HasMore`, `NextCursor`) and `IterateAsync` walks every page. `Qr.ImageAsync(qrId, WalletQrImageFormats.Png, 8)` returns the image as `LunixiBinaryResponse`.

### Basket

`Payments.RequestAsync` and `Payments.CollectAsync` require `basketItems`: what the buyer pays for, line by line. `Qr.CreateAsync` requires it on a `MERCHANT_DYNAMIC` QR (kept with the QR and copied to the payment) and refuses it on the other QR types. An item carries the card basket item fields (`WalletBasketItemFields.Required`: `id`, `name`, `price`, `category1`, `itemType`) and the optional ones (`WalletBasketItemFields.Optional`: `category2`, `productCategory`, `quantity`, `unit` (`WalletBasketUnits`), `unitPrice`, `discountAmount`, `vatRate`, `vatAmount`, `sku`, `barcode`, `description`, `imageUrl`, `productUrl`). `price` is the line total in minor units, and the prices add up to `amount`; shipping is an item too. With `unitPrice`, `price` = `unitPrice` × `quantity` − `discountAmount`. At most 200 items. `orderDescription` (at most 140 characters) is the order title the buyer sees.

```csharp
await lunixi.Wallet.Payments.RequestAsync(new
{
    buyerWalletNo, amount = "9900", currency = "TRY", paymentPurpose = "ORDER", orderRef,
    orderDescription = "2 items — Coffee, Shipping",
    basketItems = new object[]
    {
        new { id = "COFFEE-250", name = "Filter Coffee 250 g", price = "8900", category1 = "Food", itemType = "PHYSICAL", quantity = "2", unitPrice = "4450" },
        new { id = "SHIPPING", name = "Shipping", price = "1000", category1 = "Shipping", itemType = "VIRTUAL", unit = WalletBasketUnits.Service },
    },
}, $"wallet-pay-{orderRef}");
```

The gateway answers a basket error with 400 and books nothing (`WalletBasketErrorCodes`: `Required`, `Invalid`, `TotalMismatch`, `TooLarge`). `Payments.GetAsync` and `Operations.GetAsync` return the basket on `operation`: `basketItems` (each with `lineNo`), `orderDescription`, `basketItemCount`, `basketDigest` (all null without a basket); lists carry `orderDescription` and `basketItemCount`. The `wallet.payment.*` webhooks carry the basket; above 32 KB only the summary with `basketTruncated: true`.

### Fee rules

Fee rules: quote with the customer (`endUserId`, and `rail` / `recipientType` / `merchantEndUserId` when the rule depends on them) and show the fee with its reason: `appliedRuleName` (the name you gave the rule in the panel, customer-facing), `resultKind` and the remaining free allowance (`allowance`: `unit`, `period`, `limit`, `remaining`). Send the quote's `feeQuoteToken` back when starting the operation: if the fee changed before the customer confirmed (a rule or schedule changed, the allowance was used, or the token is older than 10 minutes), the gateway refuses the start (400 `WALLET_VALIDATION` "… re-quote required", or `WALLET_INTEGRITY_INVALID` for an altered token) and no money moves. Quote again, show the new fee and ask the customer to confirm again with a new key; never retry silently. Operations carry `initiationChannel`, `feeRuleName` and `feeResultKind`.

Card spending quote (`operationType` `CARD_AUTH`): send the optional `merchantCode` (the merchant's 4-digit category code), `spendRegion` (`DOMESTIC`, `INTERNATIONAL`) and `cardEntryMode` (`CONTACTLESS`, `CHIP`, `ECOMMERCE`, `OTHER`) to get the fee a real card spend would be charged. A field you leave out counts as not provided with the spend: a fee rule that looks at it does not apply. With any other `operationType` the gateway refuses these fields (400 `WALLET_VALIDATION`). Values: `WalletFeeSpendRegions`, `WalletFeeCardEntryModes`.

Card top-up quote (`operationType` `TOPUP_CARD`): the card is charged the amount, and the fee and its tax come out of the money added to the wallet. When fee + tax is not less than the amount the quote carries `amountTooLow: true`, and starting that top-up is refused before the card is charged (422 `WALLET_TOPUP_AMOUNT_TOO_LOW`, `WalletFeeErrorCodes.TopupAmountTooLow`): ask the customer for a higher amount. `amountTooLow` is `false` for every other movement; a gateway that does not send it yet means `false`.

```csharp
var quote = await lunixi.Wallet.Fees.QuoteAsync(new
{
    programId, operationType = WalletFeeOperationTypes.W2IbanWithdraw, currency = "TRY", amount = "50000",
    endUserId, rail = WalletFeeRails.Fast,
});
// show feeAmount + taxTotal, appliedRuleName, allowance
try
{
    await lunixi.Wallet.Transfers.InitiateW2IbanAsync(new
    {
        endUserId, sourceWalletAccountId, beneficiaryName, iban, amount = "50000", currency = "TRY",
        feeQuoteToken = quote.GetProperty("feeQuoteToken").GetString(),
    }, initKey);
}
catch (LunixiApiException e) when (WalletFeeErrorCodes.IsRequoteRequired(e))
{
    // the fee changed: quote again, show the new fee, ask again (new key)
}

// what a card spend would cost (card spending only)
var cardQuote = await lunixi.Wallet.Fees.QuoteAsync(new
{
    programId, operationType = WalletFeeOperationTypes.CardAuth, currency = "TRY", amount = "50000", endUserId,
    merchantCode = "5411", spendRegion = WalletFeeSpendRegions.International,
    cardEntryMode = WalletFeeCardEntryModes.Contactless,
});
```


### Wallet customer session and portal

An end user created with `customerContact: { email }` (with `externalCustomerId` and `accountType` PERSONAL) can be signed in by your server without a wallet password on first activation; the code goes to the pinned contact over the channel the platform picks.

```csharp
var started = await lunixi.Wallet.CustomerSessions.StartAsync(new
{
    programId, externalCustomerId = "customer-1", clientInstanceId = installationId, clientLabel = "Mağaza: example.com", locale = "tr",
}, persistedStartKey, endUserIp: customerIp);
var issued = await lunixi.Wallet.CustomerSessions.CompleteAsync(new
{
    programId, externalCustomerId = "customer-1", clientInstanceId = installationId,
    challengeId = started.GetProperty("challengeId").GetString(), code, newPassword,
});

var portal = lunixi.Wallet.Portal($"{programId}:customer-1", tokenStore); // your encrypted IWalletCustomerTokenStore
await portal.SaveSessionAsync(issued);
var balances = await portal.GetBalancesAsync();
```

The five customer session calls are sent once (no retry after a transport error or a 5xx; a 401 is never answered by sending again). Portal calls (`WalletPortalRoutes`) carry `Authorization: Bearer <accessToken>` and the signature of the same key; the token is refreshed before it expires and after a 401 `AUTH_CUSTOMER_SESSION_INVALID`, one refresh at a time per customer (implement `IWalletCustomerTokenLock` when several processes share the store). `WalletCustomerSessionException.SessionEnded` means the stored tokens are deleted and the customer has to start a new session; `WalletCustomerSessionBindingException` keeps them. `RevokeAsync` ends this installation's access (not on logout; use `ForgetSessionAsync` for that).

The customer can change the wallet's e-mail address (where the codes go) with the wallet password and a code to each address; completion ends the customer's sessions (the stored tokens are deleted, the customer signs in again). Pass the customer's IP when you create the portal client for a request: it is sent on every portal call as `X-Lunixi-End-User-Ip` (a signal for 3-D Secure and fraud checks, not signed).

```csharp
var portal = lunixi.Wallet.Portal($"{programId}:customer-1", tokenStore, endUserIp: httpContext.Connection.RemoteIpAddress?.ToString());
var change = await portal.StartEmailChangeAsync(new { newEmail, password, locale = "tr" }, $"email-change-{userId}-{attempt}"); // 16-64 of [A-Za-z0-9_-]
var changeId = change.GetProperty("changeId").GetString()!;
await portal.VerifyCurrentEmailChangeAsync(changeId, new { code = currentCode });   // code sent to the current address
var done = await portal.CompleteEmailChangeAsync(changeId, new { code = newCode }); // code sent to the new address
// done.GetProperty("reauthRequired") is true -> HasSessionAsync() is false; start a new session
```

`ResendEmailChangeAsync(changeId)` sends the current phase's code again and `GetEmailChangeAsync(changeId)` reads the request. Only the session that started the change can continue it.

## Bank accounts, transfers and currency exchange

```csharp
var transactions = await lunixi.BankConnect.ListTransactionsAsync(new Dictionary<string, object?>
{
    ["accountId"] = new[] { accountId },
    ["bookedFrom"] = DateTimeOffset.UtcNow.AddDays(-30),
    ["direction"] = BankTransactionDirections.Credit,
    ["limit"] = 100,
});

BankConnectWriteResult transfer = await lunixi.BankConnect.Transfers.CreateAsync(new
{
    accountId, receiverIban = "TR330006100519786457841326", receiverName = "Ayşe Yılmaz", amountMinor = "150075", description = "Invoice 1001",
}, payoutId);
```

`lunixi.BankConnect` reads banks, connections, accounts, balances and transactions (`List…Async`, `Iterate…Async`, `Get…Async`) and asks for a fresh read with `RequestSyncAsync` (HTTP 202). Every call is signed and the key decides the environment; connecting a bank happens in the Lunixi dashboard only. Filters are checked before sending (`BankConnectFilters`): unknown filters, values outside their set, `limit` outside 1–100, more than 100 account ids, non-canonical amounts, `minAmountMinor` above `maxAmountMinor`, `bookedTo` without `bookedFrom` and windows wider than 92 days throw `LunixiConfigurationException`. Status and type filters take one value or a list.

`Transfers` (`ListPurposesAsync`, `CreateAsync`, `ListAsync`, `IterateAsync`, `GetAsync`) and `Fx` (`ListRatesAsync`, `CreateQuoteAsync`, `CreateOrderAsync`, `ListOrdersAsync`, `IterateOrdersAsync`, `GetOrderAsync`) need the `bank-connect:transfer` scope and a key with an IP allowlist. `CreateAsync` and `CreateOrderAsync` check your `Idempotency-Key` (8–200 printable ASCII characters) or generate a UUID when you pass none, retry a network error or a 5xx with the same key, and return `BankConnectWriteResult` with the key used (`IdempotencyKey`), `Replayed` and the record (`Entity`). Pass your own key, such as your payout id, to retry safely across processes. Bodies are checked against `BankTransferRoutes`; a quote takes exactly one of `sourceAmountMinor` and `targetAmountMinor` and two different accounts. Read verified webhooks with `BankAccountTransactionReceivedData.FromWebhook` (`BankConnectEvents`) and `BankTransferWebhookData.FromWebhook` (`BankTransferEvents`, `bank_transfer.*`; distinct from the payment `payment.bank_transfer.*` events). Exchange orders have no webhook.

A transfer's receiver is exactly one of `receiverIban` (with `receiverName`), `recipientId` (a saved recipient) or `receiverAccountId` (your own account on the same connection); `saveRecipient = new { nickname }` saves the receiver once the bank accepts the transfer. `Transfers.PreviewAsync` shows the route (`rail`, `arrival`, `fastStatus`, `notes`: `BankTransferRails`, `BankTransferArrivals`, `BankFastStatuses`, `BankTransferPreviewNotes`) without storing anything; the transfer carries it as `plannedRail`. `TransferRecipients` (`ListAsync`, `IterateAsync`, `CreateAsync`, `UpdateAsync`, `DeleteAsync`) keeps saved recipients under the same scope and IP rule.

`PosAccounts` reads the bank's merchant (POS) records on connections with `BankCapabilities.PosAcquiring`: `ListAccountsAsync`, `GetAccountAsync`, `ListTerminalsAsync`, `ListTransactionsAsync` (`from`/`to` at most 92 days apart, `type`, `cardBrand`, amount range, `provisional`), `ListStatementAsync` (value dates, both inclusive), `GetDaySummaryAsync`, `RequestSyncAsync`, with `Iterate…Async` for the lists; filters are checked against `BankPosFilters`. Read the `bank_pos.day_closed` webhook with `BankPosDayClosedData.FromWebhook` (`BankPosEvents`).

## Sanctions screening

```csharp
var result = await lunixi.Sanction.ScreenNameAsync(new
{
    name = "Jane Doe", subjectType = SanctionSubjectTypes.Person, mode = SanctionScreenModes.SanctionsPep,
});
if (!SanctionClient.IsClearScreening(result)) { /* review the matches; the decision is yours */ }
```

`lunixi.Sanction` screens names, wallets, accounts, transactions, public procurement bans and adverse media, evaluates behavioural alerts, registers subjects for ongoing monitoring and reads alerts, matches, monitored entities, dataset freshness, entity intelligence and your deny list. Calls carry the access token only (no per-request signature) and need the `sanction:view_results` permission. Bodies and filters are checked against `SanctionRoutes` before sending, including the nested `identifiers`, `parties` and `accounts` lists, the `anyOf` groups and the value sets (`SanctionRoutes.ValueSets`). Screening returns matches, not verdicts: `IsClearScreening` is true only without any match or hit and, when the answer reports coverage, with `coverageStatus` `COMPLETE`. A screening that cannot run is HTTP 503 and throws; a 2xx answer that is not `status: "success"` throws `SanctionScreeningException`.

Country risk: name screening also takes `nationality`, `residenceCountry` (a person) and `registrationCountry` (an organization), ISO 3166-1 alpha-2, compared only with the country risk lists and never read by name matching. The answer's `jurisdictionRisk` holds `ruleVersion`, `status` (`ASSESSED`, `NO_COUNTRY`, `UNAVAILABLE`), `subjectCountries`, `matches`, `lists`, `effect` (`REVIEW`, `INFO`, `NONE`) and `decisionRaised`. A country on the FATF call-for-action list (`FATF_CALL_FOR_ACTION`) turns an `allow` into a `review` (`REVIEW_HIGH_RISK_JURISDICTION`); the FATF increased-monitoring list (`FATF_INCREASED_MONITORING`) and the EU high-risk third countries (`EU_HIGH_RISK_THIRD_COUNTRIES`) are information only; a country never blocks. A field that does not apply to the subject type, or an invalid code, is refused with 400 `sanction.screen_name.failed` (`details.issues[].code`: `FIELD_NOT_APPLICABLE_FOR_SUBJECT_TYPE`, `NATIONALITY_INVALID`, `RESIDENCE_COUNTRY_INVALID`, `REGISTRATION_COUNTRY_INVALID`). Bulk rows and column mapping take the same three fields.

```csharp
var result = await lunixi.Sanction.ScreenNameAsync(new { name = "Jane Doe", subjectType = SanctionSubjectTypes.Person, nationality = "TR" });
// result.GetProperty("jurisdictionRisk"): null on older screenings; effect SanctionJurisdictionRiskEffects.*
var site = await lunixi.Sanction.ScreenWebsiteAsync(new { website = "https://www.example.com/path" }, "site-check-cust-42");
// site.GetProperty("domain"), "hits" (matchType: SanctionWebsiteMatchTypes.*), "decision"
```

Website screening compares the host in canonical form with the websites on the lists: the listed host itself (`EXACT_HOST`) or a subdomain of it (`PARENT_DOMAIN`). The decision is `review` or `allow`, never a block. Webhook `sanction.monitoring.jurisdiction_risk_found`: a monitored subject's country entered the FATF call-for-action list.

The name, wallet, website, account, transaction and public procurement ban screenings take an optional idempotency key, sent as the `Idempotency-Key` header (8–120 printable ASCII characters without spaces; otherwise 400 `sanction.idempotency_key.invalid`); without one no header is sent. A bulk result row read one by one may carry `jurisdictionRisk[]` (`field`, `country`, `listCode`, `listName`, `effect`, `listDate`); the row list does not.

## Insurance

```csharp
var quotes = await lunixi.Insurance.CreateQuoteAsync(new { insuranceType, currency = "TRY", paymentIntentId });
var option = quotes.GetProperty("options")[0];
var order = await lunixi.Insurance.CreateOrderAsync(new
{
    quoteId = option.GetProperty("quoteId").GetString(),
    consent = InsuranceClient.ConsentFromQuote(option, acceptedAt),
}, persistedOrderKey);
BasketItem premiumItem = InsuranceClient.PremiumBasketItem(order, "Travel insurance", "Insurance");
```

`lunixi.Insurance` lists and searches products, reads reference codes, prices quotes, creates and reads orders, binds a Lunixi payment or records a premium collected outside Lunixi, requests, cancels and refunds policies, submits and reads leads, and reads reconciliation. Every call is signed. `CreateOrderAsync`, `ConfirmPaymentAsync`, `IssuePolicyAsync`, `CancelOrderAsync`, `RefundPremiumAsync` and `CreateLeadAsync` require an `Idempotency-Key` (8–200 printable ASCII characters); `CreateQuoteAsync` and `BindPaymentAsync` take one optionally. Top-level fields and filters are checked before sending (`InsuranceFields`); a quote's basket is either `paymentIntentId` or `context.items`, never both. The field rules of an insurance type's own object are left to the gateway, which answers 422 `insurance.validation.invalid` with every field error at once. `GetPolicyDocumentAsync`, `GetPolicyReceiptAsync` and `GetPolicyCertificateAsync` return the PDF as `LunixiBinaryResponse`; `ExportReconciliationAsync` returns the CSV with its trailer read (`Truncated`, `NextCursor`, `Aborted`). Read verified webhooks with `InsuranceWebhookData.FromWebhook` (order events) and `InsuranceLeadWebhookData.FromWebhook` (`insurance.lead.submitted`).

## Subscriptions

```csharp
var customer = await lunixi.Subscriptions.Customers.UpsertAsync(new
{
    externalId = "user-42", name = "Ada", surname = "Yilmaz", email = "ada@example.com", gsmNumber = "+905350000000",
    identityNumber = "11111111111", billingAddress = "Example Street 1", billingCity = "Istanbul", billingCountry = "Turkey",
    billingZipCode = "34000",
}, persistedCustomerKey);
var plan = await lunixi.Subscriptions.Plans.CreateAsync(new
{
    productId, code = "pro-monthly", name = "Pro", price = "9900", currency = "TRY",
    billing = new { frequency = SubscriptionBillingFrequencies.Monthly },
}, persistedPlanKey);
var subscription = await lunixi.Subscriptions.CreateAsync(new
{
    customerId = customer.GetProperty("id").GetString(), planId = plan.GetProperty("id").GetString(), paymentCardId,
}, persistedSubscriptionKey);
if (SubscriptionStatuses.IsActive(subscription)) { /* grant access */ }
```

`lunixi.Subscriptions` creates, reads, lists, cancels, pauses, resumes and re-plans subscriptions and hangs the related resources off sub-clients: `Plans`, `Customers`, `Cards` (saved from the checkout SDK's `paymentMethodToken`; a card number is refused by field name), `Invoices`, `Portal`, `Products`, `Features`, `Addons` and `Usage`. Calls carry the access token only (no per-request signature). `CreateAsync` requires an `Idempotency-Key` and also sends it in the body; plan, customer, card, plan-change and charge-retry writes accept one. Every call is checked against `SubscriptionRoutes` before sending (unknown fields and filters, missing required fields, value sets such as `SubscriptionCollectionMethods`, the plan's `billing` rule and supported currencies). Amounts are canonical minor-unit strings (`"0"` is a free plan), checked in bodies, filters and answers. Lists return `LunixiPage`; the subscription, plan, customer and invoice lists page with `pageToken`, which `IterateAsync` sends back. The embedded portal starts with `Portal.CreateSdkSessionAsync(customerId, origin)`; a hosted portal link from `Portal.CreatePortalLinkAsync` opens at `SubscriptionPortalLinks.HostedUrl(link)`. Webhook event names are in `SubscriptionEvents`.

## KYC and identity signals

```csharp
var created = await lunixi.Kyc.CreateSessionAsync(new
{
    subjectId = "user-42", sessionType = KycSessionTypes.Kyc, externalCustomerId = "user-42", person = new { firstName = "Ada" },
}, persistedSessionKey);

var links = await lunixi.Identity.AccountLinksAsync(traceId);
if (IdentitySignals.IsDeviceShared(links)) { /* one device, several accounts: review */ }
```

`lunixi.Kyc` creates KYC, KYB and evidence sessions (`person` / `company` are sent as `customer` with its `customerType`, `metadata` as `evidenceContextJson`), sets the jurisdiction and primary document, uploads documents from the server, submits, sends to manual review and reads the timeline, your KYC policy, webhook deliveries and erasure requests. `ListSessionsAsync` takes only `limit` and `cursor`. The browser capture runs with the publishable key; the `kyc.*` webhook (`KycEvents`) is the authority for the result, and `KycAssuranceLevels.Meets` compares an achieved assurance level with the one you require. `lunixi.Identity` analyses browser fingerprint traces (`AnalyzeSyncAsync`, `AnalyzeAsync`) and reads account links, sessions, related sessions, timelines and top sources; it returns signals, not an allow / block verdict. `AnalyzeSyncAsync` / `AnalyzeAsync` send a replay-protection `requestNonce` (1-200 characters); the SDK generates one per call when you give none (the server refuses a synchronous analysis without it, `identity.analysis.nonce_required`). A repeated attempt of the same call carries the same nonce and gets the stored result; a nonce reused with a different body is refused (`identity.analysis.nonce_reuse`). Both surfaces are bearer-only, checked against `KycRoutes` / `IdentityRoutes`, and never put a document image or field value in an error message.

### Agents calling your API or MCP tools

When an AI agent calls your API or a tool of your own MCP server, there is no browser and no fingerprint. `lunixi.Identity.Agents.VerifyAsync` checks the agent's HTTP message signature that reached your server and, optionally, an agent mandate: what the customer allowed the agent to do. The answer is evidence; Lunixi does not allow or deny anything, your rule decides.

```csharp
// Once: the customer allows an agent to pay up to TRY 500 per payment, TRY 2,000 in total.
var mandate = await lunixi.Identity.AgentMandates.CreateAsync(new IdentityAgentMandateCreateRequest
{
    Subject = new IdentityAgentMandateSubject { Id = "customer-42" },   // your customer id, stored as a keyed hash
    Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },   // granted to the publisher's agent
    Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY" },
    ValidUntil = DateTimeOffset.UtcNow.AddDays(30),
});

// Per call: forward the signature headers exactly as received.
var evidence = await lunixi.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
{
    AgentProof = new IdentityAgentProof
    {
        HttpSignature = new IdentityAgentHttpSignature
        {
            Signature = signature, SignatureInput = signatureInput, SignatureAgent = signatureAgent,
            Method = "POST", Authority = "shop.example.com", Path = "/mcp",
        },
    },
    Surface = "mcp",
    IdempotencyKey = "order-42-attempt-1",
    MandateId = mandate.GetProperty("id").GetString(), Amount = "12500", Currency = "TRY", SubjectRef = "customer-42",
    Consume = true,
});
// evidence.agent.classification: verified_agent, verification_failed, none, …
```

- Only an HTTP message signature is accepted as proof. An agent that cannot be verified is an answer (`verification_failed` or `none`), not an exception.
- `Authority` must be one of the allowed origins of your active publishable key for identity; otherwise the signature is reported as failed.
- `Consume = true` debits the mandate only for a verified agent, with `SubjectRef`, and a signature with a nonce; otherwise `mandateConsumption.skippedReason` says why not. The same `IdempotencyKey` (a body field, not a header) returns the first answer (`replayed: true`) and never debits twice; the same key with another request is 409 `identity.agent_verify.idempotency_conflict`.
- The signed evidence (`proof.token`) and the signed mandate (`documentJws`) come back only when signed with an asymmetric key (`proof.verifiable`, `documentVerifiable` true).
- Mandates: `GetAsync(id)`, `ListAsync(new IdentityAgentMandateListFilters { Status = "active", Limit = 50, Cursor = page.NextCursor })`, `RevokeAsync(id, reason)`. A mandate that is not yours throws `LunixiApiException` with `StatusCode` 404 and `Code` `identity.agent_mandate.not_found` (`IdentityAgentErrorCodes`).
- Error messages name the field, never its value: signature headers and customer references stay out of them.

#### Action scope and two-step reservation

A mandate can list what the agent may do (`Actions`, codes from `IdentityAgentValues.Actions` such as `transfer.fast` or `account.transactions_read`, or your own `custom:<name>`), which tools it may call (`Tools`), on which host (`Audience`), how much per time window (`Velocity`) and above which amount the user must confirm (`ConfirmationAbove`). Mandates without these fields behave as before.

```csharp
var mandate = await lunixi.Identity.AgentMandates.CreateAsync(new IdentityAgentMandateCreateRequest
{
    Subject = new IdentityAgentMandateSubject { Id = "customer-42" },
    Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },
    Limits = new IdentityAgentMandateLimits { PerTransactionMax = "50000", TotalMax = "200000", Currency = "TRY" },
    Actions =
    [
        new IdentityAgentMandateAction
        {
            Code = "transfer.fast",
            Limits = new IdentityAgentActionLimits
            {
                PerTransactionMax = "25000",
                AllowList = new IdentityAgentActionAllowList { RecipientRefs = ["payee-001"] },
            },
        },
        new IdentityAgentMandateAction
        {
            Code = "account.transactions_read",
            Limits = new IdentityAgentActionLimits { DataScope = new IdentityAgentActionDataScope { AccountRefs = ["account-001"], LookbackDays = 90 } },
        },
    ],
    Tools = ["create_transfer", "read_transactions"],
    Velocity = [new IdentityAgentMandateVelocity { WindowSeconds = 86_400, MaxCount = 5 }],
    ConfirmationAbove = "20000",
    ValidUntil = DateTimeOffset.UtcNow.AddDays(30),
});
```

To debit only when your tool really ran, hold the amount first, then confirm or give it back:

```csharp
var toolArguments = new Dictionary<string, object?> { ["amount"] = "12500", ["currency"] = "TRY", ["recipient"] = "payee-001" };
var digest = IdentityAgentsClient.ArgumentsDigest(toolArguments);   // "sha256:…"

var evidence = await lunixi.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
{
    AgentProof = new IdentityAgentProof { HttpSignature = signature },
    Surface = "mcp",
    IdempotencyKey = "order-42-attempt-1",
    MandateId = mandate.GetProperty("id").GetString(), Amount = "12500", Currency = "TRY", SubjectRef = "customer-42",
    Context = new IdentityAgentVerifyContext { ToolName = "create_transfer", RecipientRef = "payee-001" },
    Action = "transfer.fast",
    ArgumentsDigest = digest,
    Reserve = true,
    ReserveTtlSeconds = 120,
});
// Present only when mandateReservation.performed is true and outcome is allowed.
var reservationId = evidence.GetProperty("mandateReservation").GetProperty("reservationId").GetString()!;

try
{
    await RunYourTransferToolAsync(toolArguments);
    await lunixi.Identity.Agents.CommitReservationAsync(reservationId, new IdentityAgentReservationCommitRequest
    {
        Amount = "12500", ArgumentsDigest = digest, IdempotencyKey = "order-42-commit-1",
    });
}
catch
{
    await lunixi.Identity.Agents.ReleaseReservationAsync(reservationId,
        new IdentityAgentReservationReleaseRequest { IdempotencyKey = "order-42-release-1" });
    throw;
}
```

- `Reserve = true` and `Consume = true` cannot be combined; `ReserveTtlSeconds` (10-900, default 300) needs `Reserve = true`. A hold that is neither committed nor released is given back when it expires.
- Commit and release answer `outcome` (`committed`, `released`, or why not: `reservation_expired`, `reservation_committed`, `reservation_released`, `amount_mismatch`, `arguments_mismatch`) with `applied`. A committed hold is never reversed. A reservation that is not found throws `LunixiApiException` with `StatusCode` 404 and `Code` `identity.agent_mandate.reservation_not_found`.
- With `Action`, `Amount` is no longer required with a mandate: actions that move no money (`account.balance_read`) send none. The context may carry `AccountRef`, `LookbackDays` (0-3660), `InstrumentRef` and `InstitutionRef` for actions limited by data scope or by an allow-list.
- `ArgumentsDigest(value)` is `sha256:` and the hex SHA-256 of the canonical JSON (RFC 8785) of the value; members are sorted, so key order does not matter. It accepts a `JsonElement`, a `JsonNode`, dictionaries with string keys, lists and integers. Whole numbers only (decided by value: `1.0` is `1`; a fraction is refused): pass amounts and decimals as strings, or it throws `LunixiConfigurationException`.
- The mandate is evidence: it does not start or stop a payment. Your own rule decides.
- Integrity: `Integrity = new IdentityAgentMandateIntegrity { RequireBodyBound = true }` makes the mandate refuse a call whose agent signature does not cover the request body (forward `ContentDigest` and `BodyDigest`, see below): nothing is debited or held and the reason is `body_not_bound`. `IdentityAgentMandateAction.RequireBodyBound` overrides it for one action type. The mandate answer shows `integrity` and `actions[].requireBodyBound` when set.

#### User confirmation with a passkey

When a mandate asks for the user's confirmation (an action with `RequiresConfirmation`, or an amount above `ConfirmationAbove`), the user confirms with a passkey on your own domain. Register the passkey's public key once, get a single-use challenge, let your page run the passkey prompt, then send the assertion.

```csharp
// Once, after the user created a passkey on your page: register its public key (a JWK).
await lunixi.Identity.AgentConfirmationKeys.RegisterAsync(new IdentityAgentConfirmationKeyRegisterRequest
{
    Subject = new IdentityAgentMandateSubject { Id = "customer-42" },
    CredentialId = credentialId,
    PublicKey = new Dictionary<string, string?> { ["kty"] = "EC", ["crv"] = "P-256", ["x"] = x, ["y"] = y },
    Algorithm = "ES256",
    RpId = "shop.example.com",
});

// A held amount, in three steps: reserve (VerifyAsync with Reserve = true) → confirm → your tool → commit.
var agents = lunixi.Identity.Agents;
var challenge = await agents.CreateReservationConfirmationChallengeAsync(reservationId, new IdentityAgentReservationChallengeRequest
{
    RecipientDisplay = "TR** **** **** **** **** **26",   // masked by you: at most 6 digits, not stored
});
var context = challenge.GetProperty("context");
if (!IdentityAgentsClient.VerifyConfirmationChallenge(challenge) ||
    context.GetProperty("reservationId").GetString() != reservationId || context.GetProperty("amount").GetString() != "12500")
{
    // Not bound to its context, or not the transaction you are about to run: do not prompt.
    await agents.ReleaseReservationAsync(reservationId, new IdentityAgentReservationReleaseRequest { IdempotencyKey = "order-42-release-1" });
    return;
}
// Your page first shows challenge.statement exactly as returned (action, amount, currency, recipient, agentPublisher).
// Only when the user accepts it does it call navigator.credentials.get({ publicKey: { challenge: <challenge.challenge,
// base64url-decoded>, rpId: "shop.example.com", allowCredentials: [...] } }) and post the result back to your server.
var confirmed = await agents.ConfirmReservationAsync(reservationId, new IdentityAgentReservationConfirmRequest
{
    IdempotencyKey = "order-42-confirm-1",
    Confirmation = new IdentityAgentConfirmation
    {
        ChallengeId = challenge.GetProperty("challengeId").GetString(),
        CredentialId = credentialId, ClientDataJSON = clientDataJson, AuthenticatorData = authenticatorData, Signature = signature,
    },   // all base64url
});
if (confirmed.GetProperty("outcome").GetString() != "confirmed")
{
    // confirmation_invalid (see confirmationReason), reservation_expired, …: do not run the tool.
    await agents.ReleaseReservationAsync(reservationId, new IdentityAgentReservationReleaseRequest { IdempotencyKey = "order-42-release-1" });
    return;
}
try
{
    await RunYourTransferToolAsync(toolArguments);
    // The hold is confirmed: the commit needs no assertion. The binding fields are optional; each is compared with the
    // confirmed hold only when given.
    await agents.CommitReservationAsync(reservationId, new IdentityAgentReservationCommitRequest
    {
        Amount = "12500", ArgumentsDigest = digest, IdempotencyKey = "order-42-commit-1",
        Currency = "TRY", Action = "transfer.fast", RecipientRef = "payee-001", AgentKeyId = "agent-key-2026-01",
    });
}
catch
{
    await agents.ReleaseReservationAsync(reservationId,   // the amount comes back
        new IdentityAgentReservationReleaseRequest { IdempotencyKey = "order-42-release-1" });
    throw;
}
var receipt = await agents.GetReservationReceiptAsync(reservationId);   // stored at commit
```

- The reservation challenge is derived: `challenge` = base64url(SHA-256(`serverNonce` bytes ‖ `contextDigest` bytes)) and `contextDigest` = SHA-256 of the canonical JSON of `context` (mandate, reservation, action, amount, currency, recipient hash when the hold has one, arguments digest, agent publisher, agent key, expiry). `IdentityAgentsClient.VerifyConfirmationChallenge(answer)` recomputes both and compares them in constant time; a context whose `typ` is not `agent_confirmation_context`, whose `v` is not 1 or with a member that is not a string or null does not verify, and `contextDigest` may be left out. It does not check that the context is your transaction, so compare `context` with your own record. `IdentityAgentsClient.ConfirmationContextDigest(context)` and `IdentityAgentsClient.DeriveConfirmationChallenge(serverNonce, contextDigest)` compute the two values on their own. Show `statement` (`action`, `amount`, `currency`, `recipient` when you sent one, `agentPublisher`) to the user before the passkey prompt, exactly as returned. A `RecipientDisplay` is sent as given (the server trims it). One that is longer than 128 characters, blank, carries a control character or more than 6 digits throws `LunixiConfigurationException` before sending (the message never carries the value).
- Commit binding: `Currency`, `Action`, `RecipientRef` (hashed by the server, never stored) and `AgentKeyId` (the `keyid` of the agent call that runs the tool) are checked only when given. A mismatch answers `outcome` `currency_mismatch`, `action_mismatch`, `recipient_mismatch` or `agent_key_mismatch` with `applied` false; the hold stays open.
- Receipt: `GetReservationReceiptAsync(reservationId)` returns the receipt stored at commit: `receipt` (the agent verification with `verificationId`, `bodyBound` and the signature digest; the hold; the user's confirmation with the credential hash, challenge, context and statement digests; the commit time), `receiptDigest` (SHA-256 of its canonical JSON), `signingAlg`, `verifiable`, and `receiptJws` / `signingKid` only when `verifiable` (asymmetric signature). After the customer's data was erased `receipt` is null and `subjectErasedAt` is set. A hold without a receipt (not committed) throws `LunixiApiException` with `StatusCode` 404 and `Code` `identity.agent_mandate.receipt_not_found`.

- `ConfirmReservationAsync` verifies the assertion and records it on the hold; the hold stays `reserved` (same expiry) and can still be released. Its `outcome` is `confirmed` (already confirmed: `confirmed` with `applied` false), `confirmation_invalid` with `confirmationReason`, `reservation_expired`, `reservation_committed` or `reservation_released`. You can also send the assertion directly with the commit (`IdentityAgentReservationCommitRequest.Confirmation`).
- Commit, confirm and release answers always carry `userConfirmed` (a verified confirmation is recorded on the hold). When the mandate itself was confirmed with a passkey, a verify that debits or holds reads `agent.mandate.userConfirmed: true`; that is not a confirmation of this use.

- A mandate itself can be confirmed: `AgentMandates.CreateConfirmationChallengeAsync(request)` with the exact request you will create, then `AgentMandates.CreateAsync` with the same request and `Confirmation`. The mandate then reads `userConfirmation` (`method` `passkey`, `confirmed`, `confirmedAt`, `credentialIdHash`). An assertion that does not verify is 400 `identity.agent_mandate.confirmation_invalid` with `details.reason` (`IdentityAgentValues.ConfirmationReasonCodes`).
- When a hold needs confirmation, a commit without it answers `confirmation_required` and the hold stays open; a one-step debit (`Consume = true`) is refused with `confirmation_required`, so use reserve → confirm → commit.
- `AgentConfirmationKeys.ListAsync(new IdentityAgentConfirmationKeyListRequest { Subject = …, Status = "active" })` (the customer id travels in the body), `RevokeAsync(keyId)`. The public key and the raw credential id are never returned.
- `AgentMandates.ListReservationsAsync(mandateId, new IdentityAgentReservationListFilters { Status = "reserved" })` lists a mandate's holds with their state.
- The SDK checks the shape and sizes of the assertion only; Lunixi verifies it against the registered key.

#### Body binding, policy recommendation and verification records

If the agent's signature covers the request body (`content-digest`), forward the `Content-Digest` header and the digest of the body you received; the raw body is never sent:

```csharp
var body = await ReadRawBodyAsync(httpContext.Request);   // the bytes as they arrived
var signature = new IdentityAgentHttpSignature
{
    Method = request.Method, Authority = request.Host.Value, Path = request.Path,
    Signature = request.Headers["Signature"], SignatureInput = request.Headers["Signature-Input"],
    SignatureAgent = request.Headers["Signature-Agent"],
    ContentDigest = request.Headers["Content-Digest"],
    BodyDigest = IdentityAgentsClient.ContentDigest(body),   // "sha-256=:<base64>:"
};
```

- The answer carries `bodyBound` (and `bodyDigestAlgorithm` when bound). `ContentDigest(body)` hashes bytes as they are and a string as UTF-8.
- When you chose an agent policy in the panel (`strict`, `balanced` or `observe`), verify answers carry `recommendation` (`decision` `allow`, `deny` or `require_confirmation`, `reasonCodes`, `policy`, `policyVersion`; with `observe` also `wouldDecide`). It is advice about the agent's call: it never starts or stops a payment and is not a fraud decision; your own rule still decides. A hold made by the call stays held until you release it. `Agents.GetPolicyAsync()` reads the chosen policy (changed in the panel only).
- `Agents.ListVerificationsAsync(new IdentityAgentVerificationListFilters { Recommendation = "deny", CreatedFrom = from })` and `Agents.GetVerificationAsync(verificationId)` read the durable record of every verification; a record that is not found throws with `StatusCode` 404 and `Code` `identity.agent_verification.not_found`.

#### Agent sessions

An agent can log in with the user's mandate instead of the user's password. `OpenSessionAsync` verifies the agent's signature, debits one `auth.login` from the mandate and opens a short-lived session bound to the mandate, the customer and the agent (publisher and signing key). On each later call, `IntrospectSessionAsync` (or `VerifyAsync` with `SessionToken`) tells whether the session is still valid and whether the calling agent is the one that opened it. Lunixi only records the session and reports its state: whether to let the agent in is your decision, and your own site session is not touched.

```csharp
var agents = lunixi.Identity.Agents;

// Login: the agent signed its login request to your server.
var login = await agents.OpenSessionAsync(new IdentityAgentSessionOpenRequest
{
    AgentProof = new IdentityAgentProof { HttpSignature = loginSignature },
    Surface = "mcp", MandateId = mandateId, SubjectRef = "customer-42", IdempotencyKey = "login-42-0001",
    TtlSeconds = 900, IdleTimeoutSeconds = 300,
    Context = new IdentityAgentSessionContext { ToolName = "login" },
});
var session = login.GetProperty("session");
if (!session.GetProperty("opened").GetBoolean())
    return RefuseLogin(session.GetProperty("reason").GetString());   // gate on session.opened, not on HTTP 200
if (session.GetProperty("tokenReturned").GetBoolean())
{
    // The token is returned once. Keep it on your server (encrypted at rest), never in a URL or a log.
    await sessionStore.SaveAsync("customer-42", session.GetProperty("id").GetString()!, session.GetProperty("token").GetString()!);
}

// Each later agent call: the agent presents the token; check it with the signature of this call.
var state = (await agents.IntrospectSessionAsync(new IdentityAgentSessionIntrospectRequest
{
    SessionToken = presentedToken,
    AgentProof = new IdentityAgentProof { HttpSignature = callSignature },
})).GetProperty("session");
if (state.GetProperty("status").GetString() != "active" ||
    !state.TryGetProperty("binding", out var binding) || binding.GetString() != "matched")
    return RefuseCall();   // ended, expired, not_found, or another agent presented the token

// Logout.
await agents.EndSessionAsync(session.GetProperty("id").GetString()!, new IdentityAgentSessionEndRequest { EndReason = "logout" });
```

- The mandate must be created with action catalog version 2 or later and allow `auth.login` (`IdentityAgentValues.Actions`: `auth.login`, `auth.token_refresh`, `auth.logout`, `auth.signup`, `auth.password_reset`, `auth.session_list`; nature `access`). A mandate created earlier answers `opened: false` with `catalog_version_unsupported`; a mandate with 10 open sessions, `session_limit`.
- A replay with the same `IdempotencyKey` returns the same session id with `tokenReturned: false` and no `token` (`replayed: true`): use the token of the first answer. `TtlSeconds` is 60-86400 (default 900) and never past the mandate's `validUntil`; `IdleTimeoutSeconds` is 60-3600 and is renewed on every valid use.
- `VerifyAsync` with `SessionToken` answers `session` (`status`, `binding`) and does not debit or hold when the session is not active (`session_not_active`) or the calling agent did not open it (`session_binding_mismatch`); with an agent policy these are also recommendation reason codes. `ListVerificationsAsync(new IdentityAgentVerificationListFilters { SessionId = id })` filters the records, and each record carries `sessionId`.
- `IntrospectSessionAsync` answers `not_found` for an unknown token and for another merchant's token alike. `binding` (`IdentityAgentValues.SessionBindings`) is present only when you sent `AgentProof`.
- `RefreshSessionAsync(sessionId, new IdentityAgentSessionRefreshRequest { IdempotencyKey = …, TtlSeconds = … })` extends an active session (the token does not change; the mandate must allow `auth.token_refresh`); `refreshed: false` is an answer with a `reason`. `EndSessionAsync(sessionId[, request])` is idempotent (`ended: false` when already over); `EndReason` is `logout` (default) or `ended_by_merchant`. Revoking the mandate or erasing the customer ends its sessions at once.
- `AgentMandates.ListSessionsAsync(mandateId, new IdentityAgentSessionListFilters { Status = "active" })` lists the sessions of a mandate (never the token).
- The token never appears in an exception message, a URL or `IdentityAgentSessionIntrospectRequest.ToString()`. The answer of `OpenSessionAsync` is a `JsonElement` that holds the token: do not log it.

#### One customer's mandates

`AgentMandates.SearchAsync` lists every mandate one customer granted (delegated mandates of the same customer included), newest first, as a `LunixiPage` like `ListAsync`. The customer id travels in the request body, never in a URL, and Lunixi does not store it.

```csharp
var search = new IdentityAgentMandateSearchRequest { SubjectRef = "customer-42", Status = "active", Limit = 50 };
var page = await lunixi.Identity.AgentMandates.SearchAsync(search);
foreach (var mandate in page.Items) Show(mandate.GetProperty("id").GetString());
// next page: the same request with Cursor = page.NextCursor while page.HasMore
```

#### Emergency stop and bulk revoke

The emergency stop suspends every agent operation of your account at once; bulk revoke withdraws every mandate of one customer or of one agent publisher.

```csharp
var agents = lunixi.Identity.Agents;
var mandates = lunixi.Identity.AgentMandates;

// Stop: no agent debit, hold, confirmation, commit, session opening or refresh until you resume.
await agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = true, Reason = "suspected agent abuse" });

// Revoke every mandate of one customer (or IssuerId: every mandate granted to one publisher), 500 per call.
var revokeAll = new IdentityAgentMandateRevokeAllRequest { SubjectRef = "customer-42", Reason = "customer_request" };
JsonElement result;
do result = await mandates.RevokeAllAsync(revokeAll);   // the same request again while hasMore is true
while (result.GetProperty("hasMore").GetBoolean());

// Resume.
await agents.SetEmergencyStopAsync(new IdentityAgentEmergencyStopRequest { Suspended = false });
```

- While the stop is on, a debit or hold answers `agent_operations_suspended` (mandate outcome, `mandateConsumption.skippedReason`), commit and confirm answer the outcome `agent_operations_suspended` with the hold left open, and opening or refreshing a session is refused with the same reason. `VerifyAsync` still returns evidence about who the agent is; with an agent policy the recommendation is `deny` with `agent_operations_suspended`. Ending sessions, revoking mandates and releasing holds keep working.
- `Reason` is required when turning the stop on (at most 256 characters, not blank; refused before sending otherwise); a blank reason is not sent when turning it off. Setting the current state again changes nothing (`changed` false). `GetEmergencyStopAsync()` answers who changed it, when and why, with recent changes; policy history entries written by the stop carry `change: "emergency_stop"`.
- `RevokeAllAsync` takes exactly one of `SubjectRef` and `IssuerId` (refused before sending otherwise). Each mandate is revoked like `RevokeAsync`: its open holds are released (`releaseReason` `mandate_revoked`), its sessions end and its delegated mandates are revoked too. At most `IdentityAgentValues.RevokeAllBatchLimit` (500) mandates per call.

#### Delegation chains

A mandate created with `Delegation = new IdentityAgentMandateDelegation { Allowed = true, MaxDepth = 2 }` lets its agent hand a narrower mandate to another publisher's agent. You create the delegated mandate on behalf of the delegating agent, forwarding that agent's signature:

```csharp
var child = await lunixi.Identity.AgentMandates.CreateDelegationAsync(parentMandateId, new IdentityAgentMandateDelegationRequest
{
    Mandate = new IdentityAgentMandateCreateRequest
    {
        Subject = new IdentityAgentMandateSubject { Id = "customer-42" },
        Agent = new IdentityAgentMandateAgent { IssuerId = "partner-agent.example" },   // the publisher receiving the delegation
        Limits = new IdentityAgentMandateLimits { PerTransactionMax = "10000", TotalMax = "50000", Currency = "TRY" },
        ValidUntil = DateTimeOffset.UtcNow.AddDays(7),
    },
    AgentProof = new IdentityAgentProof { HttpSignature = delegatingAgentSignature },   // verified like VerifyAsync, replay-protected
    IdempotencyKey = "delegate-0001",
});
// child: parentMandateId, rootMandateId, depth, delegatedByIssuerId, replayed
```

- The delegated mandate must fit inside its parent: same customer and currency, scope a subset, every limit at most the parent's, validity inside the parent's, depth at most `delegation.maxDepth` (1-3; the root is depth 0). Constraints you leave out (count, lists, tools, actions, windows, confirmation threshold, body rule) are inherited from the parent by the server; the money limits follow the same rule as a create (left out only for catalog actions alone). Every use of the delegated mandate also counts against every ancestor; a refusal anywhere in the chain carries `refusedByMandateId` (and reasons `parent_not_active`, `issuer_inactive`).
- A refusal throws `LunixiApiException` with 400 and `IdentityAgentErrorCodes.MandateDelegationRefused`; `details.field` and `details.reason` (`IdentityAgentValues.DelegationRefusalReasons`) say why. A delegated mandate takes no passkey `Confirmation`.
- `GetChainAsync(mandateId)` answers the ancestors (root first) and the direct delegated mandates (ids, depth, status, publishers only). `ListAsync(new IdentityAgentMandateListFilters { ParentMandateId = id })` pages through the direct delegated mandates. The receipt of a hold committed under a delegated mandate carries `chain`; an ancestor's reservation list shows the mirror of that hold with `delegatedFromMandateId`.

#### Mandates that move no money

When every action of a mandate moves no amount (data reads, access, settings), `Limits` may be left out:

```csharp
await lunixi.Identity.AgentMandates.CreateAsync(new IdentityAgentMandateCreateRequest
{
    Subject = new IdentityAgentMandateSubject { Id = "customer-42" },
    Agent = new IdentityAgentMandateAgent { IssuerId = "agent.example" },
    Actions = [new IdentityAgentMandateAction { Code = "account.balance_read" }, new IdentityAgentMandateAction { Code = "account.transactions_read" }],
    ValidUntil = DateTimeOffset.UtcNow.AddDays(30),
});
```

- `PerTransactionMax`, `TotalMax` and `Currency` go together. Leaving them out needs `Actions` made of catalog codes only (`IdentityAgentValues.Actions`, no `custom:` or unknown code), and then `ConfirmationAbove` and `Velocity[].MaxAmount` are refused before sending; which catalog actions carry no amount is the server's decision. Such a mandate refuses any use with an amount (`amount_not_allowed`), and its answer has `limits.perTransactionMax`, `totalMax` and `currency` null: check `ValueKind` before reading them.

#### Trust layers and agent history

"Verified" is not the same as "trusted": a verified publisher signature says who the agent is, not that it behaves well. Ask `VerifyAsync` to name the layers separately, and to add the facts your account has about the publisher:

```csharp
var evidence = await lunixi.Identity.Agents.VerifyAsync(new IdentityAgentVerifyRequest
{
    AgentProof = proof, Surface = "mcp", IdempotencyKey = "order-42-verify",
    Include = ["trust", "agentHistory"],
});
// trust: publisher (verified | unverified | failed), session, bodyBound, userConfirmed, history
// agentHistory: issuerId, firstSeenAt, lastSeenAt, last24h / last30d counts, windowCapped (null when unknown)
```

- History is facts, not a score: first and last seen, verifications and failed proofs for the last 24 hours and 30 days (this call excluded); no customer data. It does not change the recommendation. With more than 10,000 verifications in 30 days `windowCapped` is true and the 30-day counts are a lower bound.
- `Agents.GetIssuerHistoryAsync("agent.example", "agent-key-2026-01")` answers the full facts of one publisher registered for your account (also mandate refusals by reason, invalid confirmations, ended sessions by reason). The issuer id is percent-encoded in the path. A publisher that is not registered throws with 404 and `IdentityAgentErrorCodes.HistoryIssuerNotFound`.

#### Agent endpoint domains and the publisher directory

If your MCP or API server answers on a host that is not one of the origins of your identity publishable keys, register it as an agent endpoint domain; the agent signature's `@authority` may then be that host. Passkey origins are not affected.

```csharp
var agents = lunixi.Identity.Agents;
await agents.AddEndpointDomainAsync(new IdentityAgentEndpointDomainRequest { Domain = "mcp.shop.example" });
var domains = await agents.ListEndpointDomainsAsync();   // items, maxItems
await agents.RemoveEndpointDomainAsync(domainId);

// Known agent publishers curated by Lunixi: enable one instead of registering it by hand.
var directory = await agents.ListPublisherDirectoryAsync();   // items
await agents.EnablePublisherDirectoryEntryAsync("example-agent");
await agents.DisablePublisherDirectoryEntryAsync("example-agent");
```

- A domain is a host with an optional port (`api.shop.example:8443`): no scheme, path, wildcard, user info, whitespace or IP address, at least two labels. One the server would refuse throws `LunixiConfigurationException` before sending (`IdentityAgentValues.EndpointDomainRejections` lists the reasons). Adding a registered domain again answers `added` false. At most 50 per account: one more is 409 `EndpointDomainLimitReached`.
- Enabling a directory entry is idempotent (`changed` false). A suspended entry is 409 `PublisherDirectoryEntrySuspended`; a publisher you registered by hand, 409 `PublisherDirectoryIssuerConflict`; an unknown entry, 404. When Lunixi suspends an entry, the publisher becomes inactive for every account that enabled it (no verification, mandate debits stop with `issuer_inactive`).

## Marketplace sub-dealers

```csharp
MarketplaceSeller[] sellers = [new("dealer-a", "60000"), new("dealer-b", "40000")];
var intent = await lunixi.Marketplace.CreateCheckoutIntentAsync(
    new CreateIntentRequest("100000", "TRY", "ORDER-7")
    {
        Buyer = buyer, BillingAddress = billingAddress, // order details as in the checkout example
        BasketItems = [new BasketItem("SKU-7", "Gift card", "100000", "VIRTUAL") { Category1 = "Digital" }],
    }, sellers, MarketplaceSellerPolicies.AllOrNothing, persistedIntentKey);

var dealer = await lunixi.Marketplace.CreateDealerAsync(new { legalName = "Acme Ltd", dealerType = MarketplaceDealerTypes.LegalEntity });
var link = await lunixi.Marketplace.OnboardingTokenAsync(dealer.GetProperty("id").GetString()!);
var onboardingUrl = MarketplaceDealerOnboarding.Url(link);
```

`lunixi.Marketplace` sends split charges across sub-dealers and runs the dealer lifecycle (create, bulk create, list, status, onboarding link, application, terms, contract, activation, KYC result), commissions (rules, preview, resolve), payouts (create, mark paid, bulk mark paid), the payout ledger, transactions and the hash-chained audit log. The split charges (`CreateCheckoutIntentAsync`, `ChargeMarketplaceCard2dAsync`, `ChargeMarketplaceCard3dAsync`, `ChargeMarketplaceCardAsync`) are signed per request and take an optional `Idempotency-Key`; the other routes are bearer-only. The seller legs must add up to `amount` and a card charge needs its commercial context (`MarketplaceRoutes.ChargeRequiredFields`), or nothing is sent. Card data is sent as given and never placed in an error message; prefer the hosted checkout intent, since a direct card charge is PCI DSS SAQ-D scope. An intent answer without a token or form throws `MarketplaceCheckoutException`.

## Coverage and explicit transport

| Surface | .NET 1.0.1 |
| --- | --- |
| Hosted intents, payment status/list, capture/refund/void, methods | Typed clients |
| BIN, installment options, card taxonomy, stored cards, marketplace intents, payment analytics | Typed `lunixi.Payments` methods |
| Payment links, including the QR image and link-image upload | `lunixi.PaymentLinks` |
| Physical POS payments, reversals, reports, end-of-day runs and management (stores, registers, terminals, devices, device keys, end-of-day policy) | `lunixi.PhysicalPos`, `lunixi.PhysicalPosManagement` |
| Payments with any method, payment actions, bank transfer exceptions, promissory notes (including the PDF) | `DirectMethodPaymentRequest` and typed `lunixi.Payments` methods |
| Türkiye address dictionary | `lunixi.Reference` |
| Split creation/status/list/refund and payment actions | Validated JSON DTO and typed client methods; rollout dependent |
| Fraud decisions, transaction event ingest (single and batch), decision logs | `lunixi.Fraud` |
| Webhooks | `WebhookVerifier`, `IWebhookReplayStore`, `WebhookProcessor` |
| Wallet: end users, wallets, transfers, withdrawals, top-ups, payments, QR codes, bulk payouts | `lunixi.Wallet` |
| Bank accounts (banks, connections, accounts, balances, transactions), outgoing transfers and route preview, saved recipients, currency exchange, POS accounts (bank records) | `lunixi.BankConnect`, `.Transfers`, `.TransferRecipients`, `.Fx`, `.PosAccounts` |
| Sanctions screening, ongoing monitoring, entity intelligence, deny list | `lunixi.Sanction` |
| Insurance products, quotes, orders, premium payment, policies and their PDFs, leads, reconciliation | `lunixi.Insurance` |
| Subscriptions with plans, customers, saved cards, invoices, the customer portal, products, features, add-ons and usage | `lunixi.Subscriptions` and its sub-clients |
| KYC, KYB and evidence sessions; identity signals (device and account linking) | `lunixi.Kyc`, `lunixi.Identity` |
| Marketplace split charges, sub-dealers, commissions, payouts, audit log | `lunixi.Marketplace` |
| Other public JSON APIs | `SendAsync` with explicit documented route/body; no typed parity claim |
| Other binary downloads, multipart uploads, browser checkout-session APIs | Not implemented by this JSON transport |

```csharp
var plans = await lunixi.Subscriptions.Plans.ListAsync(new Dictionary<string, object?> { ["pageSize"] = 25 });
var decision = await lunixi.Fraud.EvaluateAsync(new FraudEvaluateRequest(new
{
    transactionRef = "ORDER-1001", subjectType = "CUSTOMER", subjectId = "customer-1",
}));
```

Generic requests are signed by default and restricted to `/api/v1/` (and the subscription portal routes under `/api/panel/v1/subscriptions/portal/`) on the configured HTTPS origin. Consult the product's public DTO and scope documentation. Product validation remains the caller's responsibility; supply its required stable idempotency key explicitly. Generic transport never grants an unavailable product or an API scope.

## Verify exact webhook bytes

```csharp
var verifier = new WebhookVerifier(webhookSecret);
LunixiWebhook webhook = verifier.Verify(rawRequestBytes, requestHeaders);
// Commit event-id dedupe and validated order changes in the SAME database transaction.
```

The v2 verifier checks HMAC-SHA256 of `eventId.timestamp.rawBody`, constant-time rotated-signature comparisons, timestamp freshness (±300 seconds), envelope/header event-id binding and event-type binding. It rejects missing/duplicated critical headers and legacy-only signatures. `TimeProvider` permits deterministic tests without disabling freshness. `Data` remains untrusted for your business rules until payment/order references, amount, currency, merchant context and event semantics are matched.

Implement `IWebhookReplayStore` with durable atomic acquire/complete/release and fencing tokens when using `WebhookProcessor`. A completed duplicate is skipped; busy leases must return a retriable failure, body-hash conflicts must be rejected, and handler failures release the lease. **Handlers still need idempotent domain writes**; a generic coordinator cannot atomically commit your database and another external service. Prefer one database transaction for inbox + order updates. Retain event IDs at least seven days; dashboard replay can deliver older events, so retain domain idempotency records longer as required.

## ASP.NET Core sample

[samples/AspNetCore](samples/AspNetCore) is a runnable application with a real SQLite database, server-priced demo order, authenticated checkout endpoint, persisted attempt keys, strict raw-body verification and an atomic webhook-inbox/order update. It contains no mock payment-success endpoint. The browser return cannot mark an order paid. Read its setup and limitations before adapting it.

## Errors and retries

Catch `LunixiValidationException` (400/422), `LunixiRateLimitException` (429), `LunixiApiException` and `LunixiTransportException`. Gateway errors expose `Code`, `RequestId` and `RetryAfterSeconds`; bodies are available only for explicit inspection. Error messages omit upstream messages, secrets and customer input. Rate limits are not retried automatically.

Financial writes may have completed even when a connection times out. `OutcomeMayBeUnknown` identifies SDK transport failures on writes. Reconcile status and reuse the **original persisted operation key**. Caller cancellation may surface as `OperationCanceledException` and also leaves a write outcome uncertain. Never generate a new key merely because a request timed out. Normal gateway idempotency retention is 24 hours; after its retention window reconcile before resubmitting. The client uses a new signature nonce per attempt while retaining exactly the same body and key.

## Build and verification

Install the .NET 8 SDK/runtime (a newer SDK can compile the library; the sample/test host runs on .NET 8).

```bash
dotnet restore tests/Lunixi.Sdk.Tests/Lunixi.Sdk.Tests.csproj --locked-mode
dotnet build tests/Lunixi.Sdk.Tests/Lunixi.Sdk.Tests.csproj -c Release --no-restore
dotnet test tests/Lunixi.Sdk.Tests/Lunixi.Sdk.Tests.csproj -c Release --no-build
dotnet format tests/Lunixi.Sdk.Tests/Lunixi.Sdk.Tests.csproj --verify-no-changes --no-restore
dotnet list tests/Lunixi.Sdk.Tests/Lunixi.Sdk.Tests.csproj package --vulnerable --include-transitive
dotnet pack src/Lunixi.Sdk/Lunixi.Sdk.csproj -c Release --no-restore -o artifacts
```

Tests use offline HTTP handlers, a Node.js Ed25519/JSON.stringify fixture, existing cross-SDK webhook vectors, and a real ASP.NET Core TestServer + SQLite database. CI runs on Linux, Windows and macOS. No live charge is made by the test suite.

[Changelog](CHANGELOG.md) · [Contributing](CONTRIBUTING.md) · [Security](SECURITY.md) · [MIT license](LICENSE)

## Merchant-page integration example

The runnable ASP.NET Core sample now exposes authenticated `POST /checkout/{orderId}/form` for embedded HTML by default; `?mode=hosted` uses the validated backend URL. The existing `/checkout/{orderId}` JSON contract is retained. `Lunixi.AspNetCoreSample.CheckoutPresentation` contains the renderer and URL validator. `DEMO_API_TOKEN` remains strictly server-to-server: never send it to browser JavaScript. Your merchant checkout controller must authenticate the customer, verify order ownership and native CSRF before proxying/rendering this response. This sample does not implement customer login or a production tenant authorization model.

Before upgrading from 0.x, follow [the money-string migration](MIGRATION-1.0.md).

### Card rewards

See [Card rewards](docs/card-rewards.md) for signed balance queries, approved reward selections on direct or split payments, and allocation reporting.
