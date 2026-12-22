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
import collections, difflib, json, os, re, struct, sys, zlib

def _product_version():
    """The version the product under test carries: <Version> of Directory.Build.props (the one place of it). The version-stamp rule accepts 1.0.0 -> THIS number and no other."""
    here = os.path.dirname(os.path.abspath(__file__))
    props = os.path.join(here, '..', '..', '..', 'Directory.Build.props')
    with open(props, encoding='utf-8') as f:
        found = re.search(r'<Version>([0-9]+\.[0-9]+\.[0-9]+)</Version>', f.read())
    if not found:
        raise SystemExit('classify_diffs: no <Version> in Directory.Build.props')
    return found.group(1)


PRODUCT_VERSION = _product_version()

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
# the token is the bare name, HeightMode.<name>, or the JSON member `"Mode": "<name>"` (inside a JSON text returned as a string the line break is the two characters backslash-n before it)
HEIGHT_OLD = re.compile(r'^\s*(?:HeightMode\.|(?:\\n\s*)?"Mode": )?"?(Ign69AsSupplied|EllipsoidalToIgn69|Ign69ToEllipsoidal)"?$')


def renamed_height_mode(r, add):
    """a removed old name is explained only when the SAME token with the neutral name is on the new side of the same difference"""
    m = HEIGHT_OLD.match(r)
    return bool(m) and r.replace(m.group(1), HEIGHT_RENAME[m.group(1)]) in add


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
    (r'Terra\.Geodesy', r'^VerticalDatum::(?:Convert|TryConvert)$', 'VERTICAL-TEXT'),
    (r'Terra\.Core', r'^PanelModel::OneLine$', 'PANEL-LINE'),
    (r'Terra\.Geodesy', r'.', 'datum-shifts'),
    (r'Terra\.IO', r'^PointCloudFile::\.ctor$', 'COPC-BOUNDS'),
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
    # fix round AA: JPEG 2000 elevation rasters: FileKind.Jp2 is a new member of the enumeration (the fuzz picks its enumerated arguments by position, so a seed now meets another kind), the file picker offers .jp2 .j2k .j2c .jpc, and a JPEG 2000 file with one band of more than 8 bits is listed as elevation
    (r'Terra\.IO', r'^Ingest::ClassifyOtherPointCloud$', 'additions'),
    (r'Terra\.Core', r'^WizardFileFilters::', 'additions'),
    (r'Terra\.IO', r'IgnServiceOptions|IgnTileIndexClient', 'version-stamp'),
    (r'Terra\.IO', r'Sidecar', 'robustness'),
    (r'Terra\.IO', r'PointCloudSet', 'additions'),
    (r'Terra\.IO', r'LasCrs', 'robustness'),
    (r'Terra\.Pipeline', r'ContourExport', 'geojson-rfc7946'),
    (r'Terra\.Core', r'TutorialData', 'additions'),
    # fix round Z: the data list. DataFileInfo gained members (the reason a file is skipped, its format, whether it needs a coordinate system ...), AuditFixes gained the A-22 fix, IngestItem gained Info and Classify new kinds of file
    # (an outline map, a document): the dumps of these objects show the new members; the old values are the same
    (r'Terra\.Core', r'^(?:DataFileInfo|DataSummary|AuditFixes)::', 'additions'),
    (r'Terra\.IO', r'^(?:IngestItem::|Ingest::Classify)', 'additions'),
    (r'Terra\.IO', r'FootprintReader|GcpFit|GeoRefSources|HomographyMap|TextPointCloud|WorldFile', 'neutral-wording'),
    (r'Terra\.IO', r'RasterOpener', 'ux-text'),
    (r'Terra\.Verify', r'ContractMeta|ContractReportWriter|ReportWriter|VerifyContext|PointVerifier', 'credit-not-defaulted+neutral-wording'),
    (r'Terra\.Audit', r'DataFileFacts', 'robustness'),
    (r'Terra\.Audit', r'AuditOptions|PointCloudAudit|FileStatusAudit|TileLoader', 'audit-policy'),
    (r'Terra\.Audit', r'AuditReport|AuditSheet', 'credit-not-defaulted'),
    (r'Terra\.Core', r'^Messages::E202$', 'E202-TEXT'),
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
    (r'golden-adaptive-seam', 'stdout', 'readback-tolerance'),
    (r'height|datumnotes', 'stdout', 'neutral-wording'),
    (r'crs-transform', 'stderr', 'datum-shifts'),
]
GEO = [(r'.*', 'datum-shifts')]
# the console texts whose numbers are results (not prose): no number may be removed but the intended ones (see e2e_text_guard); the manual, the settings list and `terra datumnotes` (whose general text replaced the French IGN69 example) are prose and are read, not guarded
STDOUT_GUARDED = r'build-.*|sensitivity|export-all-formats|golden-adaptive-seam|golden-audit|audit-tutorial|height'


