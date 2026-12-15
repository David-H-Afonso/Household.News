#!/usr/bin/env bash
set -euo pipefail

# Exercise the container's HTTP contract against the synthetic Household token verifier.
compose=(docker compose --env-file /dev/null -p "$SMOKE_PROJECT" -f casaos/news.compose.yml -f "$RUNNER_TEMP/news-smoke.compose.yml")
xml='<rss version="2.0"><channel><title>Example source</title><item><title>Fixture headline</title><link>https://www.eurogamer.es/example</link><guid>x-in-ci</guid></item></channel></rss>'
printf '%s' "$xml" | "${compose[@]}" exec -T household-news-api sh -c 'cat > /tmp/reader-smoke.xml'
"${compose[@]}" exec -T household-news-api dotnet Household.News.dll import-rss eurogamer-es /tmp/reader-smoke.xml | grep -F 'Importadas 1 de 1 entradas'

base="${NEWS_SMOKE_URL:-http://127.0.0.1:6094}/api"
auth=(-H 'Authorization: Bearer news-smoke-reader' -H 'X-Noticias-Client: 1')
curl -fsS "${auth[@]}" "$base/articles" | python3 -c 'import json,sys; assert not json.load(sys.stdin)["items"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' \
  -d '{"sourceIds":["eurogamer-es"]}' "$base/subscriptions" | python3 -c 'import json,sys; assert json.load(sys.stdin)["saved"]'
id=$(curl -fsS "${auth[@]}" "$base/articles" | python3 -c 'import json,sys; print(json.load(sys.stdin)["items"][0]["id"])')
article="$base/articles/$id"
curl -fsS "${auth[@]}" -X PUT "$article/opened" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["firstOpenedAt"] == x["lastOpenedAt"] == x["readAt"] and x["readAt"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' -d '{"read":false}' "$article/reading" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["readAt"] is None and x["firstOpenedAt"] and x["lastOpenedAt"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' -d '{"interest":"not-interested"}' "$article/interest" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["interest"] == "not-interested" and x["interestUpdatedAt"] and x["savedAt"] and x["readAt"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' \
  -d '{"reasons":["duplicate","other"],"other":"Same event"}' "$article/interest-reasons" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["reasons"] == ["duplicate","other"] and x["otherReason"] == "Same event"'
test "$(curl -sS -o /dev/null -w '%{http_code}' "${auth[@]}" -X PUT -H 'Content-Type: application/json' \
  -d '{"reasons":["unknown"]}' "$article/interest-reasons")" = 400
curl -fsS "${auth[@]}" "$base/articles" | python3 -c 'import json,sys; assert not json.load(sys.stdin)["items"]'
curl -fsS "${auth[@]}" -X PUT -H 'Content-Type: application/json' -d '{"interest":null}' "$article/interest" \
  | python3 -c 'import json,sys; x=json.load(sys.stdin); assert x["interest"] is None and x["readAt"] and x["reasons"] is None'

# Only the explicitly configured local PhoneBox action may record an open without a browser session.
slot=$(python3 -c 'import hashlib,sys; print(int.from_bytes(hashlib.sha256(sys.argv[1].encode()).digest()[:4],"big") & 0x0fffffff)' "$id")
fixture='{"ownerId":"d399749f-9caa-4ba4-9996-260c791295a7","webhookUrl":"https://10.77.0.42:18443/api/push/household-news","webhookToken":"fixture-only-123456789012345678901234567890","certificateSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa"}'
printf '%s' "$fixture" | "${compose[@]}" exec -T household-news-api sh -c 'cat > /tmp/phonebox-fixture.json'
"${compose[@]}" exec -T -e News__PhoneBoxConfigPath=/tmp/phonebox-fixture.json household-news-api dotnet Household.News.dll phonebox-open "$slot" \
  | python3 -c 'import json,sys; assert json.load(sys.stdin)["url"] == "https://www.eurogamer.es/example"'
curl -fsS "${auth[@]}" "$base/articles" | python3 -c 'import json,sys; assert json.load(sys.stdin)["items"][0]["readAt"]'
