# Household News

**English** · [Español](README.es.md) · [Container build](.github/workflows/images.yml)

A self-hosted reader for RSS and Steam announcements. Read or unread status is stored on the server, so the web reader keeps it across devices. The first release is a single-reader pilot with three RSS feeds and two Steam games.

| Container | Role | GHCR image |
| --- | --- | --- |
| `household-news-api` | ASP.NET Core 10 API, collector, and persistent SQLite data | `ghcr.io/david-h-afonso/household-news-api:0.1.0` |
| `household-news-web` | Responsive, authenticated reader and nginx proxy | `ghcr.io/david-h-afonso/household-news-web:0.1.0` |

The API is reachable by the reader on a dedicated Docker network. Neither service needs the Household API, frontend, or databases.

## Run from the container images

On a Linux host with Docker Compose and `htpasswd`, create an authentication file outside the repository. `htpasswd` prompts for your password:

```bash
install -d -m 700 "$HOME/.config/household-news"
export NEWS_HTPASSWD_PATH="$HOME/.config/household-news/news.htpasswd"
test -e "$NEWS_HTPASSWD_PATH" || htpasswd -cB "$NEWS_HTPASSWD_PATH" reader
chmod 644 "$NEWS_HTPASSWD_PATH"
docker compose -p household-news -f casaos/news.compose.yml up -d --wait
```

The private directory protects the password hashes on the host. The read-only mount lets unprivileged nginx read the file. Open **`http://127.0.0.1:6094`** on that host and sign in. For mobile access, use a private HTTPS reverse proxy or VPN; the default bind is loopback-only. The health endpoint is `/healthz`; the reader, `/api/` and `/rss.xml` require authentication.

The [`main` workflow](.github/workflows/images.yml) builds and smoke-tests both Linux/amd64 images before publishing them to GHCR. It tags them with the version in `Api/Household.News.csproj` and the commit SHA. GitHub may create the packages with private visibility; in that case, use an authorized registry login to pull them. The workflow does not deploy a host.

## Configure and verify

- The pilot catalog is [`Api/sources.json`](Api/sources.json): Eurogamer.es, GamingOnLinux, the Factorio blog, and Steam announcements for Portal and Factorio. A read-only catalog mount and `News__CatalogPath` can select another supported catalog. Keep source IDs when editing it.
- **Refresh list** reloads the stored articles. The collector contacts the providers in the background. Opening an article or using **Mark as read** stores its status; **Mark as unread** reverses it. `/rss.xml` provides headlines; a third-party RSS client does not share the reader's marks.
- `NEWS_COLLECT=false` disables provider requests for isolated tests. `NEWS_API_IMAGE` and `NEWS_WEB_IMAGE` override the image references if you need to pin a verified digest.

```bash
dotnet build Api/Household.News.csproj -c Release
node --check Web/reader.js
```

## Attach to an existing Household app in CasaOS

Use [`casaos/news.compose.yml`](casaos/news.compose.yml) for the two new services, their network and their own data volume. For a Household app with the standard two-service layout, [`casaos/prepare_compose.py`](casaos/prepare_compose.py) can generate a private replacement candidate with Python and PyYAML. It preserves the `x-casaos` metadata and names, keeps the existing data mounts, and removes only the supported legacy or redundant settings. It never writes the active Compose file or deploys.

Validate the original and the candidate privately with `docker compose config`. Preserve the existing project's Compose file and image digests before replacing it. The reader's data lives in its volume; replacing or updating the image does not require moving Household's data.
