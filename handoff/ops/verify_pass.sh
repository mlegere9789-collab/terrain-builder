#!/bin/bash
# One full verification pass from clean builds; usage: verify_pass.sh N   (run inside a checkout of the frozen commit)
N=$1; L=${VERIFY_OUT:-$PWD/../verify-out}/pass$N; mkdir -p $L
p(){ echo "$(date -u +%T)Z $*" >> $L/progress.txt; }
p "pass $N: head $(git log -1 --format=%h)"
find src tests -type d \( -name bin -o -name obj \) -prune -exec rm -rf {} + 2>/dev/null; rm -rf dist
dotnet build Terrain.sln -c Release --disable-build-servers -m:1 > $L/build.log 2>&1; p "build exit $?"
dotnet test tests/Terra.Tests.Unit -c Release --no-build --logger "console;verbosity=minimal" > $L/unit.log 2>&1; p "unit net8 exit $?"
bash scripts/test-net48.sh --logger "console;verbosity=minimal" > $L/net48.log 2>&1; p "net48 exit $?"
bash scripts/regen_differential.sh --check > $L/diff.log 2>&1; p "differential check exit $?"
p "pass $N done"
