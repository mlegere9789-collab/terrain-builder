#!/usr/bin/env python3
"""
Classifies the differences of the differential suite and writes the category column of IntentionalDiffs.txt.

    TERRA_DIFF_DUMP=<dir> TERRA_WRITE_ALLOWLIST=1 dotnet test tests/Terra.Tests.Differential     # appends unclassified lines, dumps every difference
    python3 tests/Terra.Tests.Differential/tools/classify_diffs.py <dir> tests/Terra.Tests.Differential/IntentionalDiffs.txt

Every difference of the dump (one orig/new pair of files per difference, index.txt lists the allow-list key of each) is given a category by the
rules below. The rules were written after READING the differences (see IntentionalDiffs.md); the script is not a way to silence a difference:

  * a difference that no rule explains stops the script (exit 1) and is left 'unclassified', which the suite does not accept;
  * the rules of the "job dump" family also CHECK the content: such a difference may only ADD fields (new modules) and remove the old
    country defaults (EPSG:2154, EPSG:5720, the IGN credit, the 10 pulses/m2); any other removed token stops the script.

Categories (reason, fix round and finding in IntentionalDiffs.md):
  credit-not-defaulted  crs-not-defaulted  neutral-wording  audit-policy  datum-shifts  positions  modules-settings  modules-text  ux-text
  version-stamp  localisation  geojson-rfc7946  robustness  additions  portable-paths  height-conversion  base-label
combined with '+' when one difference has several causes.

    --prune   drops the lines of the list that the (complete) dump no longer contains: a difference whose content changed has a new fingerprint, its old line is stale.
              Only use it with the dump of a full run: a partial run would drop every line it did not reach.
"""
import collections, difflib, os, re, sys, zlib

args = [a for a in sys.argv[1:] if not a.startswith('--')]
PRUNE = '--prune' in sys.argv
dump, listfile = args[0], args[1]
sep = re.compile(r'[;,()\[\]{}=\n]')


def toks(s):
    return [t for t in sep.split(s) if t != '']


def sides(a, b):
    ca, cb = collections.Counter(toks(a)), collections.Counter(toks(b))
    return [k for k in ca if ca[k] > cb[k]], [k for k in cb if cb[k] > ca[k]]


JOB_MARK = re.compile(r'TERRAIN_LLM_API_KEY|Terrain Builder::Figures|Terra\.Core\.(?:Sun|City|Figure|Material|Env|Render|Intent|Place)Options')
OLD_DEFAULTS = {'"EPSG:2154"', '"EPSG:5720"', '"IGN - Programme LiDAR HD"', 'd:4024000000000000', '"Licence Ouverte / Etalab 2.0"'}
# fix round S (QC10-13): the three names of HeightMode carried the name of one country's height system (Ign69AsSupplied, EllipsoidalToIgn69, Ign69ToEllipsoidal); they are AsSupplied, EllipsoidalToGeoid and GeoidToEllipsoidal now.
# A removed old name is explained only when its neutral name is on the new side of the same difference (the job still reads the old names: HeightModeNames.LegacyNames).
HEIGHT_RENAME = {'Ign69AsSupplied': 'AsSupplied', 'EllipsoidalToIgn69': 'EllipsoidalToGeoid', 'Ign69ToEllipsoidal': 'GeoidToEllipsoidal'}
HEIGHT_OLD = re.compile(r'^(?:HeightMode\.)?"?(Ign69AsSupplied|EllipsoidalToIgn69|Ign69ToEllipsoidal)"?$')


def renamed_height_mode(r, add):
    m = HEIGHT_OLD.match(r)
    return bool(m) and any(HEIGHT_RENAME[m.group(1)] in a for a in add)


IGN_CREDIT = re.compile(r'IGN - Programme LiDAR HD|Licence Ouverte')

