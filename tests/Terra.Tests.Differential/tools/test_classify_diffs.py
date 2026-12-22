#!/usr/bin/env python3
"""
Self-test of the guards of classify_diffs.py (python3 -m unittest tests/Terra.Tests.Differential/tools/test_classify_diffs.py, or scripts/regen_differential.sh, which runs it first).

A rule of the classifier may only explain the change it was written for: for every guarded rule there is a case that is the intended change (it must be classified) and cases where
ONE number, verdict or field of the same text is altered (the rule must reject them: category() returns None, which leaves the line 'unclassified', which the suite does not accept).
The texts are small copies of the real differences that were read (fix round S: read-back tolerance, COPC bounds; fix round U: E202, the audit sheet path, the vertical conversion reason).
"""
import json, os, sys, unittest

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import classify_diffs as C  # noqa: E402


def prov(tol, dev=0, passed=True, faces=82398, vtol=1.884e-05, geom='c6866ad2d47d5b55', volume=199151.53137083226, plugin='1.0.0'):
    return json.dumps({
        'plugin': plugin, 'reimport_max_difference_m': dev, 'reimport_difference_is_infinite': False, 'tolerance_m': tol, 'reimport_passed': passed, 'reimport_performed': True,
        'geometry_hash': geom,
        'roundtrip': {'Format': 'Stl', 'Faces': faces, 'ReimportFaces': faces, 'MaxVertexDeviation': 0, 'VertexTolerance': vtol, 'ModelVolume': volume, 'ReimportVolume': volume,
                      'VolumeRelDiff': 0, 'VolumeTolerance': 2.9613751430730234e-06, 'MaxNodeDeviation': dev, 'NodeTolerance': tol, 'UnitsStamped': True, 'Passed': passed}}, indent=2)


def category(scope, item, orig, new, kind='e2e'):
    return C.category(kind, scope, item, orig, new)


class ReadBackTolerance(unittest.TestCase):
    item = 'DIFFERENT out/Terrain.stl.provenance.json'

    def run_pair(self, **new):
        o = prov(1.884e-05)
        n = prov(**{'tol': 0.00015561213850583006, **new})
        return category('export-all-formats', self.item, o, n)

    def test_the_intended_growth_is_explained(self):
        self.assertIn('readback-tolerance', self.run_pair() or '')

    def test_a_shrinking_tolerance_is_refused(self):
        self.assertIsNone(self.run_pair(tol=1.0e-06))

    def test_a_growth_of_a_centimetre_is_refused(self):
        self.assertIsNone(self.run_pair(tol=0.0101))

    def test_a_moved_deviation_is_refused(self):
        self.assertIsNone(self.run_pair(dev=1e-9))

    def test_a_flipped_verdict_is_refused(self):
        self.assertIsNone(self.run_pair(passed=False))

    def test_a_moved_face_count_volume_hash_or_vertex_tolerance_is_refused(self):
        self.assertIsNone(self.run_pair(faces=82396))
        self.assertIsNone(self.run_pair(volume=199151.53237083226))
        self.assertIsNone(self.run_pair(geom='c6866ad2d47d5b56'))
        self.assertIsNone(self.run_pair(vtol=1.994e-05))

    def test_the_console_row_and_line(self):
        row = 'Stl                    PASS        0 /1.884E-05        0 /2.961E-06     0 /%s  82398/82398 ok'
        o = '\n'.join(['header', row % '1.884E-05', '   export stl: re-import max diff 0 m (tol 1.884E-05) PASS'])
        n = '\n'.join(['header', row % '0.0001556', '   export stl: re-import max diff 0 m (tol 0.000155612) PASS'])
        self.assertIn('readback-tolerance', category('build-solid-default', 'stdout', o, n) or '')
        self.assertIsNone(category('build-solid-default', 'stdout', o, n.replace('82398/82398', '82396/82398')))
        self.assertIsNone(category('build-solid-default', 'stdout', o, n.replace('PASS        0 /1.884E-05', 'PASS        0.5 /1.884E-05')))
        self.assertIsNone(category('build-solid-default', 'stdout', o, n.replace('0 /2.961E-06', '0 /2.971E-06')))
        self.assertIsNone(category('build-solid-default', 'stdout', o, n.replace('Stl                    PASS', 'Stl                    FAIL')))
        self.assertIsNone(category('golden-adaptive-seam', 'stdout', 'max diff 0.0996182 m (tol 0.100018) PASS', 'max diff 0.0996183 m (tol 0.10003) PASS'))
        self.assertIsNone(category('golden-adaptive-seam', 'stdout', 'max diff 0.0996182 m (tol 0.100018) PASS', 'max diff 0.0996182 m (tol 0.1) PASS'))
        self.assertEqual('readback-tolerance', category('golden-adaptive-seam', 'stdout', 'max diff 0.0996182 m (tol 0.100018) PASS', 'max diff 0.0996182 m (tol 0.10003) PASS'))

    def test_the_pdf_cell_of_the_last_column_only(self):
        cell = 'BT /F1 8.5 Tf %s 641.44 Td (0 \\(%s\\)) Tj ET'
        o = '\n'.join([cell % ('208.588', '1.884E-05'), cell % ('308.644', '2.961E-06'), cell % ('408.701', '1.884E-05')])
        n = '\n'.join([cell % ('208.588', '1.884E-05'), cell % ('308.644', '2.961E-06'), cell % ('408.701', '0.0001556')])
        self.assertIn('readback-tolerance', category('export-all-formats', 'DIFFERENT out/roundtrip.pdf', o, n) or '')
        self.assertIsNone(category('export-all-formats', 'DIFFERENT out/roundtrip.pdf', o, n.replace('(0 \\(1.884E-05\\)) Tj ET', '(0 \\(1.994E-05\\)) Tj ET', 1)))
        self.assertIsNone(category('export-all-formats', 'DIFFERENT out/roundtrip.pdf', o, n.replace('0.0001556', '0.0000100')))


