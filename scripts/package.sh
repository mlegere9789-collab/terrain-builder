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
# and sbom.cdx.json (CycloneDX 1.5: name, version, SHA-256, licence and purpose of every program file and every library or data set of the third-party notices), made from the files
# of the folder after signing, shipped in the folder, the zip, the .yak and the .rhi, listed in SHA256SUMS.txt and checked by `terra package check` (P15, P16) and `check-folder` (F12-F14).
# Optional signing: set the environment of ONE route (TERRA_SIGN_ROUTE=signtool|artifact-signing|jsign, see scripts/sign_binaries.sh and docs/SIGNING_SETUP.md) or TERRA_SIGN_CMD / TERRA_VERIFY_CMD;
# when one is set, a dry run signs a throwaway file BEFORE the long build and stops with a plain message if the command does not work. Without any, the package is UNSIGNED and the checks say so.
# Nothing is downloaded. The manifest url (https://example.invalid/terrain-builder) is a clearly flagged PLACEHOLDER in a developer build; --release refuses to run without a real one.
# usage: scripts/package.sh [--no-build] [--keep] [--release [--manifest-url https://...] [--require-signed]]
#   --keep            leaves dist/ in place; without it the script is meant to be run, checked and followed by rm -rf dist
#   --release         a package meant to leave the machine: needs a real manifest url (--manifest-url or TERRA_MANIFEST_URL, https, not the placeholder) and says so loudly if it is unsigned
#   --manifest-url U  the project page written into manifest.yml, README and the .yak/.rhi manifest
#   --require-signed  (with or without --release) the package check fails when any Terrain Builder program file is unsigned
set -euo pipefail
# the signing secrets are for scripts/sign_binaries.sh only: every dotnet process (MSBuild with the task assemblies of the NuGet packages it restores, the package tools) runs without them (QC10-17)
nosecrets() { env -u TERRA_SIGN_STOREPASS -u TERRA_SIGN_KEYPASS -u TERRA_SIGN_PFX_BASE64 -u TERRA_SIGN_CERTFILE_BASE64 -u TERRA_SIGN_KEYSTORE_NAME -u TERRA_SIGN_ALIAS "$@"; }
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
NOBUILD=0; RELEASE=0; REQUIRE_SIGNED=0
MANIFEST_URL="${TERRA_MANIFEST_URL:-}"
PLACEHOLDER_URL="https://example.invalid/terrain-builder"
while [ $# -gt 0 ]; do
  case "$1" in
    --no-build) NOBUILD=1;;
    --keep) ;;
    --release) RELEASE=1;;
    --require-signed) REQUIRE_SIGNED=1;;
    --manifest-url) shift; [ $# -gt 0 ] || { echo "package: --manifest-url needs an address (https://...)" >&2; exit 64; }; MANIFEST_URL="$1";;
    --manifest-url=*) MANIFEST_URL="${1#--manifest-url=}";;
    *) echo "unknown option $1" >&2; exit 64;;
  esac
  shift
done
if [ "$RELEASE" = 1 ]; then
  case "$MANIFEST_URL" in
    "") echo "package: --release needs the real project address for the manifest: give --manifest-url https://... or set TERRA_MANIFEST_URL. The address in a developer build is the placeholder $PLACEHOLDER_URL and must never be shipped. Nothing was built." >&2; exit 65;;
    https://*) ;;
    *) echo "package: the manifest address must start with https:// (got: $MANIFEST_URL). Nothing was built." >&2; exit 65;;
  esac
  case "$MANIFEST_URL" in
    *example.invalid*|*example.com*|*example.org*|*localhost*|*127.0.0.1*) echo "package: the manifest address $MANIFEST_URL is a placeholder or a local address, not a real project page. Nothing was built." >&2; exit 65;;
  esac
fi
if [ -z "$MANIFEST_URL" ]; then
  MANIFEST_URL="$PLACEHOLDER_URL"
  echo "package: DEVELOPER BUILD: the manifest address is the placeholder $PLACEHOLDER_URL (give --release --manifest-url https://... for a package that is to be shipped)."
fi
# the signing command is tried on a throwaway file now, before the long build: a wrong password, a missing tool or an unreachable timestamp server stops here, in seconds
if [ -n "${TERRA_SIGN_ROUTE:-}" ] || [ -n "${TERRA_SIGN_CMD:-}" ]; then
  bash "$(dirname "$0")/sign_binaries.sh" --check
elif [ "$RELEASE" = 1 ]; then
  echo "package: WARNING: this is a release build and no signing is configured (TERRA_SIGN_ROUTE / TERRA_SIGN_CMD): the program files will be UNSIGNED. See docs/SIGNING_SETUP.md." >&2
  [ "$REQUIRE_SIGNED" = 0 ] || { echo "package: --require-signed was given and no signing is configured. Nothing was built." >&2; exit 65; }