# (scope regex, Type or Type::member regex, category); the first rule that matches wins. 'JOB' = the job-dump family (checked, see above).
FUZZ = [
    # fix K (QC-6): the label of a base names the coordinate system (no more 'L93'), the height conversions say which system they convert and E342 names the cause
    (r'Terra\.Surface', r'BaseLabels', 'base-label'),
    (r'Terra\.Geodesy', r'HeightHandling', 'height-conversion'),
    (r'Terra\.Core', r'ChoiceLabels::AllKeys|GeodesyMessages::E342', 'height-conversion'),
    (r'Terra\.IO', r'AoiImport', 'crs-not-defaulted'),
    (r'Terra\.Pipeline', r'RhinoExportReport::ProvenanceJson', 'PROVJSON'),
    (r'Terra\.Geodesy', r'LocationParser|LocationFix|GeoPlace|ModelCrs::EarthAnchor', 'positions'),
    (r'Terra\.Geodesy', r'Projection::Create', 'additions'),
    (r'Terra\.Geodesy', r'.', 'datum-shifts'),
    (r'Terra\.Surface', r'DiagonalRuleTable', 'neutral-wording'),
    (r'Terra\.Surface', r'PointTinModel', 'ux-text'),
    (r'Terra\.Surface', r'GroundCoverage|UnderBuildingResult', 'crs-not-defaulted'),
    (r'Terra\.Style', r'AtlasBuilder|AtlasRequest|AtlasResult|OrthoSampler|PhotoBake|PhotoTexture|StyleBake|TextureSet', 'crs-not-defaulted'),
    (r'Terra\.Style', r'LayerScheme|LayerTree|StyleMessages|CameraModel|FeatherMap', 'neutral-wording'),
    (r'Terra\.Style', r'SectionExport', 'credit-not-defaulted'),
    (r'Terra\.Style', r'StylePreset', 'JOB'),
    (r'Terra\.IO', r'GeoImage|ImageLoadOptions|ImageLoader|XyzOptions|XyzGridSource', 'crs-not-defaulted'),
    (r'Terra\.IO', r'GisExport::(?:ToGeoJson|WriteGeoJson)', 'geojson-rfc7946'),
    (r'Terra\.IO', r'GisExport', 'credit-not-defaulted'),
    (r'Terra\.IO', r'RasterOpener::(?:Open|OpenCore)$', 'additions'),
    (r'Terra\.IO', r'IgnServiceOptions|IgnTileIndexClient', 'version-stamp'),
    (r'Terra\.IO', r'Sidecar', 'robustness'),
    (r'Terra\.IO', r'PointCloudSet', 'additions'),
    (r'Terra\.IO', r'LasCrs', 'robustness'),
    (r'Terra\.Pipeline', r'ContourExport', 'geojson-rfc7946'),
    (r'Terra\.Core', r'TutorialData', 'additions'),
    (r'Terra\.IO', r'FootprintReader|GcpFit|GeoRefSources|HomographyMap|TextPointCloud|WorldFile', 'neutral-wording'),
    (r'Terra\.IO', r'RasterOpener', 'ux-text'),
    (r'Terra\.Verify', r'ContractMeta|ContractReportWriter|ReportWriter|VerifyContext|PointVerifier', 'credit-not-defaulted+neutral-wording'),
    (r'Terra\.Audit', r'DataFileFacts', 'robustness'),
    (r'Terra\.Audit', r'AuditOptions|PointCloudAudit|FileStatusAudit|TileLoader', 'audit-policy'),
    (r'Terra\.Audit', r'AuditReport|AuditSheet', 'credit-not-defaulted'),
    (r'Terra\.Core', r'^Par::', 'harness'),
    (r'Terra\.Core', r'Credit::|VerifyOptions', 'credit-not-defaulted'),
    (r'Terra\.Core', r'JobSource', 'crs-not-defaulted'),
    (r'Terra\.Core', r'DatumNotes|FirstRun|GeodesyMessages|InputMessages|MapText|Messages::E201|PointMessages|PolicyMessages::E207|ShellMessages|SettingsSearch', 'neutral-wording'),
    (r'Terra\.Core', r'PolicyMessages::W380', 'audit-policy'),
    (r'Terra\.Core', r'Localization|Manual|ReleaseNotes|SettingsCatalog|PanelActions|MessageLocalization|WizardModel|WizardUi::(?!DefaultsAreBuildable)|JobOptions::(?:Build|Describe|get_Groups|get_All)|SettingsPreset::(?!ApplyTo)', 'modules-text'),
    (r'Terra\.Pipeline', r'RebuildCompareReport|RoundTripTable|DerivedOutput|RhinoExportReport::ToHtml', 'credit-not-defaulted'),
    (r'Terra\.Pipeline', r'UnderBuildingStage::(?:Ring|ToGeoJson|WriteGeoJson)', 'geojson-rfc7946'),
    (r'Terra\.Pipeline', r'TerraApi::get_Version', 'version-stamp'),
    (r'Terra\.Pipeline', r'UnderBuildingStage|AreaResult|DerivedProducts|DerivedStage|ModelPart|PipelineRunner::ExtraNotesFor|PointCloudStage|ReimportModel|Reproducibility::MakeHashFile|ContractReports', 'crs-not-defaulted'),
    (r'Terra\.Pipeline', r'TerraApi::(?:ListSettings|DescribeSettings)', 'modules-text'),
    (r'Terra\.Pipeline', r'ExportService::ShouldReverify', 'credit-not-defaulted'),
    (r'.*', r'.', 'JOB'),
]

