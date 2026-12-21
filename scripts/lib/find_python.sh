# shellcheck shell=bash disable=SC2034
# Sourced by scripts/package.sh and scripts/sign_binaries.sh: finds a real Python 3 (3.8 or newer) and sets
#   PYCMD  an array holding the command (for example: python3     or     py -3)       use as   "${PYCMD[@]}" -I script.py ...
#   PY     the same as one string, for the command lines that bash -c runs later
# On Windows `python3` is often the Microsoft Store stub (it prints "Python was not found" or opens the Store and exits with an error): a candidate counts only if it really runs Python 3.8 or newer.
find_python() {
  PYCMD=(); PY=""
  local c
  for c in python3 python py; do
    command -v "$c" >/dev/null 2>&1 || continue
    if [ "$c" = py ]; then
      if py -3 -c 'import sys; sys.exit(0 if sys.version_info >= (3, 8) else 1)' >/dev/null 2>&1; then PYCMD=(py -3); PY="py -3"; return 0; fi
    elif "$c" -c 'import sys; sys.exit(0 if sys.version_info >= (3, 8) else 1)' >/dev/null 2>&1; then
      PYCMD=("$c"); PY="$c"; return 0
    fi
  done
  return 1
}
