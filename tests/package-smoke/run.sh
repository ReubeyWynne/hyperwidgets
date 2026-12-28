#!/usr/bin/env bash
# Packs the three libraries to a local feed, then restores, builds, publishes (Native AOT) and runs a consumer
# that lives outside the repository. Needs the .NET 11 SDK and a Native AOT toolchain (clang and zlib headers on Linux).
# Set SKIP_AOT=1 to skip the Native AOT publish.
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
require() { unzip -l "$1" | grep -q " $2\$" || { echo "missing $2 in $(basename "$1")"; exit 1; }; }
require_nuspec() { unzip -p "$1" "$2.nuspec" | grep -q "$3" || { echo "missing $3 in $2.nuspec"; exit 1; }; }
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
if unzip -l "$generators" | grep -q "resources.dll"; then echo "satellite resource assemblies are packed"; exit 1; fi
size_kb=$(( $(stat -c %s "$generators") / 1024 ))
echo "HyperWidgets.Generators is $size_kb KB (limit $max_generator_kb KB)"
[ "$size_kb" -le "$max_generator_kb" ] || { echo "generator package is too large"; exit 1; }
unzip -p "$feed/HyperWidgets.$version.nupkg" HyperWidgets.nuspec | grep -q 'dependency id="HyperWidgets.Generators"' \
  || { echo "HyperWidgets does not depend on HyperWidgets.Generators"; exit 1; }
for package in HyperWidgets HyperWidgets.UI; do
  nupkg="$feed/$package.$version.nupkg"
  require "$nupkg" "README.md"
  require "$nupkg" "icon.png"
  require_nuspec "$nupkg" "$package" "<icon>icon.png</icon>"
  require_nuspec "$nupkg" "$package" "<readme>README.md</readme>"
  require "$nupkg" "lib/net11.0/${package/HyperWidgets/Hyper}.dll"
done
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
# A retry must exercise the local packages even if NuGet already has this version.
export NUGET_PACKAGES="$work/packages"
dotnet build -c Release -p:HyperVersion="$version" -p:PublishAot=false --nologo -v:q -warnaserror
test -f obj/Release/net11.0/Hyper.Routes/Hyper.GeneratedRoutes.g.cs || { echo "the route tool did not run"; exit 1; }

echo "== Design-time build, as an IDE runs it"
dotnet msbuild -t:Compile -p:Configuration=Release -p:HyperVersion="$version" -p:PublishAot=false \
  -p:DesignTimeBuild=true -p:SkipCompilerExecution=true -p:ProvideCommandLineArgs=true -nologo -v:q

if [ "${SKIP_AOT:-0}" = 1 ]; then echo "== Skipping the Native AOT publish"; exit 0; fi

echo "== Native AOT publish"
rid="$(dotnet --info | awk '/RID:/ {print $2; exit}')"
dotnet publish -c Release -r "$rid" -p:HyperVersion="$version" --nologo -v:q -warnaserror -warnaserror:IL2026,IL3050 -o "$work/out"

echo "== Run the published app"
ASPNETCORE_URLS=http://127.0.0.1:5199 "$work/out/App" &
server=$!
for _ in $(seq 1 50); do curl -fs http://127.0.0.1:5199/ -o "$work/page.html" && break; sleep 0.2; done
grep -q "Count is 3" "$work/page.html" || { echo "the page did not render"; exit 1; }
module_url="$(sed -n 's/.*src="\([^" ]*\/modules\/[^" ]*\)".*/\1/p' "$work/page.html" | head -n 1)"
[ -n "$module_url" ] || { echo "the embedded module was not linked"; exit 1; }
curl -fs "http://127.0.0.1:5199$module_url" | grep -q 'embedded smoke module' || { echo "the embedded module was not served"; exit 1; }
echo "Package smoke test passed."