def job_tags(item, orig, new):
    rem, add = sides(orig, new)
    mod = bool(JOB_MARK.search(' '.join(add)))
    # counts of members and hashes of the job JSON move with the new groups: allowed only when the groups are there
    ver = any(PRODUCT_VERSION in a for a in add) and any(re.search(r'(?<![0-9.])1\.0\.0(?![0-9.])', r) for r in rem)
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
# a number with an exponent (1.884E-05) is ONE number: split at the E it would hide a change of its digits
NUM = re.compile(r'(?<![0-9A-Za-z_.])\d+(?:\.\d+)*(?:[eE][-+]?\d+)?(?![0-9A-Za-z_])')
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



# ---- the node tolerance of a read-back (fix round S, M-2) ---------------------------------------------------------------------------------------------------------
# ReimportVerifier.Measure: the node tolerance of the read-back of a mesh file is the height tolerance plus the vertex tolerance times (1 + the steepest slope of the model) / height factor;
# 1.0.0 had the vertex tolerance times 1 (a binary32 coordinate moves a point sideways by up to the vertex tolerance, and on a steep face that is a height error of slope times it).
# Only the tolerance (the number the measured deviation is compared with) moves: 1.884E-05 -> 1.556E-04 for the default build of the tutorial (a DSM with walls), 0.100018 -> 0.1000296 with 0.1 m adaptive.
# The rule masks the tolerance in the places where it is printed (JSON "tolerance_m" and "NodeTolerance", the console "(tol x)" and the round-trip table, the HTML table cell, the PDF cell of the last
# tolerance column), checks that it only GREW and by less than a millimetre, and checks that nothing else of the read-back moved: the measured deviations, the face and volume figures,
# the vertex and volume tolerances, the verdicts and the geometry hashes are compared as values (JSON) or as the multiset of verdict words (text).
TOL_NUM = r'[0-9]+(?:\.[0-9]+)?(?:[eE][-+]?[0-9]+)?'
TOL_CTX = [
    re.compile(r'("(?:tolerance_m|NodeTolerance)": )(' + TOL_NUM + r')()'),
    re.compile(r'(\(tol )(' + TOL_NUM + r')(\))'),
    re.compile(r'^(\S+\s+\S+\s+\S+ /\S+\s+\S+ /\S+\s+\S+ /)(' + TOL_NUM + r')()(?=\s)'),
    re.compile(r'(\()(' + TOL_NUM + r')(\)</td><td>\d+/\d+</td>)'),
]
PDF_TOL_CELL = re.compile(r'(BT /F1 [\d.]+ Tf )([\d.]+)( [\d.]+ Td \(\S+ \\\()(' + TOL_NUM + r')(\\\)\) Tj ET)')
TOL_MAX_GROWTH = 1e-3  # metres: the tolerance may grow by less than a millimetre (the vertex tolerance of a model of a few hundred metres is 1e-5 m and the slope is capped at 1000)
READBACK_SAME_KEYS = {'reimport_max_difference_m', 'reimport_difference_is_infinite', 'reimport_passed', 'reimport_performed', 'geometry_hash', 'canonical_geometry_hash', 'Format', 'Faces',
                      'ReimportFaces', 'MaxVertexDeviation', 'VertexTolerance', 'ModelVolume', 'ReimportVolume', 'VolumeRelDiff', 'VolumeTolerance', 'MaxNodeDeviation', 'UnitsStamped', 'Passed'}
