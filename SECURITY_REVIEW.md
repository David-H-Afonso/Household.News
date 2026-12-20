# Security Review

## Project Detection

- **API:** ASP.NET Core 10, SQLite, hosted RSS/Steam collector.
- **Reader:** vanilla JavaScript/CSS served by nginx; no React framework.
- **Authentication:** Household bearer token verified through `GET /auth/me`; News does not issue tokens or store passwords.
- **External requests:** curated RSS, Steam, public article artwork and optional public personal feeds.
- **Build/test:** `dotnet`, Node syntax/regression scripts, custom `BridgeTests.cs`; Docker Compose and GitHub Actions publish Linux/amd64 images.
- **Deployment:** CasaOS production deployment is separate from CI publication.

## Executive Summary

The artwork change keeps remote image requests server-side, behind the existing authenticated article endpoint. Outbound requests use `PublicFeedHttp`: HTTPS-only URLs, public-IP validation, safe redirect handling, bounded response size, image-signature checks, a request timeout, and bounded concurrency. Personal-feed artwork remains limited to the account that subscribed to the feed. Third-party `403` responses are treated as unavailable artwork; the reader falls back to a source mark rather than trying to evade the publisher's denial.

This is a focused review of the artwork path, not a fresh full-project audit. Version `0.10.2` was published by CI and deployed to CasaOS on 2026-12-20 after approval. Both News containers report healthy; the reader returned HTTP 200. Authenticated article-artwork behavior and final image rendering in the user's browser/device still need a user-session check.

## Changes Made

- `Api/ArticleArtwork.cs`: generalizes the existing authenticated artwork fetch to public and personal RSS articles, retaining SSRF and size/type protections.
- `Api/NewsStore.cs`: returns only active, unfiltered artwork; personal-feed artwork is still checked against the requesting account's subscription.
- `Api/Program.cs`: serves artwork through the already authenticated reader API group.
- `Web/reader.js`: fetches remote RSS artwork through the API using the Household session and lazy loading; source mark fallback is used if no image can be obtained.
- `Web/styles.css`: styles the source mark fallback.
- `tests/BridgeTests.cs`: tests public artwork access, personal-feed isolation, and fail-closed behavior for an upstream `403`.
- `Api/Household.News.csproj`, `casaos/news.compose.yml`, and bilingual READMEs: prepared version `0.10.2`.

## Findings

### Critical

- None identified in the changed artwork path.

### High

- None identified in the changed artwork path.

### Medium

- **Third-party image denial remains outside Household's control — needs manual confirmation.** Insider Gaming returned `403` for its image even with the article page as referrer; DSOGaming's feed/article returned `403` from CasaOS and the stored article had no image URL. The application cannot legitimately guarantee a photo for a source that denies access or omits one. It now degrades to a source mark rather than displaying a broken external image request.

### Low

- **Remote artwork availability varies by client network — mitigated in code, not yet deployed.** RPG Site and Nintendo Everything image URLs returned `200` from CasaOS but failed in the user's screenshot. Serving them through the authenticated API should remove the browser-to-publisher request dependency after deployment.

## Environment Variable Classification

Names only; values were not inspected.

- `News__HouseholdSessionUrl`: trusted backend URL.
- `News__LegacyReaderUserId`, `News__PersonalizationUserId`: private account identifiers.
- `News__CatalogPath`, `News__DatabasePath`: private filesystem configuration.
- `News__PublicUrl`: public URL configuration.
- `News__PhoneBoxConfigPath`: path to a private server-side secret/configuration file.
- `News__Collect`: non-secret feature switch.
- `NEWS_API_IMAGE`, `NEWS_WEB_IMAGE`, `NEWS_COLLECT`, `NEWS_HOUSEHOLD_SESSION_URL`, `NEWS_PUBLIC_URL`, `NEWS_LEGACY_READER_USER_ID`, `NEWS_PERSONALIZATION_USER_ID`: deployment configuration; image selectors/URLs/IDs are not credentials.
- `OPENAI_API_KEY`: classified as a backend secret name; the Compose example sets it empty and no value was inspected.

## Test Matrix

