#!/bin/bash
# Authenticode signing of the Terrain Builder program files of a package folder.
#
# usage:   scripts/sign_binaries.sh --check                 dry run: signs a THROWAWAY file with the configured route and verifies it (run it BEFORE the long build)
#          scripts/sign_binaries.sh --print                 shows the signing and verify command lines of the configured route (secrets stay in their environment variables)
#          scripts/sign_binaries.sh <folder> [<folder> ...] signs the Terrain Builder files in the folders
#
# ONE thing to do: set the environment for ONE of the three routes below (docs/SIGNING_SETUP.md explains each in plain steps, English and French).
#   TERRA_SIGN_ROUTE=signtool           Windows. The Windows SDK tool `signtool` with a certificate file (PFX) or a certificate in the Windows certificate store.
#       TERRA_SIGN_PFX=<file.pfx> TERRA_SIGN_PFX_PASSWORD=<password>      (or)   TERRA_SIGN_THUMBPRINT=<SHA-1 thumbprint of a certificate in the store>   (or neither: signtool picks one, /a)
#       TERRA_SIGN_CMD  line produced:   signtool sign /fd SHA256 /tr <timestamp url> /td SHA256 /f "$TERRA_SIGN_PFX" /p "$TERRA_SIGN_PFX_PASSWORD" {file}
#       TERRA_VERIFY_CMD line produced:  signtool verify /pa {file}
#   TERRA_SIGN_ROUTE=artifact-signing   Windows x64/ARM64 with the .NET 10 SDK. Microsoft's Artifact Signing service (formerly Trusted Signing) through the `sign` .NET tool (dotnet tool install --global --prerelease sign).
#       TERRA_SIGN_ARTIFACT_ENDPOINT=<https://xxx.codesigning.azure.net> TERRA_SIGN_ARTIFACT_ACCOUNT=<account> TERRA_SIGN_ARTIFACT_PROFILE=<certificate profile>
#       the Azure sign-in is the usual one (AZURE_CLIENT_ID, AZURE_TENANT_ID, AZURE_CLIENT_SECRET, or `az login`, or a managed identity)
#       TERRA_SIGN_CMD  line produced:   sign code artifact-signing --artifact-signing-endpoint "$TERRA_SIGN_ARTIFACT_ENDPOINT" --artifact-signing-account "$TERRA_SIGN_ARTIFACT_ACCOUNT" --artifact-signing-certificate-profile "$TERRA_SIGN_ARTIFACT_PROFILE" --file-digest SHA256 --timestamp-url <url> --timestamp-digest SHA256 {file}
#       TERRA_VERIFY_CMD line produced:  python3 verify_authenticode.py --require-timestamp {file}   (and `signtool verify /pa {file}` when signtool is on the PATH)
#   TERRA_SIGN_ROUTE=jsign              Any system with Java (Linux, macOS, Windows, a GitHub Actions ubuntu runner). jsign (https://github.com/ebourg/jsign) with a PKCS#12 file,
#                                       a hardware key, or a cloud key store (Azure Key Vault, AWS KMS, Google Cloud KMS, DigiCert ONE, SSL.com eSigner, Azure Trusted Signing ...).
#       TERRA_SIGN_JSIGN="java -jar /path/jsign-7.1.jar"   (or a `jsign` command on the PATH; default: jsign)
#       TERRA_SIGN_KEYSTORE=<file.p12 | key store name>  TERRA_SIGN_STOREPASS=<password or token>  [TERRA_SIGN_STORETYPE=PKCS12 (default)]  [TERRA_SIGN_ALIAS=<alias>]
#       [TERRA_SIGN_KEYPASS=<private key password>] [TERRA_SIGN_CERTFILE=<certificate chain .p7b/.spc, for cloud keys>]
#       TERRA_SIGN_CMD  line produced:   java -jar jsign.jar --keystore "$TERRA_SIGN_KEYSTORE" --storetype PKCS12 --storepass env:TERRA_SIGN_STOREPASS --alias ... --alg SHA-256 --tsaurl <url> --tsmode RFC3161 {file}
#                       (jsign reads the password from the environment variable itself: `env:NAME` is jsign's own syntax since 4.1, so the password is never on the command line, where other users of the machine could read it with `ps`)
#       TRUSTEDSIGNING / AZUREKEYVAULT: when TERRA_SIGN_STOREPASS is empty and AZURE_TENANT_ID, AZURE_CLIENT_ID and AZURE_CLIENT_SECRET are set, the access token is fetched here (scripts/signing/azure_token.py) and used as the password.
#       TERRA_VERIFY_CMD line produced:  python3 verify_authenticode.py --require-timestamp {file}
#   (no route)  TERRA_SIGN_CMD='<your own command with {file}>' [TERRA_VERIFY_CMD='<your own check with {file}>']: any other signing tool. Overrides the lines a route would produce.
#
#   TERRA_SIGN_TIMESTAMP_URL   RFC 3161 timestamp server used by every route (default http://timestamp.digicert.com; http://timestamp.acs.microsoft.com for the Artifact Signing routes). A timestamp keeps the signature valid after the certificate
#                              expires. "none" turns the timestamp off (only for tests without internet; the check then says the files are not timestamped).
#
# Only the files this project builds are signed (Terra*.dll, TerrainBuilder*.dll/.rhp/.gha, the terra command-line tool). The third-party libraries that ship next to them
# (System.*, Microsoft.*, Polyfill ...) are never re-signed. With a route, a .rhp/.gha file is signed through a temporary copy named .dll (the tools choose their file handling by the extension;
# the signature covers the bytes, not the name) and moved back; a TERRA_SIGN_CMD of your own receives every file under its own name.
# Nothing is claimed here: the package builder reads the files and records "signed" or "unsigned" in signing.json, and `terra package check` repeats it (P13).
# A signature is trusted by a computer only when its certificate is trusted there (Smart App Control / App Control for Business). Whether a given organisation's policy
# trusts a given publisher cannot be known from here: docs/SIGNING_SETUP.md and docs/APP_CONTROL.md.
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
# shellcheck source=scripts/lib/find_python.sh
. "$HERE/lib/find_python.sh"
find_python || true
# the default timestamp server: Microsoft's own for Microsoft's Artifact Signing (its certificates live three days, the timestamp is what keeps the signature valid; Microsoft's documentation uses this server), DigiCert's otherwise
DEFAULT_TS=http://timestamp.digicert.com
if [ "${TERRA_SIGN_ROUTE:-}" = artifact-signing ] || [ "${TERRA_SIGN_STORETYPE:-}" = TRUSTEDSIGNING ]; then DEFAULT_TS=http://timestamp.acs.microsoft.com; fi
TS_URL="${TERRA_SIGN_TIMESTAMP_URL:-$DEFAULT_TS}"

