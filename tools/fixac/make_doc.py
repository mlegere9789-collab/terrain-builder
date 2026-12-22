#!/usr/bin/env python3
"""Writes docs/FIXAC.md from the raw output of the measurement (docs/FIXAC_MEASURED.txt, written by tests/Terra.Tests.Unit/FixAC/Jp2BudgetTableTests.cs) so that every number of the table is one that was measured."""
import re, os, sys

root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
raw = open(os.path.join(root, 'docs', 'FIXAC_MEASURED.txt'), encoding='utf-8').read().splitlines()
rows = {}
for line in raw:
    m = re.match(r'^(R\d) \| (.*)$', line)
    if m:
        rows.setdefault(m.group(1), []).append(m.group(2))

def find(shape, pat, grp=1, cast=float, default=None):
    for l in rows.get(shape, []):
        m = re.search(pat, l)
        if m:
            return cast(m.group(grp).replace(',', '')) if cast else m.group(grp)
    return default

def fmt(v, unit='s'):
    return 'n/a' if v is None else ('%.1f %s' % (v, unit) if v >= 10 else '%.2f %s' % (v, unit))

names = {
    'R1': 'one tile, no precincts, 64 x 64 code-blocks',
    'R2': 'one tile, no precincts, 32 x 32 code-blocks',
    'R3': 'one tile, precincts of 256 x 256, 64 x 64 code-blocks',
    'R4': '1,024 tiles of 16,384 x 16,384 (524,288 x 524,288), no precincts, 64 x 64 code-blocks',
}
lines = []
lines.append('| Shape | Code-blocks | File | First window of 600 x 600 cells (half way through the file) | A window elsewhere | The far end of the file | The first window again | A window inside it | Second open, new reader, same window | Header state peak | Process memory peak | Machine load average |')
lines.append('|---|---|---|---|---|---|---|---|---|---|---|---|')
for s in ['R1', 'R2', 'R3', 'R4']:
    if s not in rows:
        continue
    blocks = find(s, r'; ([\d,]+) code-blocks', 1, float)
    if s == 'R4' and blocks is not None:
        blocks *= 1024
    size = find(s, r'file (\d+) MB', 1, float)
    first = find(s, r'first window of 600 x 600 cells.*? full detail ([\d.]+) s')
    other = find(s, r'a window of 600 x 600 elsewhere ([\d.]+) s')
    far = find(s, r'at the far end of the file.*? ([\d.]+) s$')
    again = find(s, r'the first window again, after the far one ([\d.]+) s')
    inner = find(s, r'a window of 300 x 300 inside the first one ([\d.]+) s')
    second = find(s, r'the same first window ([\d.]+) s \(index')
    state = find(s, r'compact header state peak (\d+) MB')
    rss = find(s, r'resident peak of the process (\d+) MB \(before')
    load = find(s, r'load ([\d.]+) to ([\d.]+)', 1, None)
    load2 = find(s, r'load ([\d.]+) to ([\d.]+)', 2, None)
    lines.append('| %s: %s | %s | %s MB | %s | %s | %s | %s | %s | %s | %s MB | %s MB | %s |' % (s, names[s], '{:,.0f}'.format(blocks) if blocks else 'n/a', '{:,.0f}'.format(size) if size else 'n/a', fmt(first), fmt(other), fmt(far), fmt(again), fmt(inner), fmt(second), '%d' % state if state is not None else 'n/a', '%d' % rss if rss is not None else 'n/a', ('%s to %s' % (load, load2)) if load else 'n/a'))
table = '\n'.join(lines)
open(os.path.join(root, 'docs', 'FIXAC_TABLE.generated.md'), 'w', encoding='utf-8').write(table + '\n')
print(table)
