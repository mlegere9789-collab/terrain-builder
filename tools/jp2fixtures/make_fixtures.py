#!/usr/bin/env python3
"""Writes the JPEG 2000 test files of tests/data/jp2 (see README.md). Deterministic: the same OpenJPEG gives the same bytes."""
import gzip, hashlib, json, os, struct, sys
import numpy as np
import opjtools as t

OUT = sys.argv[1] if len(sys.argv) > 1 else '.'
os.makedirs(OUT + '/codec', exist_ok=True)
os.makedirs(OUT + '/massgis_like', exist_ok=True)
os.makedirs(OUT + '/formats', exist_ok=True)


def terrain(h, w, prec, signed, seed=0):
    r = np.random.default_rng(seed)
    y, x = np.mgrid[0:h, 0:w]
    z = np.sin(x / 11.0) * 9 + np.cos(y / 7.0) * 6 + (x + y) * 0.05 + r.normal(0, 1.5, (h, w))
    lo, hi = (-(1 << (prec - 1)), (1 << (prec - 1)) - 1) if signed else (0, (1 << prec) - 1)
    z = (z - z.min()) / max(1e-9, z.max() - z.min()) * (hi - lo) * 0.6 + lo + (hi - lo) * 0.2
    return np.clip(np.round(z), lo, hi).astype(int)


manifest = {}
expected = bytearray()


def add(name, planes, prec, signed, tol=0, reduces=(0, 1, 2), ext='j2k', **kw):
    path = f'{OUT}/codec/{name}.{ext}'
    t.enc(planes, path, prec=prec, signed=signed, **kw)
    entry = {'file': f'codec/{name}.{ext}', 'tolerance': tol, 'options': {k: v for k, v in kw.items()}, 'prec': prec, 'signed': signed, 'reductions': []}
    for red in reduces:
        try:
            ref = t.dec(path, red)
        except Exception:
            continue
        comps = []
        for a, hd in ref:
            comps.append({'w': a.shape[1], 'h': a.shape[0], 'offset': len(expected) // 4})
            expected.extend(np.ascontiguousarray(a, dtype='<i4').tobytes())
        entry['reductions'].append({'reduce': red, 'components': comps})
    manifest[name] = entry


H, W = 56, 72
add('rev_1level_u16', [terrain(H, W, 16, False)], 16, False, n=2)
add('rev_5level_u16', [terrain(H, W, 16, False)], 16, False, n=5)
add('rev_s16', [terrain(H, W, 16, True, 1)], 16, True, n=4)
add('rev_u8', [terrain(H, W, 8, False)], 8, False, n=3)
add('rev_s8', [terrain(H, W, 8, True)], 8, True, n=3)
add('rev_u12', [terrain(H, W, 12, False)], 12, False, n=4)
add('rev_u1', [terrain(H, W, 1, False)], 1, False, n=2)
add('rev_s24', [terrain(H, W, 24, True)], 24, True, n=3)
for prog in range(5):
    add(f'prog{prog}_tiled_layers', [terrain(90, 100, 12, False, prog)], 12, False, n=4, prog=prog, layers=3, cbw=16, cbh=16, tw=48, th=40, prec_sizes='5,5;5,5;6,6;6,6')
for name, M in [('bypass', 1), ('reset', 2), ('termall', 4), ('vertcausal', 8), ('predterm', 16), ('segsym', 32), ('all', 63), ('bypass_termall', 5)]:
    add(f'style_{name}', [terrain(H, W, 14, False, M)], 14, False, n=4, M=M, layers=2)
add('cb_4x4', [terrain(H, W, 12, False)], 12, False, n=3, cbw=4, cbh=4)
add('cb_32x128', [terrain(H, W, 12, False)], 12, False, n=3, cbw=32, cbh=128)
add('sop_eph_plt_tlm', [terrain(90, 100, 12, False)], 12, False, n=4, SOP=True, EPH=True, PLT=True, TLM=True, tw=48, th=48)
add('tileparts_resolution', [terrain(90, 100, 12, False)], 12, False, n=4, tw=48, th=48, TP='R', prog=2)
add('tileparts_layer', [terrain(90, 100, 12, False)], 12, False, n=4, tw=48, th=48, TP='L', layers=4)
add('mct_rct', [terrain(H, W, 8, False, i) for i in range(3)], 8, False, n=3, mct=1)
add('three_components', [terrain(H, W, 8, False, i) for i in range(3)], 8, False, n=3)
add('four_components_16', [terrain(H, W, 16, False, i) for i in range(4)], 16, False, n=3)
add('roi_maxshift', [terrain(H, W, 12, False)], 12, False, n=3, roic=0, roishift=6)
add('poc_two_volumes', [terrain(H, W, 12, False, i) for i in range(2)], 12, False, n=4, layers=2, poc='0,0,1,2,2,0;2,0,2,5,2,2')
add('subsampled_chroma', [terrain(H, W, 8, False, 0), terrain(H // 2, W // 2, 8, False, 1), terrain(H // 2, W // 2, 8, False, 2)], 8, False, n=3, dx=2, dy=2)
add('image_and_tile_offset', [terrain(70, 80, 12, False)], 12, False, reduces=(0,), n=4, x0=33, y0=27, tw=40, th=40, tx0=20, ty0=20)
add('irreversible_u16', [terrain(H, W, 16, False)], 16, False, tol=1, n=4, I=True, layers=2)
add('irreversible_s16_tiled', [terrain(90, 100, 16, True)], 16, True, tol=1, n=4, I=True, tw=48, th=48)
add('irreversible_mct', [terrain(H, W, 8, False, i) for i in range(3)], 8, False, tol=2, n=3, I=True, mct=1)
add('walk_rpcl_small_precincts', [terrain(200, 240, 16, True, 9)], 16, True, n=5, prog=2, layers=3, prec_sizes='4,4;4,4;4,4;5,5;5,5;5,5', cbw=16, cbh=16)
add('raw_codestream_in_jp2', [terrain(H, W, 16, True)], 16, True, n=4, ext='jp2')

# one 256 x 256 tile for the scale test: the test repeats its tile-part into a codestream of 19,968 x 19,968 samples (a tile of 2^8 with 5 levels and 64 x 64 code-blocks has the same coding wherever it sits)
os.makedirs(OUT + '/perf', exist_ok=True)
yy, xx = np.mgrid[0:256, 0:256]
tile = np.round(np.sin(xx / 31.0) * 120 + np.cos(yy / 23.0) * 90 + (xx + yy) * 0.2 + np.random.default_rng(5).normal(0, 0.4, (256, 256))).astype(int)
t.enc([tile], f'{OUT}/perf/tile256.j2k', prec=16, signed=True, n=6, cbw=64, cbh=64)

with open(f'{OUT}/codec/expected.bin.gz', 'wb') as raw, gzip.GzipFile(fileobj=raw, mode='wb', compresslevel=9, mtime=0, filename='') as g:
    g.write(bytes(expected))
json.dump(manifest, open(f'{OUT}/codec/manifest.json', 'w'), indent=1, sort_keys=True)
print('codec fixtures:', len(manifest))
