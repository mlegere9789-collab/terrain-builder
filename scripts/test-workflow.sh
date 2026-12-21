#!/bin/bash
# Runs the shell steps of .github/workflows/release.yml on this machine (tests/signing/run_workflow.py is the stand-in for GitHub's runner) in six scenarios, with throwaway keys:
#   1 the PKCS#12 route (SIGN_ROUTE=pfx), 2 the same with the secret missing (the Check step must say which one), 3 Microsoft's Artifact Signing route against a local stand-in for Azure,
#   4 the same with a wrong client secret (the dry run must stop with Azure's refusal), 5 the generic cloud route (SIGN_ROUTE=cloud) with a PKCS#12 key store, 6 an unknown route name.
# The full build is not run here (--skip-full-build: the step stops after `scripts/package.sh --check-signing`); that part is scripts/package.sh itself.
# NOT GitHub: actions (`uses:`) and the PowerShell and Windows steps are not run. Run actionlint on the file as well.
#
# usage:  TERRA_JSIGN_JAR=/path/to/jsign-7.1.jar scripts/test-workflow.sh
# needs:  bash, java 11+, python3 with PyYAML (pip install pyyaml), openssl, and the jsign jar
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
ROOT="$(dirname "$HERE")"
JAR="${TERRA_JSIGN_JAR:-}"
[ -n "$JAR" ] && [ -f "$JAR" ] || { echo "test-workflow: set TERRA_JSIGN_JAR to the jsign jar (jsign-7.x.jar)" >&2; exit 2; }
for c in java python3 openssl; do command -v "$c" >/dev/null 2>&1 || { echo "test-workflow: $c is needed" >&2; exit 2; }; done
python3 -I -c "import yaml" 2>/dev/null || { echo "test-workflow: PyYAML is needed (pip install pyyaml)" >&2; exit 2; }
work="$(mktemp -d)"
pids=()
cleanup() { for p in "${pids[@]:-}"; do [ -z "$p" ] || kill "$p" 2>/dev/null || true; done; rm -rf "$work"; }
trap cleanup EXIT
freeport() { python3 -I -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])'; }
waitport() { for _ in $(seq 1 50); do python3 -I -c "import socket,sys; s=socket.socket(); s.settimeout(0.2); sys.exit(0 if s.connect_ex(('127.0.0.1',$1))==0 else 1)" 2>/dev/null && return 0; sleep 0.2; done; return 1; }

PASS="throwaway-$RANDOM-$RANDOM"
mkdir -p "$work/k"
openssl req -x509 -newkey rsa:3072 -nodes -keyout "$work/k/key.pem" -out "$work/k/cert.pem" -days 20 -subj "/CN=Throwaway workflow test (trusted by nobody)" -addext "keyUsage=critical,digitalSignature" -addext "extendedKeyUsage=codeSigning" >/dev/null 2>&1
openssl pkcs12 -export -inkey "$work/k/key.pem" -in "$work/k/cert.pem" -name test -out "$work/k/test.p12" -passout "pass:$PASS" >/dev/null 2>&1
openssl x509 -in "$work/k/cert.pem" -outform DER -out "$work/k/cert.der"
P12_B64="$(base64 -w0 "$work/k/test.p12" 2>/dev/null || base64 "$work/k/test.p12" | tr -d '\n')"
TPORT="$(freeport)"; python3 -I "$ROOT/tests/signing/local_tsa.py" "$work/tsa" "$TPORT" >"$work/tsa.log" 2>&1 & pids+=($!)
FPORT="$(freeport)"; python3 -I "$ROOT/tests/signing/fake_azure.py" "$FPORT" "$work/k/key.pem" "$work/k/cert.der" "$work/fake.log" >/dev/null 2>&1 & pids+=($!)
waitport "$TPORT"; waitport "$FPORT"
TS="http://127.0.0.1:$TPORT/"

scenario() {   # name, json
  printf '%s' "$2" > "$work/$1.json"
  python3 -I "$ROOT/tests/signing/run_workflow.py" --workflow "$ROOT/.github/workflows/release.yml" --repo "$ROOT" --scenario "$work/$1.json" --jsign-jar "$JAR" --skip-full-build | grep -v '^Picked up' | tail -"${3:-4}"
}
J() { python3 -I -c 'import json,sys; print(json.dumps(json.loads(sys.argv[1])))' "$1"; }

