#!/usr/bin/env bash
# Packs the three libraries to a local feed, then restores, builds, publishes (Native AOT) and runs a consumer
# that lives outside the repository. Needs the .NET 11 SDK and a Native AOT toolchain (clang and zlib headers on Linux).
# Set SKIP_AOT=1 to skip the Native AOT publish. Set SMOKE_BROWSER=1 to check Datastar reconnects
# with Chromium and the npm dependencies installed in tests/browser (set CHROME_PATH if needed).
set -euo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
work="$(mktemp -d)"
trap 'kill "${server:-}" 2>/dev/null || true; rm -rf "$work"' EXIT
feed="${PACKAGE_OUTPUT:-$work/feed}"
mkdir -p "$feed"
feed="$(cd "$feed" && pwd)"
app="$work/app"
version="${PACKAGE_VERSION:-0.1.0-smoke.$(date +%s)}"
max_generator_kb="${MAX_GENERATOR_KB:-4096}"

echo "== Pack version $version"
for project in Hyper.Generators Hyper Hyper.UI; do
  dotnet pack "$root/$project" -c Release -o "$feed" -p:Version="$version" --nologo -v:q
done

echo "== Check the package layout"
require() { unzip -l "$1" | grep " $2\$" >/dev/null || { echo "missing $2 in $(basename "$1")"; exit 1; }; }
require_nuspec() { unzip -p "$1" "$2.nuspec" | grep "$3" >/dev/null || { echo "missing $3 in $2.nuspec"; exit 1; }; }
generators="$feed/HyperWidgets.Generators.$version.nupkg"
require "$generators" "analyzers/dotnet/cs/Hyper.Generators.dll"
require "$generators" "buildTransitive/HyperWidgets.Generators.targets"
require "$generators" "tools/net11.0/Hyper.Generators.dll"
require "$generators" "tools/net11.0/Hyper.Generators.runtimeconfig.json"
require "$generators" "tools/net11.0/Microsoft.CodeAnalysis.CSharp.dll"
require "$generators" "README.md"
require "$generators" "icon.png"
require_nuspec "$generators" "HyperWidgets.Generators" "<icon>icon.png</icon>"
require_nuspec "$generators" "HyperWidgets.Generators" "<readme>README.md</readme>"
if unzip -l "$generators" | grep "resources.dll" >/dev/null; then echo "satellite resource assemblies are packed"; exit 1; fi
size_kb=$(( $(stat -c %s "$generators") / 1024 ))
echo "HyperWidgets.Generators is $size_kb KB (limit $max_generator_kb KB)"
[ "$size_kb" -le "$max_generator_kb" ] || { echo "generator package is too large"; exit 1; }
unzip -p "$feed/HyperWidgets.$version.nupkg" HyperWidgets.nuspec | grep 'dependency id="HyperWidgets.Generators"' >/dev/null \
  || { echo "HyperWidgets does not depend on HyperWidgets.Generators"; exit 1; }
require_nuspec "$feed/HyperWidgets.UI.$version.nupkg" "HyperWidgets.UI" 'dependency id="HyperWidgets"'
if unzip -p "$feed/HyperWidgets.$version.nupkg" HyperWidgets.nuspec | grep 'dependency id="HyperWidgets.UI"' >/dev/null; then
  echo "core package depends on optional UI package"; exit 1
fi
for package in HyperWidgets HyperWidgets.UI HyperWidgets.Generators; do
  nupkg="$feed/$package.$version.nupkg"
  if unzip -Z1 "$nupkg" | grep -Ei '(^|/)(wwwroot|staticwebassets|contentFiles)/|(^|/)datastar[^/]*\.(js|mjs)$' >/dev/null; then
    echo "unexpected public browser assets in $package"; exit 1
  fi
