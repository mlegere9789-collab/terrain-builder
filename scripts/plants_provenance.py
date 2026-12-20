#!/usr/bin/env python3
"""Rewrites the SHA-256 table of the Terra.Plants section of docs/PROVENANCE.md after the data files changed.
Run from the repository root:  python3 scripts/plants_provenance.py
"""
import hashlib, os, re
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
doc = os.path.join(root, 'docs', 'PROVENANCE.md')
files = ['Terra.Plants.species.psv', 'Terra.Plants.companions.psv', 'Terra.Plants.SettingsCatalog.json']
s = open(doc, encoding='utf-8').read()
for f in files:
    h = hashlib.sha256(open(os.path.join(root, 'src', 'Terra.Plants', f), 'rb').read()).hexdigest()
    s, n = re.subn(r'(\| `%s` \| )[0-9a-f]{64}( \|)' % re.escape(f), r'\g<1>%s\g<2>' % h, s)
    assert n == 1, f
open(doc, 'w', encoding='utf-8', newline='').write(s)
print('updated')