is_ours() {
  case "$(basename "$1")" in
    Terra*.dll|Terra*.exe|TerrainBuilder*.rhp|TerrainBuilder*.gha|terra.dll|terra.exe) return 0 ;;   # Terra*.dll also covers TerrainBuilder*.dll
    *) return 1 ;;
  esac
}

die() { echo "signing: $*" >&2; exit "${2:-2}"; }

# ---- the command lines of the chosen route (with {file}; secrets are read from their environment variables when the command runs)
SIGN_CMD="${TERRA_SIGN_CMD:-}"
VERIFY_CMD="${TERRA_VERIFY_CMD:-}"
ROUTE="${TERRA_SIGN_ROUTE:-}"
MISSING=()
need() { local n; for n in "$@"; do [ -n "${!n:-}" ] || MISSING+=("$n"); done; }

# the command that verifies the signature block of a file on any system (python3, standard library only)
VERIFY_BLOCK=""
if [ -n "$PY" ]; then
  VERIFY_BLOCK="$PY -I \"$HERE/signing/verify_authenticode.py\""   # $PY is "python3", "python" or "py -3": the first one that really runs Python 3
  [ "$TS_URL" = none ] || VERIFY_BLOCK="$VERIFY_BLOCK --require-timestamp"
fi

# signtool.exe: from TERRA_SIGNTOOL, the PATH, or the newest Windows SDK folder (it is not on the PATH of a normal Windows shell)
find_signtool() {
  if [ -n "${TERRA_SIGNTOOL:-}" ]; then export TERRA_SIGNTOOL; return 0; fi
  local c
  for c in signtool signtool.exe; do
    if command -v "$c" >/dev/null 2>&1; then TERRA_SIGNTOOL="$(command -v "$c")"; export TERRA_SIGNTOOL; return 0; fi
  done
  c="$(ls -d "/c/Program Files (x86)/Windows Kits/10/bin/"*/x64/signtool.exe "/c/Program Files/Windows Kits/10/bin/"*/x64/signtool.exe 2>/dev/null | sort -V | tail -1 || true)"
  if [ -n "$c" ]; then TERRA_SIGNTOOL="$c"; export TERRA_SIGNTOOL; return 0; fi
  TERRA_SIGNTOOL="signtool"; export TERRA_SIGNTOOL   # not found: the dry run then fails with the shell's own message "command not found"
}

