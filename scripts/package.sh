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
# What this script needs on the computer that runs it (nothing is downloaded by the script itself; dotnet restores NuGet packages when it builds):
#   bash (Linux, macOS, WSL, or Git for Windows' Git Bash), the .NET 8 SDK (it also builds the net7.0 and net48 layouts: the reference assemblies come from NuGet), Python 3.8+ (python.org, NOT the Microsoft Store stub),
#   git (to get the source), and for signing only: Java 11+ for jsign (or the Windows SDK's signtool).
#   NOT needed: zip, unzip, sha256sum (scripts/pkgtools.py does the zip and the checksums with the Python standard library). On Windows scripts/package.ps1 checks all of this and starts this script.
# usage: scripts/package.sh [--no-build] [--keep] [--check-signing] [--release [--manifest-url https://...] [--require-signed]]
#   --check-signing   only the dry run of the signing command on a throwaway file (seconds, no build), then stop
#   --keep            leaves dist/ in place; without it the script is meant to be run, checked and followed by rm -rf dist
#   --release         a package meant to leave the machine: needs a real manifest url (--manifest-url or TERRA_MANIFEST_URL, https, not the placeholder) and says so loudly if it is unsigned
#   --manifest-url U  the project page written into manifest.yml, README and the .yak/.rhi manifest
#   --require-signed  (with or without --release) the package check fails when any Terrain Builder program file is unsigned
set -euo pipefail
# the signing secrets are for scripts/sign_binaries.sh only: every dotnet process (MSBuild with the task assemblies of the NuGet packages it restores, the package tools) runs without them
nosecrets() { env -u TERRA_SIGN_STOREPASS -u TERRA_SIGN_KEYPASS -u TERRA_SIGN_PFX_BASE64 -u TERRA_SIGN_CERTFILE_BASE64 -u TERRA_SIGN_KEYSTORE_NAME -u TERRA_SIGN_ALIAS -u TERRA_SIGN_PFX_PASSWORD -u TERRA_SIGN_CLIENT_P12_BASE64 -u AZURE_CLIENT_SECRET -u AZURE_CLIENT_ID -u AZURE_TENANT_ID "$@"; }
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
# shellcheck source=scripts/lib/find_python.sh
. scripts/lib/find_python.sh
find_python || { echo "package: Python 3.8 or newer was not found (tried python3, python, py -3). Install it from https://www.python.org/downloads/ and tick 'Add python.exe to PATH'. On Windows the 'python3' that opens the Microsoft Store is not Python. Nothing was built." >&2; exit 66; }
pytool() { "${PYCMD[@]}" -I scripts/pkgtools.py "$@"; }
NOBUILD=0; RELEASE=0; REQUIRE_SIGNED=0; CHECK_SIGNING=0
MANIFEST_URL="${TERRA_MANIFEST_URL:-}"
PLACEHOLDER_URL="https://example.invalid/terrain-builder"
while [ $# -gt 0 ]; do
  case "$1" in
    --no-build) NOBUILD=1;;
    --keep) ;;
    --release) RELEASE=1;;
    --check-signing) CHECK_SIGNING=1;;
    --require-signed) REQUIRE_SIGNED=1;;
    --manifest-url) shift; [ $# -gt 0 ] || { echo "package: --manifest-url needs an address (https://...)" >&2; exit 64; }; MANIFEST_URL="$1";;
    --manifest-url=*) MANIFEST_URL="${1#--manifest-url=}";;
    *) echo "unknown option $1" >&2; exit 64;;
  esac
  shift
