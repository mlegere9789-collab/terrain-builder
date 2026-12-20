#!/usr/bin/env python3
"""Adds or refreshes the rows of docs/traceability_expansion.json that trace the foundation tests (tests/Terra.Tests.Unit/Global and SmokeTests) and writes rows for
tests of other modules that no row named yet (given on the command line as Namespace.Class.Method, one per argument, or in a text file with --list FILE).
Idempotent: rows with the module "M-TEST FOUNDATION" are rebuilt, other new rows are skipped when the test is already named.
usage: python3 scripts/gen_traceability_foundation.py [--list untraced.txt]"""
import json, os, re, sys, collections
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
os.chdir(root)
P = 'docs/traceability_expansion.json'
d = json.load(open(P, encoding='utf-8'))
rows = [r for r in d['rows'] if r['module'] != 'M-TEST FOUNDATION']
named = {t for r in rows for t in r['tests']}

def words(name):
    s = re.sub(r'(?<=[a-z0-9])(?=[A-Z])', ' ', name.replace('_', ' '))
    return s[0].upper() + s[1:] if s else s

def sentence(cls, methods):
    parts = [words(m) for m in methods]
    text = words(cls) + ': ' + '; '.join(parts)
    return text if len(text) <= 600 else text[:597] + '...'

# --- the foundation tests, read from the sources
found = collections.OrderedDict()
gdir = 'tests/Terra.Tests.Unit/Global'
for fn in sorted(os.listdir(gdir)):
    if not fn.endswith('Tests.cs'):
        continue
    t = open(os.path.join(gdir, fn), encoding='utf-8').read()
    for cm in re.finditer(r'(?m)^public class (\w+)', t):
        cls = cm.group(1)
        nxt = re.search(r'(?m)^public class \w+', t[cm.end():])
        body = t[cm.end(): cm.end() + (nxt.start() if nxt else len(t))]
        ms = re.findall(r'\[(?:Fact|Theory)\][^\n]*\n(?:\s*\[[^\n]*\]\s*\n)*\s*public (?:async Task|void) (\w+)\(', body)
        if ms:
            found[('Terra.Tests.Global.' + cls, cls)] = ms
found[('Terra.Tests', 'SmokeTests')] = ['TheSuiteRuns']
groups = {
 'GlobalSourceGuardTests': 'Global source guards over all of src/: the lexer, comment swallow, stamps, worker threads, unit scale, options, Enter on prompts, English literals, culture, places',
 'GlobalDocsGuardTests': 'Global identity, manual, Rhino verification, notices, package and dialog layout guards',
 'GlobalLocalisationGuardTests': 'Global localisation guards: string tables, keys asked for, settings catalogs',
 'MessageCodeAuditTests': 'Message code audit: allocation table, shared codes, documentation of every code, catalog texts',
 'TraceabilityGateTests': 'Traceability gate over docs/traceability_expansion.json',
 'SmokeTests': 'The suite runs',
}
n = 0
new = []
for (ns, cls), ms in found.items():
    n += 1
    new.append({'id': 'FT-%02d' % n, 'module': 'M-TEST FOUNDATION',
                'feature': groups.get(cls, words(cls)) + ' (' + str(len(ms)) + ' tests)',
                'tests': [ns + '.' + cls + '.' + m if ns != 'Terra.Tests' else ns + '.' + cls + '.' + m for m in ms]})
# fix the full names: namespace already holds the class for Global (ns + '.' + cls)
for r in new:
    r['tests'] = [t.replace('Terra.Tests.Global.' + t.split('.')[3] + '.' + t.split('.')[3] + '.', 'Terra.Tests.Global.' + t.split('.')[3] + '.') if t.startswith('Terra.Tests.Global.') else t for t in r['tests']]
# --- tests of other modules that no row names
extra = []
if '--list' in sys.argv:
    extra = [l.strip() for l in open(sys.argv[sys.argv.index('--list') + 1], encoding='utf-8') if l.strip()]
bycls = collections.OrderedDict()
for t in extra:
    if t in named:
        continue
    cls, m = t.rsplit('.', 1)
    bycls.setdefault(cls, []).append(m)
modinfo = {}
for r in rows:
    for t in r['tests']:
        ns = '.'.join(t.split('.')[:3])
        modinfo.setdefault(ns, (r['module'], re.sub(r'\d+$', '', r['id'])))
maxn = collections.Counter()
for r in rows:
    pre = re.sub(r'\d+$', '', r['id']); maxn[pre] = max(maxn[pre], int(re.search(r'\d+$', r['id']).group(0)))
added = 0
pool = collections.OrderedDict()
for cls, ms in bycls.items():
    ns = '.'.join(cls.split('.')[:3])
    mod, pre = modinfo.get(ns, ('M-TEST FOUNDATION', 'FT-'))
    if mod == 'M-TEST FOUNDATION':
        continue
    if len(ms) < 2:
        pool.setdefault((mod, pre), []).append((cls, ms[0]))
        continue
    maxn[pre] += 1
    rows.append({'id': '%s%02d' % (pre, maxn[pre]), 'module': mod, 'feature': sentence(cls.split('.')[-1], ms), 'tests': [cls + '.' + m for m in ms]})
    added += 1
for (mod, pre), items in pool.items():
    maxn[pre] += 1
    feature = 'Further checks of ' + mod + ': ' + '; '.join(words(c.split('.')[-1]) + ' - ' + words(m) for c, m in items)
    tests = [c + '.' + m for c, m in items]
    if len(tests) < 2:
        # a single test joins the last row of its module so that no row names fewer than two
        last = [r for r in rows if r['module'] == mod][-1]
        last['tests'].append(tests[0])
        maxn[pre] -= 1
    else:
        rows.append({'id': '%s%02d' % (pre, maxn[pre]), 'module': mod, 'feature': feature[:600], 'tests': tests})
    added += 1
d['rows'] = rows + new
open(P, 'w', encoding='utf-8', newline='').write(json.dumps(d, indent=1, ensure_ascii=False))
print('foundation rows', len(new), 'rows added for other modules', added)