class HeightModeRename(unittest.TestCase):
    def test_the_old_name_is_explained_only_by_its_neutral_counterpart(self):
        self.assertTrue(C.renamed_height_mode('HeightMode.Ign69AsSupplied', ['HeightMode.AsSupplied']))
        self.assertTrue(C.renamed_height_mode('\\n    "Mode": "EllipsoidalToIgn69"', ['\\n    "Mode": "EllipsoidalToGeoid"']))
        self.assertTrue(C.renamed_height_mode('      "Mode": "Ign69ToEllipsoidal"', ['      "Mode": "GeoidToEllipsoidal"']))
        self.assertFalse(C.renamed_height_mode('HeightMode.Ign69AsSupplied', ['HeightMode.GeoidToEllipsoidal']))
        self.assertFalse(C.renamed_height_mode('\\n    "Mode": "Ign69AsSupplied"', ['AsSupplied']))


class AuditSheetPath(unittest.TestCase):
    base_o = 'A-03   WARN   Vertical datum: not identified on every tile\n<ROOT>/terra-audit.html'
    base_n = 'A-03   WARN   Vertical datum: not identified on every tile\n./terra-audit-E-1027_MNT_300m.html'

    def test_the_path_line_is_explained_and_nothing_else_may_move(self):
        self.assertIn('ux-text', category('audit-tutorial', 'stdout', self.base_o, self.base_n) or '')
        self.assertIsNone(category('audit-tutorial', 'stdout', self.base_o, self.base_n.replace('./terra-audit-E-1027_MNT_300m.html', '/tmp/evil.html')))
        self.assertIsNone(category('audit-tutorial', 'stdout', self.base_o.replace('A-03', 'A-03 7 tiles'), self.base_n))

    def test_the_new_file_beside_the_input(self):
        self.assertEqual('ux-text', category('golden-audit', 'only in rebuilt: terra-audit-g.html', '', ''))
        self.assertIsNone(category('golden-audit', 'only in rebuilt: other.html', '', ''))


