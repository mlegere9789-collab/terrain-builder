#!/bin/bash
# Builds the final offline package of Terrain Builder into ./dist:
#   dist/TerrainBuilder-<v><suffix>-offline/        the folder (net48, net7.0, net8.0 plug-in layouts, cli, docs, tutorial, samples, SHA256SUMS.txt)
#   dist/TerrainBuilder-<v><suffix>-offline.zip     the same folder as one zip
#   dist/terrain-builder-<v>-rh8_0-any.yak            the Yak package (Rhino's package manager)
#   dist/terrain-builder-<v>.rhi                      the Rhino installer package (double-click)
#   dist/SHA256SUMS                                   checksums of the zip, the .yak and the .rhi
# and checks every one of them: yakcheck and rhicheck (terra package check: structure, manifest, checksums, safe paths, one .rhp per runtime),
# packcheck (the offline folder and its zip: required files, every checksum of SHA256SUMS.txt, the zip holds the folder), and an install into a scratch folder.
# <v> is the <Version> of Directory.Build.props, followed by the label <TerraVersionSuffix> in the folder and zip names.
# Optional signing: TERRA_SIGN_CMD / TERRA_VERIFY_CMD (see scripts/sign_binaries.sh and docs/APP_CONTROL.md); without them the package is UNSIGNED and the checks say so. Nothing is downloaded; the manifest url stays a placeholder until the owner names the project page.
# usage: scripts/package.sh [--no-build] [--keep]     (--keep leaves dist/ in place; without it the script is meant to be run, checked and followed by rm -rf dist)
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
NOBUILD=0
for arg in "$@"; do
  case "$arg" in --no-build) NOBUILD=1;; --keep) ;; *) echo "unknown option $arg" >&2; exit 64;; esac
