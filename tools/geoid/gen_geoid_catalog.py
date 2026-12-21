#!/usr/bin/env python3
"""Writes src/Terra.Geodesy/geoid_catalog.tsv.gz: the grids of the PROJ-data distribution that turn ellipsoidal heights into heights above a vertical
datum (types VERTICAL_OFFSET_GEOGRAPHIC_TO_VERTICAL), with their area of use, file size and SHA-256, so that Terra can offer them BY PLACE and download
the one that is needed (consent-gated, hash-checked, cached).  Nothing in the catalogue is a grid: the grids themselves are downloaded.

    curl -L -o files.geojson https://raw.githubusercontent.com/OSGeo/PROJ-data/master/files.geojson
    python3 tools/geoid/gen_geoid_catalog.py files.geojson [proj.db dir]       (needs pyproj for the accuracy and licence flags of PROJ's database)
"""
import gzip, json, os, sqlite3, sys, warnings
warnings.simplefilter("ignore")
src = sys.argv[1]
import pyproj
dbdir = sys.argv[2] if len(sys.argv) > 2 else pyproj.datadir.get_data_dir()
db = sqlite3.connect(os.path.join(dbdir, 'proj.db'))
acc = {}
for grid, a in db.execute("select grid_name, accuracy from grid_transformation where deprecated=0 and auth_name='EPSG' and grid_name is not null"):
    if a is not None and a < 900:
        acc[grid] = min(a, acc.get(grid, 1e9))
alt = {}
for orig, proj, openl in db.execute("select original_grid_name,proj_grid_name,open_license from grid_alternatives"):
    alt[proj] = (orig, openl)
for proj, (orig, openl) in alt.items():
    if proj not in acc and orig in acc:
        acc[proj] = acc[orig]
root = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
vert = json.load(gzip.open(os.path.join(root, 'src', 'Terra.Geodesy', 'epsg_registry.json.gz')))['vert']
# the country (and territories) that use the height system of a grid: ISO 3166 alpha-2 codes as in the country outlines of Terra.AnyPlace; empty = a world model
COUNTRIES = {'USA': 'US,PR,VI,GU,AS,MP', 'Canada': 'CA', 'Argentina': 'AR', 'Australia': 'AU,CX,CC', 'Austria': 'AT', 'Belgium': 'BE', 'Colombia': 'CO', 'Cyprus': 'CY', 'Czech Republic': 'CZ',
             'Denmark': 'DK,GL,FO', 'Finland': 'FI,AX', 'France': 'FR,GP,MQ,GF,RE,YT,PM,BL,MF,NC,PF,WF', 'Germany': 'DE', 'Hungary': 'HU', 'Iceland': 'IS', 'Japan': 'JP', 'Latvia': 'LV',
             'Mexico': 'MX', 'Netherlands': 'NL,AW,CW,SX', 'New Caledonia': 'NC', 'New Zealand': 'NZ,CK,NU', 'Norway': 'NO', 'Poland': 'PL', 'Portugal': 'PT', 'Slovakia': 'SK', 'Slovenia': 'SI',
             'South Africa': 'ZA', 'Spain': 'ES', 'Sweden': 'SE', 'Switzerland': 'CH,LI', 'United Kingdom': 'GB,IM,JE,GG'}
def countries(name, country, vertical):
    if vertical == '3855' or vertical == '5773':
        return ''
    c = COUNTRIES[country]
    if name in ('uk_os_OSGM15_Malin.tif', 'uk_os_OSGM15_Belfast.tif'):
        c += ',IE'
    return c
out = []
for f in json.load(open(src, encoding='utf-8'))['features']:
    p = f['properties']
    if p.get('type') != 'VERTICAL_OFFSET_GEOGRAPHIC_TO_VERTICAL' or p.get('version_removed'):
        continue
    tgt = (p.get('target_crs_code') or '').replace('EPSG:', '')
    g = f['geometry']
    if g is None:
        rings = []
    elif g['type'] == 'Polygon':
        rings = [g['coordinates'][0]]
    else:
        rings = [poly[0] for poly in g['coordinates']]
    if not rings and p.get('full_bbox'):
        pass
    o = alt.get(p['name'], (None, None))[1]
    out.append({'f': p['name'], 'u': p['url'], 's': p['sha256sum'], 'z': p['file_size'], 'v': tgt, 'vn': p.get('target_crs_name') or (p.get('description') or '').split(' to ', 1)[-1], 'sc': (p.get('source_crs_code') or '').replace('EPSG:', ''),
                'c': p.get('source_country', ''), 'iso': countries(p['name'], p.get('source_country', ''), tgt), 'a': p.get('area_of_use', ''), 'acc': acc.get(p['name']), 'o': (1 if o else 0) if o is not None else -1,
                'r': [[[round(x, 3), round(y, 3)] for x, y in ring] for ring in rings]})
out.sort(key=lambda e: (e['c'], e['v'], e['f']))
def clean(t):
    return str(t).replace('\t', ' ').replace('\n', ' ').replace('\r', ' ')
lines = ['# PROJ-data grids that turn ellipsoidal heights into heights above a vertical datum, from files.geojson of https://github.com/OSGeo/PROJ-data; accuracy and licence flag from PROJ %s proj.db' % pyproj.proj_version_str,
         '# file\turl\tsha256\tbytes\tvertical_crs\tvertical_name\tsource_crs\tcountry\tarea\taccuracy_m\topen(1/0/-1)\trings(lon lat,lon lat;...)\tcountries(ISO2,...)']
for e in out:
    acc_txt = '' if e['acc'] is None or e['acc'] <= 0 else ('%g' % e['acc'])
    rings = ';'.join(','.join('%g %g' % (x, y) for x, y in ring) for ring in e['r'])
    lines.append('\t'.join([e['f'], e['u'], e['s'], str(e['z']), e['v'], clean(e['vn']), e['sc'], clean(e['c']), clean(e['a']), acc_txt, str(e['o']), rings, e['iso']]))
data = ('\n'.join(lines) + '\n').encode('utf-8')
dst = os.path.join(root, 'src', 'Terra.Geodesy', 'geoid_catalog.tsv.gz')
with open(dst, 'wb') as fh:
    fh.write(gzip.compress(data, 9, mtime=0))
print(len(out), 'grids,', len(data), 'bytes text,', os.path.getsize(dst), 'bytes gz;', len({e['v'] for e in out}), 'vertical CRS;', len({e['c'] for e in out}), 'countries')