echo "--- 1 pfx route"
scenario 1 "$(J "{\"vars\": {\"SIGN_ROUTE\": \"pfx\", \"TERRA_SIGN_TIMESTAMP_URL\": \"$TS\"}, \"secrets\": {\"TERRA_SIGN_PFX_BASE64\": \"$P12_B64\", \"TERRA_SIGN_STOREPASS\": \"$PASS\"}, \"expect\": \"ok\", \"expect_text\": [\"signing check PASSED\", \"Nothing was built\"]}")"
echo "--- 2 pfx route, the password secret missing"
scenario 2 "$(J "{\"vars\": {\"SIGN_ROUTE\": \"pfx\"}, \"secrets\": {\"TERRA_SIGN_PFX_BASE64\": \"$P12_B64\"}, \"expect\": \"fail\", \"expect_text\": [\"Set the secret TERRA_SIGN_STOREPASS\"]}")"
echo "--- 3 Artifact Signing route against a local stand-in for Azure"
scenario 3 "$(J "{\"vars\": {\"SIGN_ROUTE\": \"artifact-signing\", \"ARTIFACT_SIGNING_ENDPOINT\": \"http://127.0.0.1:$FPORT\", \"ARTIFACT_SIGNING_ACCOUNT\": \"throwaway-account\", \"ARTIFACT_SIGNING_PROFILE\": \"throwaway-profile\", \"TERRA_SIGN_TIMESTAMP_URL\": \"$TS\"}, \"secrets\": {\"AZURE_TENANT_ID\": \"00000000-aaaa-bbbb-cccc-000000000000\", \"AZURE_CLIENT_ID\": \"11111111-aaaa-bbbb-cccc-111111111111\", \"AZURE_CLIENT_SECRET\": \"throwaway-client-secret\"}, \"env\": {\"AZURE_AUTHORITY_HOST\": \"http://127.0.0.1:$FPORT\"}, \"expect\": \"ok\", \"expect_text\": [\"signing check PASSED\"]}")"
echo "--- 4 Artifact Signing route, wrong client secret"
scenario 4 "$(J "{\"vars\": {\"SIGN_ROUTE\": \"artifact-signing\", \"ARTIFACT_SIGNING_ENDPOINT\": \"http://127.0.0.1:$FPORT\", \"ARTIFACT_SIGNING_ACCOUNT\": \"a\", \"ARTIFACT_SIGNING_PROFILE\": \"p\"}, \"secrets\": {\"AZURE_TENANT_ID\": \"00000000-aaaa-bbbb-cccc-000000000000\", \"AZURE_CLIENT_ID\": \"11111111-aaaa-bbbb-cccc-111111111111\", \"AZURE_CLIENT_SECRET\": \"wrong-secret\"}, \"env\": {\"AZURE_AUTHORITY_HOST\": \"http://127.0.0.1:$FPORT\"}, \"expect\": \"fail\", \"expect_text\": [\"Azure refused the sign-in\"]}")"
echo "--- 5 generic cloud route (a PKCS#12 key store named by a variable)"
scenario 5 "$(J "{\"vars\": {\"SIGN_ROUTE\": \"cloud\", \"TERRA_SIGN_STORETYPE\": \"PKCS12\", \"TERRA_SIGN_TIMESTAMP_URL\": \"$TS\"}, \"secrets\": {\"TERRA_SIGN_PFX_BASE64\": \"$P12_B64\", \"TERRA_SIGN_STOREPASS\": \"$PASS\"}, \"expect\": \"ok\", \"expect_text\": [\"signing check PASSED\"]}")"
echo "--- 6 an unknown route name"
scenario 6 "$(J '{"vars": {"SIGN_ROUTE": "carrier-pigeon"}, "secrets": {}, "expect": "fail", "expect_text": ["must be one of: pfx, artifact-signing, azure-keyvault, cloud, signtool, sign-tool"]}')"
grep -q "POST sign account=throwaway-account profile=throwaway-profile bearer_ok=True" "$work/fake.log" || { echo "test-workflow: scenario 3 never reached the stand-in's signing endpoint" >&2; exit 1; }
echo "WORKFLOW STEPS TEST PASSED: six scenarios ended as expected (the shell steps of release.yml, not GitHub itself)."
