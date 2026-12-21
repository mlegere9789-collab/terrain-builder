#!/usr/bin/env python3
"""Writes src/Terra.Flora/koppen_geiger_0p5deg.bin.gz: the Koppen-Geiger climate class of every 0.5 degree cell of the Earth (720 x 360 bytes, row 0 = 90N..89.5N, column 0 = 180W..179.5W; 0 = open ocean, 1..31 = the classes of kg_zoneNum.csv).
Source: the 100 arc-second map of Rubel et al. (2016) distributed in the PyPI package kgcpy 1.1.8 (BSD 3-Clause; Rubel is an author of the package): each cell takes the most frequent LAND class of its 18 x 18 source pixels (ocean only when it has no land pixel).
    pip download kgcpy==1.1.8 --no-deps ; unzip the wheel ;  python3 tools/koppen/gen_koppen_map.py <folder with kgcpy/kmz_int_reshape.png>"""
import gzip, os, sys
import numpy as np
from PIL import Image
Image.MAX_IMAGE_PIXELS = None
src = os.path.join(sys.argv[1], 'kgcpy', 'kmz_int_reshape.png')
a = np.array(Image.open(src))
H, W = a.shape
assert (W, H) == (12960, 6480)
f = 18
out = np.zeros((360, 720), dtype=np.uint8)
for r in range(360):
    block = a[r * f:(r + 1) * f]
    for c in range(720):
        cell = block[:, c * f:(c + 1) * f].ravel()
        land = cell[cell != 32]
        if land.size == 0:
            out[r, c] = 0
        else:
            out[r, c] = np.bincount(land, minlength=33).argmax()
root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
dst = os.path.join(root, 'src', 'Terra.Flora', 'koppen_geiger_0p5deg.bin.gz')
open(dst, 'wb').write(gzip.compress(out.tobytes(), 9, mtime=0))
print(os.path.getsize(dst), 'bytes;', int((out > 0).sum()), 'land cells')
