#!/bin/bash
# End-to-end test of the signing plumbing with a THROWAWAY self-signed certificate (jsign route) and a throwaway local timestamp server. Nothing here is a trust claim:
# a self-signed certificate is trusted by no App Control / Smart App Control policy; this only proves that the commands run, that the signature is applied to .dll, .rhp, .gha and .exe files
# (PE files, whatever the extension), that third-party files are left alone, that the signature block matches the file and carries a timestamp, and that tampering is caught.
#
# It runs three signing set-ups end to end, none of them with a real certificate or a real Azure account:
#   A  a PKCS#12 file with a self-signed certificate (route jsign, password through jsign's own env: syntax, a local RFC 3161 timestamp server);
#   B  a PKCS#12 file with a certificate issued by a throwaway CA (the block then carries the certificate, so the chain and the signature calculation are read back);
#   C  Microsoft's Artifact Signing (jsign --storetype TRUSTEDSIGNING with an Azure access token fetched from a service principal), against tests/signing/fake_azure.py, a local stand-in for the
#      token endpoint and the signing endpoint that speaks what jsign 7.1 sends. The real service may differ in details; the first run against it is the owner's test.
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
fake_pid=""
cleanup() { [ -z "$tsa_pid" ] || kill "$tsa_pid" 2>/dev/null || true; [ -z "$fake_pid" ] || kill "$fake_pid" 2>/dev/null || true; rm -rf "$work"; }
trap cleanup EXIT

# 1. a throwaway key and self-signed code-signing certificate (30 days)
PASS="throwaway-$RANDOM-$RANDOM"
keytool -genkeypair -alias terra-test -keyalg RSA -keysize 3072 -sigalg SHA256withRSA -validity 30 -storetype PKCS12 -keystore "$work/test.p12" -storepass "$PASS" \
  -dname "CN=Terrain Builder TEST ONLY (self-signed and trusted by nobody), O=Not a real publisher" -ext EKU=codeSigning -ext KU=digitalSignature 2>&1 | grep -v "^Picked up" >&2 || true
# 2. a throwaway RFC 3161 timestamp server on a free local port
PORT="$(python3 -I -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])')"
python3 -I "$ROOT/tests/signing/local_tsa.py" "$work/tsa" "$PORT" >"$work/tsa.log" 2>&1 &
tsa_pid=$!
for _ in $(seq 1 50); do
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
# ---- B: a certificate issued by a throwaway CA (the signature block carries it)
mkdir -p "$work/ca"
openssl req -x509 -newkey rsa:3072 -nodes -keyout "$work/ca/ca.key" -out "$work/ca/ca.crt" -days 30 -subj "/CN=Throwaway test CA (trusted by nobody)" -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign" >/dev/null 2>&1
openssl req -newkey rsa:3072 -nodes -keyout "$work/ca/leaf.key" -out "$work/ca/leaf.csr" -subj "/CN=Throwaway test publisher/O=Not a real publisher" >/dev/null 2>&1
printf 'basicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature\nextendedKeyUsage=codeSigning\n' > "$work/ca/ext.cnf"
openssl x509 -req -in "$work/ca/leaf.csr" -CA "$work/ca/ca.crt" -CAkey "$work/ca/ca.key" -CAcreateserial -out "$work/ca/leaf.crt" -days 20 -extfile "$work/ca/ext.cnf" >/dev/null 2>&1
openssl pkcs12 -export -inkey "$work/ca/leaf.key" -in "$work/ca/leaf.crt" -certfile "$work/ca/ca.crt" -name test -out "$work/ca/chain.p12" -passout "pass:$PASS" >/dev/null 2>&1
mkdir -p "$work/pkgB"
cp "$work/probe.dll" "$work/pkgB/Terra.Core.dll"
( export TERRA_SIGN_KEYSTORE="$work/ca/chain.p12" TERRA_SIGN_ALIAS=test; bash "$HERE/sign_binaries.sh" "$work/pkgB" 2>&1 | grep -v '^Picked up' )
out="$(python3 -I "$HERE/signing/verify_authenticode.py" --require-timestamp --details "$work/pkgB/Terra.Core.dll")"
grep -q "signer: CN=Throwaway test publisher" <<<"$out" || { echo "test-signing: B: the signer was not read from the block: $out" >&2; exit 1; }
grep -q "signature calculation verified with the signer's public key" <<<"$out" || { echo "test-signing: B: the signature calculation was not verified: $out" >&2; exit 1; }
# a changed signature value is found by the calculation, not only by the digest of the file: flip one byte of the signer's RSA signature (a 3072-bit key: the OCTET STRING 04 82 01 80 after the signed attributes)
python3 -I - "$work/pkgB/Terra.Core.dll" "$work/pkgB/Terra.Core.bad.dll" <<'PY'
import struct, sys
d = bytearray(open(sys.argv[1], "rb").read())
pe = struct.unpack_from("<I", d, 0x3C)[0]
magic = struct.unpack_from("<H", d, pe + 24)[0]
dd = pe + 24 + (96 if magic == 0x10B else 112)
pos, length = struct.unpack_from("<II", d, dd + 4 * 8)
i = d.find(bytes.fromhex("04820180"), pos)
assert i > 0, "no 3072-bit signature value found"
d[i + 20] ^= 0x01
open(sys.argv[2], "wb").write(d)
PY
if python3 -I "$HERE/signing/verify_authenticode.py" "$work/pkgB/Terra.Core.bad.dll" >"$work/bad.txt" 2>&1; then echo "test-signing: B: an edited signature value still passed" >&2; exit 1; fi
grep -q "does not verify with the public key" "$work/bad.txt" || { echo "test-signing: B: the edited signature was refused for another reason: $(cat "$work/bad.txt")" >&2; exit 1; }
echo "B passed: a certificate issued by a throwaway CA; the block was read back (signer, signature calculation); an edited block was refused."

