# Hostpanel Idram plugin

[Hostpanel](https://github.com/innovayse/hostpanel) |
[Documentation](https://hostpanel.innovayse.com/docs/) |
[Payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) |
[Idram on the plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/idram) |
[Discord](https://discord.gg/NfqTkyTgD)

**Where to get it.** This plugin has its own page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/idram). **Configuration.** The settings are listed below. For how payment gateways are set up and how online payments are confirmed, see the [payment gateway guide](https://hostpanel.innovayse.com/docs/payments/gateways) in the Hostpanel documentation.

A payment gateway plugin that lets a [Hostpanel](https://github.com/innovayse/hostpanel) client pay an invoice from an
Idram wallet, published by Innovayse. It is an external plugin: a class library built against the published
[`Hostpanel.Sdk`](https://www.nuget.org/packages/Hostpanel.Sdk) package (pinned to `[3.19.0]`), shipped as a signed ZIP.
The manifest's `sdkVersion` of `1.0` is the plugin contract level the host checks, not the version of the SDK package:
the package is at 3.19.0 while the contract level it implements is still 1.0.

Proprietary, all rights reserved by Innovayse. See `LICENSE`.

## What it does
1. **Start.** `CreatePaymentAsync` records the order in the host's plugin data store (the amount asked for, kept for 30
   days when the store can expire values) and returns a form post session: the host renders the Idram merchant form
   and the payer's browser posts it to Idram. The form carries `EDP_LANGUAGE`, `EDP_REC_ACCOUNT`, `EDP_DESCRIPTION`,
   `EDP_AMOUNT` (main units, `1500.00`) and `EDP_BILL_NO` (the host's order number), and `EDP_EMAIL` when the host knows
   the payer's e-mail address, so Idram can send the payer a receipt. Idram settles in Armenian dram only, so the
   plugin accepts currency `051`. Starting an order that is already paid is refused.
2. **Pre-check.** Idram posts `EDP_PRECHECK=YES` with the order number, account and amount to the merchant result
   address. The plugin answers `OK` only when the account is ours, the amount is valid, the order is not recorded as
   paid and, when the plugin started the order, the amount equals what was asked. The amount is read from the store, so
   every instance of the host and every restart compares it.
3. **Confirmation.** Idram posts the payer account, transaction id, date and `EDP_CHECKSUM`. The plugin recomputes the
   checksum, compares it in constant time, re-checks account and amount, records the order as paid in the host's plugin
   data store, drops the record of the amount asked and answers `OK`. A repeated confirmation of the same transaction
   is answered `OK` again; a different transaction for a paid order is refused. On a host that offers it, the plugin
   then asks the host to read the order right away, so the payment settles within a moment instead of at the host's
   next poll. The host still reads the paid record through `GetStatusAsync`, and a host without that capability or a
   failed request changes nothing for Idram.
4. **Status.** `GetStatusAsync` reads the paid record from the same store, so every instance and every restart agrees. It
   reports `Paid` (with Idram's transaction id, amount and currency `051`) after a verified confirmation, otherwise
   `Pending`. It never reports `Declined`, because Idram has no decline notice and an order with no confirmation must
   not be read as failed.
5. **Refund.** Not supported: `RefundAsync` throws `NotSupportedException`. Refund in the Idram merchant cabinet.

The checksum is `MD5(EDP_REC_ACCOUNT:EDP_AMOUNT:SECRET_KEY:EDP_BILL_NO:EDP_PAYER_ACCOUNT:EDP_TRANS_ID:EDP_TRANS_DATE)`,
computed over the values exactly as Idram sent them.

The plugin needs a host that serves form post sessions (Hostpanel 0.12.0 or later, the first host release that ships plugin SDK 3.19.0).

## Settings

| Key | Type | Required | Meaning |
|---|---|---|---|
| `EDP_REC_ACCOUNT` | text | yes | Merchant Idram ID issued by Idram. |
| `SECRET_KEY` | secret | yes | Merchant secret key. Only verifies callbacks; never sent to Idram. |
| `EDP_LANGUAGE` | select | no | `AM`, `EN` or `RU`. Used when the payer's language is unknown. Default `AM`. |
| `PAYMENT_URL` | url | no | Payment form address. Must be an absolute `https` address on an Idram host (`banking.idram.am`, listed in `IdramPaymentUrl.AllowedHosts`); anything else is refused with a configuration error before the payer is sent anywhere. Leave empty for production. |

Texts are in English, Russian and Armenian in `plugin.json`.

## Assumptions to verify in the sandbox

This plugin was written from Idram's merchant API as documented to merchants. The documents were not available
while building it, so the points below are assumptions to confirm against the Idram test environment.
They need real merchant test credentials (account, secret key, a test payer wallet and the callback addresses registered
in the Idram merchant cabinet):

- **Form fields.** The payment form is posted with `EDP_LANGUAGE`, `EDP_REC_ACCOUNT`, `EDP_DESCRIPTION`, `EDP_AMOUNT`
  and `EDP_BILL_NO`, plus the optional `EDP_EMAIL`. Confirm that Idram accepts `EDP_EMAIL` and sends the receipt
  from it; the field is left out when the host knows no usable address, so a payment never depends on it.
- **Callback delivery.** The plugin declares `/precheck` and `/confirmation` under `api.callbacks` in `plugin.json` and
  answers them through `IPluginEndpoints` with `PluginReply.Raw` (`200`, `text/plain`, `OK` or `REJECTED`). Idram posts
  both calls to one result address, told apart by `EDP_PRECHECK`, so either path serves either call: register one of
  them as the result address. The call carries no session; the checksum is the proof.
- **State.** The plugin asks the host for its data store in its constructor, and keeps all state there: one key per
  payment that was started and is not confirmed yet (the amount asked for), and one key per confirmed payment (the
  transaction), both found by a digest of the order number. A restart forgets nothing and several host instances agree
  on what was started and what was paid. A host whose store can expire values removes an abandoned start after 30 days, the store's longest time to live (Idram documents no shorter validity);
  a host without that capability keeps it until the order is started again or confirmed. Confirmed payments are never
  removed, because the plugin cannot tell which orders are old, so they count against the store's key quota. An order
  with no record (started before this version, or expired) is judged on the paid record and the checksum alone.
- **Order number rules.** `EDP_BILL_NO` is sent as the host's order number (for example `INV7-1762257600`). Confirm that
  Idram accepts hyphens and that no shorter limit applies; the plugin only enforces 64 characters.
- **Field formats.** Confirm `EDP_AMOUNT` is always `0.00` formatted, `EDP_TRANS_DATE` is `dd/MM/yyyy`, and the exact body
  Idram wants for a refusal (anything other than `OK` is treated as a refusal here).
- **Checksum letter case.** Both cases are accepted.
- **Success and failure return pages** are configured in the Idram merchant cabinet, not sent in the form.
- **Refund and status calls.** No public refund or status call is known, so none is used. If Idram documents one, it
  replaces the throwing refund and the status that rests on the callbacks alone.

## Install

1. Download the signed ZIP from the plugin page on the [plugin marketplace](https://plugins-hostpanel.innovayse.com/plugins/idram) and check it against the `.sha256` file.
2. Add the public key of the release to the host (`PluginSigning__OperatorKeys__0__KeyId` and `__PublicKey`), or the package is
   refused with `PLUGIN_SIGNATURE_KEY_UNKNOWN`.
3. In Hostpanel open Settings, Plugin Manager, Install Plugin, upload the ZIP and restart when asked.
4. Open Integrations, configure Idram and enable it.

## Development

```bash
dotnet restore Innovayse.Hostpanel.Plugins.Idram.sln
dotnet build Innovayse.Hostpanel.Plugins.Idram.sln -c Release
dotnet test Innovayse.Hostpanel.Plugins.Idram.sln -c Release
```

The tests cover the checksum, amount conversion, the form, the callback processor (including forged, tampered, underpaid
and repeated confirmations, restart and second instance status, the form post session), the order book, the layer rules and the manifest (settings, locales,
entry point). They use no network and no Idram credentials.

Documentation of private and internal members, like the rest of `rules/documentation.md`, is enforced by review and by
the rules, not by the build: the build fails on a missing summary of a public member (`CS1591`) and on a missing brace,
nothing more.

Layout:

```
src/Innovayse.Hostpanel.Plugins.Idram/
  Domain/            amount, checksum, language codes, form fields and body, payer e-mail rule, order and paid records, enums
  Application/       IdramPaymentGateway (the entry point), IdramCallbackProcessor, Interfaces/ (IIdramOrderBook, IIdramPaidLedger)
  Infrastructure/    Storage/ (IdramOrderBook and IdramPaidLedger over the plugin data store, IdramStoreKeys, IdramStoreCodec), Configuration/IdramConfigKeys
  plugin.json        the manifest shipped in the package
  assets/icon.svg    the plugin icon named by "icon" in plugin.json (the Idram logo mark from idram.am, cleaned of its XML header and external namespace)
screenshots/idram-cover.webp   the cover image the marketplace shows (WebP, at most 2 MiB), shipped in the package
design/idram-cover.svg         the editable source of the cover image (not packaged)
tests/Innovayse.Hostpanel.Plugins.Idram.Tests/   mirrors src/, plus Architecture/ and Support/
rules/                                           the house rules for this repository (start with rules/README.md)
.github/workflows/                               ci.yml, release.yml
```

See `CONTRIBUTING.md` and `rules/`.

## Signing and release

The package is signed with an Ed25519 key that belongs to Innovayse. The private key exists only as a secret of the
protected `release` environment of this repository; it is never in the repository, in a log or on a branch workflow.

1. Raise `<Version>` in `src/Innovayse.Hostpanel.Plugins.Idram/Innovayse.Hostpanel.Plugins.Idram.csproj` and `version` in
   `plugin.json` to the same number, and add a `CHANGELOG.md` section headed `## [X.Y.Z]` with at least 10 characters of notes: the file ships inside the package, the marketplace shows that section as the release notes, and the release stops without it.
2. Merge to `main` once `ci.yml` (build with warnings as errors, tests, package check) is green.
3. Create the tag `vX.Y.Z` on the merged commit and push the tag. `release.yml` checks that the tagged commit is an
   ancestor of `origin/main`, that the tag, the project version and the manifest version agree, builds and tests, then waits for a reviewer to approve the `release` environment.
4. After approval it stages exactly `Innovayse.Hostpanel.Plugins.Idram.dll`, `plugin.json`, `CHANGELOG.md`, `assets/icon.svg` and the `screenshots/` images (no SDK or host assembly), signs the folder with the Hostpanel
   `PluginSigner`, zips it as `hostpanel-idram-X.Y.Z.zip` and publishes a GitHub release with the zip and its SHA-256.
5. The `publish` job, in the same `release` environment, downloads that zip from the GitHub release, checks it against the
   `.sha256` file and uploads it to the plugin marketplace (`POST /v1/plugins/idram/versions`).

One-time setup by the repository owner:

1. Generate a key outside any git working tree and keep it offline: in a Hostpanel checkout run
   `dotnet run --project backend/tools/Innovayse.Hostpanel.PluginSigner -- keygen idram.key`. Publish the printed public key
   and choose a key id.
2. Create the environment `release` (Settings, Environments) with required reviewers and deployment tags limited to `v*`.
   Add the environment secrets `PLUGIN_SIGNING_KEY` (the content of the key file) and `PLUGIN_SIGNING_KEY_ID`.
3. Add the repository variable `HOSTPANEL_SIGNER_REF`: the full commit SHA of the public Hostpanel repository the signer is
   built from. A commit, never a branch, so the tool that touches the key cannot change under a release.

**Marketplace upload.** Required configuration, by name only:

| Name | Kind | Where | Meaning |
|---|---|---|---|
| `HOSTPANEL_PLUGINS_API_KEY` | secret | `release` environment | Upload-only organization API key of the publisher, made in the marketplace publisher dashboard. |
| `HOSTPANEL_PLUGINS_API_URL` | variable | organization or repository | The https origin of the marketplace API: an `innovayse.com` subdomain (`https://<name>.innovayse.com`), without a path, port or user info. |

The `release` job refuses to start when either is missing or the URL is not an `innovayse.com` https origin, before anything
is signed or released, so publishing is never skipped silently. The key is read from the environment only and is never
printed. A re-run is safe: when the GitHub release for the tag already exists, the `plan` job skips building and signing,
and the `publish` job uploads the signed zip downloaded from that release, so the marketplace always gets the same bytes.
A `409 VERSION_ALREADY_PUBLISHED` counts as success only when the sha256 the marketplace reports for that version equals the
release asset's; a different package under the same version fails the job. A `201` whose version status is `InReview` is
reported as a warning and in the job summary: the version is stored but is not offered until a marketplace administrator
publishes it. Any other answer fails the job with the API's error type and detail, printed inside a stop-commands block so
server text cannot start a workflow command.

To retry only the upload for an existing release, run the `Release` workflow by hand (workflow_dispatch) from the tag ref
itself and enter the same tag as the `tag` input. It runs the `publish` job alone, in the `release` environment. The plugin id
`idram` must already exist under the publisher in the marketplace.

A signature does not block a downgrade: to revoke a bad release, remove its public key from `PluginSigning:OperatorKeys`.

## Brand assets

The Idram mark in `assets/icon.svg` and on the marketplace cover is the official mark published by Idram, the mobile logo at https://idram.am/assets/icons/logo_mobile.svg (from https://idram.am), with its path data and gradient unaltered. The name and logo belong to their owner. They are used here only to identify the integration, and they do not mean the owner endorses this plugin. The plugin's licence does not cover the logo.
