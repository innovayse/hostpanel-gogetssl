# Testing

> **Required:** every member documented (tests included), every block braced, every change tested.
> [documentation.md](documentation.md) · [code-style.md](code-style.md)

A change is finished when its tests exist and pass. Tests are written with the code, in the same change.

## The test project

`tests/Innovayse.Hostpanel.Plugins.GoGetSsl.Tests` mirrors `src/`: `Domain/`, `Application/`, `Infrastructure/`, plus
`Architecture/` and `Support/`. xUnit.

| Folder | Tests | Against |
|---|---|---|
| `Domain/` | error codes, status words, order ids, CSR fingerprints, placements, contact | nothing, pure |
| `Application/` | the provider through its public surface, including the SDK's `CertificateContract` checks | `StubHttpServer` behind a fake `IPanelTransport`, an in-memory plugin store |
| `Infrastructure/` | the endpoint and the placement store | the same fakes |
| `Architecture/` | the layer rules | the compiled assembly |
| root | manifest tests | the manifest copied beside the test assembly |

## Rules

- **No network, ever.** GoGetSSL is `StubHttpServer`, which answers each route with queued replies and records requests.
- **Reply bodies come from the GoGetSSL documentation** (`Support/GoGetSslSamples.cs`), with secrets and real-looking
  values replaced by synthetic ones of the same shape. Certificates and CSRs are generated in memory.
- **No mocks of our own code.** Only the outside (HTTP, transport, store, clock) is replaced.
- **Secrets never leak.** Tests assert that the password, the auth key, a CSR, a certificate, an approver or a contact
  never appears in a log line or an exception message.

## Running

Build and test inside the dev containers, with the repository's `.editorconfig` in the build; warnings are errors:

```bash
dotnet build -p:NuGetAudit=false
dotnet test --no-build
```