| Area | Status | Evidence |
| --- | --- | --- |
| API build | passed locally and in CI | `dotnet build Api/Household.News.csproj -c Release` |
| Bridge and artwork authorization tests | passed locally and in CI | `dotnet run --project tests/BridgeTests.csproj -c Release` |
| Reader JavaScript syntax | passed locally | `node --check Web/reader.js` |
| HTTP 403 upstream failure | added; passed in BridgeTests | Test requires API result `404`, not a propagated third-party `403`. |
| User isolation for personal feed artwork | added; passed in BridgeTests | Test checks owner receives the image URL and another user receives none. |
| CI image smoke test | passed | [Run 50555991866](https://github.com/David-H-Afonso/Household.News/actions/runs/50555991866) built, smoke-tested, and published both `0.10.2` images. |
| CasaOS deployment | verified healthy | API and web both run `0.10.2`; reader root returned HTTP 200; FitGirl `extra_hosts` mapping was preserved. |
| End-to-end browser image rendering | not run | Still requires a check in the user's authenticated browser/device. |
| Dependency, secret, SAST scans | not run in this focused fix | CI dependency audit passed; no new packages or workflows added. |

## Auth And Authorization Matrix

- Anonymous/invalid bearer: reader endpoints remain behind `HouseholdSession`; expected `401`.
- Valid user: public RSS artwork can be fetched through an authenticated endpoint.
- Personal feed artwork: selected personal feed is checked against that user's saved profile; another user receives no URL.
- Admin vs normal user: no privileged News route added.
- Invalid/expired/revoked token: delegated to Household `/auth/me`; not re-exercised in this focused change.

## Password Reset Review

Not applicable to News. Login, password changes, and reset are owned by Household; News stores no passwords or reset tokens.

## Rate Limiting Review

- Artwork fetches: maximum six concurrent requests, eight-second budget, response cap, bounded redirect handling.
- Feed polling: bounded collector queue/concurrency and provider backoff are existing behavior.
- No new public anonymous expensive endpoint is introduced; artwork remains authenticated.
- General application-wide rate limiting was not re-audited here.

## CORS, Cookies, CSRF, Headers

- CORS/cookie authentication: not changed; existing same-origin bearer/session integration remains.
- CSRF: mutations still require the existing reader-client marker and bearer validation; artwork is read-only.
- External artwork: fetched by the server, not directly by the reader; external HTML is not rendered.
- `PublicFeedHttp` enforces HTTPS, public IPs, safe redirects, and no outbound proxy.
- Global security headers were not re-audited in this focused change.

## Scripts

- `security:secrets`: skipped; no secret-scanning script was added.
- `security:deps`: skipped; no dependencies changed.
- `security:sast`: skipped; no SAST tool is configured for this focused fix.
- `security:react`: not applicable; reader is vanilla JavaScript.
- `security:zap`: not run; production active scanning is outside scope.
- `security:all`: not configured.

## GitHub Actions And Free Alerts

- Existing validation and image-publication workflows are present.
- A push to `main` builds/smoke-tests and publishes both API and web images and creates the versioned release; it does not deploy CasaOS.
- No workflow was run or changed as part of this local fix. GitHub UI notifications, Dependabot, and secret-scanning settings were not checked.

## ZAP And Dynamic Scanning

Not run. The production app requires Household authentication; no disposable local browser session was provisioned for a DAST scan. No active scan was authorized.

## React Doctor

Not applicable; no React project is present.

## Manual Checks Still Required

- Verify an RPG Site and Nintendo Everything article image through the Household origin on the affected device.
- Verify Insider Gaming/DSOGaming show the fallback source mark when the publisher still returns `403` or omits an image.
- Confirm authenticated access to the artwork endpoint and that personal-feed images remain invisible to other accounts.
- The pre-deployment SQLite backup and image rollback tags are retained under `/home/elite/Downloads/Household-News-artwork-rollback-20261220/`; remove only after the browser check and a later routine backup are confirmed, with David's approval.
- Confirm the fixed FitGirl `extra_hosts` mapping still points to a valid, certificate-verified address before any separate DNS change.

## Commands To Run

```bash
dotnet build Api/Household.News.csproj -c Release
dotnet run --project tests/BridgeTests.csproj -c Release
node --check Web/reader.js
bash tests/reader-regressions.sh
```

## Continuation Notes For AI Agents

- Commit `c7d870a` is on `main`; CI published release `0.10.2`, and CasaOS now runs both `0.10.2` images.
- Upstream `403` is treated as an unavailable image, not bypassed. Use a source mark fallback unless the publisher provides an authorized image endpoint.
- The pre-deployment consistent SQLite backup and current image IDs/digests are recorded in the retained rollback directory; see the CasaOS operational note for its path and removal condition.
- The browser-facing UI now requests `GET /api/articles/{id}/artwork`; keep it within the authenticated route group and preserve `PublicFeedHttp` validation.
