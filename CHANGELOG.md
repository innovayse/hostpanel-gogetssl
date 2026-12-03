# Changelog

All notable changes to this plugin are documented here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the plugin follows
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [1.0.0]

### Added

- GoGetSSL certificate plugin (`IProvisioningCertificatePlugin`, capability `certificate`): product and price catalogue,
  orders with a CSR and e-mail, HTTP or DNS validation, validation steps, download of the certificate and its chain,
  reissue, renewal and cancellation. Revocation answers `NotSupported`, because the reseller API has none.
- Idempotent orders without a vendor reference: a placement per service reference in the plugin store, written before
  the order is sent, and recovery by CSR fingerprint after a lost answer that never buys twice.
- Built on Hostpanel SDK 3.19.0, the release that ships the certificate contract (host 0.12.0).
- E-mail validation for orders and reissues with additional names: one approver per name (`approver_emails`, aligned
  with `dns_names`) from `CertificateDcvChoice.ApproverEmailFor`.
- The organization contact person's given and family name on the administrative and technical contacts, with the full
  name split as a fallback, and the organization division as `org_division`.

### Fixed

- A reissue GoGetSSL accepted no longer throws or refuses when the status read right after it fails: it answers the order
  as `Validating`, so the host never repeats a reissue that already started.
- A retried order whose CSR differs from the one stored with the placement under its service reference is refused with
  `CsrInvalid` before any call, instead of answering the order bound to the old CSR or placing the new CSR under the old
  reservation.

### Notes

- `DnsTxt` validation is refused with `DcvMethodNotAllowed`: GoGetSSL's `dns` method is a CNAME record and it documents
  no TXT method.
- The manifest does not declare `certificateRevoke`, because GoGetSSL has no revocation call; the contract tests use
  `AssertRevokeMatchesCapabilityAsync`.
