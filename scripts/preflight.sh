#!/bin/bash
# Pre-submission gate for an agent clone (plan A-7). usage: preflight.sh <clone-dir>; stops at the first failure.
# Everyday tier T1: skips the Slow category (rule S-3). The release gate (verify passes, net48, package) runs with NO category filter; a guard test keeps both true.
C=${1:?clone dir}; cd "$C" || exit 2; fail(){ echo "PREFLIGHT FAIL: $*"; exit 1; }
[ -e dist ] && fail "dist/ exists in the repo root (delete it)"
git remote 2>/dev/null >/dev/null
base=${MASTER_REF:?set MASTER_REF to the checkout that holds master}
git fetch -q "$base" master:preflight-master 2>/dev/null || fail "cannot fetch master snapshot"
git merge-base --is-ancestor preflight-master HEAD || fail "branch does not contain the current master (merge it first, plan A-6)"
dotnet build Terrain.sln -c Release -v q --nologo >/tmp/pf_build_$$.log 2>&1 || fail "build (see /tmp/pf_build_$$.log)"
v=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props | head -1)
head -c 400 src/Terra.Core/Terra.RELEASE_NOTES.md | grep -q "## $v" || fail "top release-note heading is not $v"
git diff preflight-master...HEAD --name-only | grep -E '^(docs/traceability|src/Terra.Core/Terra.Strings|tests/Terra.Tests.Unit/Global/PlaceAllowLists|tests/Terra.Tests.Differential/IntentionalDiffs)' && echo "NOTE: shared files edited directly (plan A-5 wants fragments)"
git diff preflight-master...HEAD | grep -E '^\+.*(\[Fact\(Skip|catch *\{ *\}|TODO|HACK)' | head -5 && echo "NOTE: smell lines above, explain them in the report"
flock /tmp/terra-heavy.lock dotnet test tests/Terra.Tests.Unit -c Release --no-build --filter "(FullyQualifiedName~Global|FullyQualifiedName~Traceability|FullyQualifiedName~Strings|FullyQualifiedName~Neutrality)&Category!=Slow" --logger "console;verbosity=minimal" 2>&1 | grep -E 'Passed!|Failed!' | tee /tmp/pf_guards_$$.log | grep -q Passed! || fail "guard classes (see /tmp/pf_guards_$$.log)"
echo "PREFLIGHT GREEN $(git log -1 --format=%h) $(date -u +%FT%TZ)"
