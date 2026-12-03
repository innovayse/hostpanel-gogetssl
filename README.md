# Hostpanel GoGetSSL plugin

A Hostpanel provisioning plugin that sells TLS certificates through the GoGetSSL reseller API. It implements
`IProvisioningCertificatePlugin` from `Hostpanel.Sdk` (capability `certificate`) and is built against the GoGetSSL API v1
as documented at <https://doc-v1.gogetssl.com> (the official Postman documentation linked from the GoGetSSL API wiki).

> **Status: not tested against GoGetSSL.** The plugin has been tested only with unit tests against a stub of the API
> whose reply bodies are the examples of the official documentation. It has **not** been run against a live GoGetSSL
> reseller account, and GoGetSSL documents no separate sandbox environment for the reseller API. The section
> "Assumptions to verify against a real account" lists what that first run must confirm.
>
> **SDK.** The certificate contract (`IProvisioningCertificatePlugin`, `CertificateContract`) ships with `Hostpanel.Sdk`
> 3.19.0, which `Directory.Packages.props` pins; the first host that ships it is 0.12.0 (`minHostVersion`).

## What it does

| Host operation | GoGetSSL call |
|---|---|
| List products and prices | `GET /api/account/balance` (currency), `GET /api/products/ssl` |
| Order | `GET /api/orders/ssl/all` (watermark), `POST /api/orders/add_ssl_order`, `GET /api/orders/status/{id}` |
| Find an order by service reference | plugin store; `GET /api/orders/ssl/all` and `GET /api/orders/status/{id}` after a lost answer |
| Status and validation steps | `GET /api/orders/status/{id}` |
| Download certificate and chain | `GET /api/orders/status/{id}` (`crt_code`, `ca_code`) |
| Reissue | `POST /api/orders/ssl/reissue/{id}` |
| Renew | `POST /api/orders/add_ssl_renew_order`, keyed like an order |
| Cancel | `POST /api/orders/cancel_ssl_order/` |
| Revoke | not available: GoGetSSL documents no revocation call, so the manifest does not declare `certificateRevoke` and the plugin answers `NotSupported` |
| Test connection | `POST /api/auth`, `GET /api/account/balance` |

Validation methods: e-mail (`email`), HTTP file (`http`) and DNS CNAME (`dns`). GoGetSSL's `dns` method is a CNAME
record and the API documents no TXT record method, so the host's `DnsTxt` is refused with `DcvMethodNotAllowed` before
anything is sent. The validation steps the client sees come from `approver_method` (primary domain) and
`san[].validation` (each additional name) of the order status.

### Fail closed

- **No double purchase.** GoGetSSL takes no reseller reference with an order and cannot be searched by one, so the plugin
  writes a placement for each host service reference to its plugin store *before* it sends the order: the SHA-256
  fingerprint of the CSR, the common name and the newest order id of the account at that moment (the watermark). It
  completes the placement with the order id GoGetSSL answers. A retry with a completed placement answers the same order
  (`AlreadyApplied`). A retry that finds a placement whose answer was lost reads the newest orders, and among the orders
  newer than the watermark looks for the one with the same CSR and common name. It places the order again only when the
  listing proves no such order exists; when it cannot prove that, the call throws (`Unsettled`) and an operator checks
  the reseller account. A clear refusal by GoGetSSL removes the placement, because nothing was bought.
- **Never reported issued by guess.** Only an `active` order whose answer carries a certificate is `Issued`; a status word
  the documentation does not list, and a vendor that cannot be reached, are thrown, so the service stays pending.
- **No private key, ever.** The contract carries none; the plugin sends only the CSR and refuses to pass on a download
  that holds a `PRIVATE KEY` block.

## Credentials

Create a server in Hostpanel for each GoGetSSL reseller account:

| Server field | Value |
|---|---|
| Host name | `my.gogetssl.com` (any other host is refused, so credentials cannot be sent elsewhere) |
| Port | empty or 443 |
| SSL | on (required) |
| Username | the GoGetSSL client area login |
| Password | the API password generated under *Client area → Reseller Modules → API settings* (not the account password) |

The host stores the credentials encrypted. The plugin logs in with them and keeps the auth key GoGetSSL answers in
memory only (it is valid for 365 days); a key GoGetSSL no longer accepts is replaced by one new login. Neither the
credentials nor the auth key are written to a log line, an error message, a response or the plugin store. The auth key
travels in the `auth_key` query argument, as the API requires; the plugin never logs an address.

## Settings

GoGetSSL requires an administrative and a technical contact on every order. Both are the reseller's own contact, set
once in the plugin settings: `contactFirstName`, `contactLastName`, `contactTitle`, `contactEmail`, `contactPhone`
(5 to 20 characters: digits, an optional leading `+`, spaces, dots, hyphens), `contactCity` and `contactCountry`
(ISO 3166-1 alpha-2, upper case). An order is refused before anything is sent while a setting is missing or malformed.
For an organization or extended validation order, the organization the host collects is sent as `org_*` and on both
contacts; its division, when the host collects one, is sent as `org_division`. The contact person's name replaces the
reseller's first and last name on both contacts: the given and family name when the host sends both, otherwise the full
name split at its first space. A one-word name, or a part longer than 100 characters, leaves the reseller's names.

