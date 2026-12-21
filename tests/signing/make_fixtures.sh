#!/bin/bash
# Makes the three signed test files of tests/signing/fixtures/ with THROWAWAY keys (a root CA, an intermediate CA and a code-signing leaf, 20 years, RSA 2048): the tests of the signature reader
# (scripts/signing/verify_authenticode.py) use them without Java. They are signed by nobody you could trust; the keys are not kept.
# usage: TERRA_JSIGN_JAR=/path/jsign-7.1.jar tests/signing/make_fixtures.sh
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"; ROOT="$(dirname "$(dirname "$HERE")")"
JAR="${TERRA_JSIGN_JAR:?set TERRA_JSIGN_JAR}"
w="$(mktemp -d)"; trap 'rm -rf "$w"' EXIT
mkca() { # name subject signer-name
  openssl req -newkey rsa:2048 -nodes -keyout "$w/$1.key" -out "$w/$1.csr" -subj "$2" >/dev/null 2>&1
}
printf 'basicConstraints=critical,CA:TRUE\nkeyUsage=critical,keyCertSign,cRLSign\n' > "$w/ca.ext"
printf 'basicConstraints=CA:FALSE\nkeyUsage=critical,digitalSignature\nextendedKeyUsage=codeSigning\n' > "$w/leaf.ext"
openssl req -x509 -newkey rsa:2048 -nodes -keyout "$w/root.key" -out "$w/root.crt" -days 7300 -subj "/CN=Terra throwaway root CA (test only, trusted by nobody)" -addext "basicConstraints=critical,CA:TRUE" -addext "keyUsage=critical,keyCertSign,cRLSign" >/dev/null 2>&1
mkca mid "/CN=Terra throwaway intermediate CA (test only)"
openssl x509 -req -in "$w/mid.csr" -CA "$w/root.crt" -CAkey "$w/root.key" -CAcreateserial -out "$w/mid.crt" -days 7300 -extfile "$w/ca.ext" >/dev/null 2>&1
mkca leaf "/CN=Terra throwaway publisher (test only)/O=Not a real publisher"
openssl x509 -req -in "$w/leaf.csr" -CA "$w/mid.crt" -CAkey "$w/mid.key" -CAcreateserial -out "$w/leaf.crt" -days 7300 -extfile "$w/leaf.ext" >/dev/null 2>&1
cat "$w/leaf.crt" "$w/mid.crt" "$w/root.crt" > "$w/chain.pem"
openssl pkcs12 -export -inkey "$w/leaf.key" -in "$w/leaf.crt" -certfile "$w/chain.pem" -name test -out "$w/chain.p12" -passout pass:fixture >/dev/null 2>&1
python3 -I "$ROOT/scripts/signing/make_probe_pe.py" "$w/probe.dll"
export STOREPASS_F=fixture
sign() { java -jar "$JAR" --keystore "$1" --storetype PKCS12 --storepass env:STOREPASS_F --alg SHA-256 ${3:+--tsaurl "$3" --tsmode RFC3161} "$2" 2>&1 | grep -v '^Picked up' >&2; }
cp "$w/probe.dll" "$HERE/fixtures/signed_chain.dll";        sign "$w/chain.p12" "$HERE/fixtures/signed_chain.dll"
PORT="$(python3 -I -c 'import socket; s=socket.socket(); s.bind(("127.0.0.1",0)); print(s.getsockname()[1])')"
python3 -I "$HERE/local_tsa.py" "$w/tsa" "$PORT" >/dev/null 2>&1 & tsa=$!
for _ in $(seq 1 50); do python3 -I -c "import socket,sys; s=socket.socket(); s.settimeout(0.2); sys.exit(0 if s.connect_ex(('127.0.0.1',$PORT))==0 else 1)" 2>/dev/null && break; sleep 0.2; done
cp "$w/probe.dll" "$HERE/fixtures/signed_chain_timestamped.dll"; sign "$w/chain.p12" "$HERE/fixtures/signed_chain_timestamped.dll" "http://127.0.0.1:$PORT/"
kill "$tsa" 2>/dev/null || true
keytool -genkeypair -alias t -keyalg RSA -keysize 2048 -validity 7300 -storetype PKCS12 -keystore "$w/self.p12" -storepass fixture -dname "CN=Terra throwaway self-signed (test only)" -ext eku=codeSigning 2>/dev/null
cp "$w/probe.dll" "$HERE/fixtures/signed_selfsigned.dll";   sign "$w/self.p12" "$HERE/fixtures/signed_selfsigned.dll"
ls -l "$HERE/fixtures"