fi
VERSION=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)
[ -n "$VERSION" ] || { echo "no <Version> in Directory.Build.props" >&2; exit 1; }
SUFFIX=$(sed -n 's:.*<TerraVersionSuffix>\(.*\)</TerraVersionSuffix>.*:\1:p' Directory.Build.props | head -1)
NAME=TerrainBuilder-${VERSION}${SUFFIX}-offline
OUT=dist/$NAME
YAK=terrain-builder-$VERSION-rh8_0-any.yak
RHI=terrain-builder-$VERSION.rhi
[ "$NOBUILD" = 1 ] || nosecrets dotnet build Terrain.sln -c Release --disable-build-servers -m:1
rm -rf dist; mkdir -p "$OUT"/{cli,net7.0,net8.0,net48,docs}
R=docs/recovered_1.0.0
# tutorial, samples. The README, the manifest and the manual pages at the root are NOT copied from the recovered first delivery (they say version 1.0.0, "working title" and name one agency as the only use of the
# network); they are generated from this version of the product by `terra package docs` below (QC-4 M-2).
cp -r "$R"/tutorial "$R"/samples "$OUT"/
# the SYNTHETIC tutorial tiles (generated by tools/tutorial/gen_synthetic_tiles.py, embedded in the plug-in too) and the line that says they are invented
for f in src/Terra.Plugin/Terra.Tutorial.Synthetic_*.tif; do cp "$f" "$OUT/tutorial/$(basename "$f" | sed 's/^Terra\.Tutorial\.//')"; done
cp tools/tutorial/SYNTHETIC.txt "$OUT"/tutorial/
cp LICENSE "$OUT"/   # the owner has not chosen a licence yet: the file says so (QC-2 F-12)
cp docs/THIRD-PARTY-NOTICES.md "$OUT"/   # the ONE complete notices file (code, embedded data, services, licence texts); the recovered 1.0.0 one is a subset and is not shipped
# the documents: exactly the "ship:" lines of docs/PACKAGE_DOCS.txt (the others to docs/; START_HERE*.md go to the root just below). The audit and QC logs of the recovered first delivery, the fix-round records and the developers' notes
# are "internal:" there and do not ship (QC-6 m-6); a document that is in docs/ and not in that list fails the test PackageLicenseAndDocsTests.
while IFS= read -r line; do
  case "$line" in ship:*) ;; *) continue;; esac
  f=${line#ship:}; f=${f# }
  [ -f "docs/$f" ] || { echo "package: docs/PACKAGE_DOCS.txt lists docs/$f, which does not exist" >&2; exit 2; }
  case "$f" in START_HERE*.md) ;; *) cp "docs/$f" "$OUT/docs/$(basename "$f")";; esac
done < docs/PACKAGE_DOCS.txt
# the easy guide (EN + FR) goes at the package root, next to README.md, and only there: it names docs/... paths relative to the root
for g in START_HERE.md START_HERE.fr.md; do cp "docs/$g" "$OUT"/; done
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
  nosecrets dotnet publish src/Terra.Cli/Terra.Cli.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false --disable-build-servers -o "$WINPUB"
  cp "$WINPUB"/terra.exe "$OUT"/terra.exe
  rm -rf "$WINPUB"
fi
# the texts at the root, generated from the current product: README.md and README.fr.md (version, platforms, network statement generated by Terra.Env.NetworkStatement), manifest.yml, manual.en.html, manual.fr.html
nosecrets dotnet "$OUT/cli/terra.dll" package docs --out "$OUT" --version "$VERSION" --url "$MANIFEST_URL"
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
# the software bill of materials, from the files as they are now (after signing) and from the notices; a shipped third-party file the notices do not describe stops the build
nosecrets dotnet "$OUT/cli/terra.dll" package sbom --folder "$OUT" --notices docs/THIRD-PARTY-NOTICES.md --version "$VERSION"
( cd "$OUT" && find . -type f ! -name SHA256SUMS.txt | sort | xargs sha256sum > SHA256SUMS.txt )
echo "package folder: $OUT ($(find "$OUT" -type f | wc -l) files)"
TERRA="nosecrets dotnet $OUT/cli/terra.dll"
# Yak (.yak) and Rhino installer (.rhi) packages; the manifest url stays a placeholder until the owner names the project page
$TERRA package build --build-dir "$OUT" --version "$VERSION" --out dist --url "$MANIFEST_URL" --license "$OUT"/LICENSE --notices docs/THIRD-PARTY-NOTICES.md --sbom "$OUT"/sbom.cdx.json --docs "$OUT"/docs --start-here "$OUT"
# the offline zip: the folder, in a fixed order, no extra file attributes
# every entry gets the same fixed time (the yak and the rhi use 2026-01-01 too) so the zip is byte-identical from run to run; TZ=UTC because the zip format stores local time
find "$OUT" -exec touch -h -d "2026-01-01 00:00:00 UTC" {} +
( cd dist && find "$NAME" -type f | LC_ALL=C sort | TZ=UTC zip -X -q "$NAME.zip" -@ )
# one list of checksums for the three files that leave the machine
( cd dist && sha256sum "$NAME.zip" "$YAK" "$RHI" > SHA256SUMS )
# ---- checks
# the .yak and the .rhi carry the LICENSE (terra package check reports P14 as an error when it is missing); the build is reproducible from a git clone and from a source archive (scripts/repro-check.sh)
echo "== yakcheck and rhicheck"
SIGNFLAG=""; [ "$REQUIRE_SIGNED" = 1 ] && SIGNFLAG="--require-signed"
$TERRA package check $SIGNFLAG "dist/$YAK" "dist/$RHI"
echo "== packcheck: the offline folder"
for f in LICENSE sbom.cdx.json net48/TerrainBuilder.rhp net7.0/TerrainBuilder.rhp net8.0/TerrainBuilder.rhp net48/TerrainBuilder.Gh.gha net7.0/TerrainBuilder.Gh.gha net48/Terra.Core.dll cli/terra.dll README.md README.fr.md THIRD-PARTY-NOTICES.md manual.en.html manual.fr.html manifest.yml docs/MESSAGE_CODES.md docs/PROVIDER-NOTICES.md docs/RHINO_VERIFICATION.md docs/RHINO_VERIFICATION.fr.md SHA256SUMS.txt; do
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