VERDICT_WORDS = re.compile(r'\b(PASS|FAIL|WARN|BLOCK|BAD)\b')


def pdf_node_column_x(text):
    xs = [float(m.group(2)) for m in PDF_TOL_CELL.finditer(text)]
    return max(xs) if xs else None


def mask_tolerances(lines, node_x=None):
    """returns the lines with every printed read-back tolerance replaced by <TOL>, and the list of the values found, in order"""
    vals, out = [], []

    def sub(m):
        vals.append(float(m.group(2)))
        return m.group(1) + '<TOL>' + m.group(3)

    def pdf_sub(m):
        if node_x is None or float(m.group(2)) != node_x:
            return m.group(0)
        vals.append(float(m.group(4)))
        return m.group(1) + m.group(2) + m.group(3) + '<TOL>' + m.group(5)

    for l in lines:
        for rx in TOL_CTX:
            l = rx.sub(sub, l)
        l = PDF_TOL_CELL.sub(pdf_sub, l)
        out.append(l)
    return out, vals


def json_values(node, names, acc=None):
    """every value of the members called one of `names`, in document order"""
    acc = [] if acc is None else acc
    if isinstance(node, dict):
        for k, v in node.items():
            if k in names and not isinstance(v, (dict, list)):
                acc.append((k, v))
            json_values(v, names, acc)
    elif isinstance(node, list):
        for v in node:
            json_values(v, names, acc)
    return acc


def readback_rows_equal(item, ma_lines, mb_lines, orig_masked, new_masked):
    """the rows that carry a masked tolerance must be identical on both sides (the measured deviations, the volume figures, the faces, the units and the verdict of the same row)"""
    sstar = lambda t: re.sub(r'S\d+ G', 'S# G', t)
    if item.endswith('.pdf'):
        cell = re.compile(r'BT /F1 [\d.]+ Tf ([\d.]+) ([\d.]+) Td \((.*?)\) Tj ET')

        def rows(text):
            by = collections.defaultdict(list)
            for m in cell.finditer(text):
                by[m.group(2)].append((m.group(1), sstar(m.group(3))))
            return {y: sorted(v) for y, v in by.items() if any('<TOL>' in t for _, t in v)}
        return collections.Counter(map(str, rows(orig_masked).values())) == collections.Counter(map(str, rows(new_masked).values()))
    if item.endswith('.html'):
        row = lambda t: collections.Counter(sstar(r) for r in re.findall(r'<tr>.*?</tr>', t, flags=re.S) if '<TOL>' in r)
        return row(orig_masked) == row(new_masked)
    la = collections.Counter(sstar(l) for l in ma_lines if '<TOL>' in l)
    lb = collections.Counter(sstar(l) for l in mb_lines if '<TOL>' in l)
    return la == lb


def tolerance_guard(item, orig, new, ra, rb):
    """(ra, rb, readback) with the printed tolerances masked; readback is True when a tolerance moved. None when the movement is not the intended one"""
    node_x = pdf_node_column_x(orig) if item.endswith('.pdf') else None
    ma, va = mask_tolerances(ra, node_x)
    mb, vb = mask_tolerances(rb, node_x)
    if len(va) != len(vb):
        sys.stderr.write('read-back tolerance: not the same number of printed tolerances on both sides: %s\n' % item[:90])
        return None
    moved = False
    for x, y in zip(va, vb):
        if y < x or y - x > TOL_MAX_GROWTH:
            sys.stderr.write('read-back tolerance changed by something other than a growth of under a millimetre: %s %r -> %r\n' % (item[:80], x, y))
            return None
        moved = moved or y != x
    if not moved:
        return ra, rb, False
    # nothing else of the read-back may have moved
    if item.endswith('.json'):
        try:
            jo, jn = json.loads(orig), json.loads(new)
        except ValueError:
            sys.stderr.write('read-back tolerance: the JSON does not parse: %s\n' % item[:90])
            return None
        if json_values(jo, READBACK_SAME_KEYS) != json_values(jn, READBACK_SAME_KEYS):
            sys.stderr.write('read-back tolerance: another figure of the read-back moved too: %s\n' % item[:90])
            return None
        if item.endswith('.provenance.json') and not (jo.get('tolerance_m') == (jo.get('roundtrip') or {}).get('NodeTolerance') and jn.get('tolerance_m') == (jn.get('roundtrip') or {}).get('NodeTolerance')):
            sys.stderr.write('read-back tolerance: tolerance_m is not the node tolerance of the round trip: %s\n' % item[:90])
            return None
    if collections.Counter(VERDICT_WORDS.findall(orig)) != collections.Counter(VERDICT_WORDS.findall(new)):
        sys.stderr.write('read-back tolerance: a verdict word moved too: %s\n' % item[:90])
        return None
    if not item.endswith('.json'):
        node_x2 = node_x
        om = '\n'.join(mask_tolerances(orig.split('\n'), node_x2)[0])
        nm = '\n'.join(mask_tolerances(new.split('\n'), node_x2)[0])
        if not readback_rows_equal(item, ma, mb, om, nm):
            sys.stderr.write('read-back tolerance: the row of a tolerance changed in more than the tolerance: %s\n' % item[:90])
            return None
    return ma, mb, True


