#!/usr/bin/env python3
"""Asks every portal / licence address of the United States records of the provider registry ONCE (curl, through the environment's proxy, 20 s, never around it) and writes tools/anyplace/provider_reach_us.tsv, which tools/anyplace/gen_provider_automation.py prints into docs/PROVIDER_AUTOMATION.md.
usage: python3 tools/anyplace/probe_provider_pages.py [--from-tsv results.tsv]
Without --from-tsv it runs curl (8 at a time); with it, it only writes the document from an earlier result file (lines 'HTTP-code<TAB>address'). 000 = the proxy refused the connection."""
import json, os, subprocess, sys
from concurrent.futures import ThreadPoolExecutor
root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
d = json.load(open(os.path.join(root, 'src', 'Terra.AnyPlace', 'Data', 'providers.json'), encoding='utf-8'))['providers']
urls = set()
for p in d:
    if p['id'].startswith('us-') or p['id'] in ('xx-usgs-earthexplorer', 'xx-nasa-earthdata-search'):
        for u in (p['homepage'], p['licenceUrl']):
            if u.startswith('http'):
                urls.add(u)
        if p['endpoint'].startswith('http') and p['access'] == 'Portal':
            urls.add(p['endpoint'])
def ask(u):
    r = subprocess.run(['curl', '-s', '-o', '/dev/null', '-L', '-m', '20', '-A', 'TerrainBuilderRegistryCheck/1.0', '-w', '%{http_code}', u], capture_output=True, text=True)
    return (r.stdout.strip() or '000', u)
if '--from-tsv' in sys.argv:
    rows = [tuple(l.rstrip('\n').split('\t')) for l in open(sys.argv[sys.argv.index('--from-tsv') + 1]) if l.strip()]
else:
    with ThreadPoolExecutor(8) as ex:
        rows = list(ex.map(ask, sorted(urls)))
rows = sorted(rows, key=lambda r: r[1])
open(os.path.join(root, 'tools', 'anyplace', 'provider_reach_us.tsv'), 'w', encoding='utf-8', newline='\n').write(''.join('%s\t%s\n' % r for r in rows))
print(len(rows), 'addresses;', len([r for r in rows if r[0] == '000']), 'refused; now run tools/anyplace/gen_provider_automation.py')
