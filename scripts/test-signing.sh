#!/bin/bash
# End-to-end test of the signing plumbing with a THROWAWAY self-signed certificate (jsign route) and a throwaway local timestamp server. Nothing here is a trust claim:
# a self-signed certificate is trusted by no App Control / Smart App Control policy; this only proves that the commands run, that the signature is applied to .dll, .rhp, .gha and .exe files
# (PE files, whatever the extension), that third-party files are left alone, that the signature block matches the file and carries a timestamp, and that tampering is caught.
#
# usage:  TERRA_JSIGN_JAR=/path/to/jsign-7.1.jar scripts/test-signing.sh
# needs:  bash, java 11 or newer with keytool, python3, openssl, and the jsign jar (https://github.com/ebourg/jsign/releases, 7.x)
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(dirname "$HERE")"
JAR="${TERRA_JSIGN_JAR:-}"
[ -n "$JAR" ] && [ -f "$JAR" ] || { echo "test-signing: set TERRA_JSIGN_JAR to the jsign jar (jsign-7.x.jar)" >&2; exit 2; }
for c in java keytool python3 openssl; do command -v "$c" >/dev/null 2>&1 || { echo "test-signing: $c is needed" >&2; exit 2; }; done
work="$(mktemp -d)"
tsa_pid=""
cleanup() { [ -z "$tsa_pid" ] || kill "$tsa_pid" 2>/dev/null || true; rm -rf "$work"; }
trap cleanup EXIT

# 1. a throwaway key and self-signed code-signing certificate (30 days)
PASS="throwaway-$RANDOM-$RANDOM"
keytool -genkeypair -alias terra-test -keyalg RSA -keysize 3072 -sigalg SHA256withRSA -validity 30 -storetype PKCS12 -keystore "$work/test.p12" -storepass "$PASS" \
  -dname "CN=Terrain Builder TEST ONLY (self-signed and trusted by nobody), O=Not a real publisher" -ext EKU=codeSigning -ext KU=digitalSignature 2>&1 | grep -v "^Picked up" >&2 || true
# 2. a throwaway RFC 3161 timestamp server on a free local port
PORT="$(python3 -I -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])')"
python3 -I "$ROOT/tests/signing/local_tsa.py" "$work/tsa" "$PORT" >"$work/tsa.log" 2>&1 &
tsa_pid=$!
for i in $(seq 1 50); do
  python3 -I -c "import socket,sys; s=socket.socket(); s.settimeout(0.2); sys.exit(0 if s.connect_ex(('127.0.0.1',$PORT))==0 else 1)" 2>/dev/null && break
  sleep 0.2
done
export TERRA_SIGN_ROUTE=jsign TERRA_SIGN_JSIGN="java -jar $JAR" TERRA_SIGN_KEYSTORE="$work/test.p12" TERRA_SIGN_STOREPASS="$PASS" TERRA_SIGN_ALIAS=terra-test
export TERRA_SIGN_TIMESTAMP_URL="http://127.0.0.1:$PORT/"
unset TERRA_SIGN_CMD TERRA_VERIFY_CMD

# 3. the dry run on a throwaway file (what package.sh does before the build)
bash "$HERE/sign_binaries.sh" --check 2>&1 | grep -v '^Picked up'
# 4. a package-like folder: our files under four extensions and two names of the command-line tool, and a third-party library
mkdir -p "$work/pkg/net48" "$work/pkg/net7.0" "$work/pkg/cli"
python3 -I "$HERE/signing/make_probe_pe.py" "$work/probe.dll"
for f in net48/Terra.Core.dll net48/TerrainBuilder.rhp net48/TerrainBuilder.Gh.gha net7.0/TerrainBuilder.rhp net7.0/Terra.Core.dll cli/terra.dll cli/Terra.Audit.dll; do cp "$work/probe.dll" "$work/pkg/$f"; done
cp "$work/probe.dll" "$work/pkg/terra.exe"
cp "$work/probe.dll" "$work/pkg/net48/System.Memory.dll"        # third party: must stay unsigned
bash "$HERE/sign_binaries.sh" "$work/pkg" "$work/pkg/net48" "$work/pkg/net7.0" "$work/pkg/cli" 2>&1 | grep -v '^Picked up'
# 5. what was signed and what was not, read from the files
signed=0
for f in net48/Terra.Core.dll net48/TerrainBuilder.rhp net48/TerrainBuilder.Gh.gha net7.0/TerrainBuilder.rhp net7.0/Terra.Core.dll cli/terra.dll cli/Terra.Audit.dll terra.exe; do
  python3 -I "$HERE/signing/verify_authenticode.py" --require-timestamp "$work/pkg/$f" >/dev/null || { echo "test-signing: $f is not signed with a timestamp" >&2; exit 1; }
  signed=$((signed + 1))
done
if python3 -I "$HERE/signing/verify_authenticode.py" "$work/pkg/net48/System.Memory.dll" >/dev/null 2>&1; then echo "test-signing: a third-party library was signed" >&2; exit 1; fi
# 6. tampering is caught
printf '\x90' | dd of="$work/pkg/net48/Terra.Core.dll" bs=1 seek=600 conv=notrunc 2>/dev/null
if python3 -I "$HERE/signing/verify_authenticode.py" "$work/pkg/net48/Terra.Core.dll" >/dev/null 2>&1; then echo "test-signing: a changed file still passed the signature check" >&2; exit 1; fi
# 7. a wrong password stops before anything is signed
if TERRA_SIGN_STOREPASS=wrong bash "$HERE/sign_binaries.sh" --check >/dev/null 2>&1; then echo "test-signing: a wrong password passed the dry run" >&2; exit 1; fi
echo "SIGNING TEST PASSED: $signed files of four kinds (.dll, .rhp, .gha, .exe) signed with a timestamp, the third-party library left alone, a changed file caught, a wrong password stopped at the dry run."
echo "This certificate is self-signed: no App Control or Smart App Control policy trusts it. It proves the plumbing only (docs/SIGNING_SETUP.md)."