BYTES = re.compile(r'"Bytes": (\d+)')
NOTES = re.compile(r'"(?:datum_notes_(?:en|fr)|Note)": "(?:[^"\\]|\\.)*"')
PATHLINE = re.compile(r'^\s*"(?:Path|path|Origin)": "(?:<DIR>|<ROOT>)[^"]*",?$')

# ---- JSON outputs: every leaf is compared as a value ---------------------------------------------------------------------------------------------------------------
# The job JSON, the provenance, the terrahash and the round-trip table are parsed and every member of the original is compared with the same member of the new text: a leaf may differ only
# in one of the ways below (read in the 77 JSON differences of the 25 scenarios: the old defaults that went away, the version, the neutral height mode, the portable paths, the golden tiles'
# own hashes, the length of the credit text in a file size, the prose of the height notes and the audit evidence, the read-back tolerance); a number, a boolean or any other text that moved
# is a regression. New members (the modules added after 1.0.0) are free: a member of the original that is missing from the new text is refused.
JSON_PROSE = {'heights', 'datum_notes_en', 'datum_notes_fr', 'evidence', 'Note'}
JSON_HEX = re.compile(r'^(?:[0-9a-f]{40}|[0-9a-f]{64})$')


def json_leaf_ok(scope, key, a, b):
    if key in ('Plugin', 'plugin'):
        return a == '1.0.0' and b == PRODUCT_VERSION
    if key == 'Mode':
        return HEIGHT_RENAME.get(a) == b
    if key in ('Crs', 'Vertical'):
        return a in ('EPSG:2154', 'EPSG:5720') and b == ''
    if key == 'horizontal':
        return scope.startswith('golden') and a == 'EPSG:2154' and isinstance(b, str) and re.fullmatch(r'EPSG:\d+', b) is not None
    if key in ('Attribution', 'attribution', 'license', 'License', 'Licence'):
        return isinstance(a, str) and IGN_CREDIT.search(a) is not None and b == ''
    if key in ('Path', 'path', 'Origin'):
        return isinstance(a, str) and isinstance(b, str) and b == re.split(r'[\\/]', a.rstrip('/\\'))[-1]
    if key in ('sha256', 'Sha256', 'SourceSha256'):
        return scope.startswith('golden') and isinstance(a, str) and isinstance(b, str) and JSON_HEX.match(a) is not None and JSON_HEX.match(b) is not None
    if key in JSON_PROSE:
        return isinstance(a, str) and isinstance(b, str)
    if key == 'Bytes':
        return isinstance(a, int) and isinstance(b, int) and abs(a - b) <= 400
    if key in ('NodeTolerance', 'tolerance_m'):
        return isinstance(a, float) and isinstance(b, float) and 0 <= b - a <= TOL_MAX_GROWTH
    return False


