#!/usr/bin/env python3
"""Compiles the authored plant source files into the species table that ships with Terra.Plants.

Run from the repository root:   python3 tools/plants/build_species.py

Input : tools/plants/data/*.txt   (genus blocks written by hand, see FORMAT below)
Output: src/Terra.Plants/Terra.Plants.species.psv   (one fully resolved row per species, 24 columns)

The source files are AUTHORED knowledge, not a copy of any dataset. Every value is a class or a range, never a
measurement. The script only expands the genus defaults, validates every field and links rows to Terra.Flora ids.

FORMAT
  # comment
  @Genus[#label]|Family|form|hc|zones|climates|native|water|sun|growth|poll|hab|bloom|fcol|tags|crop|conf
  epithet|English name|Nom francais|key=value;key=value
  keys: f form, h height class, z zones (lo-hi), k climates, n native regions, i invasive regions, w water, s sun,
        g growth, p pollinator, a habitat, b bloom, c flower colour, t tags (+add,-remove or a full list),
        r crop, fl flora id, q confidence
  An epithet may start with "x " for a hybrid, or contain " var. " / " subsp. " for a variety or subspecies.
"""
import glob, os, re, sys, unicodedata

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, 'tools', 'plants', 'data')
OUT = os.path.join(ROOT, 'src', 'Terra.Plants', 'Terra.Plants.species.psv')
FLORA = os.path.join(ROOT, 'src', 'Terra.Flora', 'Terra.Flora.species.psv')

FORMS = 'tree conifer palm shrub climber perennial annual biennial bulb grass fern succulent groundcover bamboo aquatic'.split()
REGIONS = 'EUR MED WAS SAS EAS SEA AFN AFW AFE AFS MAD NAM CAM SAT SAN AUS NZL PAC BOR COS'.split()
GROUPS = {
    'TR': ['Af', 'Am', 'Aw'], 'AR': ['BWh', 'BWk', 'BSh', 'BSk'], 'MD': ['Csa', 'Csb', 'Csc'],
    'ST': ['Cfa', 'Cwa', 'Cwb', 'Cwc'], 'OC': ['Cfb', 'Cfc'],
    'CC': ['Dfa', 'Dfb', 'Dwa', 'Dwb', 'Dsa', 'Dsb'], 'SA': ['Dfc', 'Dfd', 'Dwc', 'Dwd', 'Dsc', 'Dsd'], 'PO': ['ET', 'EF'],
}
KNOWN = ['Af', 'Am', 'Aw', 'BWh', 'BWk', 'BSh', 'BSk', 'Csa', 'Csb', 'Csc', 'Cwa', 'Cwb', 'Cwc', 'Cfa', 'Cfb', 'Cfc',
         'Dsa', 'Dsb', 'Dsc', 'Dsd', 'Dwa', 'Dwb', 'Dwc', 'Dwd', 'Dfa', 'Dfb', 'Dfc', 'Dfd', 'ET', 'EF']
BLOOM = set('sp su au wi yr wet dry'.split())
COLOURS = set('white yellow orange red pink purple blue green brown mixed'.split())
CROPKINDS = set('veg herb fruit nut grain pulse'.split())
KINDMAP = {'veg': 'vegetable', 'herb': 'herb', 'fruit': 'fruit', 'nut': 'nut', 'grain': 'grain', 'pulse': 'pulse'}


PROBLEMS = []


def soft(msg):
    """A data problem: stops the build, or, with LINT=1, is collected so that all can be fixed in one pass."""
    if os.environ.get('LINT'):
        PROBLEMS.append(msg)
    else:
        die(msg)


def die(msg):
    sys.stderr.write('ERROR: ' + msg + '\n')
    sys.exit(1)


def expand_climates(spec, where):
    out = set()
    for t in re.split(r'[+,]', spec):
        t = t.strip()
        if not t:
            continue
        if t in GROUPS:
            out.update(GROUPS[t])
        elif t in KNOWN:
            out.add(t)
        else:
            die('%s: unknown climate token %r' % (where, t))
    if not out:
        die('%s: empty climate list' % where)
    return [z for z in KNOWN if z in out]