# the access token of a service principal of Azure (for the Azure cloud key stores of jsign), without putting the secret on a command line
fetch_azure_token() {
  local scope="https://codesigning.azure.net/.default"
  [ "${TERRA_SIGN_STORETYPE:-}" != AZUREKEYVAULT ] || scope="https://vault.azure.net/.default"
  [ -n "${PY:-}" ] || die "signing: python3 is needed to fetch the Azure access token and was not found."
  local tok
  tok="$(AZURE_TOKEN_SCOPE="$scope" "${PYCMD[@]}" -I "$HERE/signing/azure_token.py")" || die "signing: the Azure access token could not be fetched (read the message above). Nothing was signed."
  TERRA_SIGN_STOREPASS="$(printf '%s' "$tok" | tr -d '\r\n')"; export TERRA_SIGN_STOREPASS
}

# a path as the tool will read it: Git Bash paths (/c/...) become C:\... for signtool.exe (and the arguments are not rewritten by MSYS, see run_tool)
native_path() {
  if [ "$ROUTE" = signtool ] && command -v cygpath >/dev/null 2>&1; then cygpath -w "$1"; else printf '%s' "$1"; fi
}

build_route() {
  [ -z "$ROUTE" ] && return 0
  case "$ROUTE" in
    signtool)
      # signtool.exe is a Windows program: it cannot open the Linux paths of WSL (and the temporary copies this script makes live in the Linux part of the disk), so the route stops there on purpose
      if [ -r /proc/version ] && grep -qi "microsoft" /proc/version 2>/dev/null; then
        die "TERRA_SIGN_ROUTE=signtool cannot work inside WSL: signtool.exe is a Windows program and cannot open files of the Linux file system. Use TERRA_SIGN_ROUTE=jsign (it runs inside WSL), or run this script from Git Bash or from the GitHub workflow on a Windows runner (docs/SIGNING_SETUP.md)."
      fi
      find_signtool
      local ts=""; [ "$TS_URL" = none ] || ts="/tr $TS_URL /td SHA256"
      local who="/a"
      if [ -n "${TERRA_SIGN_PFX:-}" ]; then
        need TERRA_SIGN_PFX_PASSWORD
        who='/f "$TERRA_SIGN_PFX" /p "$TERRA_SIGN_PFX_PASSWORD"'
      elif [ -n "${TERRA_SIGN_THUMBPRINT:-}" ]; then
        who='/sha1 "$TERRA_SIGN_THUMBPRINT"'
      fi
      [ -n "$SIGN_CMD" ] || SIGN_CMD="\"\$TERRA_SIGNTOOL\" sign /fd SHA256 $ts $who {file}"
      [ -n "$VERIFY_CMD" ] || VERIFY_CMD="\"\$TERRA_SIGNTOOL\" verify /pa {file}"
      ;;
    artifact-signing)
      need TERRA_SIGN_ARTIFACT_ENDPOINT TERRA_SIGN_ARTIFACT_ACCOUNT TERRA_SIGN_ARTIFACT_PROFILE
      local ts=""; [ "$TS_URL" = none ] || ts="--timestamp-url $TS_URL --timestamp-digest SHA256"
      [ -n "$SIGN_CMD" ] || SIGN_CMD="sign code artifact-signing --artifact-signing-endpoint \"\$TERRA_SIGN_ARTIFACT_ENDPOINT\" --artifact-signing-account \"\$TERRA_SIGN_ARTIFACT_ACCOUNT\" --artifact-signing-certificate-profile \"\$TERRA_SIGN_ARTIFACT_PROFILE\" --file-digest SHA256 $ts {file}"
      [ -n "$VERIFY_CMD" ] || [ -z "$VERIFY_BLOCK" ] || VERIFY_CMD="$VERIFY_BLOCK {file}"
      ;;
    jsign)
      # the key store is a file, a cloud store name or an endpoint; DigiCert ONE and SSL.com eSigner have a default host and take none
      case "${TERRA_SIGN_STORETYPE:-PKCS12}" in
        DIGICERTONE|ESIGNER) ;;
        *) need TERRA_SIGN_KEYSTORE ;;
      esac
      # a cloud key store of Azure takes an access token as its password: fetched here from the service principal when no password was given
      case "${TERRA_SIGN_STORETYPE:-PKCS12}" in
        TRUSTEDSIGNING|AZUREKEYVAULT)
          if [ -z "${TERRA_SIGN_STOREPASS:-}" ] && [ -n "${AZURE_TENANT_ID:-}" ] && [ -n "${AZURE_CLIENT_ID:-}" ] && [ -n "${AZURE_CLIENT_SECRET:-}" ]; then
            if [ "$PRINT_ONLY" = 1 ]; then TERRA_SIGN_STOREPASS="(an Azure access token, fetched when the signing runs)"; else fetch_azure_token; fi
          fi;;
      esac
      need TERRA_SIGN_STOREPASS
      local ts=""; [ "$TS_URL" = none ] || ts="--tsaurl $TS_URL --tsmode RFC3161"
      local extra=""
      [ -z "${TERRA_SIGN_ALIAS:-}" ] || extra="$extra --alias \"\$TERRA_SIGN_ALIAS\""
      [ -z "${TERRA_SIGN_KEYPASS:-}" ] || extra="$extra --keypass env:TERRA_SIGN_KEYPASS"
      [ -z "${TERRA_SIGN_CERTFILE:-}" ] || extra="$extra --certfile \"\$TERRA_SIGN_CERTFILE\""
      local ks=""; [ -z "${TERRA_SIGN_KEYSTORE:-}" ] || ks="--keystore \"\$TERRA_SIGN_KEYSTORE\" "
      [ -n "$SIGN_CMD" ] || SIGN_CMD="${TERRA_SIGN_JSIGN:-jsign} ${ks}--storetype ${TERRA_SIGN_STORETYPE:-PKCS12} --storepass env:TERRA_SIGN_STOREPASS$extra --alg SHA-256 $ts {file}"
      [ -n "$VERIFY_CMD" ] || [ -z "$VERIFY_BLOCK" ] || VERIFY_CMD="$VERIFY_BLOCK {file}"
      ;;
    *) die "TERRA_SIGN_ROUTE='$ROUTE' is not one of: signtool, artifact-signing, jsign (or leave it empty and set TERRA_SIGN_CMD)." ;;
  esac
}
PRINT_ONLY=0; [ "${1:-}" = "--print" ] && PRINT_ONLY=1
build_route
# the signature block of every signed file is checked by the script itself (the block belongs to this content, and carries a timestamp) for the routes and in the dry run; a command of your own
# (TERRA_SIGN_CMD without a route) is trusted as before unless you give TERRA_VERIFY_CMD, because it may sign in a way that a Windows tool, not this script, can read
BUILTIN_VERIFY=0
[ -z "$ROUTE" ] || BUILTIN_VERIFY=1