def json_leaf_guard(scope, item, orig, new):
    """True when every member of the original JSON is the same in the new one, or differs in one of the intended ways; None when the texts are not JSON (the line rules decide)"""
    try:
        jo, jn = json.loads(orig), json.loads(new)
    except ValueError:
        return None

    def walk(a, b, key, path):
        if isinstance(a, dict):
            if not isinstance(b, dict):
                return 'type of ' + path
            for k, v in a.items():
                if k not in b:
                    return 'member removed: ' + path + '/' + k
                r = walk(v, b[k], k, path + '/' + k)
                if r:
                    return r
            return None
        if isinstance(a, list):
            if not isinstance(b, list) or len(a) != len(b):
                return 'list changed: ' + path
            for i, (x, y) in enumerate(zip(a, b)):
                r = walk(x, y, key, path + '[%d]' % i)
                if r:
                    return r
            return None
        if isinstance(b, (dict, list)):
            return 'type of ' + path
        if type(a) is bool or type(b) is bool or a is None or b is None:
            return None if (a == b and type(a) is type(b)) else 'flag or null moved: ' + path
        if a == b:
            return None
        return None if json_leaf_ok(scope, key, a, b) else 'value moved: %s %r -> %r' % (path, a if not isinstance(a, str) else a[:50], b if not isinstance(b, str) else b[:50])

    r = walk(jo, jn, '', '')
    if r:
        sys.stderr.write('e2e JSON: %s: %s\n' % (item[:60], r))
        return False
    return True



AUDIT_PATH_OLD = re.compile(r'^<ROOT>/terra-audit\.html$')
AUDIT_PATH_NEW = re.compile(r'^\./terra-audit-[^/\\\s]+\.html$')
JSON_FILES = re.compile(r'\.provenance\.json$|\.terrahash\.json$|roundtrip\.json$')


def e2e_text_guard(scope, item, orig, new):
    """returns the extra category tags, or None when the content is not explained"""
    extra = []
    ol, nl = orig.split('\n'), new.split('\n')
    ra, rb = changed_lines(ol, nl)
    # the node tolerance of a read-back (fix round S): masked where printed, checked to have only grown (see tolerance_guard)
    tg = tolerance_guard(item, orig, new, ra, rb)
    if tg is None:
        return None
    ra, rb, moved = tg
    if moved:
        extra.append('readback-tolerance')
    # IGES: the number of 72-character description cards follows the wrapped credit text (S record count)
    ra = [re.sub(r'S\d+ G', 'S# G', l) for l in ra]
    rb = [re.sub(r'S\d+ G', 'S# G', l) for l in rb]
    # fix round S (QC10-13): "Mode": "Ign69AsSupplied" is "Mode": "AsSupplied" (job, provenance): a removed old name must have its own neutral name on a new line, any other change of the mode is refused
    old_modes = [l for l in ra if re.search(r'"Mode": "(?:Ign69AsSupplied|EllipsoidalToIgn69|Ign69ToEllipsoidal)"', l)]
    if old_modes:
        newc = collections.Counter(rb)
        for l in old_modes:
            m = re.search(r'(Ign69AsSupplied|EllipsoidalToIgn69|Ign69ToEllipsoidal)', l)
            want = l.replace(m.group(1), HEIGHT_RENAME[m.group(1)])
            if newc[want] <= 0:
                sys.stderr.write('e2e: the height mode changed to something else than its neutral name: %s %s\n' % (item[:80], l.strip()))
                return None
            newc[want] -= 1
        extra.append('height-conversion')
    if JSON_FILES.search(item) or item == 'job JSON':
        if json_leaf_guard(scope, item, orig, new) is False:
            return None
    if JSON_FILES.search(item):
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
        # the datum notes are prose (IGN wording removed for data that name no such system); their numbers are not checked as results
        ra = [NOTES.sub('"-": "-"', l) for l in ra]
        rb = [NOTES.sub('"-": "-"', l) for l in rb]
        # a geometry hash, face count, volume or Euler number must not be on a removed line
        for l in ra:
            if re.search(r'GeometryHash|Faces|Volume|Euler|VertexCount|FaceCount|Triangles', l):
                sys.stderr.write('e2e: a geometry figure is on a removed line: %s %s\n' % (item[:80], l.strip()[:80]))
                return None
    elif item == 'stdout' and scope in ('golden-audit', 'audit-tutorial'):
        # fix round U (QC-7 m-1): the audit sheet is written next to the input as terra-audit-<name>.html (the last printed line is its path), not as terra-audit.html in the temporary folder
        pa = [l for l in ra if AUDIT_PATH_OLD.match(l)]
        pb = [l for l in rb if AUDIT_PATH_NEW.match(l)]
        if len(pa) != len(pb) or len(pa) > 1:
            sys.stderr.write('e2e: the audit sheet path lines do not pair up: %s\n' % item[:80])
            return None
        if pa:
            extra.append('ux-text')
        ra = [l for l in ra if not AUDIT_PATH_OLD.match(l)]
        rb = [l for l in rb if not AUDIT_PATH_NEW.match(l)]
    if item == 'stdout' and scope == 'golden-audit':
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