done
if [ "$RELEASE" = 1 ]; then
  [ -n "$MANIFEST_URL" ] || { echo "package: --release needs the real project address for the manifest: give --manifest-url https://... or set TERRA_MANIFEST_URL. The address in a developer build is the placeholder $PLACEHOLDER_URL and must never be shipped. Nothing was built." >&2; exit 65; }
  # https, a real host name with a dot, not a number, not a name reserved for examples or the computer itself (the same rule as the tests: scripts/pkgtools.py release-url)
  pytool release-url "$MANIFEST_URL" || exit 65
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
if [ "$CHECK_SIGNING" = 1 ]; then
  if [ -z "${TERRA_SIGN_ROUTE:-}" ] && [ -z "${TERRA_SIGN_CMD:-}" ]; then echo "package: --check-signing: no signing is configured (TERRA_SIGN_ROUTE / TERRA_SIGN_CMD): a package built now would be UNSIGNED. See docs/SIGNING_SETUP.md." >&2; exit 3; fi
  echo "package: --check-signing: the signing command works on a throwaway file. Nothing was built."
  exit 0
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
# samples (the tutorial folder gets only the SYNTHETIC tiles and their note just below). The README, the manifest and the manual pages at the root are NOT copied from the recovered first delivery (they say version 1.0.0, "working title" and name one agency as the only use of the
# network); they are generated from this version of the product by `terra package docs` below (QC-4 M-2).
# shellcheck disable=SC2336   # cp -r is meant: the folders are plain trees and -r exists in every cp (GNU, BSD, Git for Windows)
mkdir -p "$OUT"/tutorial
cp -r "$R"/samples "$OUT"/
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
RUNTIME_PACK_LIB=""; RUNTIME_VERSION=""
if [ "${TERRA_NO_EXE:-0}" != 1 ]; then
  WINPUB=$(mktemp -d)
  nosecrets dotnet publish src/Terra.Cli/Terra.Cli.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -p:DebugSymbols=false --disable-build-servers -o "$WINPUB"
  cp "$WINPUB"/terra.exe "$OUT"/terra.exe
  rm -rf "$WINPUB"
  # terra.exe holds the .NET runtime, whose own notices (zlib, Brotli, Unicode data, ...) and licence travel with it: taken from the very runtime package this publish used, and compared with the reviewed copy
  RT=$(pytool runtime-notices src/Terra.Cli/obj/project.assets.json tools/runtime-notices "$OUT" | tr -d '\r') || { echo "package: the licence texts of the .NET runtime inside terra.exe could not be added (read the message above). Nothing more was built." >&2; exit 2; }
  printf '%s\n' "$RT" | grep -v '^RUNTIME_PACK_LIB=\|^RUNTIME_VERSION='
  RUNTIME_PACK_LIB=$(printf '%s\n' "$RT" | sed -n 's/^RUNTIME_PACK_LIB=//p')
  RUNTIME_VERSION=$(printf '%s\n' "$RT" | sed -n 's/^RUNTIME_VERSION=//p')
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
RTVER=(); [ -z "$RUNTIME_VERSION" ] || RTVER=(--runtime-version "$RUNTIME_VERSION")
nosecrets dotnet "$OUT/cli/terra.dll" package sbom --folder "$OUT" --notices docs/THIRD-PARTY-NOTICES.md --version "$VERSION" ${RTVER[@]+"${RTVER[@]}"}
pytool sums "$OUT"
echo "package folder: $OUT ($(find "$OUT" -type f | wc -l) files)"
TERRA="nosecrets dotnet $OUT/cli/terra.dll"
# Yak (.yak) and Rhino installer (.rhi) packages; the manifest url stays a placeholder until the owner names the project page
$TERRA package build --build-dir "$OUT" --version "$VERSION" --out dist --url "$MANIFEST_URL" --license "$OUT"/LICENSE --notices docs/THIRD-PARTY-NOTICES.md --sbom "$OUT"/sbom.cdx.json --docs "$OUT"/docs --start-here "$OUT"
# the offline zip: the folder, in a fixed order, one fixed time, no extra file attributes (scripts/pkgtools.py: Python's zipfile, so neither `zip` nor `unzip` has to exist), the same bytes on every run
pytool zip dist "$NAME" "dist/$NAME.zip"
# one list of checksums for the three files that leave the machine, and the hash of the folder's own SHA256SUMS.txt (the value to compare with `terra package check-folder --sums-sha256`)
pytool dist-sums dist "$NAME.zip" "$YAK" "$RHI" "$NAME/SHA256SUMS.txt"
# ---- checks
# the .yak and the .rhi carry the LICENSE (terra package check reports P14 as an error when it is missing); the build is reproducible from a git clone and from a source archive (scripts/repro-check.sh)
echo "== yakcheck and rhicheck"
SIGNFLAG=""; [ "$REQUIRE_SIGNED" = 1 ] && SIGNFLAG="--require-signed"
$TERRA package check $SIGNFLAG "dist/$YAK" "dist/$RHI"
echo "== packcheck: the offline folder (terra package check-folder: SHA256SUMS.txt read file by file, every required file present, start-up on every OS, the licence texts of the runtime, no build-machine path)"
NOEXE=""; [ "${TERRA_NO_EXE:-0}" = 1 ] && NOEXE="--no-exe"
RTARGS=(); [ -z "$RUNTIME_PACK_LIB" ] || RTARGS=(--runtime-pack "$RUNTIME_PACK_LIB")
BUILD_ROOT=$(pwd -W 2>/dev/null || pwd)   # Git Bash: the Windows form of the path (C:/...), the one a Windows program could have written into a file
$TERRA package check-folder "$OUT" --build-root "$BUILD_ROOT" $NOEXE ${RTARGS[@]+"${RTARGS[@]}"}
# the Python sample takes the DLLs from net7.0/ and the tutorial file from tutorial/ of the same unzipped folder
"${PYCMD[@]}" -I "$OUT/samples/python/build_example.py" --where "$OUT" >/dev/null || { echo "packcheck: samples/python/build_example.py does not find its files in the package layout" >&2; exit 2; }
echo "== packcheck: the zip"
pytool check-dist-sums dist
pytool check-zip "dist/$NAME.zip" "$NAME"
SCRATCH=$(mktemp -d)
trap 'rm -rf "$SCRATCH"' EXIT
echo "== install into a scratch folder, then remove it"
$TERRA package install "dist/$YAK" --root "$SCRATCH/packages"
$TERRA package status --root "$SCRATCH/packages"
$TERRA package uninstall --root "$SCRATCH/packages"
echo "package: dist/ holds $(ls dist | tr '\n' ' ')"