configured() { [ -n "$SIGN_CMD" ]; }

run_tool() {
  local template="$1" file="$2" cmd
  file="$(native_path "$file")"
  case "$template" in
    *"{file}"*) cmd="${template//\{file\}/\"\$1\"}" ;;
    *) cmd="$template \"\$1\"" ;;
  esac
  # Git Bash (MSYS) rewrites arguments that look like paths (/fd, /tr, /f ...) before a Windows program sees them: switched off for the signtool route
  if [ "$ROUTE" = signtool ]; then MSYS2_ARG_CONV_EXCL='*' bash -c "$cmd" _ "$file"; else bash -c "$cmd" _ "$file"; fi
}

# signs one file; with a route a .rhp/.gha goes through a temporary .dll copy (the tools choose their file handling by the extension and the signature covers the bytes, not the name);
# a command of your own gets every file under its own name
sign_one() {
  local file="$1" ext="${1##*.}" tmp
  case "$ext" in
    dll|DLL|exe|EXE) run_tool "$SIGN_CMD" "$file" ;;
    *)
      if [ -z "$ROUTE" ]; then run_tool "$SIGN_CMD" "$file"; return; fi
      tmp="$(mktemp -d)"
      cp "$file" "$tmp/$(basename "$file").dll"
      if ! run_tool "$SIGN_CMD" "$tmp/$(basename "$file").dll"; then rm -rf "$tmp"; return 1; fi
      cp "$tmp/$(basename "$file").dll" "$file"
      rm -rf "$tmp"
      ;;
  esac
}

verify_one() {
  local file="$1"
  if [ -n "$VERIFY_CMD" ]; then run_tool "$VERIFY_CMD" "$file" || return 1; fi
  if [ -n "$PY" ] && [ "$BUILTIN_VERIFY" = 1 ]; then
    if [ "$TS_URL" = none ]; then "${PYCMD[@]}" -I "$HERE/signing/verify_authenticode.py" "$file" >/dev/null || return 1
    else "${PYCMD[@]}" -I "$HERE/signing/verify_authenticode.py" --require-timestamp "$file" >/dev/null || return 1; fi
  fi
}

