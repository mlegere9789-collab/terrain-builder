#!/bin/bash
# Build the offline package folder (same layout as TerrainBuilder-1.0.0-offline) into ./dist/TerrainBuilder-<version><suffix>-offline.
# The version comes from ONE place: <Version> in Directory.Build.props (and the label <TerraVersionSuffix>).
# usage: scripts/package.sh [--no-build]
# optional signing: TERRA_SIGN_CMD / TERRA_VERIFY_CMD (see scripts/sign_binaries.sh and docs/APP_CONTROL.md). Without them the package is UNSIGNED and the checks say so.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)
SUFFIX=$(sed -n 's:.*<TerraVersionSuffix>\(.*\)</TerraVersionSuffix>.*:\1:p' Directory.Build.props | head -1)
[ -n "$VERSION" ] || { echo "no <Version> in Directory.Build.props" >&2; exit 1; }
OUT=dist/TerrainBuilder-${VERSION}${SUFFIX}-offline
[ "${1:-}" = "--no-build" ] || dotnet build Terrain.sln -c Release --disable-build-servers -m:1
rm -rf "$OUT"; mkdir -p "$OUT"/{cli,net7.0,net8.0,net48,docs}
R=docs/recovered_1.0.0
# documents, tutorial, samples
cp "$R"/README.md "$R"/manifest.yml "$R"/manual.en.html "$R"/manual.fr.html "$OUT"/
cp -r "$R"/tutorial "$R"/samples "$OUT"/
cp docs/THIRD-PARTY-NOTICES.md "$OUT"/   # the ONE complete notices file (code, embedded data, services, licence texts); the recovered 1.0.0 one is a subset and is not shipped
for f in "$R"/*.md "$R"/*.png; do b=$(basename "$f"); case "$b" in README.md|THIRD-PARTY-NOTICES.md) ;; *) cp "$f" "$OUT/docs/";; esac; done
cp -r "$R"/integration "$OUT"/docs/
cp docs/*.md "$OUT"/docs/   # the rebuilt modules' own documents (they replace same-named recovered ones)
# the easy guide (EN + FR) goes at the package root, next to README.md, and only there: it names docs/... paths relative to the root
for g in START_HERE.md START_HERE.fr.md; do cp "docs/$g" "$OUT"/; rm -f "$OUT/docs/$g"; done
# plug-in layouts
for tfm in net7.0 net48; do
  PLUG=src/Terra.Plugin/bin/Release/$tfm; GH=src/Terra.Gh/bin/Release/$tfm
  for d in "$PLUG"/Terra.*.dll; do cp "$d" "$OUT/$tfm/"; done
  cp "$PLUG"/TerrainBuilder.dll "$OUT/$tfm/TerrainBuilder.rhp"
  cp "$GH"/TerrainBuilder.Gh.dll "$OUT/$tfm/TerrainBuilder.Gh.gha"
done
# net48 runtime dependencies shipped next to the plug-in
for f in Microsoft.Bcl.AsyncInterfaces Microsoft.Bcl.HashCode System.Buffers System.Memory System.Numerics.Vectors System.Runtime.CompilerServices.Unsafe System.Text.Encodings.Web System.Text.Json System.Threading.Tasks.Extensions System.ValueTuple; do
  cp src/Terra.Plugin/bin/Release/net48/$f.dll "$OUT/net48/"
done
cp "$OUT"/net7.0/* "$OUT"/net8.0/
# command-line tool (net8.0)
CLI=src/Terra.Cli/bin/Release/net8.0
cp "$CLI"/terra "$CLI"/terra.dll "$CLI"/terra.pdb "$CLI"/terra.deps.json "$CLI"/terra.runtimeconfig.json "$OUT"/cli/
for n in Audit Core Geodesy IO Mosaic Pipeline Style Surface Verify AnyPlace Install; do cp "$CLI"/Terra.$n.dll "$CLI"/Terra.$n.pdb "$OUT"/cli/; done
# optional Authenticode signing (env TERRA_SIGN_CMD, see scripts/sign_binaries.sh); without it the package is unsigned and says so
bash scripts/sign_binaries.sh "$OUT/net48" "$OUT/net7.0" "$OUT/net8.0" "$OUT/cli"
( cd "$OUT" && find . -type f ! -name SHA256SUMS.txt | sort | xargs sha256sum > SHA256SUMS.txt )
echo "package: $OUT ($(find "$OUT" -type f | wc -l) files)"
# Yak (.yak) and Rhino installer (.rhi) packages, checked; the manifest url stays a placeholder until the owner names the project page
dotnet "$OUT"/cli/terra.dll package build --build-dir "$OUT" --out dist --version "$VERSION" --notices docs/THIRD-PARTY-NOTICES.md --docs "$OUT"/docs --start-here "$OUT"
dotnet "$OUT"/cli/terra.dll package check "dist/terrain-builder-${VERSION}-rh8_0-any.yak" "dist/terrain-builder-${VERSION}.rhi"