done
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)
[ -n "$VERSION" ] || { echo "no <Version> in Directory.Build.props" >&2; exit 1; }
SUFFIX=$(sed -n 's:.*<TerraVersionSuffix>\(.*\)</TerraVersionSuffix>.*:\1:p' Directory.Build.props | head -1)
NAME=TerrainBuilder-${VERSION}${SUFFIX}-offline
OUT=dist/$NAME
YAK=terrain-builder-$VERSION-rh8_0-any.yak
RHI=terrain-builder-$VERSION.rhi
[ "$NOBUILD" = 1 ] || dotnet build Terrain.sln -c Release --disable-build-servers -m:1
rm -rf dist; mkdir -p "$OUT"/{cli,net7.0,net8.0,net48,docs}
R=docs/recovered_1.0.0
# tutorial, samples. The README, the manifest and the manual pages at the root are NOT copied from the recovered first delivery (they say version 1.0.0, "working title" and name one agency as the only use of the
# network); they are generated from this version of the product by `terra package docs` below (QC-4 M-2).
cp -r "$R"/tutorial "$R"/samples "$OUT"/
cp LICENSE "$OUT"/   # the owner has not chosen a licence yet: the file says so (QC-2 F-12)
cp docs/THIRD-PARTY-NOTICES.md "$OUT"/   # the ONE complete notices file (code, embedded data, services, licence texts); the recovered 1.0.0 one is a subset and is not shipped
for f in "$R"/*.md "$R"/*.png; do b=$(basename "$f"); case "$b" in README.md|THIRD-PARTY-NOTICES.md) ;; *) cp "$f" "$OUT/docs/";; esac; done
cp -r "$R"/integration "$OUT"/docs/
cp docs/*.md "$OUT"/docs/   # the rebuilt modules' own documents (they replace same-named recovered ones), among them PROVIDER-NOTICES.md and MESSAGE_CODES.md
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
# command-line tool (net8.0): the tool and every Terra library it loads
CLI=src/Terra.Cli/bin/Release/net8.0
cp "$CLI"/terra.dll "$CLI"/terra.pdb "$CLI"/terra.deps.json "$CLI"/terra.runtimeconfig.json "$OUT"/cli/   # NOT the apphost "terra": it is an ELF program of the build machine
for d in "$CLI"/Terra.*.dll; do b=$(basename "$d" .dll); cp "$d" "$OUT"/cli/; [ -f "$CLI/$b.pdb" ] && cp "$CLI/$b.pdb" "$OUT"/cli/; done
# how to start the tool on every OS (QC-2 F-01): terra.cmd (Windows) and terra (macOS, Linux) run cli/terra.dll with the .NET 8 runtime; terra.exe is the same tool as ONE self-contained
# Windows x64 program that needs nothing installed (set TERRA_NO_EXE=1 to leave it out, e.g. without the NuGet runtime pack; the check then says so)
cp scripts/launchers/terra.cmd scripts/launchers/terra "$OUT"/
chmod 755 "$OUT"/terra
if [ "${TERRA_NO_EXE:-0}" != 1 ]; then
  WINPUB=$(mktemp -d)
  dotnet publish src/Terra.Cli/Terra.Cli.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false --disable-build-servers -o "$WINPUB"
  cp "$WINPUB"/terra.exe "$OUT"/terra.exe
  rm -rf "$WINPUB"
fi
# the texts at the root, generated from the current product: README.md and README.fr.md (version, platforms, network statement generated by Terra.Env.NetworkStatement), manifest.yml, manual.en.html, manual.fr.html
dotnet "$OUT/cli/terra.dll" package docs --out "$OUT" --version "$VERSION"
# nothing stale may be at the root: the recovered first delivery said "IGN only", "working title" and its own version number
for f in README.md README.fr.md manifest.yml manual.en.html manual.fr.html START_HERE.md START_HERE.fr.md; do
  for stale in "IGN only" "working title" "Working title" "example.invalid/terrain-builder-1" "Not built or tested for macOS" "no network access unless you use the optional download assistant"; do
    if grep -qF -- "$stale" "$OUT/$f"; then echo "package: $f still says \"$stale\"" >&2; exit 2; fi
  done
  if [ "$VERSION" != "1.0.0" ] && grep -qE -- "(^|[^0-9.])1\.0\.0([^0-9.]|$)" "$OUT/$f"; then echo "package: $f still names the version 1.0.0 (this package is $VERSION)" >&2; exit 2; fi
done
grep -qE "^version: '?$VERSION'?\s*$" "$OUT/manifest.yml" || { echo "package: manifest.yml does not carry version $VERSION" >&2; exit 2; }
# the notices file is the one complete docs/THIRD-PARTY-NOTICES.md (copied above); the optional signing step runs before the checksums are written
bash scripts/sign_binaries.sh "$OUT" "$OUT/net48" "$OUT/net7.0" "$OUT/net8.0" "$OUT/cli"
( cd "$OUT" && find . -type f ! -name SHA256SUMS.txt | sort | xargs sha256sum > SHA256SUMS.txt )
echo "package folder: $OUT ($(find "$OUT" -type f | wc -l) files)"
TERRA="dotnet $OUT/cli/terra.dll"
# Yak (.yak) and Rhino installer (.rhi) packages; the manifest url stays a placeholder until the owner names the project page
$TERRA package build --build-dir "$OUT" --version "$VERSION" --out dist --notices docs/THIRD-PARTY-NOTICES.md --docs "$OUT"/docs --start-here "$OUT"
# the offline zip: the folder, in a fixed order, no extra file attributes
# every entry gets the same fixed time (the yak and the rhi use 2026-01-01 too) so the zip is byte-identical from run to run; TZ=UTC because the zip format stores local time
find "$OUT" -exec touch -h -d "2026-01-01 00:00:00 UTC" {} +
( cd dist && find "$NAME" -type f | LC_ALL=C sort | TZ=UTC zip -X -q "$NAME.zip" -@ )
# one list of checksums for the three files that leave the machine
( cd dist && sha256sum "$NAME.zip" "$YAK" "$RHI" > SHA256SUMS )
# ---- checks
echo "== yakcheck and rhicheck"
$TERRA package check "dist/$YAK" "dist/$RHI"
echo "== packcheck: the offline folder"
for f in LICENSE net48/TerrainBuilder.rhp net7.0/TerrainBuilder.rhp net8.0/TerrainBuilder.rhp net48/TerrainBuilder.Gh.gha net7.0/TerrainBuilder.Gh.gha net48/Terra.Core.dll cli/terra.dll README.md README.fr.md THIRD-PARTY-NOTICES.md manual.en.html manual.fr.html manifest.yml docs/MESSAGE_CODES.md docs/PROVIDER-NOTICES.md docs/RHINO_VERIFICATION.md SHA256SUMS.txt; do
  [ -f "$OUT/$f" ] || { echo "packcheck: missing $f" >&2; exit 2; }
done
for lib in Core Sun Flora Plants Materials Figures City Env AnyPlace Render Intent; do
  for tfm in net48 net7.0; do [ -f "$OUT/$tfm/Terra.$lib.dll" ] || { echo "packcheck: $tfm/Terra.$lib.dll is not in the package" >&2; exit 2; }; done
done
for lib in Core Audit AnyPlace Install City Materials Env Render Pipeline; do
  [ -f "$OUT/cli/Terra.$lib.dll" ] || { echo "packcheck: cli/Terra.$lib.dll is not in the package" >&2; exit 2; }
done
( cd "$OUT" && sha256sum --quiet -c SHA256SUMS.txt ) || { echo "packcheck: a file of the folder does not match SHA256SUMS.txt" >&2; exit 2; }
echo "packcheck: $(wc -l < "$OUT/SHA256SUMS.txt") files match SHA256SUMS.txt"
echo "== packcheck: the offline folder starts on every OS and carries no build-machine path"
NOEXE=""; [ "${TERRA_NO_EXE:-0}" = 1 ] && NOEXE="--no-exe"
$TERRA package check-folder "$OUT" --build-root "$PWD" $NOEXE
# the Python sample takes the DLLs from net7.0/ and the tutorial file from tutorial/ of the same unzipped folder (QC-2 F-14)
if command -v python3 >/dev/null 2>&1; then
  python3 -I "$OUT/samples/python/build_e1027.py" --where "$OUT" >/dev/null || { echo "packcheck: samples/python/build_e1027.py does not find its files in the package layout" >&2; exit 2; }
fi
echo "== packcheck: the zip"
( cd dist && sha256sum --quiet -c SHA256SUMS ) || { echo "packcheck: dist/SHA256SUMS does not match" >&2; exit 2; }
SCRATCH=$(mktemp -d)
trap 'rm -rf "$SCRATCH"' EXIT
unzip -q "dist/$NAME.zip" -d "$SCRATCH"
( cd "$SCRATCH/$NAME" && sha256sum --quiet -c SHA256SUMS.txt ) || { echo "packcheck: the zip does not hold the folder" >&2; exit 2; }
echo "packcheck: the zip unpacks to $(find "$SCRATCH/$NAME" -type f | wc -l) files that match their checksums"
echo "== install into a scratch folder, then remove it"
$TERRA package install "dist/$YAK" --root "$SCRATCH/packages"
$TERRA package status --root "$SCRATCH/packages"
$TERRA package uninstall --root "$SCRATCH/packages"
echo "package: dist/ holds $(ls dist | tr '\n' ' ')"