# ---- fuzz: guards of the rules that name one member -------------------------------------------------------------------------------------------------------------
# Terra.Surface, Terra.Mosaic, Terra.IO, Terra.Verify and Terra.Audit are the libraries of the terrain pipeline: no number of their results may move. The numbers (every plain number, every
# double written d:<hex>, every integer token) that are on the original side of a difference only must be 0 or one of the documented old defaults of that member (the IGN density of 10 pulses
# per m2 (d:4024000000000000 = 10.0) and its text, the Lambert-93 text, the version of the user agent of the IGN downloads, the IGN accuracy limits of the AC-9 statement): any other number that goes away is a regression.
NUMERIC_SCOPES = {'Terra.Surface', 'Terra.Mosaic', 'Terra.IO', 'Terra.Verify', 'Terra.Audit'}
FUZZ_NUM_ALLOW = [
    (r'IgnServiceOptions|IgnTileIndexClient', {'1.0'}),
    (r'FootprintReader', {'93'}),
    (r'PointCloudAudit::Census', {'5'}),
    (r'IngestItem|Ingest::Classify', {'-1', '1'}),   # fix round Z: the new member Info shifts the values the fuzzer gives to the members of the record
    (r'PointCloudAudit::HtmlSection', {'10', '200', '3', '5'}),
    # fix round AA: FileKind.Jp2 is a new member of the enumeration, so the same fuzz seed meets another kind than in 1.0.0 (a damaged Erdas header of 24 bytes there, a square-tile HGT size here): the number belongs to the old kind's message
    (r'RasterOpener::Describe', {'24'}),
]


def fuzz_numeric_guard(name, orig, new):
    rem, add = sides(orig, new)
    allowed = {'0', 'd:0', '4024000000000000', 'd:4024000000000000'} | NUM_OK  # 10.0: the IGN density default of the audit (category audit-policy)
    for rx, nums in FUZZ_NUM_ALLOW:
        if re.search(rx, name):
            allowed = allowed | nums
    bad = {t for t in rem if re.fullmatch(r'd:[0-9a-f]+|-?\d+', t) and t not in allowed}
    left = numbers(rem) - numbers(add)
    bad |= {k for k in left if k not in allowed}
    if bad:
        sys.stderr.write('fuzz: a number of a pipeline library goes away: %s %s\n' % (name[:70], sorted(bad)[:6]))
        return False
    return True


MSG_FIELD = re.compile(r'(Code|Evidence|Fix|Text)="((?:[^"\\]|\\.)*)"')


def e202_guard(orig, new):
    """fix round U (QC-7 M-1): E202 (tiles in different height systems) no longer says "(IGN69 and IGN78C)" / "Do not mix mainland and Corsican tiles" for every country: only the Text and the Fix move"""
    fo, fn = dict(MSG_FIELD.findall(orig)), dict(MSG_FIELD.findall(new))
    so, sn = re.search(r'Severity=(\S+?);', orig), re.search(r'Severity=(\S+?);', new)
    if not (fo.get('Code') == fn.get('Code') == 'E202' and fo.get('Evidence') == fn.get('Evidence') and so and sn and so.group(1) == sn.group(1)):
        sys.stderr.write('E202: code, evidence or severity moved\n')
        return None
    if not (re.search(r'IGN69|IGN78', fo.get('Text', '')) and 'Corsican' in fo.get('Fix', '')):
        sys.stderr.write('E202: the original side is not the French wording\n')
        return None
    if re.search(r'IGN|Lambert|Corsic|France|French', fn.get('Text', '') + fn.get('Fix', '')) or not fn.get('Text', '').startswith('The tiles use different height systems'):
        sys.stderr.write('E202: the new wording still names a country or is not the expected sentence\n')
        return None
    return 'neutral-wording'


