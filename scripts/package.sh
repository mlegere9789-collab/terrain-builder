#!/bin/bash
# Build the 1.0.1-recovered offline package folder (same layout as TerrainBuilder-1.0.0-offline) into ./dist/TerrainBuilder-1.0.1-recovered-offline
# usage: scripts/package.sh [--no-build]
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
OUT=dist/TerrainBuilder-1.0.1-recovered-offline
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
( cd "$OUT" && find . -type f ! -name SHA256SUMS.txt | sort | xargs sha256sum > SHA256SUMS.txt )
echo "package: $OUT ($(find "$OUT" -type f | wc -l) files)"
# Yak (.yak) and Rhino installer (.rhi) packages, checked; the manifest url stays a placeholder until the owner names the project page
dotnet "$OUT"/cli/terra.dll package build --build-dir "$OUT" --out dist --version 1.0.1 --notices docs/THIRD-PARTY-NOTICES.md --docs "$OUT"/docs
dotnet "$OUT"/cli/terra.dll package check dist/terrain-builder-1.0.1-rh8_0-any.yak dist/terrain-builder-1.0.1.rhi
