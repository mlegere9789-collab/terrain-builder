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
  version-stamp  localisation  geojson-rfc7946  robustness  additions
combined with '+' when one difference has several causes.
"""
import collections, os, re, sys

dump, listfile = sys.argv[1], sys.argv[2]
sep = re.compile(r'[;,()\[\]{}=\n]')


def toks(s):
    return [t for t in sep.split(s) if t != '']


def sides(a, b):
    ca, cb = collections.Counter(toks(a)), collections.Counter(toks(b))
    return [k for k in ca if ca[k] > cb[k]], [k for k in cb if cb[k] > ca[k]]


JOB_MARK = re.compile(r'TERRAIN_LLM_API_KEY|Terrain Builder::Figures|Terra\.Core\.(?:Sun|City|Figure|Material|Env|Render|Intent|Place)Options')
OLD_DEFAULTS = {'"EPSG:2154"', '"EPSG:5720"', '"IGN - Programme LiDAR HD"', 'd:4024000000000000', '"Licence Ouverte / Etalab 2.0"'}
IGN_CREDIT = re.compile(r'IGN - Programme LiDAR HD|Licence Ouverte')

# (scope regex, Type or Type::member regex, category); the first rule that matches wins. 'JOB' = the job-dump family (checked, see above).
FUZZ = [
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
                rem, add = sides(orig, new)
                mod = bool(JOB_MARK.search(' '.join(add)))
                # counts of members and hashes of the job JSON move with the new groups: allowed only when the groups are there
                ver = any('1.0.1' in a for a in add) and any(re.search(r'(?<![0-9.])1\.0\.0(?![0-9.])', r) for r in rem)
                isver = lambda r: ver and re.search(r'(?<![0-9.])1\.0\.0(?![0-9.])', r) is not None and len(r) < 40
                bad = [r for r in rem if r not in OLD_DEFAULTS and not IGN_CREDIT.search(r) and not isver(r) and not (mod and (re.fullmatch(r'\d+', r) or re.fullmatch(r'"[0-9a-f]{64}"', r)))]
                if bad:
                    sys.stderr.write('job-dump difference removes more than the old defaults: %s %s\n' % (item[:80], bad[:3]))
                    return None
                tags = []
                if mod: tags.append('modules-settings')
                if any(r in ('"EPSG:2154"', '"EPSG:5720"') for r in rem): tags.append('crs-not-defaulted')
                if any(IGN_CREDIT.search(r) for r in rem): tags.append('credit-not-defaulted')
                if 'd:4024000000000000' in rem: tags.append('audit-policy')
                if ver: tags.append('version-stamp')
                if not tags:
                    sys.stderr.write('job-dump difference with no recognised cause: %s\n' % item[:80])
                    return None
                return '+'.join(tags)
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

out, bad, n = [], [], 0
for line in open(listfile, encoding='utf-8'):
    if line.startswith('#') or not line.strip():
        out.append(line.rstrip('\n'))
        continue
    p = line.rstrip('\n').split('|')
    key = '|'.join(p[:4])
    if key not in idx:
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
for k, v in sorted(c.items()):
    print('%5d  %s' % (v, k))
if bad:
    print('UNCLASSIFIED: %d' % len(bad))
    for b in bad[:20]:
        print('  ', b[:160])
    sys.exit(1)
