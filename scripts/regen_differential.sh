#!/usr/bin/env bash
# Records the INTENDED differences between this tree and the original 1.0.0 binaries (tests/Terra.Tests.Differential/IntentionalDiffs.txt), the safe way (QC10-01):
#
#   scripts/regen_differential.sh              dump every difference, classify it by the rules of tools/classify_diffs.py, prune the lines that no longer exist,
#                                              then run the whole suite a SECOND time, unmodified, which must pass
#   scripts/regen_differential.sh --check      only the second step: run the suite against the list as it is and say whether it is green
#   scripts/regen_differential.sh --keep       keep the dump folder (default: kept only when something is left to read)
#
# What this script does NOT do: decide for you. A difference is recorded only if a rule of classify_diffs.py explains it (those rules were written after reading differences), and the script stops,
# with the lines left 'unclassified' (the suite does not accept them), on one that no rule explains: READ the orig/new files of that difference in the dump (the script prints the folder),
# decide whether it is intended (write its rule in tests/Terra.Tests.Differential/tools/classify_diffs.py with a guard) or a regression (fix the code). Never regenerate to silence a number that changed.
#
# Takes about 20 minutes on a 4-core machine (two full runs of the suite of about 8 minutes, plus the build). One dotnet process at a time. Needs: dotnet, python3, the original binaries (recovered_binaries_1.0.0).
set -uo pipefail
cd "$(dirname "$0")/.."
CONF="${CONFIGURATION:-Release}"
LIST=tests/Terra.Tests.Differential/IntentionalDiffs.txt
TOOL=tests/Terra.Tests.Differential/tools/classify_diffs.py
MODE=regen
KEEP=0
for a in "$@"; do
  case "$a" in
    --check) MODE=check ;;
    --keep) KEEP=1 ;;
    -h|--help) sed -n '2,15p' "$0"; exit 0 ;;
    *) echo "unknown option $a (see --help)" >&2; exit 2 ;;
  esac
done
die() { echo "regen_differential: $*" >&2; exit 1; }
command -v dotnet >/dev/null || die "dotnet is not installed"
command -v python3 >/dev/null || die "python3 is not installed (classify_diffs.py needs it)"
[ -d recovered_binaries_1.0.0 ] || [ -n "${TERRA_ORIG_DIR:-}" ] || die "the original 1.0.0 binaries (recovered_binaries_1.0.0, or TERRA_ORIG_DIR) are absent: the suite would skip, nothing can be recorded"
[ "${TERRA_SKIP_DIFFERENTIAL:-}" = "1" ] && die "TERRA_SKIP_DIFFERENTIAL=1 is set: unset it"

echo "== self-test of the guards of the classifier (a rule must reject an altered number: tests/Terra.Tests.Differential/tools/test_classify_diffs.py)"
python3 "$(dirname "$TOOL")/test_classify_diffs.py" 2>/dev/null || die "the self-test of the classifier's guards failed: a rule no longer rejects what it must reject (run it without 2>/dev/null to see which)"

echo "== building ($CONF)"
dotnet build tests/Terra.Tests.Differential -c "$CONF" --disable-build-servers -m:1 -v q || die "the build failed"

confirm() {
  echo "== confirmation run: the suite against $LIST as it is (must be green)"
  local dump2; dump2="$(mktemp -d "${TMPDIR:-/tmp}/terra-diff-confirm-XXXXXX")"
  if TERRA_DIFF_DUMP="$dump2" dotnet test tests/Terra.Tests.Differential -c "$CONF" --no-build --logger "console;verbosity=normal"; then
    local unlisted; unlisted=$(grep -c '|unlisted$' "$dump2/index.txt" 2>/dev/null || true)
    if [ "${unlisted:-0}" != "0" ]; then die "the run passed but the dump lists $unlisted unlisted difference(s): $dump2/index.txt"; fi
    rm -rf "$dump2"
    echo "== GREEN: the list matches this tree"
    return 0
  fi
  echo "== RED: the suite fails against the list. The unlisted differences are in $dump2/index.txt (orig/new files beside it)." >&2
  return 1
}

if [ "$MODE" = check ]; then
  confirm || exit 1
  exit 0
fi

DUMP="$(mktemp -d "${TMPDIR:-/tmp}/terra-diff-dump-XXXXXX")"
cp "$LIST" "$LIST.before"
echo "== step 1: a full run that dumps every difference and appends the unlisted ones as 'unclassified' (dump: $DUMP)"
TERRA_DIFF_DUMP="$DUMP" TERRA_WRITE_ALLOWLIST=1 dotnet test tests/Terra.Tests.Differential -c "$CONF" --no-build --logger "console;verbosity=normal" || {
  cp "$LIST.before" "$LIST"; rm -f "$LIST.before"
  die "the dump run did not complete (a partial dump would make --prune drop good lines); the list was restored. Dump: $DUMP"
}
[ -s "$DUMP/index.txt" ] || { cp "$LIST.before" "$LIST"; rm -f "$LIST.before"; die "the dump is empty: the suite probably skipped (is TERRA_ORIG_DIR right?)"; }

echo "== step 2: classify by the rules, prune the lines of differences that no longer exist"
if ! python3 "$TOOL" "$DUMP" "$LIST" --prune; then
  echo >&2
  echo "regen_differential: a difference no rule explains. Its line is left 'unclassified' in $LIST (the suite does not accept it)." >&2
  echo "READ the orig/new files in $DUMP (index.txt names them), then either fix the code (a regression) or add the rule to $TOOL (an intended change)." >&2
  echo "The list before this run is $LIST.before" >&2
  exit 1
fi
echo "== lines of the list: before $(grep -vc '^#' "$LIST.before"), after $(grep -vc '^#' "$LIST")"; rm -f "$LIST.before"

echo "== step 3: the second, unmodified run"
confirm || exit 1
[ "$KEEP" = 1 ] && echo "dump kept: $DUMP" || rm -rf "$DUMP"
echo "Done. Review 'git diff --stat $LIST', add a line to the 'what changed' part of tests/Terra.Tests.Differential/IntentionalDiffs.md, and commit."
