#!/usr/bin/env bash
# Prints the SHA-256 lines of the data files of Terra.Flora for docs/PROVENANCE.md (run after editing a table).
set -euo pipefail
cd "$(dirname "$0")/../src/Terra.Flora"
for f in Terra.Flora.species.psv Terra.Flora.grass.psv Terra.Flora.SettingsCatalog.json; do
  printf '| `%s` | %s |\n' "$f" "$(sha256sum "$f" | cut -d' ' -f1)"
done
