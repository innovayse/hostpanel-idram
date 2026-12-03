# Changelog

All notable changes to this plugin are written here. The project follows [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.4.0] - 2026-12-03

A minor release. The SDK moves from 3.11.0 to 3.19.0, and `minHostVersion` is now 0.12.0, the first host release that ships `Hostpanel.Sdk` 3.19.0. The manifest now names the pinned package in `sdkPackageVersion`.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.19.0 (pinned to `[3.19.0]`). Behaviour does not change.
- `plugin.json` declares `sdkPackageVersion` 3.19.0, and the manifest test checks it.

### Still open (tracked in the issue)

- Refunds still answer `NotSupportedException`: SDK 3.19.0 has no way for a payment plugin to declare that it does not refund, and Idram's merchant API has no refund call.
- The shared building blocks for callback-only wallet plugins (ledger, form body parsing, description cleaning) are not in SDK 3.19.0 either, so the plugin keeps its own copies.

## [1.3.0] - 2026-11-21

A minor release. `minHostVersion` stays 0.8.0.

### Added

- After a confirmation is verified and recorded, the plugin asks the host to read the order now (`IPluginHostPaymentApi.RequestOrderReadAsync`), so the payment settles within a moment instead of at the host's next poll. The plugin still never settles a payment itself: the host reads the paid record through `GetStatusAsync`. A host without that capability, or a request that fails, changes nothing, and Idram still gets its `OK`. A pre-check and a refused confirmation send no request, and a repeated confirmation sends it again, which the host treats as a safe repeat.

## [1.2.0] - 2026-11-21

A minor release. The SDK moves from 3.7.0 to 3.11.0, and `minHostVersion` is now 0.8.0, the first host release that ships `Hostpanel.Sdk` 3.11.0, because the plugin now calls `PluginMoney`, and because with its own legacy refund override removed the type fails to load on an older host, where that member is abstract.

### Changed

- The plugin is built on `Hostpanel.Sdk` 3.11.0.
- The `EDP_AMOUNT` text is written and read with `PluginMoney` of the SDK, using the decimals of the dram, instead of a fixed factor of 100 and a two decimal format. The plugin keeps only the rule that an Idram amount is positive. A confirmation amount such as `10.` or `.5`, which Idram does not send, is now refused as not a plain decimal amount.
- The old `RefundAsync(string, long, CancellationToken)` override is removed. The refusal, with its pointer to the Idram merchant cabinet, now sits on `RefundAsync(RefundInstruction, CancellationToken)`, the overload the host calls.

## [1.1.0] - 2026-11-20

### Added

- `EDP_EMAIL` is sent with the payment form when the host knows the payer's e-mail address (`PaymentInstruction.PayerEmail`), so Idram can send the payer a receipt. An address that is missing or not a plain address is left out, and a payment is never refused over it. `IdramPayerEmail` holds the rule.
- `PluginLocalesTests`: every text key of a setting exists in English, Russian and Armenian, and no locale holds a key nothing uses.

### Changed

- The payment form is posted. `CreatePaymentAsync` returns a form post session (`PaymentSession` with a `PaymentFormPost`), where it returned a GET address with the fields in a query string, which Idram may refuse. The plugin now needs a host that serves form post sessions, so `minHostVersion` is 0.5.0.
- The plugin takes the host's data store in its constructor and keeps all state there. The amount asked for is recorded in the store when a payment starts (and removed when Idram confirms it, or after 30 days, the longest time the store allows, on a host whose store can expire values), so the amount check of the pre-check and the confirmation runs on every instance of the host and after every restart. `GetStatusAsync` reads the paid record from the store, so a paid order no longer stays `Pending` after a restart or on a second instance.
- `BuildRedirectForm` is now the internal `BuildFormPost` and returns the SDK's `PaymentFormPost`. `HandleCallbackAsync` no longer takes a store.
- The README no longer says the SDK cannot post a form or that callbacks are not served for payment plugins, and its step 3 is no longer written twice.

### Removed

- The static in-memory order book (`SharedBook`, the old `IdramOrderBook`), `IdramOrderState`, the `IdramOrderRecord` members that only the memory book used, and `IdramRedirectForm` with `ToQueryUrl`: nothing uses them any more.

## [1.0.4] - 2026-11-12

### Changed

- The paid-order ledger records an order with one conditional write (`IPluginStoreAdvanced.SetIfAbsentAsync`) when the host supports it, so two callbacks for one order at the same instant cannot both record it. A host without that capability keeps the read and write path. No other behaviour changes.
- Adopted `Hostpanel.Sdk` 3.7.0 (pinned to `[3.7.0]`).

## [1.0.3] - 2026-11-12

### Removed

- `IIdramOrderBook.TryConfirm` and its implementation and tests. Nothing called it: a confirmation is decided by the durable ledger (`IdramPaidLedger`) and the order book only caches the result through `MarkPaid`. No behaviour changes.

