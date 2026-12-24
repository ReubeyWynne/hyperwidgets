#!/usr/bin/env bash
set -euo pipefail
base=${1%/}
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT

insecure=()
if [ "${SMOKE_INSECURE:-0}" = 1 ]; then
  insecure=(--insecure)
fi
curl_args=(--fail --silent --show-error --max-time 10 "${insecure[@]}")

curl "${curl_args[@]}" --retry 15 --retry-all-errors --retry-delay 2 "$base/healthz" -o "$tmp/health"

curl "${curl_args[@]}" "$base/" -o "$tmp/home.html"
grep -Fq "<link rel=\"canonical\" href=\"$base/\">" "$tmp/home.html"
grep -Fq "<meta property=\"og:image\" content=\"$base/og-image.png\">" "$tmp/home.html"

curl "${curl_args[@]}" "$base/kit" -o "$tmp/kit.html"
grep -Fq "<table" "$tmp/kit.html"
grep -Fq 'scope="col"' "$tmp/kit.html"

curl "${curl_args[@]}" "$base/clockwork" -o "$tmp/clockwork.html"
grep -Fq 'id="cw-house"' "$tmp/clockwork.html"

for path in /showcase /layout /forms /streams /benchmarks /search "/search?q=DataList" /docs /docs/getting-started /docs/architecture /docs/layout /docs/regions /docs/testing /docs/cookbook /docs/kit /docs/diagnostics /docs/source-map /docs/hyper-api /docs/hyper-ui-api; do
  curl "${curl_args[@]}" "$base$path" -o "$tmp/page.html"
done

curl "${curl_args[@]}" "$base/docs/hyper-api" -o "$tmp/hyper-api.html"
grep -Fq 'id="hyper-patch"' "$tmp/hyper-api.html"
grep -Fq 'site-api-summary' "$tmp/hyper-api.html"
grep -Fq 'data-on-intersect__once' "$tmp/hyper-api.html"

curl "${curl_args[@]}" "$base/api-details/hyper-api/hyper-alignment" -o "$tmp/api-details.sse"
grep -Fq 'hyper-alignment--deconstruct-double-double' "$tmp/api-details.sse"

curl "${curl_args[@]}" "$base/docs/hyper-api?type=hyper-alignment" -o "$tmp/hyper-api-type.html"
grep -Fq 'site-api-details' "$tmp/hyper-api-type.html"
grep -Fq 'id="hyper-alignment--deconstruct-double-double"' "$tmp/hyper-api-type.html"

curl "${curl_args[@]}" "$base/docs/hyper-ui-api" -o "$tmp/hyper-ui-api.html"
grep -Fq 'Hyper.UI.Kit' "$tmp/hyper-ui-api.html"

curl "${curl_args[@]}" "$base/docs/diagnostics" -o "$tmp/diagnostics.html"
grep -Fq 'HWR107' "$tmp/diagnostics.html"

curl "${curl_args[@]}" "$base/robots.txt" -o "$tmp/robots.txt"
grep -Fq 'Sitemap:' "$tmp/robots.txt"

curl "${curl_args[@]}" "$base/sitemap.xml" -o "$tmp/sitemap.xml"
grep -Fq '/docs/architecture' "$tmp/sitemap.xml"

curl "${curl_args[@]}" "$base/llms.txt" -o "$tmp/llms.txt"
grep -Fq '/docs/getting-started.md' "$tmp/llms.txt"

curl "${curl_args[@]}" "$base/llms-full.txt" -o "$tmp/llms-full.txt"
grep -Fq '<!-- source: /docs/cookbook.md -->' "$tmp/llms-full.txt"

curl "${curl_args[@]}" "$base/docs/getting-started.md" -o "$tmp/getting-started.md"
grep -Fq '# Getting started' "$tmp/getting-started.md"

for asset in /favicon.svg /icon.png /og-image.png /images/kit.gif /images/responsive.gif /images/portfolio.png /images/skirmish.png; do
  curl "${curl_args[@]}" "$base$asset" -o "$tmp/asset.bin"
  test -s "$tmp/asset.bin"
done

curl "${curl_args[@]}" -H 'Datastar-Request: true' "$base/kit" -o "$tmp/kit.sse"
grep -Fq 'event: datastar-patch-elements' "$tmp/kit.sse"

status=$(curl --silent --show-error --max-time 10 "${insecure[@]}" --output /dev/null --write-out '%{http_code}' "$base/docs/does-not-exist")
test "$status" = "404"

echo 'PASS site readiness, canonical and OG metadata, Showcase, discovery endpoints, API XML docs, search, assets, 404 and Datastar navigation'