done
for package in HyperWidgets HyperWidgets.UI; do
  nupkg="$feed/$package.$version.nupkg"
  require "$nupkg" "README.md"
  require "$nupkg" "icon.png"
  require_nuspec "$nupkg" "$package" "<icon>icon.png</icon>"
  require_nuspec "$nupkg" "$package" "<readme>README.md</readme>"
  require "$nupkg" "lib/net11.0/${package/HyperWidgets/Hyper}.dll"
done
require "$feed/HyperWidgets.$version.nupkg" "Datastar.LICENSE.txt"
require "$feed/HyperWidgets.$version.nupkg" "buildTransitive/HyperWidgets.targets"
require "$feed/HyperWidgets.$version.nupkg" "lib/net11.0/Hyper.xml"
require "$feed/HyperWidgets.UI.$version.nupkg" "lib/net11.0/Hyper.UI.xml"

echo "== Restore and build the consumer"
mkdir -p "$app"
cp "$root"/tests/package-smoke/consumer/* "$app/"
cat > "$app/nuget.config" <<NUGET
<configuration>
  <packageSources>
    <clear />
    <add key="smoke" value="$feed" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="smoke"><package pattern="HyperWidgets" /><package pattern="HyperWidgets.*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
NUGET
cd "$app"
# Simulate adding a component stylesheet to an existing consumer without editing its project.
mkdir -p Components bin obj
printf ':root { --smoke-convention-css: 1 }\n' > Components/CountCard.hyper.css
printf ':root { --smoke-unlisted-css: 1 }\n' > Components/unlisted.css
printf ':root { --smoke-excluded-css: 1 }\n' | tee bin/Generated.hyper.css > obj/Generated.hyper.css
# A retry must exercise the local packages even if NuGet already has this version.
export NUGET_PACKAGES="$work/packages"
dotnet build -c Release -p:HyperVersion="$version" -p:PublishAot=false --nologo -v:q -warnaserror
test -f obj/Release/net11.0/Hyper.Routes/Hyper.GeneratedRoutes.g.cs || { echo "the route tool did not run"; exit 1; }

echo "== Design-time build, as an IDE runs it"
dotnet msbuild -t:Compile -p:Configuration=Release -p:HyperVersion="$version" -p:PublishAot=false \
  -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -nologo -v:q

echo "== Check live adjacent CSS in the development consumer"
dotnet build -c Debug -p:HyperVersion="$version" -p:PublishAot=false --nologo -v:q -warnaserror
base=http://127.0.0.1:5199
ASPNETCORE_ENVIRONMENT=Development ASPNETCORE_URLS="$base" dotnet "$app/bin/Debug/net11.0/App.dll" &
server=$!
curl -fsS --retry 20 --retry-connrefused --retry-delay 1 "$base/_hyper/styles.css" -o "$work/live.css"
grep -Fq -- '--smoke-convention-css: 1' "$work/live.css"
printf ':root { --smoke-convention-css: 2 }\n' > Components/CountCard.hyper.css
curl -fsS "$base/_hyper/styles.css" -o "$work/live.css"
grep -Fq -- '--smoke-convention-css: 2' "$work/live.css"
kill "$server"
wait "$server" || true
unset server
printf ':root { --smoke-convention-css: 1 }\n' > Components/CountCard.hyper.css

if [ "${SKIP_AOT:-0}" = 1 ]; then
  echo "== Run the managed consumer (Native AOT skipped)"
  app_command=(dotnet "$app/bin/Release/net11.0/App.dll")
else
  echo "== Native AOT publish"
  rid="$(dotnet --info | awk '/RID:/ {print $2; exit}')"
  dotnet publish -c Release -r "$rid" -p:HyperVersion="$version" --nologo -v:q -warnaserror -warnaserror:IL2026,IL3050 -o "$work/out"
  echo "== Run the published app"
  app_command=("$work/out/App")
fi
ASPNETCORE_URLS=http://127.0.0.1:5199 "${app_command[@]}" &
server=$!
for _ in $(seq 1 50); do curl -fs http://127.0.0.1:5199/ -o "$work/page.html" && break; sleep 0.2; done
grep -q "Count is 3" "$work/page.html" || { echo "the page did not render"; exit 1; }
grep -q 'data-palette="smoke-vault"' "$work/page.html" || { echo "the packed palette did not render"; exit 1; }
curl -fs http://127.0.0.1:5199/_hyper/styles.css -o "$work/styling.css"
grep -Fq -- '--ui-card-fill:transparent' "$work/styling.css"
grep -Fq -- '--ui-card-pad-inline:0px' "$work/styling.css"
grep -Fq -- '--hw-motion-hover:110ms ease' "$work/styling.css"
grep -Fq '.layout-error-retry' "$work/styling.css"
if grep -Eq -- 'ui-site-|ui-hero|ui-media-gallery|\.marketing-|--site-layout-' "$work/styling.css"; then
  echo "sample marketing styles were bundled in the package"
  exit 1
fi
tr '\n' ' ' < "$work/styling.css" | grep -E '\.ui-btn:enabled:active[[:space:]]*\{[[:space:]]*background-color:[[:space:]]*color-mix\(' >/dev/null
grep -Fq -- '--hw-edge-color: var(--ui-border)' "$work/styling.css"
grep -Fq -- '--smoke-adjacent-css: 1' "$work/styling.css"
test "$(grep -Fc -- '--smoke-convention-css: 1' "$work/styling.css")" -eq 1
if grep -Eq -- '--smoke-(unlisted|excluded)-css:' "$work/styling.css"; then
  echo "unlisted or SDK-excluded CSS was bundled"
  exit 1
fi
button_line="$(grep -nFm1 '.ui-btn:enabled:active' "$work/styling.css" | cut -d: -f1)"
card_line="$(grep -nFm1 -- '--hw-edge-color: var(--ui-border)' "$work/styling.css" | cut -d: -f1)"
test "$button_line" -lt "$card_line" || { echo "adjacent CSS was not sorted by project-relative path"; exit 1; }
datastar_url="$(sed -n 's/.*href="\([^" ]*\/datastar\.js\)".*/\1/p' "$work/page.html" | head -n 1)"
[ -n "$datastar_url" ] || { echo "bundled Datastar not linked"; exit 1; }
curl -fs "http://127.0.0.1:5199$datastar_url" -o "$work/datastar.js"
printf '%s  %s\n' 2837d87acf6ee0ba8e4e63765926c25a98d63883b02f88be194a86b81d3fd24a "$work/datastar.js" | sha256sum -c -
module_url="$(sed -n 's/.*src="\([^" ]*\/modules\/[^" ]*\)".*/\1/p' "$work/page.html" | head -n 1)"
[ -n "$module_url" ] || { echo "the embedded module was not linked"; exit 1; }
curl -fs "http://127.0.0.1:5199$module_url" | grep -q 'embedded smoke module' || { echo "the embedded module was not served"; exit 1; }
curl -fs http://127.0.0.1:5199/no-script -o "$work/no-script.html"
grep -q "Plain page" "$work/no-script.html" || { echo "script-free page did not render"; exit 1; }
grep -Fq 'name="role"' "$work/no-script.html"
grep -Fq 'multiple name="roles"' "$work/no-script.html"
grep -Fq 'name="roles.__present" value="1"' "$work/no-script.html"
grep -Fq 'value="5" selected' "$work/no-script.html"
if grep -Eiq '<script|importmap|modulepreload|/modules/' "$work/no-script.html"; then echo "script-free page included script or a module"; exit 1; fi
curl -fs http://127.0.0.1:5199/typed/37 -o "$work/typed.html"
grep -q "Typed value: 37" "$work/typed.html" || { echo "generated typed route did not bind"; exit 1; }
form_token="$(curl -fs -c "$work/form-cookies" http://127.0.0.1:5199/form-token)"
post_form() {
  local endpoint="$1" status="$2" expected="$3"
  shift 3
  local actual
  actual="$(curl -sS -b "$work/form-cookies" -o "$work/form-response" -w '%{http_code}' \
    --data-urlencode "__RequestVerificationToken=$form_token" "$@" "http://127.0.0.1:5199/$endpoint")"
  if [ "$actual" != "$status" ] || [ "$(cat "$work/form-response")" != "$expected" ]; then
    echo "POST /$endpoint: expected $status ($expected), got $actual ($(cat "$work/form-response"))"
    return 1
  fi
}
post_form form-scalar 200 '3:<absent>' --data-urlencode quantity=3
post_form form-scalar 200 '3:' --data-urlencode quantity=3 --data-urlencode note=
post_form form-scalar 400 '' --data-urlencode quantity=malformed
post_form form-scalar 400 ''
# curl encodes each value. The field names with percent escapes need URL encoding as well.
post_form form-attempt 200 'added.2:12x:;first:1:<absent>' \
  --data-urlencode 'Lines.index=added%2E2' --data-urlencode 'Lines.index=first' \
  --data-urlencode 'Lines[first].Quantity=1' --data-urlencode 'Lines[removed].Quantity=99' \
  --data-urlencode 'Lines%5Badded%252E2%5D.Quantity=12x' --data-urlencode 'Lines%5Badded%252E2%5D.Tags.__present=1'