E2E = [
    (r'job JSON', 'modules-settings+crs-not-defaulted+credit-not-defaulted'),
    (r'\.terrahash\.json$', 'modules-settings'),
    (r'\.provenance\.json$', 'modules-settings+crs-not-defaulted+credit-not-defaulted+neutral-wording'),
    (r'contract\.html$', 'modules-settings+credit-not-defaulted+crs-not-defaulted+neutral-wording'),
    (r'(?:report|contract)\.(?:html|pdf)$', 'credit-not-defaulted+crs-not-defaulted+neutral-wording'),
    (r'roundtrip\.(?:json|html|pdf)$', 'credit-not-defaulted'),
    (r'DIFFERENT out/.*\.geojson$', 'geojson-rfc7946'),
    (r'DIFFERENT out/.*\.(?:obj|ply|stp|step|igs|fbx|dxf|tif|3mf|dbf)$', 'credit-not-defaulted'),
    # the invented tiles that `terra golden` writes (the E2E golden scenarios build from them): 1.0.0 wrote them in EPSG:2154, now the neutral EPSG:32631 (no country default). Read on all 14 tiles of a 500-node set:
    # the files have the same length and differ in exactly two bytes (offset 297-298, the ProjectedCSTypeGeoKey value 0x086A = 2154 -> 0x7F77 = 32631); the guard below accepts only a binary of equal length
    (r'DIFFERENT g/LHD_FXX_\d{4}_\d{4}_MNT_O_0M50_LAMB93_IGN69$', 'crs-not-defaulted'),
]
E2E_BY_SCOPE = [
    (r'manual-en', 'stdout', 'modules-text+neutral-wording+ux-text'),
    (r'options', 'stdout', 'modules-text+credit-not-defaulted'),
    (r'audit-tutorial|build-.*|sensitivity', 'stdout', 'neutral-wording'),
    (r'golden-audit|export-all-formats', 'stdout', 'credit-not-defaulted'),
    (r'height|datumnotes', 'stdout', 'neutral-wording'),
    (r'crs-transform', 'stderr', 'datum-shifts'),
]
GEO = [(r'.*', 'datum-shifts')]


def job_tags(item, orig, new):
    rem, add = sides(orig, new)
    mod = bool(JOB_MARK.search(' '.join(add)))
    # counts of members and hashes of the job JSON move with the new groups: allowed only when the groups are there
    ver = any('1.0.1' in a for a in add) and any(re.search(r'(?<![0-9.])1\.0\.0(?![0-9.])', r) for r in rem)
    isver = lambda r: ver and re.search(r'(?<![0-9.])1\.0\.0(?![0-9.])', r) is not None and len(r) < 40
    bad = [r for r in rem if r not in OLD_DEFAULTS and not renamed_height_mode(r, add) and not IGN_CREDIT.search(r) and not isver(r) and not (mod and (re.fullmatch(r'\d+', r) or re.fullmatch(r'"[0-9a-f]{64}"', r)))]
    if bad:
        sys.stderr.write('job-dump difference removes more than the old defaults: %s %s\n' % (item[:80], bad[:3]))
        return None
    tags = []
    if mod: tags.append('modules-settings')
    if any(r in ('"EPSG:2154"', '"EPSG:5720"') for r in rem): tags.append('crs-not-defaulted')
    if any(IGN_CREDIT.search(r) for r in rem): tags.append('credit-not-defaulted')
    if 'd:4024000000000000' in rem: tags.append('audit-policy')
    if any(renamed_height_mode(r, add) for r in rem): tags.append('height-conversion')
    if ver: tags.append('version-stamp')
    if not tags:
        sys.stderr.write('job-dump difference with no recognised cause: %s\n' % item[:80])
        return None
    return '+'.join(tags)