## [1.0.2] - 2026-11-11

### Added

- Marketplace listing: three screenshots (a branded hero with the official logo, the settings screen and the invoice payment screen) in `screenshots/`, shipped in the package next to the cover. The editable sources are in `design/`. Only generic example data is shown.
- The manifest is complete for the marketplace: `minHostVersion` 0.4.0 (the host range), `permissions` (an empty list: the plugin needs no process, raw socket, reflection emit, native or file system access), `license` (Proprietary), `documentationUrl` and `supportUrl`. `ReleaseMetadataTests` pins these members.
- `CHANGELOG.md` is shipped inside the signed package, so the marketplace reads the release notes of each version from its `## [x.y.z]` section. The release workflow stops when the tagged version has no such section of at least 10 characters, and `ReleaseMetadataTests` checks the same in the tests.

## [1.0.1] - 2026-11-08

### Added

- The release workflow uploads the signed package to the plugin marketplace after the GitHub release. It needs the `HOSTPANEL_PLUGINS_API_KEY` environment secret and the `HOSTPANEL_PLUGINS_API_URL` variable (organization or repository level, an `innovayse.com` https origin with no path, port or user info) and refuses to run without them. A re-run reuses the existing release and uploads its signed zip after checking its sha256, treats an already published version as success only when the marketplace sha256 matches, and a manual run with a tag input retries just the upload.
- Marketplace listing: `tags` in `plugin.json` (payments, wallet, armenia, idram) and a cover image. The cover is `screenshots/idram-cover.webp`, which the package carries in its `screenshots` folder so the marketplace shows it; its editable source is `design/idram-cover.svg`. The package check and the release staging now include it, and `PluginListingTests` pins the tags and the image.
- The callbacks are served through the SDK: the manifest declares `/precheck` and `/confirmation` under `api.callbacks`
  and the `endpoints` capability, and `IdramPaymentGateway` implements `IPluginEndpoints`, answering with
  `PluginReply.Raw` (`200`, `text/plain`, `OK` or `REJECTED`) after the checksum verification that was already written.
- Confirmed payments are recorded in the host's plugin data store (`IdramPaidLedger`, one key per order), so a restart
  forgets nothing and several host instances agree on what was paid. The in-memory book remains for the amount asked
  for and the status poll, which the SDK gives no store.
- `RefundAsync(RefundInstruction, CancellationToken)`. Idram has no refund call and so no idempotency key; it states
  that and refuses like the other overload.

- `PAYMENT_URL` is checked before a payer is sent anywhere: it must be an absolute `https` address on an Idram host
  (`banking.idram.am`), with no credentials in it and the default port. Anything else is a configuration error that
  names the setting and not the value.

### Changed

- Built against `Hostpanel.Sdk` `[3.0.0]` (the package was `Innovayse.SDK`); `nuget.config` keeps nuget.org as the only
  active source and carries a commented-out local source for verifying an unreleased SDK.
- `IdramPaymentGateway.HandleCallback` (synchronous, form in) is replaced by `HandleAsync(PluginCall, ...)`.
- A pre-check or confirmation for an order this instance did not start is judged on the ledger and the checksum instead
  of being refused, so a second instance or a restart can take the payment. An order this instance did start still
  has its amount checked.
- `IdramOrderRecord` no longer prints the payer's account in its generated text.
- A description cut to the length limit no longer splits a surrogate pair.
- The status words and the language codes are named constants instead of literals.
- `release.yml` keeps the signing secrets in the signing step only and refuses a tag whose commit is not on `main`.

### Removed

- `IdramRedirectForm.ToAutoSubmitHtml`, which nothing used, and the unused `Microsoft.Extensions.Http` package pin.

- The code is organised in three layers (Domain, Application, Infrastructure) under the namespace
  `Innovayse.Hostpanel.Plugins.Idram`, and the manifest entry point names the new type. The plugin is published by Innovayse,
  the manifest author is Innovayse and the repository is proprietary.
- Central package versions, the shared `.editorconfig`, a layer architecture test, the house rules in `rules/`,
  `ci.yml` and a `release.yml` that signs with a signer pinned by `HOSTPANEL_SIGNER_REF`.

## [1.0.0] - unreleased

- Idram payment gateway plugin for Hostpanel, built against Innovayse SDK 2.0.0 with a version 2 manifest.
- Typed settings: merchant account (`EDP_REC_ACCOUNT`), secret key (stored as a secret), payment page language and an optional payment form address.
- Merchant redirect form (`EDP_LANGUAGE`, `EDP_REC_ACCOUNT`, `EDP_DESCRIPTION`, `EDP_AMOUNT`, `EDP_BILL_NO`).
- Pre-check and payment confirmation callbacks with `EDP_CHECKSUM` verification, amount and account checks and idempotent retries.
- Not yet verified against the Idram test environment. See the README, "Assumptions to verify in the sandbox".