class Messages(unittest.TestCase):
    old = 'ret=Terra.Core.Msg(Code="E202";Evidence="Lambert-93";Fix="Do not mix mainland and Corsican tiles.";Severity=Severity.Block;Text="Tiles use different height systems (IGN69 and IGN78C).";)'
    new = 'ret=Terra.Core.Msg(Code="E202";Evidence="Lambert-93";Fix="Use tiles that share one height system.";Severity=Severity.Block;Text="The tiles use different height systems.";)'
    item = 'DIFF Terra.Core.Messages::E202(System.String)'

    def test_e202(self):
        self.assertEqual('neutral-wording', category('Terra.Core', self.item, self.old, self.new, 'fuzz'))
        self.assertIsNone(category('Terra.Core', self.item, self.old, self.new.replace('Lambert-93', 'x'), 'fuzz'))
        self.assertIsNone(category('Terra.Core', self.item, self.old, self.new.replace('Severity.Block', 'Severity.Warn'), 'fuzz'))
        self.assertIsNone(category('Terra.Core', self.item, self.old, self.new.replace('systems.', 'systems (IGN69).'), 'fuzz'))

    vo = 'ret=EX Terra.Geodesy.CrsException:Conversion between two normal-altitude systems (Lambert-93 to 1.5) goes through the ellipsoid and needs a grid for each; only ellipsoidal <-> IGN69 / IGN78 is provided.'
    vn = 'ret=EX Terra.Geodesy.CrsException:Conversion between two normal-altitude systems (Lambert-93 to 1.5) goes through the ellipsoid and needs a grid for each; Terra converts between ellipsoidal heights and one height system at a time (the grids that come with it serve the world geoid EGM96, EPSG:5773, and two national systems, EPSG:5720 and EPSG:5721).'

    def test_vertical_reason(self):
        item = 'DIFF Terra.Geodesy.VerticalDatum::Convert(System.String)'
        self.assertEqual('height-conversion', category('Terra.Geodesy', item, self.vo, self.vn, 'fuzz'))
        self.assertIsNone(category('Terra.Geodesy', item, self.vo, self.vn.replace('to 1.5', 'to 1.6'), 'fuzz'))


class CopcBounds(unittest.TestCase):
    head = 'ret=Terra.IO.PointCloudFile(Bounds=%s;Copc=Terra.IO.CopcInfo(CenterX=d:0;CenterY=d:bff0000000000000;CenterZ=d:4046800000000000;GpsMax=d:1;GpsMin=d:2;HalfSize=d:3fe0000000000000;Spacing=d:3fe0000000000000;);FormatName="COPC";%sPointFormat=0;)'
    zero = 'Terra.IO.PointBounds(Area=d:0;MaxX=d:0;MaxY=d:0;MaxZ=d:0;MinX=d:0;MinY=d:0;MinZ=d:0;)'
    cube = 'Terra.IO.PointBounds(Area=d:3ff0000000000000;MaxX=d:3fe0000000000000;MaxY=d:bfe0000000000000;MaxZ=d:4046c00000000000;MinX=d:bfe0000000000000;MinY=d:bff8000000000000;MinZ=d:4046400000000000;)'
    item = 'DIFF Terra.IO.PointCloudFile::.ctor(System.String)'

    def pair(self, cube=None, tail='BoundsUnknown=False;HeaderBoundsEmpty=True;'):
        return self.head % (self.zero, ''), self.head % (cube or self.cube, tail)

    def test_the_bounds_of_a_cube(self):
        o, n = self.pair()
        self.assertEqual('robustness', category('Terra.IO', self.item, o, n, 'fuzz'))

    def test_any_other_bound_is_refused(self):
        o, n = self.pair(cube=self.cube.replace('MaxX=d:3fe0000000000000', 'MaxX=d:3fe0000000000001'))
        self.assertIsNone(category('Terra.IO', self.item, o, n, 'fuzz'))
        o, n = self.pair(cube=self.cube.replace('Area=d:3ff0000000000000', 'Area=d:4000000000000000'))
        self.assertIsNone(category('Terra.IO', self.item, o, n, 'fuzz'))
        o, n = self.pair()
        self.assertIsNone(category('Terra.IO', self.item, o, n.replace('PointFormat=0', 'PointFormat=1'), 'fuzz'))
        self.assertIsNone(category('Terra.IO', self.item, o.replace('MaxX=d:0', 'MaxX=d:3ff0000000000000', 1), n, 'fuzz'))