# ---- E2E content guards -------------------------------------------------------------------------------------------------------------------------------------------
# The file-name rules above say WHICH causes a report/provenance file may have; these guards check the CONTENT: no number may be removed or changed except what the intended
# changes explain (product version 1.0.0, the old IGN/Lambert-93/IGN69 defaults and their statements, the size of a file that carries the credit text), and no geometry hash,
# face count or volume may move. A number that is only present on the original side is a regression until proven otherwise.
NUM = re.compile(r'(?<![0-9A-Za-z_.])\d+(?:\.\d+)*(?![0-9A-Za-z_])')
# numbers that may disappear: the version, EPSG:2154 / 5720 (+ the 69 of IGN69), the Etalab licence number, the IGN accuracy limits 0.5 / 0.50 / 0.10 m of the AC-9 statement
NUM_OK = {'1.0.0', '2154', '5720', '69', '2.0', '0.5', '0.50', '0.10', '0'}
HEXHASH = re.compile(r'\b[0-9a-f]{64}\b')


def numbers(lines):
    c = collections.Counter()
    for l in lines:
        l = HEXHASH.sub('H', l)
        l = re.sub(r'&#\d+;', "'", l)  # an HTML entity (&#39;) is not a number
        l = re.sub(r'limits of 50 cm horizontal and 10 cm vertical', 'limits of IGN', l)  # the IGN statement of AC-9 (quoted only for IGN credits)
        c.update(NUM.findall(l))
    return c


def changed_lines(a, b):
    ra, rb = [], []
    for l in difflib.unified_diff(a, b, lineterm='', n=0):
        if l.startswith(('---', '+++', '@@')):
            continue
        (ra if l[0] == '-' else rb).append(l[1:])
    return ra, rb


def number_guard(item, ra, rb, ign_statements=0):
    """removed-only numbers must be in NUM_OK, plus the 50 and the 10 of "IGN specifies absolute accuracy limits of 50 cm horizontal and 10 cm vertical" once per statement that went away"""
    left = numbers(ra) - numbers(rb)
    bad = [k for k in left if k not in NUM_OK and not (k in ('50', '10') and left[k] <= ign_statements)]
    if bad:
        sys.stderr.write('e2e difference removes numbers that no intended change explains: %s %s\n' % (item[:90], bad[:6]))
        return False
    return True


BYTES = re.compile(r'"Bytes": (\d+)')
NOTES = re.compile(r'"(?:datum_notes_(?:en|fr)|Note)": "(?:[^"\\]|\\.)*"')
PATHLINE = re.compile(r'^\s*"(?:Path|path|Origin)": "(?:<DIR>|<ROOT>)[^"]*",?$')


def e2e_text_guard(scope, item, orig, new):
    """returns the extra category tags, or None when the content is not explained"""
    extra = []
    ol, nl = orig.split('\n'), new.split('\n')
    ra, rb = changed_lines(ol, nl)
    if item.endswith('.provenance.json') or item.endswith('.terrahash.json'):
        if any(PATHLINE.match(l) for l in ra):
            extra.append('portable-paths')
        # the portable paths: what remains of a path must be its last segment
        ra = [l for l in ra if not PATHLINE.match(l)]
        rb = [l for l in rb if not re.match(r'^\s*"(?:Path|path|Origin)": "[^"/<>]*",?$', l)]
        # the sizes of the files that carry the credit text change by the length of that text and nothing else
        ba = [int(m.group(1)) for l in ra for m in [BYTES.search(l)] if m]
        bb = [int(m.group(1)) for l in rb for m in [BYTES.search(l)] if m]
        if len(ba) != len(bb) or any(abs(x - y) > 400 for x, y in zip(ba, bb)):
            sys.stderr.write('e2e: Bytes changed by more than the credit text: %s %s %s\n' % (item[:80], ba[:3], bb[:3]))
            return None
        ra = [BYTES.sub('"Bytes": B', l) for l in ra]
        rb = [BYTES.sub('"Bytes": B', l) for l in rb]
        # IGES: the number of 72-character description cards follows the wrapped credit text (S record count)
        ra = [re.sub(r'S\d+ G', 'S# G', l) for l in ra]
        rb = [re.sub(r'S\d+ G', 'S# G', l) for l in rb]
        # the datum notes are prose (IGN wording removed for data that name no such system); their numbers are not checked as results
        ra = [NOTES.sub('"-": "-"', l) for l in ra]
        rb = [NOTES.sub('"-": "-"', l) for l in rb]
        # a geometry hash, face count, volume or Euler number must not be on a removed line
        for l in ra:
            if re.search(r'GeometryHash|Faces|Volume|Euler|VertexCount|FaceCount|Triangles', l):
                sys.stderr.write('e2e: a geometry figure is on a removed line: %s %s\n' % (item[:80], l.strip()[:80]))
                return None
    elif item.endswith('contract.html'):
        pass
    elif item == 'stdout' and scope == 'golden-audit':
        # the layout and IGN-origin lines, and the CRS line of the audit: `terra golden` now writes its invented tiles in the neutral EPSG:32631 instead of EPSG:2154 (see the E2E rule for the tiles),
        # so the audit's one line "EPSG:2154 on all 14 tiles" (PASS) becomes one INFO line per tile that names EPSG:32631 and says the CRS library knows it
        allowed = re.compile(r'^A-\d+\s+INFO\s+(?:Layout:|Licence and attribution: IGN origin)|^A-02\s+PASS\s+Embedded CRS present and recognized: EPSG:2154 on all \d+ tiles; basis: ProjectedCSTypeGeoKey$')
        added_ok = re.compile(r'^A-\d+\s+INFO\s+(?:Layout:|Licence and attribution: IGN origin)|^A-02\s+INFO\s+CRS: \S+: EPSG:32631 \(WGS 84 / UTM zone 31N\): known to the CRS library; basis: ProjectedCSTypeGeoKey$')
        if not all(allowed.match(l) for l in ra) or not all(added_ok.match(l) for l in rb):
            sys.stderr.write('e2e: audit lines changed beyond the layout, IGN-origin and CRS lines: %s\n' % item[:80])
            return None
        if any(l.startswith('A-02') for l in ra):
            extra.append('crs-not-defaulted')
        return extra
    else:
        return extra
    if not number_guard(item, ra, rb):
        return None
    return extra