# ---- C: Microsoft's Artifact Signing (jsign TRUSTEDSIGNING), against a local stand-in for Azure
FPORT="$(python3 -I -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])')"
openssl x509 -in "$work/ca/leaf.crt" -outform DER -out "$work/ca/leaf.der"
python3 -I "$ROOT/tests/signing/fake_azure.py" "$FPORT" "$work/ca/leaf.key" "$work/ca/leaf.der" "$work/fake.log" >/dev/null 2>&1 &
fake_pid=$!
for _ in $(seq 1 50); do
  python3 -I -c "import socket,sys; s=socket.socket(); s.settimeout(0.2); sys.exit(0 if s.connect_ex(('127.0.0.1',$FPORT))==0 else 1)" 2>/dev/null && break
  sleep 0.2
done
mkdir -p "$work/pkgC"
cp "$work/probe.dll" "$work/pkgC/Terra.Core.dll"
cp "$work/probe.dll" "$work/pkgC/TerrainBuilder.rhp"
(
  unset TERRA_SIGN_STOREPASS TERRA_SIGN_KEYPASS
  export TERRA_SIGN_STORETYPE=TRUSTEDSIGNING TERRA_SIGN_KEYSTORE="http://127.0.0.1:$FPORT" TERRA_SIGN_ALIAS=throwaway-account/throwaway-profile
  export AZURE_TENANT_ID=00000000-aaaa-bbbb-cccc-000000000000 AZURE_CLIENT_ID=11111111-aaaa-bbbb-cccc-111111111111 AZURE_CLIENT_SECRET=throwaway-secret AZURE_AUTHORITY_HOST="http://127.0.0.1:$FPORT"
  bash "$HERE/sign_binaries.sh" --check 2>&1 | grep -v '^Picked up'
  bash "$HERE/sign_binaries.sh" "$work/pkgC" 2>&1 | grep -v '^Picked up'
  # a wrong client secret stops at the token, in plain words, before anything is signed
  if AZURE_CLIENT_SECRET=wrong-secret bash "$HERE/sign_binaries.sh" --check >"$work/wrong.txt" 2>&1; then echo "test-signing: C: a wrong client secret passed" >&2; exit 1; fi
  grep -q "Azure refused the sign-in" "$work/wrong.txt" || { echo "test-signing: C: the refusal was not said in plain words: $(cat "$work/wrong.txt")" >&2; exit 1; }
)
for f in Terra.Core.dll TerrainBuilder.rhp; do
  python3 -I "$HERE/signing/verify_authenticode.py" --require-timestamp "$work/pkgC/$f" >/dev/null || { echo "test-signing: C: $f is not signed with a timestamp" >&2; exit 1; }
