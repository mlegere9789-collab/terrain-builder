#!/bin/bash
# Optional Authenticode signing of the Terrain Builder program files of a package folder (AUD-2 B-1).
#
# usage:   scripts/sign_binaries.sh <folder> [<folder> ...]
# env:     TERRA_SIGN_CMD    the signing command, run once per Terrain Builder file. "{file}" in it is replaced by the file path;
#                            without "{file}" the path is added as the last argument. Examples (run on the machine that holds the certificate):
#                              TERRA_SIGN_CMD='signtool sign /fd SHA256 /a /tr http://timestamp.digicert.com /td SHA256 {file}'
#                              TERRA_SIGN_CMD='osslsigncode sign -certs cert.pem -key key.pem -h sha256 -ts http://timestamp.digicert.com -in {file} -out {file}.signed && mv {file}.signed {file}'
#          TERRA_VERIFY_CMD  optional; run on each file after it was signed (for example 'signtool verify /pa {file}'). A failure stops the script.
#
# Only the files this project builds are signed (Terra*.dll, TerrainBuilder*.dll/.rhp/.gha, the terra command-line tool). The third-party libraries that
# ship next to them (System.*, Microsoft.*, Polyfill ...) are never re-signed.
# Nothing is claimed here: the package builder reads the files and records "signed" or "unsigned" in signing.json, and `terra package check` repeats it.
set -euo pipefail

is_ours() {
  case "$(basename "$1")" in
    Terra*.dll|Terra*.exe|TerrainBuilder*.dll|TerrainBuilder*.rhp|TerrainBuilder*.gha|terra.dll|terra.exe) return 0 ;;
    *) return 1 ;;
  esac
}

run_tool() {
  local template="$1" file="$2" cmd
  case "$template" in
    *"{file}"*) cmd="${template//\{file\}/\"\$1\"}" ;;
    *) cmd="$template \"\$1\"" ;;
  esac
  bash -c "$cmd" _ "$file"
}

if [ -z "${TERRA_SIGN_CMD:-}" ]; then
  echo "signing: TERRA_SIGN_CMD is not set, so the package is UNSIGNED. A computer where App Control for Business allows only signed code will refuse it (see docs/APP_CONTROL.md)."
  exit 0
fi

count=0
for dir in "$@"; do
  [ -d "$dir" ] || continue
  while IFS= read -r -d '' file; do
    is_ours "$file" || continue
    if ! run_tool "$TERRA_SIGN_CMD" "$file"; then
      echo "signing FAILED for $file (the signing command returned an error); the package is not built" >&2
      exit 1
    fi
    if [ -n "${TERRA_VERIFY_CMD:-}" ]; then
      if ! run_tool "$TERRA_VERIFY_CMD" "$file"; then
        echo "signature check FAILED for $file (TERRA_VERIFY_CMD returned an error); the package is not built" >&2
        exit 1
      fi
    fi
    count=$((count + 1))
  done < <(find "$dir" -maxdepth 1 -type f -print0 | sort -z)
done
echo "signing: the signing command ran on $count file(s). Which files really carry a signature is read from the files by the package builder and shown by 'terra package check'."