def regions(spec, where, allow_dash=True):
    if spec in ('-', ''):
        return '-' if allow_dash else die(where + ': regions needed')
    items = [x.strip() for x in spec.split(',') if x.strip()]
    for r in items:
        if r not in REGIONS:
            die('%s: unknown region %r' % (where, r))
    return ','.join(items)


def zones(spec, where):
    m = re.fullmatch(r'(\d{1,2})-(\d{1,2})', spec)
    if not m:
        die('%s: zones must look like 4-9, got %r' % (where, spec))
    lo, hi = int(m.group(1)), int(m.group(2))
    if not (1 <= lo <= hi <= 13):
        die('%s: zones out of range %r' % (where, spec))
    return lo, hi


def bloom(spec, where):
    if spec in ('-', ''):
        return '-'
    items = [x.strip() for x in spec.split(',')]
    for b in items:
        if b not in BLOOM:
            die('%s: unknown bloom token %r' % (where, b))
    return ','.join(items)


def crop(spec, where):
    if spec in ('-', ''):
        return '-'
    p = spec.split(':')
    if len(p) != 5:
        die('%s: crop needs kind:season:frost:method:days, got %r' % (where, spec))
    kind, season, frost, method, days = p
    if kind not in CROPKINDS:
        die('%s: crop kind %r' % (where, kind))
    if season not in ('any', 'cool', 'warm'):
        die('%s: crop season %r' % (where, season))
    if frost not in ('tender', 'half', 'hardy'):
        die('%s: crop frost %r' % (where, frost))
    if method not in ('direct', 'transplant', 'either', 'plant'):
        die('%s: crop method %r' % (where, method))
    if days not in ('0', '1', '2', '3', '4'):
        die('%s: crop days class %r' % (where, days))
    return '%s:%s:%s:%s:%s' % (KINDMAP[kind], season, frost, method, days)


def consistent(klist, zlo, zhi, form):
    """True when the climate classes and the hardiness range do not contradict each other."""
    if form in ('annual', 'biennial'):
        return True
    if zlo >= 8 and any(z[0] in 'DE' for z in klist):
        return False
    if zlo >= 6 and any(z[0] == 'E' or z in ('Dfc', 'Dfd', 'Dwc', 'Dwd', 'Dsc', 'Dsd') for z in klist):
        return False
    return True


def consistent_climates(klist, zlo, zhi, form):
    """Drops the classes a plant cannot grow in because of its cold limit, so the two fields agree. Never leaves the list empty."""
    if form in ('annual', 'biennial'):
        return klist
    out = list(klist)
    if zlo >= 8:
        out = [z for z in out if z[0] not in 'DE']
    elif zlo >= 6:
        out = [z for z in out if not (z[0] == 'E' or z in ('Dfc', 'Dfd', 'Dwc', 'Dwd', 'Dsc', 'Dsd'))]
    if zhi <= 6:
        out = [z for z in out if z[0] != 'A']
    return out if out else list(klist)


def slug(latin):
    s = latin.replace('\u00d7', ' x ').lower()
    s = unicodedata.normalize('NFKD', s)
    s = ''.join(c for c in s if not unicodedata.combining(c))
    s = re.sub(r'[^a-z0-9]+', '-', s).strip('-')
    return s


def norm_latin(s):
    s = s.replace('\u00d7', ' x ')
    s = re.sub(r"'[^']*'", '', s)
    s = re.sub(r'\s+', ' ', s).strip().lower()
    return s


def load_flora():
    m = {}
    for line in open(FLORA, encoding='utf-8'):
        if line.startswith('#') or not line.strip():
            continue
        c = line.rstrip('\n').split('|')
        if "'" in c[1]:
            continue  # a cultivar of Flora must be linked by hand with fl=
        m.setdefault(norm_latin(c[1]), []).append(c[0])
    return m


def apply_tags(base, spec):
    spec = spec.strip()
    if not spec:
        return base
    if spec[0] in '+-':
        tags = list(base)
        for t in spec.split(','):
            t = t.strip()
            if not t:
                continue
            if t[0] == '-':
                tags = [x for x in tags if x != t[1:]]
            else:
                t = t.lstrip('+')
                if t not in tags:
                    tags.append(t)
        return tags
    return [t.strip() for t in spec.split(',') if t.strip()]