def hexdouble(h):
    return struct.unpack('>d', bytes.fromhex(h.rjust(16, '0')))[0]


BOUNDS_RX = re.compile(r'Bounds=Terra\.IO\.PointBounds\(Area=d:([0-9a-f]+);MaxX=d:([0-9a-f]+);MaxY=d:([0-9a-f]+);MaxZ=d:([0-9a-f]+);MinX=d:([0-9a-f]+);MinY=d:([0-9a-f]+);MinZ=d:([0-9a-f]+);\)')
COPC_RX = re.compile(r'Copc=Terra\.IO\.CopcInfo\(CenterX=d:([0-9a-f]+);CenterY=d:([0-9a-f]+);CenterZ=d:([0-9a-f]+);.*?HalfSize=d:([0-9a-f]+);')


def copc_bounds_guard(orig, new):
    """fix round S: a COPC whose header bounds are zero is read from its octree cube (PointCloudFile.HeaderBoundsEmpty, BoundsUnknown): the bounds go from zero to the cube, and nothing else of the file moves"""
    bo, bn = BOUNDS_RX.search(orig), BOUNDS_RX.search(new)
    cm = COPC_RX.search(new)
    if not (bo and bn and cm):
        sys.stderr.write('PointCloudFile: no bounds or no COPC info in the text\n')
        return None
    vo = [hexdouble(g) for g in bo.groups()]
    vn = [hexdouble(g) for g in bn.groups()]
    cx, cy, cz, h = [hexdouble(g) for g in cm.groups()]
    area, maxx, maxy, maxz, minx, miny, minz = vn
    if any(v != 0.0 for v in vo):
        sys.stderr.write('PointCloudFile: the original bounds are not zero\n')
        return None
    if not (maxx == cx + h and minx == cx - h and maxy == cy + h and miny == cy - h and maxz == cz + h and minz == cz - h and area == (maxx - minx) * (maxy - miny)):
        sys.stderr.write('PointCloudFile: the new bounds are not the octree cube\n')
        return None
    if 'BoundsUnknown=False;' not in new or 'HeaderBoundsEmpty=True;' not in new:
        sys.stderr.write('PointCloudFile: the new members are not as expected\n')
        return None
    strip = lambda t: re.sub(r'BoundsUnknown=\w+;|HeaderBoundsEmpty=\w+;|BoundsMeasured=\w+;', '', BOUNDS_RX.sub('', t))
    if strip(orig) != strip(new):
        sys.stderr.write('PointCloudFile: something else than the bounds moved\n')
        return None
    return 'robustness'


VERT_OLD = re.compile(r'only ellipsoidal <-> IGN69 / IGN78 is provided\.')
VERT_NEW = re.compile(r'Terra converts between ellipsoidal heights and one height system at a time \([^)]*\)\.')


def vertical_text_guard(orig, new):
    """fix round U (QC-7 M-1): the reason of a refused conversion between two normal-altitude systems names the grids that come with Terra instead of 'IGN69 / IGN78' only; the rest of the text is the same"""
    if not (VERT_OLD.search(orig) and VERT_NEW.search(new)) or re.search(r'IGN|France|French|Lambert', VERT_NEW.search(new).group(0)):
        sys.stderr.write('VerticalDatum: the sentence is not the expected one\n')
        return None
    if VERT_OLD.sub('<S>', orig) != VERT_NEW.sub('<S>', new):
        sys.stderr.write('VerticalDatum: more than the sentence moved\n')
        return None
    return 'height-conversion'


PANEL_OLD = 'No terrain built by this plug-in in this document. Start the wizard to build one.'
PANEL_NEW = 'No terrain yet. Start the wizard to build one.'


