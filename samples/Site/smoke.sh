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

for path in /forms /streams /benchmarks /docs /docs/layout /docs/regions /docs/kit /docs/hyper-api /docs/hyper-ui-api; do
  curl "${curl_args[@]}" "$base$path" -o "$tmp/page.html"
done

for asset in /favicon.svg /icon.png /og-image.png /images/kit.gif /images/responsive.gif; do
  curl "${curl_args[@]}" "$base$asset" -o "$tmp/asset.bin"
  test -s "$tmp/asset.bin"
done

curl "${curl_args[@]}" -H 'Datastar-Request: true' "$base/kit" -o "$tmp/kit.sse"
grep -Fq 'event: datastar-patch-elements' "$tmp/kit.sse"

status=$(curl --silent --show-error --max-time 10 "${insecure[@]}" --output /dev/null --write-out '%{http_code}' "$base/docs/does-not-exist")
test "$status" = "404"

echo 'PASS site readiness, canonical and OG metadata, native tables, docs, assets, 404 and Datastar navigation'
