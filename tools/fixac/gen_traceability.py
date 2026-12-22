#!/usr/bin/env python3
"""Writes the rows FFIXAC-nn of docs/traceability_expansion.json from the tests of tests/Terra.Tests.Unit/FixAC (every test is named by one row). One block, appended at the end of the rows."""
import json, re, os

root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
folder = os.path.join(root, 'tests', 'Terra.Tests.Unit', 'FixAC')
tests = {}
for f in sorted(os.listdir(folder)):
    if not f.endswith('Tests.cs'):
        continue
    text = open(os.path.join(folder, f), encoding='utf-8').read()
    for m in re.finditer(r'\[(?:Fact|Theory)[^\]]*\](?:\s*\[[^\]]*\])*\s*public void (\w+)\(', text):
        cls = re.findall(r'public (?:sealed )?class (\w+)', text[:m.start()])[-1]
        tests.setdefault(cls, []).append(m.group(1))

rows = [
    ('FFIXAC-01', 'A precinct with very many code-blocks (a JPEG 2000 file written without precinct sizes has one per resolution) is parsed with a compact state of 3.3 bytes per code-block instead of an object per block: every fixture of the manifest and the walked fixtures give the same samples (and damaged or cut files give only clean failures) through the compact state as through the ordinary state, and a synthetic file gives the same windows whether it is coded with or without precincts', 'Jp2CompactTests', lambda n: n.startswith('EveryFixture') or n.startswith('TheFixturesThatAreWalked') or n.startswith('ASyntheticFile') or n.startswith('DamagedAndCut')),
    ('FFIXAC-02', 'A file written without precinct sizes whose top resolution has 4.2 million code-blocks in each band (17 million in all) opens and gives a window through the public reader with its default options: the test that ended in the memory refusal on the code of master 615cea7', 'Jp2HugePrecinctTests', lambda n: True),
    ('FFIXAC-03', 'A band of 4.2 million code-blocks (17 million in all, no precinct sizes) opens at once and gives a window with a header state of 3.3 bytes per code-block of the top resolution (no longer refused at 6 million code-blocks, no longer an object per block)', 'Jp2CompactTests', lambda n: n.startswith('ABandOf')),
    ('FFIXAC-04', 'The memory and the time of the walk of the packet headers grow linearly with the number of code-blocks (4,194,304 to 16,777,216 code-blocks measured; the state is 3.3 bytes per top-resolution code-block at every size)', 'Jp2CompactTests', lambda n: n.startswith('TimeAndMemory')),
    ('FFIXAC-05', 'The walk of the packet headers reports progress that never goes back, Esc or Cancel stops it within two seconds (0.03 s measured) and the next reading goes on from where it stopped, and the first reading of a raster is one line of progress in three parts that never go back', 'Jp2ProgressTests', lambda n: n.startswith('TheWalk') or n.startswith('Cancelling') or n.startswith('TheElevationSource') or n.startswith('AfterEsc')),
    ('FFIXAC-06', 'A window inside an earlier window of the same tile, by the same reader or by another reader of the same file (the audit, the estimate, the preview and the build each open the raster), is served from the kept code-blocks without another walk of the packet headers', 'Jp2ProgressTests', lambda n: n.startswith('AWindowInside') or n.startswith('AnotherReader')),
    ('FFIXAC-07', 'The progress hook of the JPEG 2000 reader is wired to the wizard ("Reading the JPEG 2000 index: N %" in the work row and in the session), to the progress of a build and to the command line, with English and French texts; the wizard session cancels the reading when it closes (Rhino code: compile-only, wiring read from the source)', 'Jp2ProgressTests', lambda n: n.startswith('ThePipeline') or n.startswith('TheWizardSession') or n.startswith('TheCommandLine') or n.startswith('TheThreeNewTexts')),
    ('FFIXAC-08', 'The time and memory budget of the owner\'s likely file shapes (one tile with and without precincts, 32 x 32 and 64 x 64 code-blocks, 1,024 tiles) measured on synthetic files of the owner\'s geometry; the measurement runs on request and its numbers are in docs/FIXAC.md', 'Jp2BudgetTableTests', lambda n: True),
    ('FFIXAC-09', 'Fix round AC records: the round document with the budget table, the rows of this file, the owner step CO-103 in both guides, no new message code', 'Jp2AcDocsTests', lambda n: True),
]
out = []
used = set()
for rid, feat, cls, pred in rows:
    names = [n for n in tests.get(cls, []) if pred(n) and (cls, n) not in used]
    for n in names:
        used.add((cls, n))
    out.append({'id': rid, 'module': 'FIX-AC', 'feature': feat, 'tests': sorted('Terra.Tests.FixAC.%s.%s' % (cls, n) for n in names)})
for cls, ns in tests.items():
    for n in ns:
        assert (cls, n) in used, (cls, n)
for r in out:
    assert r['tests'], r['id']
path = os.path.join(root, 'docs', 'traceability_expansion.json')
doc = json.load(open(path, encoding='utf-8'))
doc['rows'] = [r for r in doc['rows'] if not r['id'].startswith('FFIXAC-')] + out
with open(path, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(doc, f, indent=1, ensure_ascii=False)
    f.write('\n')
print(sum(len(r['tests']) for r in out), 'tests in', len(out), 'rows')
