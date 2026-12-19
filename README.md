# Household News

**English** · [Español](README.es.md) · [Container build](.github/workflows/images.yml)

A self-hosted newspaper-style reader for RSS and Steam announcements, opened at `/noticias` with the same account and session as Household. Read status, bookmarks, interest and private notes are stored per account and shared across browsers.

| Container | Role | GHCR image |
| --- | --- | --- |
| `household-news-api` | ASP.NET Core 10 API, collector, and persistent SQLite data | `ghcr.io/david-h-afonso/household-news-api:0.10.2` |
| `household-news-web` | Editorial reader assets and nginx proxy | `ghcr.io/david-h-afonso/household-news-web:0.10.2` |

News has its own persistent volume and collector. For reading, Household Front **2.5.0 or later** mounts the reader at `/noticias` and forwards its existing access token on same-origin requests. The News API validates it with Household API `/auth/me`. The collector does not need Household to poll feeds. Keep the two News services on their dedicated network and join the existing `household-net` for the two application links. There is no shared database, JWT signing key, password file or additional login.

## Run from the container images

Merge [`casaos/news.compose.yml`](casaos/news.compose.yml) into the same Compose project as Household. Open **`/noticias` on your Household HTTPS origin**. The optional loopback listener on `6094` is for service checks; in normal operation use Household's proxy. API requests and `/rss.xml` require a Household bearer token. From the reader you can download the RSS without entering credentials again.

**Games and technology** is the default edition. **Spanish current affairs** is a separate tab (`/noticias/?edicion=espana`) and feed (`/rss.xml?edition=espana`). Set `"edition": "espana"` on a Spanish current affairs source; older catalogs default to `portada`. Household Front 2.6.0 or later offers a separate home-screen shortcut that opens `/noticias/` directly.

The [`main` workflow](.github/workflows/images.yml) builds and smoke-tests both Linux/amd64 images before publishing them to GHCR. It tags them with the version in `Api/Household.News.csproj` and the commit SHA. GitHub may create the packages with private visibility; in that case, use an authorized registry login to pull them. The workflow does not deploy a host.

## Configure and verify

Accounts start with no RSS subscriptions when upgrading. Steam announcements continue as before. Use **Settings → RSS** to choose from the directory or add a public HTTPS feed. JSON imports can add definitions under `customFeeds` (`name`, `url`, `edition`); leave `id` out for a new feed. RSS and games export independently. Removing a subscription changes what you see, not your reading history or saved feedback. The collector shares work when multiple accounts subscribe to the same personal feed in the same edition. RSS artwork is fetched through the authenticated reader API with public-network, redirect, and image-size checks, so readers do not contact publisher image hosts directly. A publisher that denies the server request may still show the source mark instead of a photograph. Personal artwork remains scoped to the account that subscribed to the feed.

**Settings → Backups** exports and restores a private account backup (up to 8 MiB for restore). It merges article state, replaces the two profiles and retains pending marks for articles not yet present. It does not include credentials; only use public feed URLs. For installation recovery, run `python3 casaos/backup_news.py /path/to/private/backups` on the host. It checks SQLite integrity, snapshots the private catalog under its lock, and records the two SHA-256 hashes. Keep it outside the live data directory. A server restore is an operator procedure with News stopped; a version rollback should keep the current database.

- [`Api/sources.json`](Api/sources.json) is a public example catalog. A read-only catalog mount and `News__CatalogPath` can select another supported catalog. Keep source IDs when editing it. To verify the loaded file without a user's token, run `dotnet Household.News.dll catalog-check` **inside the API container**; it prints its SHA-256.
- To populate an enabled source from a downloaded XML feed, run `dotnet Household.News.dll import-rss <source-id> <file.xml>` inside the API container with the file available there. This inserts new rows without replacing existing articles or claiming a successful online poll.
- **Refresh headlines** asks the collector to check eligible RSS feeds for this edition, then reloads the list. It respects feed backoff and does not speed up Steam requests. Headline cards keep a consistent size and chronological order. Nintenderos uses publisher page artwork when its RSS has no cover; Steam falls back to the official game art if the announcement has no image.
- Opening a headline marks it as read and records the first and last opening for that account. Marking it unread preserves those dates. Interested saves the article; Not interested saves it with the rating, dims the row in the reader list until the next list reload or source refresh, and excludes it from PhoneBox and the RSS feed for that account. The action can be undone immediately. Nothing is deleted or hidden from another user. Notes are private and editable. Use the SQLite online backup API to include changes committed in WAL, verify with `PRAGMA integrity_check` and encrypt the snapshot.
- **PhoneBox (optional):** `News__PhoneBoxConfigPath` names a private, read-only JSON file containing `ownerId`, `webhookUrl`, `webhookToken` and `certificateSha256`. No file means no publication. The target must be a private HTTPS PhoneBox webhook at `/api/push/household-news`, pinned by certificate SHA-256. The panel receives only main-edition headlines, read marks and a numeric action ID; never notes, passwords or tokens. The local `phonebox-open <id>` command runs inside the container only after an explicit tap, records the open for the configured account and returns a public link. There is no unauthenticated write endpoint.
- Set `NEWS_PUBLIC_URL` to the canonical Household HTTPS URL ending in `/noticias` for RSS. `NEWS_HOUSEHOLD_SESSION_URL` selects the trusted `/auth/me` endpoint; the default points to Household API on the shared Docker network. `NEWS_COLLECT=false` disables provider requests for isolated tests. `NEWS_API_IMAGE` and `NEWS_WEB_IMAGE` can pin verified digests.

The operator supplied the FitGirl source image in `Web/assets/fitgirl-repacks.jpg`; its origin and reuse terms have not been independently verified.

```bash
dotnet build Api/Household.News.csproj -c Release
dotnet run --project tests/BridgeTests.csproj -c Release
node --check Web/reader.js
```

## Attach to an existing Household app in CasaOS

For a Household app with the standard two-service layout, [`casaos/prepare_compose.py`](casaos/prepare_compose.py) can generate a private candidate with Python and PyYAML. It preserves `x-casaos`, names, and existing mounts. On an existing News installation, update the two image references and their shared-network membership in place, keep the catalog mount and volume, and remove the old `htpasswd` bind. Keep the former host as a redirect to Household `/noticias` if it is still bookmarked.

Validate the old and new Compose and back up the News SQLite database before updating. For legacy reading marks, set `NEWS_LEGACY_READER_USER_ID` to the verified Household account ID of the old reader. Migration imports those marks once and leaves the original rows intact; without a confirmed ID it does not assign them to another account. The update does not require moving Household's data.

## Future review and filters

A dedicated review view is still pending. Ratings mark articles as read; dismissed articles remain editable in the full web list. Feedback reasons are private and separate from notes. For You diversifies the gaming front page; Most Recent keeps chronological order. See [the upgrade instructions](casaos/news-0.7.0.md) for per-account topical preferences and production rollout.