def main():
    flora = load_flora()
    rows = {}
    order = []
    files = sorted(glob.glob(os.path.join(SRC, '*.txt')))
    if not files:
        die('no source files in ' + SRC)
    g = None
    for path in files:
        for no, raw in enumerate(open(path, encoding='utf-8'), 1):
            line = raw.rstrip('\n').rstrip('\r')
            where = '%s:%d' % (os.path.basename(path), no)
            if not line.strip() or line.lstrip().startswith('#'):
                continue
            if line.startswith('@'):
                p = line[1:].split('|')
                if len(p) != 17:
                    die('%s: genus header needs 17 fields, has %d' % (where, len(p)))
                name = p[0].split('#')[0].strip()
                form = p[2].strip()
                if form not in FORMS:
                    die('%s: unknown form %r' % (where, form))
                hc = int(p[3])
                if not 1 <= hc <= 8:
                    die('%s: height class' % where)
                zlo, zhi = zones(p[4].strip(), where)
                g = {
                    'genus': name, 'family': p[1].strip(), 'form': form, 'hc': hc, 'zlo': zlo, 'zhi': zhi,
                    'k': ','.join(expand_climates(p[5].strip(), where)),
                    'n': regions(p[6].strip(), where),
                    'w': p[7].strip(), 's': p[8].strip(), 'g': p[9].strip(),
                    'p': int(p[10]), 'a': int(p[11]), 'b': bloom(p[12].strip(), where),
                    'c': p[13].strip(), 't': [t.strip() for t in p[14].split(',') if t.strip() and t.strip() != '-'],
                    'r': crop(p[15].strip(), where), 'q': p[16].strip(),
                }
                for key, allowed in (('w', 'DMW'), ('g', 'SMF')):
                    if g[key] not in list(allowed):
                        die('%s: bad %s %r' % (where, key, g[key]))
                if not re.fullmatch(r'[FPS]{1,3}', g['s']):
                    die('%s: bad sun %r' % (where, g['s']))
                if not (0 <= g['p'] <= 3 and 0 <= g['a'] <= 3):
                    die('%s: pollinator/habitat range' % where)
                if g['c'] != '-' and g['c'] not in COLOURS:
                    die('%s: colour %r' % (where, g['c']))
                if g['q'] not in ('H', 'M', 'L'):
                    die('%s: confidence' % where)
                continue
            if g is None:
                die('%s: species before any genus header' % where)
            p = line.split('|')
            if len(p) < 2 or len(p) > 4:
                die('%s: species line needs epithet|English[|French[|overrides]]' % where)
            epithet = p[0].strip()
            en = p[1].strip()
            fr = p[2].strip() if len(p) > 2 else ''
            ov = {}
            if len(p) > 3 and p[3].strip():
                for kv in p[3].split(';'):
                    kv = kv.strip()
                    if not kv:
                        continue
                    if '=' not in kv:
                        die('%s: override %r' % (where, kv))
                    k, v = kv.split('=', 1)
                    ov[k.strip()] = v.strip()
            if not epithet or not en:
                die('%s: epithet and English name are required' % where)
            for field in (epithet, en, fr):
                if '|' in field:
                    die('%s: bad character' % where)
            if epithet.startswith('x '):
                latin = '%s \u00d7 %s' % (g['genus'], epithet[2:].strip())
            else:
                latin = '%s %s' % (g['genus'], epithet)
            sid = slug(latin)
            if sid in rows:
                die('%s: duplicate species %s' % (where, latin))
            form = ov.get('f', g['form'])
            if form not in FORMS:
                die('%s: unknown form %r' % (where, form))
            hc = int(ov.get('h', g['hc']))
            if not 1 <= hc <= 8:
                die('%s: height class' % where)
            zlo, zhi = zones(ov['z'], where) if 'z' in ov else (g['zlo'], g['zhi'])
            if form == 'annual' and 'z' not in ov:
                zlo, zhi = 1, 13  # an annual is grown as an annual in any hardiness zone
            k_list = expand_climates(ov['k'], where) if 'k' in ov else g['k'].split(',')
            if 'k' not in ov:
                k_list = consistent_climates(k_list, zlo, zhi, form)
            elif not consistent(k_list, zlo, zhi, form):
                soft('%s: climate list contradicts the hardiness zones %d-%d' % (where, zlo, zhi))
            k = ','.join(k_list)
            n = regions(ov['n'], where) if 'n' in ov else g['n']
            inv = regions(ov.get('i', '-'), where)
            if inv != '-' and set(n.split(',')) & set(inv.split(',')):
                soft('%s: a plant cannot be native and invasive in the same region (%s)' % (where, latin))
            w = ov.get('w', g['w'])
            s = ov.get('s', g['s'])
            gr = ov.get('g', g['g'])
            poll = int(ov.get('p', g['p']))
            hab = int(ov.get('a', g['a']))
            bl = bloom(ov['b'], where) if 'b' in ov else g['b']
            col = ov.get('c', g['c'])
            tags = apply_tags(g['t'], ov['t']) if 't' in ov else list(g['t'])
            cr = crop(ov['r'], where) if 'r' in ov else g['r']
            q = ov['q'] if 'q' in ov else ('M' if g['q'] == 'H' else g['q'])
            if w not in ('D', 'M', 'W') or gr not in ('S', 'M', 'F') or not re.fullmatch(r'[FPS]{1,3}', s):
                die('%s: bad w/g/s override' % where)
            if col != '-' and col not in COLOURS:
                die('%s: colour %r' % (where, col))
            if q not in ('H', 'M', 'L') or not (0 <= poll <= 3 and 0 <= hab <= 3):
                die('%s: bad q/p/a' % where)
            fl = ov.get('fl', '-')
            rows[sid] = [sid, latin, g['genus'], g['family'], en, fr, form, str(hc), str(zlo), str(zhi), k, n, inv, w, s, gr,
                         str(poll), str(hab), bl, col, ','.join(tags) if tags else '-', cr, fl, q]
            order.append(sid)
    # confidence H only for the Terra.Flora trees, crops of a reliable genus and the well known list
    wk = set()
    for line in open(os.path.join(SRC, 'well_known.lst'), encoding='utf-8'):
        line = line.strip()
        if line and not line.startswith('#'):
            wk.add(slug(line))
    missing_wk = [x for x in wk if x not in rows]
    if missing_wk:
        die('well_known.lst names not in the table: ' + ', '.join(sorted(missing_wk)))
    for sid in order:
        r = rows[sid]
        if r[23] == 'M' and sid in wk:
            r[23] = 'H'
    # link Flora tree ids by Latin name
    used = {}
    for sid in order:
        r = rows[sid]
        if r[22] != '-':
            continue
        hits = flora.get(norm_latin(r[1]), [])
        if len(hits) == 1:
            r[22] = hits[0]
            used[hits[0]] = sid
        elif len(hits) > 1:
            die('ambiguous Flora match for ' + r[1])
    for sid in order:
        r = rows[sid]
        if r[22] != '-':
            used[r[22]] = sid
            r[23] = 'H'
    all_flora = [c.split('|')[0] for c in open(FLORA, encoding='utf-8').read().split('\n') if c and not c.startswith('#')]
    missing = [f for f in all_flora if f not in used and f != 'id']
    if missing:
        die('Terra.Flora species without a plant row: ' + ', '.join(missing))
    out = ['# Terra.Plants species table. AUTHORED for Terrain Builder from general botanical and horticultural knowledge; no dataset was copied.',
           '# Every value is a class or a range, never a measurement. The confidence column (H, M, L) says how far the traits of a row can be trusted.',
           '# A horticulturist should check this table before it is relied on. Compiled by tools/plants/build_species.py from tools/plants/data/*.txt.',
           '# id|latin|genus|family|en|fr|form|heightClass|zoneMin|zoneMax|koppen|native|invasive|water|sun|growth|pollinator|habitat|bloom|flowerColour|tags|crop|floraId|confidence']
    for sid in sorted(rows):
        out.append('|'.join(rows[sid]))
    with open(OUT, 'w', encoding='utf-8', newline='\n') as f:
        f.write('\n'.join(out) + '\n')
    forms = {}
    for r in rows.values():
        forms[r[6]] = forms.get(r[6], 0) + 1
    if PROBLEMS:
        print('\n'.join(PROBLEMS))
        sys.exit(1)
    print('species: %d, genera: %d' % (len(rows), len(set(r[2] for r in rows.values()))))
    print('forms: ' + ', '.join('%s %d' % kv for kv in sorted(forms.items())))
    print('flora links: %d' % len(used))


if __name__ == '__main__':
    main()