post_form form-attempt 200 'first:1:' \
  --data-urlencode '__order:Lines=first' --data-urlencode 'Lines[first].Quantity=1' \
  --data-urlencode '__present:Lines[first].Tags=1'
if [ "${FormComplexProbe:-false}" = true ]; then
  post_form form-complex 200 'Ada:3' --data-urlencode Customer=Ada --data-urlencode 'Lines[0].Quantity=3'
  post_form form-complex 400 '' --data-urlencode Customer=Ada --data-urlencode 'Lines[0].Quantity=malformed'
  post_form form-collection 200 '3,5' --data-urlencode '[0].Quantity=3' --data-urlencode '[1].Quantity=5'
  post_form form-collection 400 '' --data-urlencode '[0].Quantity=malformed'
fi

if [ "${SMOKE_BROWSER:-0}" = 1 ]; then
  BASE_URL=http://127.0.0.1:5199 node "$root/tests/browser/packed-terminal.mjs"
fi

kill "$server"
wait "$server" || true
SMOKE_OPTIONAL=0 ASPNETCORE_URLS=http://127.0.0.1:5199 "${app_command[@]}" &
server=$!
for _ in $(seq 1 50); do curl -fs http://127.0.0.1:5199/ -o "$work/ordinary.html" && break; sleep 0.2; done
grep -q "Ordinary page" "$work/ordinary.html" || { echo "ordinary page did not render"; exit 1; }
if grep -q '/modules/' "$work/ordinary.html"; then echo "unregistered module linked on ordinary page"; exit 1; fi
script_url="$(sed -n 's/.*src="\([^" ]*\/hyper\.js?[^" ]*\)".*/\1/p' "$work/ordinary.html" | head -n 1)"
[ -n "$script_url" ] || { echo "ordinary page did not link Hyper script"; exit 1; }
curl -fs "http://127.0.0.1:5199$script_url" -o "$work/hyper.js"
if grep -Eq 'window\.HyperClipboard|data-combobox|ui-sheet-scroller' "$work/hyper.js"; then echo "unregistered optional script included"; exit 1; fi
for missing in /_hyper/hyper-viewer.js "$module_url"; do
  status="$(curl -s -o /dev/null -w '%{http_code}' "http://127.0.0.1:5199$missing")"
  [ "$status" = 404 ] || { echo "unregistered asset $missing returned $status"; exit 1; }
done
echo "Package smoke test passed."