def pdf_strings(text):
    """the strings shown by the PDF: the harness has already inflated the content streams (<<inflated>>), so the text operators are plain"""
    return [m.group(1) for m in re.finditer(r'\((.*)\) Tj', text)]


def e2e_pdf_guard(item, orig, new):
    """the text of the PDF (every shown string) is compared as a multiset: the strings only on the original side may carry no number but the intended ones"""
    o, n = collections.Counter(pdf_strings(orig)), collections.Counter(pdf_strings(new))
    if not o or not n:
        sys.stderr.write('e2e: no text found in the PDF: %s\n' % item[:90])
        return False
    ra = [k for k in o for _ in range(o[k] - n[k]) if o[k] > n[k]]
    rb = [k for k in n for _ in range(n[k] - o[k]) if n[k] > o[k]]
    stmt = orig.count('IGN specifies absolute accuracy limits') - new.count('IGN specifies absolute accuracy limits')
    return number_guard(item, ra, rb, max(stmt, 0))


def category(kind, scope, item, orig, new):
    if kind == 'geo-sweep':
        return 'datum-shifts'
    if kind == 'e2e':
        cat = None
        for sc, it, c in E2E_BY_SCOPE:
            if re.fullmatch(sc, scope) and item == it:
                cat = c
                break
        if cat is None:
            for rx, c in E2E:
                if re.search(rx, item):
                    cat = c
                    break
        if cat is None:
            return None
        if item.startswith('DIFFERENT g/'):
            mo, mn = re.match(r'binary (\d+) bytes', orig), re.match(r'binary (\d+) bytes', new)
            if not (mo and mn and mo.group(1) == mn.group(1)):
                sys.stderr.write('a golden tile differs in more than its content: %s\n' % item)
                return None
        elif item.endswith('.pdf') and re.search(r'(?:report|contract)\.pdf$', item):
            if not e2e_pdf_guard(item, orig, new):
                return None
        elif re.search(r'\.provenance\.json$|\.terrahash\.json$|contract\.html$', item) or (item == 'stdout' and scope == 'golden-audit'):
            extra = e2e_text_guard(scope, item, orig, new)
            if extra is None:
                return None
            if extra:
                cat += '+' + '+'.join(extra)
        # fix round G: the product version 1.0.0 -> 1.0.1 in job, hashes, reports and file headers; the HTML pages carry a lang attribute
        if re.search(r'1\.0\.0', orig) and re.search(r'1\.0\.1', new) and orig.count('1.0.0') > new.count('1.0.0'):
            cat += '+version-stamp'
        if '<html>' in orig and '<html lang=' in new:
            cat += '+localisation'
        return cat
    m = re.match(r'(DIFF|MISSING METHOD|MISSING TYPE|HANG-MISMATCH) (?:(\S+?)::)?(\S+)', item)
    kindword = m.group(1)
    full = m.group(2) or m.group(3)
    ty = full.split('.')[-1]
    mem = (m.group(3).split('(')[0]) if m.group(2) else ''
    name = ty + '::' + mem
    if kindword == 'HANG-MISMATCH':
        return None
    for sc, rx, cat in FUZZ:
        if re.fullmatch(sc, scope) and re.search(rx, name):
            if kindword.startswith('MISSING'):
                # a member that is gone (a setter that became a computed property, an optional parameter): the cause is that of its family
                return 'api-signature' if cat in ('modules-text', 'JOB') else cat.replace('+neutral-wording', '')
            if cat == 'JOB':
                return job_tags(item, orig, new)
            if cat == 'PROVJSON':
                # the datum notes are text of their own (own-grid height descriptions, no IGN wording for data that are not French); everything else is checked as a job dump
                strip = lambda t: re.sub(r'"datum_notes_(?:en|fr)": "(?:[^"\\]|\\.)*"', '"datum_notes": "-"', t)
                rem, add = sides(orig, new)
                if not any('Datum notes' in r or 'Heights in this model' in r for r in rem):
                    sys.stderr.write('provenance JSON: no datum-note change where one was expected: %s\n' % item[:80])
                    return None
                tags = job_tags(item, strip(orig), strip(new))
                return None if tags is None else tags + '+neutral-wording'
            if cat == 'height-conversion':
                rem, add = sides(orig, new)
                if kindword.startswith('MISSING'):
                    return cat
                if not (any(re.search(r'h\.asis|heights as supplied', a) for a in add) and not any(re.search(r'EPSG:\d+', r) for r in add)):
                    sys.stderr.write('height-conversion difference without the new labels/text: %s\n' % item[:80])
                    return None
                return cat
            if cat == 'crs-not-defaulted' and name.startswith('AoiImport'):
                rem, add = sides(orig, new)
                if not (any('Check the file' in r for r in rem) and any('EPSG' in a for a in add)):
                    sys.stderr.write('AoiImport difference other than the E201 hint: %s\n' % item[:80])
                    return None
                return cat
            if cat == 'harness':
                return None
            if cat == 'crs-not-defaulted':
                rem, add = sides(orig, new)
                # the old default must be what went away (the zip of TextureSet.Encode holds it inside meta.json, so only its bytes change)
                if not (any(re.search(r'EPSG:2154|EPSG:5720', r) for r in rem) or 'TextureSet' in name):
                    sys.stderr.write('crs-default difference without the old default: %s\n' % item[:80])
                    return None
                if name.startswith('UnderBuildingStage::ToGeoJson'):
                    return 'crs-not-defaulted+credit-not-defaulted'
                if name.startswith('XyzGridSource'):
                    return 'crs-not-defaulted+ux-text'
            return cat
    return None


