#!/usr/bin/env bash
set -euo pipefail

# Exercise the container's HTTP contract against the synthetic Household token verifier.
compose=(docker compose --env-file /dev/null -p "$SMOKE_PROJECT" -f casaos/news.compose.yml -f "$RUNNER_TEMP/news-smoke.compose.yml")
xml='<rss version="2.0"><channel><title>Example source</title><item><title>Fixture headline</title><link>https://www.eurogamer.es/example</link><guid>x-in-ci</guid></item></channel></rss>'
printf '%s' "$xml" | "${compose[@]}" exec -T household-news-api sh -c 'cat > /tmp/reader-smoke.xml'
"${compose[@]}" exec -T household-news-api dotnet Household.News.dll import-rss eurogamer-es /tmp/reader-smoke.xml | grep -F 'Importadas 1 de 1 entradas'

base=http://127.0.0.1:6094/api
auth=(-H 'Authorization: Bearer news-smoke-reader' -H 'X-Noticias-Client: 1')
id=$(curl -fsS "${auth[@]}" "$base/articles" | python3 -c 'import json,sys; print(json.load(sys.stdin)["items"][0]["id"])')
article="$base/articles/$id"
curl -fsS "${auth[@]}" -X PUT "$article/opened" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["firstOpenedAt"] == x["lastOpenedAt"] == x["readAt"] and x["readAt"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' -d '{"read":false}' "$article/reading" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["readAt"] is None and x["firstOpenedAt"] and x["lastOpenedAt"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' -d '{"interest":"not-interested"}' "$article/interest" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["interest"] == "not-interested" and x["interestUpdatedAt"] and x["savedAt"]'
