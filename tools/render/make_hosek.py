#!/usr/bin/env python3
"""Extracts the RGB coefficient tables of the Hosek-Wilkie sky model from the original C header
(ArHosekSkyModelData_RGB.h, 3-clause BSD, Lukas Hosek and Alexander Wilkie) into the compact text resource
src/Terra.Render/Terra.Render/Terra.Render.hosek_rgb.txt.  Usage: make_hosek.py ArHosekSkyModelData_RGB.h
Format: lines 'cfg <channel> v v v ...' (1080 values: albedo 0/1 x turbidity 1..10 x 6 elevation knots x 9 coefficients)
and 'rad <channel> v v ...' (120 values: albedo x turbidity x 6 elevation knots)."""
import re, sys, hashlib
src = sys.argv[1]
raw = open(src, 'rb').read()
txt = raw.decode('utf-8', 'replace')
def arr(name):
    m = re.search(r'double ' + name + r'\[\]\s*=\s*\{(.*?)\};', txt, re.S)
    body = re.sub(r'//[^\n]*', '', m.group(1))
    return re.findall(r'[-+]?\d+\.\d+e[-+]\d+', body)
out = ['# Hosek-Wilkie RGB sky model data (Hosek and Wilkie, 2012/2013), 3-clause BSD licence, see docs/PROVENANCE.md',
       '# source header sha256 ' + hashlib.sha256(raw).hexdigest()]
for i in (1, 2, 3):
    c = arr('datasetRGB%d' % i); r = arr('datasetRGBRad%d' % i)
    assert len(c) == 1080 and len(r) == 120, (len(c), len(r))
    out.append('cfg %d %s' % (i - 1, ' '.join(str(float(x)) for x in c)))
    out.append('rad %d %s' % (i - 1, ' '.join(str(float(x)) for x in r)))
open('src/Terra.Render/Terra.Render/Terra.Render.hosek_rgb.txt', 'w').write('\n'.join(out) + '\n')
print('written')