idx = {}
for line in open(os.path.join(dump, 'index.txt'), encoding='utf-8'):
    p = line.rstrip('\n').split('|')
    key = '|'.join(p[:4])
    idx[key] = p[4]

out, bad, n, pruned = [], [], 0, 0
for line in open(listfile, encoding='utf-8'):
    if line.startswith('#') or not line.strip():
        out.append(line.rstrip('\n'))
        continue
    p = line.rstrip('\n').split('|')
    key = '|'.join(p[:4])
    if key not in idx:
        if PRUNE:
            pruned += 1
            continue
        out.append(line.rstrip('\n'))
        continue
    kind, scope, item = p[0], p[1], p[2]
    fid = idx[key]
    orig = open(os.path.join(dump, '%s-%s.orig.txt' % (kind, fid)), encoding='utf-8', errors='replace').read()
    new = open(os.path.join(dump, '%s-%s.new.txt' % (kind, fid)), encoding='utf-8', errors='replace').read()
    cat = category(kind, scope, item, orig, new)
    if cat is None:
        bad.append(key)
        cat = 'unclassified'
    n += 1
    out.append(key + '|' + cat)
# the lines come from parallel tests in any order: the file is kept sorted (comments first) so that it is the same bytes on every run
head = [l for l in out if l.startswith('#')]
body = sorted(set(l for l in out if l and not l.startswith('#')))
out = head + body
open(listfile, 'w', encoding='utf-8', newline='\n').write('\n'.join(out) + '\n')
c = collections.Counter(l.split('|')[-1] for l in out if l and not l.startswith('#'))
print('classified %d lines' % n)
if PRUNE:
    print('pruned %d stale lines (their difference no longer exists with that content)' % pruned)
for k, v in sorted(c.items()):
    print('%5d  %s' % (v, k))
if bad:
    print('UNCLASSIFIED: %d' % len(bad))
    for b in bad[:20]:
        print('  ', b[:160])
    sys.exit(1)
