"""Thin Python wrappers around the two OpenJPEG test drivers (see README.md)."""
import os, subprocess
import numpy as np

BIN = os.environ.get('OPJ_BIN', '.') + os.sep


def enc(planes, out, prec=16, signed=False, **kw):
    h, w = planes[0].shape
    raw = out + '.raw'
    with open(raw, 'wb') as f:
        for p in planes:
            f.write(np.ascontiguousarray(p, dtype='<i4').tobytes())
    args = [BIN + 'opjenc', '-i', raw, '-o', out, '-w', str(w), '-h', str(h), '-nc', str(len(planes)), '-prec', str(prec), '-signed', str(int(signed))]
    for k, v in kw.items():
        if v is True:
            args.append('-' + k)
        elif v is False or v is None:
            pass
        else:
            args += ['-' + k, str(v)]
    r = subprocess.run(args, capture_output=True, text=True)
    os.remove(raw)
    if r.returncode:
        raise RuntimeError(r.stderr)


def dec(path, reduce=0, area=None):
    out = path + '.dec'
    args = [BIN + 'opjdec', path, out, str(reduce)] + ([str(a) for a in area] if area else [])
    r = subprocess.run(args, capture_output=True, text=True)
    if r.returncode:
        raise RuntimeError(r.stderr)
    b = open(out, 'rb').read()
    os.remove(out)
    n = int(np.frombuffer(b[:4], '<i4')[0])
    pos = 4
    res = []
    for c in range(n):
        hd = np.frombuffer(b[pos:pos + 32], '<i4')
        pos += 32
        w, h = int(hd[0]), int(hd[1])
        a = np.frombuffer(b[pos:pos + 4 * w * h], '<i4').reshape(h, w)
        pos += 4 * w * h
        res.append((a, tuple(int(x) for x in hd)))
    return res
