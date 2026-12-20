#!/bin/bash
# Builds the same source tree in TWO different directories (different names and depth) and compares the SHA-256 of the assemblies:
# a reproducible build gives the same bytes wherever the source was cloned (QC-2 F-04: absolute build paths used to end up in every assembly).
#   scripts/repro-check.sh                 Terra.Core (net7.0 and net48) of the current working tree, committed or not
#   scripts/repro-check.sh --project src/Terra.Cli/Terra.Cli.csproj --tfm net8.0 --dll terra.dll     another project
#   scripts/repro-check.sh --git           the last commit (git archive) instead of the working tree
# Exit 0: identical; 1: the files differ (the first differing strings are shown); 64: bad options.
# Needs: the same NuGet packages as a normal build (offline cache is enough), about 1 GB of disk and 2-4 minutes; one dotnet process at a time.
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_CLI_TELEMETRY_OPTOUT=1
PROJECT=src/Terra.Core/Terra.Core.csproj
DLL=Terra.Core.dll
TFMS="net7.0 net48"
FROM_GIT=0
while [ $# -gt 0 ]; do
  case "$1" in
    --project) PROJECT=$2; shift 2;;
    --dll) DLL=$2; shift 2;;
    --tfm) TFMS=$2; shift 2;;
    --git) FROM_GIT=1; shift;;
    *) echo "unknown option $1" >&2; exit 64;;
  esac
done
ROOT=$PWD
WORK=$(mktemp -d)
trap 'rm -rf "$WORK"' EXIT
A="$WORK/first/clone-a"
B="$WORK/second/deeper/other name/clone-b"
mkdir -p "$A" "$B"
copy_tree() {
  if [ "$FROM_GIT" = 1 ]; then
    git archive HEAD | tar -x -C "$1"
  else
    # tracked and new (not ignored) files of the working tree, without bin/ and obj/
    git ls-files -co --exclude-standard -z | grep -zv '/\(bin\|obj\)/' | xargs -0 -I{} cp --parents {} "$1"/
  fi
}
copy_tree "$A"
copy_tree "$B"
build() {
  local dir=$1 tfm
  for tfm in $TFMS; do
    ( cd "$dir" && dotnet build "$PROJECT" -c Release -f "$tfm" --disable-build-servers -m:1 -nologo -v q > "$WORK/build-$(basename "$dir")-$tfm.log" 2>&1 ) || { cat "$WORK/build-$(basename "$dir")-$tfm.log" >&2; echo "repro-check: the build of $dir ($tfm) failed" >&2; exit 2; }
  done
}
build "$A"
build "$B"
status=0
PROJDIR=$(dirname "$PROJECT")
for tfm in $TFMS; do
  fa="$A/$PROJDIR/bin/Release/$tfm/$DLL"
  fb="$B/$PROJDIR/bin/Release/$tfm/$DLL"
  ha=$(sha256sum "$fa" | cut -d' ' -f1)
  hb=$(sha256sum "$fb" | cut -d' ' -f1)
  if [ "$ha" = "$hb" ]; then
    echo "repro-check: $tfm/$DLL identical  $ha"
  else
    echo "repro-check: $tfm/$DLL DIFFERENT"
    echo "  first : $ha  ($fa)"
    echo "  second: $hb  ($fb)"
    diff <(strings -a "$fa") <(strings -a "$fb") | head -10 || true
    status=1
  fi
  # the source paths of the symbol file must not name the clone either
  for f in "$fa" "${fa%.dll}.pdb"; do
    [ -f "$f" ] || continue
    if grep -aq "$A" "$f" || grep -aq "$B" "$f" || grep -aq "$WORK" "$f"; then
      echo "repro-check: $(basename "$f") ($tfm) contains the path of its build folder"
      status=1
    fi
  done
done
[ "$status" = 0 ] && echo "repro-check: the build does not depend on the directory it was made in"
exit $status
