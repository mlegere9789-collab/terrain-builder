#!/usr/bin/env python3
"""Maintenance helper used while authoring: blanks the French name of the listed species (no reliable name is known)
and optionally deletes rows. Usage: blank_fr.py file spec.txt   where spec lines are  Genus epithet  or  -Genus epithet."""
import sys, re
path, spec = sys.argv[1], sys.argv[2]
want_blank, want_del = set(), set()
for l in open(spec, encoding='utf-8'):
    l = l.strip()
    if not l or l.startswith('#'):
        continue
    if l.startswith('-'):
        g, e = l[1:].split(None, 1)
        want_del.add((g, e.strip()))
    else:
        g, e = l.split(None, 1)
        want_blank.add((g, e.strip()))
out, genus = [], None
done = set()
for line in open(path, encoding='utf-8').read().split('\n'):
    if line.startswith('@'):
        genus = line[1:].split('|')[0].split('#')[0]
        out.append(line); continue
    p = line.split('|')
    if genus and len(p) >= 3 and not line.startswith('#'):
        key = (genus, p[0].strip())
        if key in want_del:
            done.add(('-',) + key); continue
        if key in want_blank:
            p[2] = ''
            line = '|'.join(p)
            done.add(key)
    out.append(line)
open(path, 'w', encoding='utf-8').write('\n'.join(out))
miss = [k for k in want_blank if k not in done] + [k for k in want_del if ('-',) + k not in done]
if miss:
    print('NOT FOUND:', miss)