def panel_line_guard(orig, new):
    """fix round Y (the panel): the one-line summary of a document with no terrain is shorter; nothing else of the call (the arguments, the other lines) moved"""
    if PANEL_OLD not in orig or PANEL_NEW not in new:
        sys.stderr.write('PanelModel.OneLine: the sentence is not the expected one\n')
        return None
    if orig.replace(PANEL_OLD, '<S>') != new.replace(PANEL_NEW, '<S>'):
        sys.stderr.write('PanelModel.OneLine: more than the sentence moved\n')
        return None
    return 'ux-text'


def category(kind, scope, item, orig, new):
    if kind == 'geo-sweep':
        return 'datum-shifts'
    if kind == 'e2e':
        # fix round U: the audit sheet is written beside the input; the harness lists the new file (its content is not compared: the original wrote it to its temporary folder, outside the compared folders)
        if re.fullmatch(r'only in rebuilt: terra-audit-[^/\\]+\.html', item) and scope in ('audit-tutorial', 'golden-audit') and not orig and not new:
            return 'ux-text'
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
        tags = None
        if item.startswith('DIFFERENT g/'):
            mo, mn = re.match(r'binary (\d+) bytes', orig), re.match(r'binary (\d+) bytes', new)
            if not (mo and mn and mo.group(1) == mn.group(1)):
                sys.stderr.write('a golden tile differs in more than its content: %s\n' % item)
                return None
        elif item.endswith('.pdf') and re.search(r'(?:report|contract|roundtrip)\.pdf$', item):
            # the tolerance cells of the last tolerance column are masked in the shown strings; everything else is compared as before
            node_x = pdf_node_column_x(orig)
            ra, rb = changed_lines(orig.split('\n'), new.split('\n'))
            tg = tolerance_guard(item, orig, new, ra, rb)
            if tg is None:
                return None
            tags = ['readback-tolerance'] if tg[2] else []
            mo_text = '\n'.join(mask_tolerances(orig.split('\n'), node_x)[0])
            mn_text = '\n'.join(mask_tolerances(new.split('\n'), node_x)[0])
            if not e2e_pdf_guard(item, mo_text, mn_text):
                return None
        elif re.search(r'\.provenance\.json$|\.terrahash\.json$|contract\.html$|roundtrip\.(?:json|html)$', item) or item == 'job JSON' or (item == 'stdout' and re.fullmatch(STDOUT_GUARDED, scope)):
            extra = e2e_text_guard(scope, item, orig, new)
            if extra is None:
                return None
            tags = extra
        if tags:
            cat += '+' + '+'.join(tags)
        # fix round G: the product version 1.0.0 -> the product version (Directory.Build.props) in job, hashes, reports and file headers; the HTML pages carry a lang attribute
        if re.search(r'1\.0\.0', orig) and re.search(r'(?<![0-9.])' + re.escape(PRODUCT_VERSION) + r'(?![0-9.])', new) and orig.count('1.0.0') > new.count('1.0.0'):
            cat += '+version-stamp'
        if '<html>' in orig and '<html lang=' in new:
            cat += '+localisation'
        if scope == 'golden-adaptive-seam' and item == 'stdout' and 'readback-tolerance' not in cat:
            sys.stderr.write('golden-adaptive-seam stdout differs by more than the read-back tolerance: %s\n' % item)
            return None
        seen = []
        for t in cat.split('+'):
            if t not in seen:
                seen.append(t)
        return '+'.join(seen)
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
                return 'api-signature' if cat in ('modules-text', 'JOB', 'E202-TEXT', 'COPC-BOUNDS', 'VERTICAL-TEXT', 'PANEL-LINE') else cat.replace('+neutral-wording', '')
            if kindword == 'DIFF' and scope in NUMERIC_SCOPES and not fuzz_numeric_guard(name, orig, new):
                return None
            if cat == 'E202-TEXT':
                return e202_guard(orig, new)
            if cat == 'COPC-BOUNDS':
                return copc_bounds_guard(orig, new)
            if cat == 'VERTICAL-TEXT':
                return vertical_text_guard(orig, new)
            if cat == 'PANEL-LINE':
                return panel_line_guard(orig, new)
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


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    PRUNE = '--prune' in sys.argv
    dump, listfile = args[0], args[1]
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


if __name__ == '__main__':
    main()
