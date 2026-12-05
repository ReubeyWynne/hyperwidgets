#!/usr/bin/env bash
set -euo pipefail
base=${1%/}
tmp=$(mktemp -d)
trap 'rm -rf -- "$tmp"' EXIT

curl --fail --silent --show-error --retry 15 --retry-all-errors --retry-delay 2 --max-time 10 \
  "$base/healthz" -o "$tmp/health"
curl --fail --silent --show-error --max-time 10 "$base/portfolio/work/above-the-clouds" -o "$tmp/project.html"
grep -Fq "<link rel=\"canonical\" href=\"$base/portfolio/work/above-the-clouds\">" "$tmp/project.html"
curl --fail --silent --show-error --max-time 10 "$base/portfolio-art/above-the-clouds.jpg" -o "$tmp/project.jpg"
test -s "$tmp/project.jpg"
curl --fail --silent --show-error --max-time 10 -H 'Datastar-Request: true' "$base/todos" -o "$tmp/todos.sse"
grep -Fq 'event: datastar-patch-elements' "$tmp/todos.sse"
echo 'PASS demo readiness, canonical URL, static artwork and Datastar navigation'