done
grep -q "POST token tenant=00000000-aaaa-bbbb-cccc-000000000000 scope=https://codesigning.azure.net/.default form_ok=True" "$work/fake.log" || { echo "test-signing: C: the token request was not what Azure expects" >&2; exit 1; }
grep -q "POST sign account=throwaway-account profile=throwaway-profile bearer_ok=True" "$work/fake.log" || { echo "test-signing: C: the signing request did not name the account and profile with the token" >&2; exit 1; }
if grep -q "throwaway-secret" "$work/fake.log"; then echo "test-signing: C: the secret reached the log" >&2; exit 1; fi
# C2: the placeholder-token shape of docs/SIGNING_SETUP.md section 5: no Azure sign-in at all, a placeholder in TERRA_SIGN_STOREPASS; jsign must send exactly that text as its bearer token (a proxy that replaces it would find it there)
mkdir -p "$work/pkgC2"; cp "$work/probe.dll" "$work/pkgC2/Terra.Core.dll"; : > "$work/fake.log"
(
  unset AZURE_TENANT_ID AZURE_CLIENT_ID AZURE_CLIENT_SECRET AZURE_AUTHORITY_HOST TERRA_SIGN_KEYPASS
  export TERRA_SIGN_STORETYPE=TRUSTEDSIGNING TERRA_SIGN_KEYSTORE="http://127.0.0.1:$FPORT" TERRA_SIGN_ALIAS=throwaway-account/throwaway-profile TERRA_SIGN_STOREPASS=fake-token-placeholder
  bash "$HERE/sign_binaries.sh" "$work/pkgC2" 2>&1 | grep -v '^Picked up'
)
grep -q "POST sign account=throwaway-account profile=throwaway-profile bearer_ok=True" "$work/fake.log" || { echo "test-signing: C2: the placeholder was not sent as the bearer token" >&2; exit 1; }
if grep -q "POST token" "$work/fake.log"; then echo "test-signing: C2: a token was requested although a password was given" >&2; exit 1; fi
echo "C passed: Artifact Signing route (jsign TRUSTEDSIGNING) against a local stand-in: token fetched with the service principal, account/profile and bearer token sent, .dll and .rhp signed with a timestamp."
# ---- D: the argument shapes of two more services of docs/SIGNING_SETUP.md section 4.4 (DigiCert ONE, SSL.com eSigner): jsign must accept them and get as far as asking the service (the service is not reachable here: a dead proxy makes it fail at once, and the message names the step it was at)
(
  export JAVA_TOOL_OPTIONS="-Dhttps.proxyHost=127.0.0.1 -Dhttps.proxyPort=9 -Dhttp.proxyHost=127.0.0.1 -Dhttp.proxyPort=9" _JAVA_OPTIONS=
  cp "$work/probe.dll" "$work/pkgD.dll"
  export TERRA_SHAPE_ONE="throwaway-api-key|$work/test.p12|$PASS" TERRA_SHAPE_ESIGNER="throwaway-user|throwaway-password" TERRA_SHAPE_TOTP="THROWAWAYTOTPSECRET=="
  out1="$(java -jar "$JAR" --storetype DIGICERTONE --storepass env:TERRA_SHAPE_ONE --alias throwaway-keypair --alg SHA-256 "$work/pkgD.dll" 2>&1 || true)"
  grep -q "Unable to retrieve DigiCert ONE certificate 'throwaway-keypair'" <<<"$out1" || { echo "test-signing: D: jsign did not take the DigiCert ONE shape: $out1" >&2; exit 1; }
  out2="$(java -jar "$JAR" --storetype ESIGNER --storepass env:TERRA_SHAPE_ESIGNER --keypass env:TERRA_SHAPE_TOTP --alias throwaway-credential --alg SHA-256 "$work/pkgD.dll" 2>&1 || true)"
  grep -q "Authentication failed with SSL.com" <<<"$out2" || { echo "test-signing: D: jsign did not take the eSigner shape: $out2" >&2; exit 1; }
  export TERRA_SHAPE_TOKEN="throwaway-token"
  out3="$(java -jar "$JAR" --storetype AZUREKEYVAULT --keystore throwaway-vault --storepass env:TERRA_SHAPE_TOKEN --alias throwaway-certificate --alg SHA-256 "$work/pkgD.dll" 2>&1 || true)"
  grep -q "Unable to retrieve Azure Key Vault certificate 'throwaway-certificate'" <<<"$out3" || { echo "test-signing: D: jsign did not take the Azure Key Vault shape: $out3" >&2; exit 1; }
  out4="$(java -jar "$JAR" --storetype SIGNPATH --keystore throwaway-organisation --storepass env:TERRA_SHAPE_TOKEN --alias project/policy --alg SHA-256 "$work/pkgD.dll" 2>&1 || true)"
  grep -q "Unable to retrieve the SignPath signing policies" <<<"$out4" || { echo "test-signing: D: jsign did not take the SignPath shape: $out4" >&2; exit 1; }
)
echo "D passed: the DigiCert ONE, SSL.com eSigner, Azure Key Vault and SignPath argument shapes are accepted by jsign (the services themselves were not reached)."
echo "SIGNING TEST PASSED: A: $signed files of four kinds (.dll, .rhp, .gha, .exe) signed with a timestamp, the third-party library left alone, a changed file caught, a wrong password stopped at the dry run; B: a throwaway CA's certificate read back from the block; C: the Artifact Signing route against a local stand-in, with a service principal and with a placeholder token; D: the DigiCert ONE, eSigner, Azure Key Vault and SignPath argument shapes accepted by jsign."
echo "This certificate is self-signed: no App Control or Smart App Control policy trusts it. It proves the plumbing only (docs/SIGNING_SETUP.md)."
