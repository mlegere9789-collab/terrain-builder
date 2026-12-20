#!/usr/bin/env python3
"""Authoring helper: drop whole genus blocks (by header name) and single species rows (Genus epithet) from a data file."""
import sys
path=sys.argv[1]; names=set(sys.argv[2].split(',')) if len(sys.argv)>2 and sys.argv[2] else set()
rows=set(tuple(x.split(':')) for x in sys.argv[3].split(',')) if len(sys.argv)>3 and sys.argv[3] else set()
out=[];skip=False;genus=None
for line in open(path,encoding='utf-8').read().split('\n'):
    if line.startswith('@'):
        genus=line[1:].split('|')[0]
        skip=genus in names
    if skip: continue
    if not line.startswith('@') and not line.startswith('#') and genus:
        if (genus.split('#')[0],line.split('|')[0]) in rows: continue
    out.append(line)
open(path,'w',encoding='utf-8').write('\n'.join(out))
