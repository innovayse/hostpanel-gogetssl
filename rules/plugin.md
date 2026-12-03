# The plugin

> **Required:** every member documented, every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md) · [testing.md](testing.md)

This repository holds one Hostpanel provisioning plugin for GoGetSSL certificates, published by Innovayse. The plugin
contract is the `Hostpanel.Sdk` NuGet package, pinned to one released version in `Directory.Packages.props`. Move the pin
deliberately, with a `CHANGELOG.md` entry.

## Layout

```
src/Innovayse.Hostpanel.Plugins.GoGetSsl/
  plugin.json                  the manifest the host reads
  assets/icon.png              the icon the manifest names
  Domain/                      pure rules and value types: error codes, status words, order ids, CSR fingerprints, placements
    Enums/                     the enums, with explicit values
    Exceptions/                the one exception for an answer that leaves the outcome unknown
  Application/                 the entry point (GoGetSslProvisioningProvider) and the behaviour it orchestrates
    Interfaces/                ports: the API calls (IGoGetSslApi) and the plugin store records (IGoGetSslPlacements)
  Infrastructure/              everything that touches the outside world
    Configuration/             the endpoint and credentials, paths, field names, operation labels and read limits
    Dtos/                      the API's JSON shapes (the Wire records), mapped to Domain types before they leave
    Storage/                   the placements and cancel marks in the host's plugin store
design/ and screenshots/       the listing artwork: SVG sources and their 1600 by 1000 WebP renders
tests/Innovayse.Hostpanel.Plugins.GoGetSsl.Tests/   mirrors src/, plus Architecture/ and Support/
```

Dependencies point inward only, as `Architecture/LayerDependencyTests` enforces. The entry point is the one Application
class allowed to build the Infrastructure client.

## What a plugin may and may not do

- **Never carry the host's assemblies.** The SDK is referenced with `ExcludeAssets="runtime"`.
- **Reach GoGetSSL only through `IPanelTransport`**, never a client of its own.
- **Credentials go only to `my.gogetssl.com` on 443 over HTTPS.** A server record that names another host or port, or is
  not saved with SSL, gets no endpoint and nothing is sent.
- **Never accept, store, log or return a private key.** Only the CSR is sent; a download holding a `PRIVATE KEY` block is
  thrown.
- **Never log a credential, the auth key, an address (it holds the auth key), a CSR, a certificate, an approver address,
  a contact or a vendor description.** The plugin store keeps only a CSR fingerprint.
- **The auth key lives in memory only**, keyed by a one-way identifier of the credentials.
- **A refusal is decided from the documented `message` of the error envelope only**, matched exactly; the `description`
  is never read.
- **A rate limit, a server error, an unknown answer and an unknown status word are thrown**, never turned into an outcome,
  and an order is never reported issued without a certificate in the answer.
- **An order is never bought twice**: the placement is written before the order is sent, and an order whose answer was
  lost is recovered by CSR fingerprint among the orders newer than the watermark, or the call throws `Unsettled`.
- **Every read of an answer is bounded** by a size limit and a deadline.
- **A vendor word is read by its exact name** (a `switch` on constants), never with `Enum.TryParse`.

## Signing and release

As in every Innovayse plugin repository: bump `<Version>` and `version` in `plugin.json`, add a `CHANGELOG.md` section,
merge with a green `ci.yml`, and push the tag `vX.Y.Z`; `release.yml` signs the package in the protected `release`
environment. The private key never enters this repository.

The package holds exactly the plugin assembly, `plugin.json`, `CHANGELOG.md`, `assets/icon.png` (the icon the manifest
names) and the `screenshots/` images before signing.