## Behaviour to know

- **E-mail validation** sends the common name's approver as `approver_email` and one approver per additional name as
  `approver_emails`, in the order of `dns_names`, as the documentation requires. Each name uses its own approver from the
  host (`CertificateDcvChoice.ApproverEmailFor`), or the shared one. An order where a name has no approver is refused
  with `DcvMethodNotAllowed` before anything is sent.
- **HTTP validation of a wildcard name** is refused with `DcvMethodNotAllowed`, as the documentation requires.
- **Cancel** is a request GoGetSSL reviews within 2 to 48 hours: it answers `Pending`, is recorded in the plugin store
  and is not sent again; once the order shows `cancelled` the answer is `AlreadyApplied`. An issued certificate is not
  cancelled (`Refused`).
- **Revoke** answers `NotSupported` and the manifest does not declare `certificateRevoke`, so the host hides revoke and
  a termination only cancels: the reseller API has no revocation call. Revoke an issued certificate in the GoGetSSL
  client area.
- **Renew** places an `add_ssl_renew_order` with the same fields as an order; GoGetSSL adds the remaining days of the
  original order itself. The previous order id is used only so it is never mistaken for the new order.
- **Catalogue**: products whose `product_type` is not `domain_validation`, `business_validation` or
  `extended_validation`, or that have no priced period, are left out. The cost is the base price of the shortest term
  in the account currency.
- **Plugin store entries** expire after 30 days on a host that supports expiry: long enough for every retry of the
  host, which keeps the order id once it has it.
- **Vendor text** is never read beyond the documented `message` code of an error, and never logged or returned.

## Assumptions to verify against a real account

- The order listing (`orders/ssl/all`) lists the newest orders first and order ids increase over time. The plugin does not
  rely on it for safety (a listing that is not newest first is treated as unable to prove anything), but recovery after a
  lost answer only succeeds when it holds.
- `getOrderStatus` answers an unknown order id with the error envelope and code `120`, as the documentation shows for
  `getOrderInvoice`, or with `Order not found.`; any other refusal of an unknown order maps to `Refused(Other)`.
- An expired or revoked auth key is answered with `Auth key required for this method`; another message would surface as
  a refusal instead of a fresh login.
- Error answers come with HTTP 200 or a 4xx status and the documented envelope.
- `csr_code` is present in the status of a processing order (the documentation lists it "if status active", but its
  processing example carries it). Recovery after a lost answer depends on it.
- `server_count` 1 is accepted for products sold with unlimited licences.
- The documentation (`addSSLOrder`, "Organization division. Required for OV/EV certificates.") marks `org_division` as
  required for organization and extended validation orders, so it is kept there, and only there: it is the organization
  record GoGetSSL validates, not a certificate field. The CA/Browser Forum Baseline Requirements (7.1.2.7.4, Ballot SC47)
  forbid `organizationalUnitName` in publicly-trusted TLS certificates, so the issuing CA leaves it out of the subject.
  It is sent only when the host collects a division; an order without one may be refused by GoGetSSL.

## Development

The plugin targets .NET 8 and the house rules in [rules/](rules/README.md). Build and test inside the dev containers:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```

The tests run the SDK's `CertificateContract` checks against a stub of the API (`tests/.../Support/StubHttpServer.cs`)
whose reply bodies are taken from the GoGetSSL documentation (`GoGetSslSamples.cs`).

## Marketplace listing

The cover and three screenshots are in `screenshots/` (1600 by 1000, WebP) and ship in the package; their editable SVG
sources are in `design/`. They are mockups of this plugin's own Hostpanel screens (the settings and the validation steps
of an order). Only generic example data is shown.

## Brand assets

The GoGetSSL name and logo belong to their owner and are used here only to identify the service this plugin connects to.
GoGetSSL has no brand or press page, so the icon is the vendor's own app icon, taken unaltered from its website
https://www.gogetssl.com/:

- https://www.gogetssl.com/favicon_512x512_website.png (the site's app icon and `og:image`, 512 by 512; kept byte for byte as
  `src/Innovayse.Hostpanel.Plugins.GoGetSsl/assets/icon.png` and embedded unaltered in the design sources)
- https://www.gogetssl.com/apple-touch-icon.png and https://www.gogetssl.com/safari-pinned-tab.svg (the vendor's other
  icons; reviewed, not used)

The cover and the screenshots in `screenshots/` are rendered at 1600 by 1000 from the editable SVG sources in `design/`.
`BrandAssetsTests` pins the SHA-256 of the icon and of the image embedded in each design source.