# ---- --print
if [ "${1:-}" = "--print" ]; then
  if ! configured; then echo "signing: nothing is configured (no TERRA_SIGN_ROUTE, no TERRA_SIGN_CMD): the package would be UNSIGNED."; exit 0; fi
  [ ${#MISSING[@]} -eq 0 ] || echo "signing: not yet set: ${MISSING[*]}"
  echo "route:       ${ROUTE:-custom}"
  echo "timestamp:   $TS_URL"
  echo "SIGN   cmd:  $SIGN_CMD"
  echo "VERIFY cmd:  ${VERIFY_CMD:-(none; the built-in block check still runs)}"
  exit 0
fi

# ---- --check: the dry run on a throwaway file
if [ "${1:-}" = "--check" ]; then
  if ! configured; then
    echo "signing check: nothing is configured (no TERRA_SIGN_ROUTE, no TERRA_SIGN_CMD): the package would be UNSIGNED. docs/SIGNING_SETUP.md explains how to set up signing."
    exit 3
  fi
  if [ ${#MISSING[@]} -gt 0 ]; then
    die "signing check FAILED: route '$ROUTE' needs these environment variables and they are empty: ${MISSING[*]}. Nothing was signed; the long build was not started."
  fi
  BUILTIN_VERIFY=1
  [ -n "$PY" ] || die "signing check FAILED: python3 is needed (it makes the throwaway file and checks the signature block) and was not found on the PATH."
  work="$(mktemp -d)"; trap 'rm -rf "$work"' EXIT
  "${PYCMD[@]}" -I "$HERE/signing/make_probe_pe.py" "$work/terra-sign-check.dll"
  cp "$work/terra-sign-check.dll" "$work/TerrainBuilder-sign-check.rhp"
  echo "signing check: route ${ROUTE:-custom}, timestamp $TS_URL; signing a throwaway file (it is deleted afterwards, it is never shipped)"
  for f in "$work/terra-sign-check.dll" "$work/TerrainBuilder-sign-check.rhp"; do
    if ! sign_one "$f"; then
      die "signing check FAILED: the signing command did not work on a throwaway file ($(basename "$f")). Read its message above. Nothing was built." 1
    fi
    if ! verify_one "$f"; then
      die "signing check FAILED: the signing command ran but the signature of $(basename "$f") does not pass the verify step (TERRA_VERIFY_CMD / the signature block check). Nothing was built." 1
    fi
  done
  if [ "$TS_URL" = none ]; then tsnote="no timestamp (TERRA_SIGN_TIMESTAMP_URL=none)"; else tsnote="timestamp $TS_URL"; fi
  echo "signing check PASSED: the command signed a .dll and a .rhp throwaway file, and reading them back shows a signature block that belongs to each file's content (digest, the signature's own calculation when the key is RSA, the certificates it carries); $tsnote."
  echo "signing check: this proves the plumbing only. NOT checked here: whether Windows trusts the certificate, revocation, the time of the timestamp (docs/SIGNING_SETUP.md; \`signtool verify /pa\` on Windows does that); a self-signed test certificate is trusted by no policy."
  exit 0
fi

if ! configured; then
  echo "signing: no signing is configured (no TERRA_SIGN_ROUTE, no TERRA_SIGN_CMD), so the package is UNSIGNED. A computer where App Control for Business allows only signed code will refuse it (see docs/SIGNING_SETUP.md and docs/APP_CONTROL.md)."
  exit 0
fi
[ ${#MISSING[@]} -eq 0 ] || die "signing FAILED: route '$ROUTE' needs these environment variables and they are empty: ${MISSING[*]}"

count=0
for dir in "$@"; do
  [ -d "$dir" ] || continue
  while IFS= read -r -d '' file; do
    is_ours "$file" || continue
    if ! sign_one "$file"; then
      echo "signing FAILED for $file (the signing command returned an error); the package is not built" >&2
      exit 1
    fi
    if ! verify_one "$file"; then
      echo "signature check FAILED for $file (the verify step returned an error); the package is not built" >&2
      exit 1
    fi
    count=$((count + 1))
  done < <(find "$dir" -maxdepth 1 -type f -print0 | sort -z)
done
echo "signing: the signing command ran on $count file(s); reading each one back showed a signature block that belongs to its content. That is NOT a check that Windows trusts it: validity, the chain to a trusted root and revocation are checked by \`signtool verify /pa <file>\` on Windows (the GitHub workflow's Windows job runs it). Which files carry a signature is read from the files by the package builder and shown by 'terra package check' (P13)."
