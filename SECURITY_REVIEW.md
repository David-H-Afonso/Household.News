# Security Review

## Project Detection

ASP.NET Core 10 and SQLite collector/API, no-build browser module served by nginx, and a same-origin route in Household Front. GitHub Actions builds and verifies both News containers. There is no News password store, registration, upload endpoint or token issuer.

## Executive Summary

Household validates its own bearer token (`GET /auth/me`). News uses only the verified account ID to scope SQLite reads and writes. No signing key or refresh token belongs in News. Browser calls use the existing Household session client, and the collector does not need an active session. Release and production routing still need verification after the approved publication.

## Changes Made / Findings

| Area | Status | Evidence or action |
| --- | --- | --- |
| Separate Basic login and global read status | Fixed | `Web/nginx.conf` removes the password challenge; `Api/HouseholdSession.cs` and `Api/NewsStore.cs` enforce the verified account boundary. |
| Refresh, expiry, revoked and restricted accounts | Verified in isolation | Browser reused Household login and refresh. Real Household API rejected a revoked token and a temporary-password account could not read News. |
| Optional note and votes | Verified in isolation | Parameterized SQLite, fixed routes/values, 1,000-character limit, JSON body cap. Two accounts saw independent article state; note markup stayed literal in the browser. |
| Legacy marks | Verified in isolation | One-time migration for an explicitly identified account. Existing global rows are kept for old versions. |
| Media and external links | Verified in code and browser | HTTPS artwork URLs from known hosts, original links are HTTP(S) without userinfo, browser-only image loads and no referrer. No publisher HTML is rendered. Third-party image hosts can still observe image requests. |
| Authentication backend outage | Closed by design | Validation timeout, redirect-disabled client and non-success rejection; collector health and caching are independent. Production smoke still pending. |
| Optional PhoneBox integration | Scoped | Off unless a private settings file is mounted. Snapshot publication accepts only private LAN HTTPS and pins the destination certificate. It sends headline data and read flags, not notes or credentials. A user tap uses an existing authenticated SSH connection and a validated numeric ID; no unauthenticated write endpoint is added. |

## Environment Variable Classification

`News__HouseholdSessionUrl` is trusted backend configuration. `News__LegacyReaderUserId` is private deployment configuration. `News__CatalogPath` and `News__DatabasePath` are private filesystem settings. `News__PublicUrl` is a public URL. Never put a Household JWT, refresh token or signing secret into News configuration. The live catalog, database, Compose exports and credentials stay outside Git.

`News__PhoneBoxConfigPath` names an optional server-side file. Its webhook token is a secret, its `ownerId` selects the account, and the certificate hash pins the local receiver. Protect the file, never commit it, and remove the path or file to disable the publisher. The tap-to-open command uses SSH with the existing server account and the Docker group; anyone with that account's Docker access already has broad server privileges. The numeric slot is validated and ambiguous collisions fail closed.

## Auth And Authorization Matrix

- Anonymous and invalid bearer: 401 on articles, RSS and source data. Static reader code and health contain no account data.
- Normal or admin user: only own notes, reading, interest and saves. No privileged News endpoint.
- Password change required: 403 with `password_change_required` for Household to handle.
- The catalog digest is queried over loopback from the collector container. The browser proxy does not serve `/internal`.

## Password Reset, Rate Limiting, CORS and Headers

Password changes, session renewal and login limits are enforced by Household. News mutations require a bearer token and `X-Noticias-Client: 1`; preferences have bounded JSON bodies, while the open and refresh operations have no body. Manual RSS checks share the collector, use a bounded queue, and honor its per-provider minimum interval and error backoff. Nintenderos cover enrichment uses bounded HTML reads, no redirect following, and only URLs and artwork on the publisher's HTTPS host. News sends no CORS allowances and no account responses are saved by the installable app for offline use.

## Tests, CI and Manual Checks

`dotnet build Api/Household.News.csproj -c Release`, `node --check Web/reader.js` and `actionlint` pass. The container smoke test uses a synthetic verifier to check proxy flow and rejection codes. A separate local run used the real Household API, two disposable accounts, the actual News API and browser, and a migrated database. The nginx path, bearer forwarding and missing internal route were also checked in disposable containers on the Beelink. No active scanner or scheduled workflow was added.

After deploying images, verify the canonical HTTPS route, browser installation, the former hostname redirect, and account-scoped reading on the intended device. Confirm provider status separately from article counts imported from snapshots. Online backup, integrity verification and encryption belong to the host's backup workflow, outside the web API.