class PipelineLibrariesKeepTheirNumbers(unittest.TestCase):
    def test_a_removed_number_of_a_pipeline_library_is_a_regression(self):
        o = 'ret=Terra.Surface.X(Spacing=d:3fe0000000000000;Text="at 12.5 m";)'
        item = 'DIFF Terra.Surface.DiagonalRuleTable::ToReportTable(x)'
        self.assertIsNone(category('Terra.Surface', item, o, o.replace('d:3fe0000000000000', 'd:3fd0000000000000'), 'fuzz'))
        self.assertIsNone(category('Terra.Surface', item, o, o.replace('12.5', '12.6'), 'fuzz'))
        self.assertEqual('neutral-wording', category('Terra.Surface', item, o, o.replace('at', 'at about'), 'fuzz'))
        # the documented old default of the audit (10 pulses per m2) may go away, another density may not
        item = 'DIFF Terra.Audit.AuditOptions::.ctor()'
        self.assertIsNotNone(category('Terra.Audit', item, 'ret=Terra.Audit.AuditOptions(MinDensity=d:4024000000000000;)', 'ret=Terra.Audit.AuditOptions(MinDensity=d:0;)', 'fuzz'))
        self.assertIsNone(category('Terra.Audit', item, 'ret=Terra.Audit.AuditOptions(MinDensity=d:4034000000000000;)', 'ret=Terra.Audit.AuditOptions(MinDensity=d:0;)', 'fuzz'))


class JobJsonLeaves(unittest.TestCase):
    def job(self, mode='Ign69AsSupplied', offset=0, crs='EPSG:2154', plugin='1.0.0', passed=True, extra=None):
        d = {'Plugin': plugin, 'Height': {'Mode': mode, 'Offset': offset}, 'Aoi': {'Crs': crs, 'Side': 100}, 'Flag': passed}
        d.update(extra or {})
        return json.dumps(d, indent=2)

    def test_the_intended_leaves_and_new_members(self):
        n = self.job(mode='AsSupplied', crs='', plugin=C.PRODUCT_VERSION, extra={'Sun': {'Latitude': 0}})
        self.assertIsNotNone(category('estimate', 'job JSON', self.job(), n))

    def test_any_other_leaf_that_moves_is_a_regression(self):
        ok = dict(mode='AsSupplied', crs='', plugin=C.PRODUCT_VERSION)
        self.assertIsNone(category('estimate', 'job JSON', self.job(), self.job(**{**ok, 'offset': 5})))
        self.assertIsNone(category('estimate', 'job JSON', self.job(), self.job(**{**ok, 'mode': 'GeoidToEllipsoidal'})))
        self.assertIsNone(category('estimate', 'job JSON', self.job(), self.job(**{**ok, 'crs': 'EPSG:32631'})))
        self.assertIsNone(category('estimate', 'job JSON', self.job(), self.job(**{**ok, 'passed': False})))
        self.assertIsNone(category('estimate', 'job JSON', self.job(), self.job(**{**ok, 'plugin': '9.9.9'})))
        # a member of the original that is missing from the new text
        n = json.loads(self.job(**ok)); del n['Aoi']['Side']
        self.assertIsNone(category('estimate', 'job JSON', self.job(), json.dumps(n, indent=2)))


class PanelLine(unittest.TestCase):
    """fix round Y: the one-line summary of a document with no terrain says 'No terrain yet.' and nothing else of the call moves"""
    OLD = 'ret="' + C.PANEL_OLD + '"\narg0=Terra.Core.PanelSummary(Faces=2;HasTerrain=False;Name="a";)'

    def new(self, sentence=None, tail='Name="a";'):
        return 'ret="' + (sentence or C.PANEL_NEW) + '"\narg0=Terra.Core.PanelSummary(Faces=2;HasTerrain=False;' + tail + ')'

    def cat(self, new):
        return category('Terra.Core', 'DIFF Terra.Core.PanelModel::OneLine(Terra.Core.PanelSummary)', self.OLD, new, kind='fuzz')

    def test_the_intended_sentence(self):
        self.assertEqual('ux-text', self.cat(self.new()))

    def test_any_other_change_is_a_regression(self):
        self.assertIsNone(self.cat(self.new(sentence='No terrain. Start the wizard.')))
        self.assertIsNone(self.cat(self.new(tail='Name="b";')))
        self.assertIsNone(self.cat(self.OLD.replace('Faces=2', 'Faces=3').replace(C.PANEL_OLD, C.PANEL_NEW)))


if __name__ == '__main__':
    unittest.main()
