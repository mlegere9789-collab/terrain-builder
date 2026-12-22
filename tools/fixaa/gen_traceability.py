#!/usr/bin/env python3
"""Writes the rows FFIXAA-nn of docs/traceability_expansion.json from the tests of tests/Terra.Tests.Unit/FixAA (every test is named by one row)."""
import json, re, sys, os

root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
folder = os.path.join(root, 'tests', 'Terra.Tests.Unit', 'FixAA')
tests = {}
for f in sorted(os.listdir(folder)):
    if not f.endswith('Tests.cs'):
        continue
    text = open(os.path.join(folder, f), encoding='utf-8').read()
    for m in re.finditer(r'\[(?:Fact|Theory)[^\]]*\](?:\s*\[[^\]]*\])*\s*public void (\w+)\(', text):
        cls = re.findall(r'public (?:sealed )?class (\w+)', text[:m.start()])[-1]
        tests.setdefault(cls, []).append(m.group(1))

rows = [
    ('FFIXAA-01', 'A pure managed JPEG 2000 Part 1 decoder (ISO/IEC 15444-1): reversible 5/3 and irreversible 9/7, signed and unsigned samples of 1 to 24 bits, one to four components, sub-sampled components, all five progression orders, precincts, quality layers, tiles and tile-parts, image and tile origins, SOP, EPH, PLT, TLM, the six code-block style flags, the component transform, ROI max-shift and progression order changes: bit-exact against OpenJPEG for the reversible files and within one level for the 9/7 ones, whole, in windows and at reduced resolution', 'Jp2DecoderTests', lambda n: not n.startswith('ATileWalked') and 'Thread' not in n and 'MainHeader' not in n and 'Reduction' not in n and 'WindowOutside' not in n),
    ('FFIXAA-02', 'Windowed and reduced-resolution reads: only the tiles, precincts and code-blocks of the window are decoded; a reduction beyond the levels and a window outside the image are refused; the main header is described without a pass over the file; one thread and four give the same samples', 'Jp2DecoderTests', lambda n: n.startswith('OneThread') or 'MainHeader' in n or 'Reduction' in n or 'WindowOutside' in n),
    ('FFIXAA-03', 'A tile too large to keep in memory is walked: precincts that the window does not need are never kept, the packet headers are skipped with checkpoints (RPCL tile with one precinct grid for all components), and the checkpoints are kept in a cache file for the next open', 'Jp2DecoderTests', lambda n: n.startswith('ATileWalked')),
    ('FFIXAA-04', 'Georeferencing of JPEG 2000 rasters from the file (GeoJP2 box, GMLJP2 box) and from the files beside it (world file, .prj, GDAL .aux.xml, Esri .xml metadata with its spatial reference, vertical datum, unit and lineage statement of the no-data value, Esri .aux, value attribute table); the real MassGIS side files are read; nothing is guessed: what no file states stays unstated and the audit says so', 'Jp2SidecarTests', lambda n: True),
    ('FFIXAA-05', 'The JPEG 2000 elevation source: heights of a window with the no-data values of the producer read as no data, scale and offset applied, the area chosen cut out with a margin, a raster that does not touch the area left out, a lower detail for a raster larger than the cell budget, views that share one open file, errors of the decoder reported as TerraException', 'Jp2SourceTests', lambda n: True),
    ('FFIXAA-06', 'A JPEG 2000 raster is recognised by its content and listed with its sidecars (used for the coordinate system, units, no-data value; display styles and tables noted), a photograph stays a photograph, a damaged file is listed with its reason', 'Jp2IngestTests', lambda n: True),
    ('FFIXAA-07', 'Hostile and damaged JPEG 2000 files: cut at any point, thousands of random damages, sizes the file cannot hold (refused through the inflate budget before anything is allocated), more than 65,535 tiles, marker lengths that do not add up, tile-part lengths, tile indexes, HTJ2K recognised and refused, boxes that lie about their length: no crash, no hang, no unexplained exception', 'Jp2HostileTests', lambda n: True),
    ('FFIXAA-08', 'terra ingest, terra audit and terra build on a JPEG 2000 raster with its sidecars end to end: the audit rows, the whole-metre warning, a verified solid from the nodes of the file, the same geometry hash as the same terrain stored as GeoTIFF, a raster of classes refused, a raster outside the area left out', 'Jp2EndToEndTests', lambda n: True),
    ('FFIXAA-09', 'A raster of 19,968 x 19,968 samples in 6,084 tiles: a window of 1,000 x 1,000 in seconds with bounded memory, an overview of the whole raster, the tile-part index kept for the second open, checkpoints of a walked tile kept for the next open', 'Jp2ScaleTests', lambda n: True),
    ('FFIXAA-10', 'Fix round AA records: the round document, the rows of this file, the two owner steps CO-101 and CO-102 in both guides, no native or unsafe code for JPEG 2000, no new message code', 'Jp2DocsTests', lambda n: True),
]
out = []
used = set()
for rid, feat, cls, pred in rows:
    names = [n for n in tests.get(cls, []) if pred(n) and (cls, n) not in used]
    for n in names:
        used.add((cls, n))
    out.append({'id': rid, 'module': 'FIX-AA', 'feature': feat, 'tests': sorted('Terra.Tests.FixAA.%s.%s' % (cls, n) for n in names)})
for cls, ns in tests.items():
    for n in ns:
        assert (cls, n) in used, (cls, n)
path = os.path.join(root, 'docs', 'traceability_expansion.json')
doc = json.load(open(path, encoding='utf-8'))
doc['rows'] = [r for r in doc['rows'] if not r['id'].startswith('FFIXAA-')] + out
with open(path, 'w', encoding='utf-8', newline='\n') as f:
    json.dump(doc, f, indent=1, ensure_ascii=False)
    f.write('\n')
print(sum(len(r['tests']) for r in out), 'tests in', len(out), 'rows')
