#!/usr/bin/env python3
"""Compares the windows that the managed decoder read from the synthetic files of Jp2BudgetTableTests.WriteTheSyntheticFilesAndOurWindowsForTheOpenJpegCrossCheck with what OpenJPEG decodes from the same files.
usage: OPJ_BIN=/path/to/the/test/drivers python3 xcheck_openjpeg.py <the folder TERRA_AC_XCHECK_DIR named>   (drivers: tools/jp2fixtures/opjdec.c)"""
import os, subprocess, sys
import numpy as np

d = sys.argv[1]
bin_dir = os.environ.get('OPJ_BIN', '.')
bad = 0
n = 0
for line in open(os.path.join(d, 'windows.txt')):
    f, red, x, y, w, h, ours = line.split()
    red, x, y, w, h = int(red), int(x), int(y), int(w), int(h)
    out = os.path.join(d, 'opj.bin')
    args = [os.path.join(bin_dir, 'opjdec'), os.path.join(d, f), out, str(red)]
    if red == 0:
        args += [str(x), str(y), str(x + w), str(y + h)]
    r = subprocess.run(args, capture_output=True, text=True)
    if r.returncode:
        print('opjdec failed', line.strip(), r.stderr.strip())
        bad += 1
        continue
    b = open(out, 'rb').read()
    hd = np.frombuffer(b[4:36], '<i4')
    ow, oh = int(hd[0]), int(hd[1])
    a = np.frombuffer(b[36:36 + 4 * ow * oh], '<i4').reshape(oh, ow)
    mine = np.frombuffer(open(os.path.join(d, ours), 'rb').read(), '<i4')
    mine = mine.reshape(h, w)
    if red:
        # OpenJPEG rounds the size of a reduced image its own way; compare the common part
        hh, ww = min(h, oh), min(w, ow)
        same = np.array_equal(a[:hh, :ww], mine[:hh, :ww])
    else:
        same = a.shape == mine.shape and np.array_equal(a, mine)
    n += 1
    print('OK  ' if same else 'DIFF', line.strip(), 'opj', a.shape, 'nonzero', int((a != 0).sum()))
    if not same:
        bad += 1
print(n, 'windows compared,', bad, 'different')
sys.exit(1 if bad else 0)
