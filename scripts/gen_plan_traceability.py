#!/usr/bin/env python3
"""Writes docs/traceability.json (the plan-ID matrix, plan section 10.6) and docs/TRACEABILITY.md from the table below.

    python3 scripts/gen_plan_traceability.py            # rewrites both files
    python3 scripts/gen_plan_traceability.py --check    # exits 1 when they are not what this script would write

The 174 feature IDs, their priority (M, S, C) and their titles are READ from docs/recovered_1.0.0/PLAN_REQUIREMENTS_MATRIX.md (extracted from the plan's text layer); this file only says which
tests protect each ID. The gate test PlanTraceabilityGateTests (tests/Terra.Tests.Unit/FixN) then checks the result against the code: every named test exists, every owner-run step exists, every
[M] requirement has a test or an explicit owner-run Rhino step, and nothing is left without either. Names:

  Namespace.Class.Method            one unit test           Namespace.Class.*       every test of a class (at least one must exist)
  differential scenario             Terra.Tests.Differential.E2E.OriginalAndRebuiltCliAgree[<scenario>]
  differential fuzz of a library    Terra.Tests.Differential.DiffFuzz.EveryMethodFamily[Terra.<Lib>]
  row:FFIXN-02                      every test named by that row of docs/traceability_expansion.json (how tests that arrive later, for example from another fix round, are attached)
  rhino steps                       CO-n of docs/RHINO_VERIFICATION.md (run by the owner in Rhino 8)

Basis (what kind of test protects the ID): unit, reference (the independent numpy reference), differential (only the comparison with the recovered 1.0.0 binaries, which proves "unchanged", not "right"),
rhino (an owner-run step only).
"""
import json
import os
import re
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MATRIX = os.path.join(ROOT, "docs", "recovered_1.0.0", "PLAN_REQUIREMENTS_MATRIX.md")
OUT_JSON = os.path.join(ROOT, "docs", "traceability.json")
OUT_MD = os.path.join(ROOT, "docs", "TRACEABILITY.md")

DIFF = "Terra.Tests.Differential."


def E2E(*names):
    return [DIFF + "E2E.OriginalAndRebuiltCliAgree[" + n + "]" for n in names]


def FZ(*libs):
    return [DIFF + "DiffFuzz.EveryMethodFamily[Terra." + l + "]" for l in libs]


SWEEP = [DIFF + "GeodesySweep.EveryRegistryCrsConvertsToWgs84AndBackIdentically"]
RP = ["Terra.Tests.FixN.RefPyTests.TerraAgreesWithTheIndependentNumpyReferenceOnSyntheticFixtures"]
RPF = ["Terra.Tests.FixN.RefPyTests.TheComparisonCatchesEveryInjectedFault"]


def U(*classes):
    return ["Terra.Tests." + c + ".*" for c in classes]


TH = "Terra.Tests.FixN.AcceptanceThresholdTests."
ESTIMATE = [TH + "ExactGridEstimatesMeetTheBudgetsOfSection103", TH + "AdaptiveEstimatesMeetTheBudgetsOfSection103", TH + "CalibratedTimeEstimatesHoldInAFreshProcess"]
CANCEL = [TH + "CancellationStopsABuildWithinOneSecond", TH + "ACancelRequestedBeforeTheBuildStopsItAtTheFirstCheckpoint"]
SCALE = [TH + "NoStageIsWorseThanNLogNAtTheCiSizes", TH + "AStreamedMosaicOfThirtySixMillionNodesIsCountedExactly"]
COV = "Terra.Tests.FixN.PlanCoverageTests."

# id -> (tests, owner-run steps, note)
M = {}


def flat(x):
    if isinstance(x, (list, tuple)):
        for y in x:
            yield from flat(y)
    else:
        yield x


def row(i, tests=(), rhino=(), note=""):
    M[i] = (list(flat(tests)), list(rhino), note)


# ---- 6.1 ingest
row("I-01", [E2E("golden-audit", "audit-tutorial"), FZ("IO")], ["CO-7", "CO-98", "CO-100", "CO-105", "CO-106"])
row("I-02", [E2E("golden-audit"), FZ("IO")], note="the 14 golden tiles have no extension: the audit identifies them by content")
row("I-03", [RP, E2E("build-solid-cleanwalls-off", "golden-seam-build")], note="the numpy reference writes its own GeoTIFFs; Terra places them from the embedded georeference")
row("I-04", [E2E("golden-audit"), FZ("IO")], note="no direct unit test of the name parser: the differential audit of the golden set reads names of the plan's layout (the missing tile is found from names)")
row("I-05", [E2E("golden-audit", "audit-tutorial"), FZ("IO")])
row("I-06", [E2E("audit-tutorial"), FZ("Audit", "Pipeline")])
row("I-07", [RP, FZ("IO"), U("FixAA.Jp2DecoderTests", "FixAA.Jp2SidecarTests", "FixAA.Jp2SourceTests", "FixAA.Jp2IngestTests", "FixAA.Jp2EndToEndTests")], ["CO-101", "CO-102", "CO-103"], "float32 strip GeoTIFF written by the numpy reference is read exactly; JPEG 2000 is compared with OpenJPEG sample by sample (fix round AA); the other formats are protected by the differential fuzz of the readers only")
row("I-08", [U("FixF.PointsCliTests"), FZ("IO")])
row("I-09", [U("AnyPlace.TileDownloaderTests", "FixA.FixDownloadTests", "Residuals.IgnDownloaderLimitTests")], ["CO-44"])
row("I-10", [E2E("build-solid-cleanwalls-off", "golden-audit"), FZ("Core")])
row("I-11", [TH + "AStreamedMosaicOfThirtySixMillionNodesIsCountedExactly", FZ("IO"), U("FixAA.Jp2ScaleTests")], note="a 36-million-node mosaic is read window by window and counted exactly, in constant memory")
row("I-12", [FZ("Core")], ["CO-47"], "RecentStore has no unit test of its own yet")
row("I-13", [E2E("golden-audit"), FZ("Pipeline")])
# ---- 6.2 audit
AUD = [E2E("audit-tutorial", "golden-audit"), FZ("Audit")]
for i in ("A-01", "A-02", "A-03", "A-04", "A-05", "A-06", "A-07", "A-08", "A-09", "A-10", "A-13", "A-14", "A-15", "A-21", "A-22", "A-23"):
    row(i, AUD, ["CO-45"])
row("A-02", AUD, ["CO-45", "CO-99"])
row("A-11", [RP, E2E("golden-audit", "golden-nodata-build")], ["CO-45"], "the audit's nodata count equals the count in a numpy-written fixture (check A1)")
row("A-12", [U("Global.AuditHeightRangeTests"), AUD], ["CO-45"])
row("A-16", [U("Diff.CreditConsistencyTests", "FixA.FixCreditNoticesAndTextTests"), AUD], ["CO-45"])
row("A-17", [ESTIMATE, E2E("estimate")], ["CO-48"], "the plan's +/-20 % memory and +/-30 % time (10.3); two adaptive cases are recorded as outside the bound in docs/ACCEPTANCE_THRESHOLDS.md")
row("A-18", [FZ("Audit")], ["CO-45"], "needs Rhino: the line is absent headless")
row("A-19", [FZ("Audit")], ["CO-45"], "needs Rhino: the line is absent headless")
row("A-20", [FZ("Audit")], ["CO-45"], "needs Rhino: the line is absent headless")
row("A-24", [E2E("audit-tutorial"), FZ("Audit")], ["CO-46"])
# ---- 6.3 georeferencing
row("G-01", [U("Qc1.CrsSweepTests", "FixG.CrsDefinitionTests", "Geodesy.GeodesyFixTests", "Geodesy.DatumAreaOfUseTests", "FixI.CrsAboveFiveCentimetresTests"), SWEEP, E2E("crs-info", "crs-info-wkt", "crs-find", "crs-transform", "crs-transform-grid", "crs-transform-utm")])
row("G-02", [RP, E2E("build-solid-cleanwalls-off")], ["CO-31"], "the numpy reference recovers the origin translation from the OBJ and checks every node against it")
row("G-03", [U("FixK.HeightModeNeutralTests", "FixF.DatumCliTests", "FixT.FixTHeightRegionTests", "FixT.FixTWorldNumbersTests"), E2E("height")], ["CO-32", "CO-90", "CO-94"])
row("G-04", [], ["CO-14"])
row("G-05", [SWEEP], ["CO-12", "CO-14"], "the coordinate round trip of every CRS is compared with 1.0.0; the probe itself is Rhino")
row("G-06", [FZ("Core")], ["CO-31"])
row("G-07", [U("Fix.UnitsTests")], ["CO-29", "CO-56"])
row("G-08", [E2E("build-solid-cleanwalls-off"), FZ("Core")], ["CO-7"], "AC-7 (exaggeration) is one line of every verification report")
row("G-09", [U("AnyPlace.PlaceParserTests", "AnyPlace.PlaceResolverTests")], ["AP-2", "AP-3", "CO-104"])
row("G-10", [E2E("datumnotes"), FZ("Geodesy", "Core")])
# ---- 6.4 area of interest
row("B-01", [RP, E2E("build-solid-cleanwalls-off", "estimate"), FZ("Core")], ["CO-7"], "typed and computed rectangles; the drag handles are Rhino")
row("B-02", [U("FixF.AoiShapeTests"), FZ("Core")])
row("B-03", [], ["CO-7", "CO-30"])
row("B-04", [FZ("Core", "Pipeline")], ["CO-7"], "no direct test of whole-tile selection")
row("B-05", [FZ("Core")], ["CO-7"])
row("B-06", [FZ("Pipeline")], ["CO-7"], "multi-area runs are exercised by the fuzz only; creating the Rhino objects is Rhino")
row("B-07", [FZ("Surface")], ["CO-33"])
row("B-08", [U("FixF.GeoJsonTests", "FixI.GeoJsonAntimeridianTests", "FixF.AntimeridianTests"), FZ("IO")], ["CO-35"])
row("B-09", [E2E("estimate"), FZ("Pipeline")], ["CO-7", "CO-48"])
row("B-10", [FZ("Core", "Pipeline")], ["CO-7"])
# ---- 6.5 mosaic
row("T-01", [RP, E2E("golden-seam-build", "golden-adaptive-seam")], note="mosaic placement of tiles of three frames, a missing tile and a nodata block equals the numpy placement node for node")
row("T-02", [FZ("Mosaic")])
row("T-03", [FZ("Mosaic")])
row("T-04", [E2E("audit-tutorial"), FZ("Pipeline", "Audit")])
row("T-05", [FZ("Mosaic")])
row("T-06", [RP, E2E("golden-seam-build")], note="the same tiles read in the opposite order give the same file")
row("T-07", [RP, FZ("Pipeline")])
row("T-08", [], ["CO-80"])
# ---- 6.6 nodata
row("V-01", [RP, E2E("golden-nodata-build")], note="nodata is carried through, never filled, unless a rule says so")
row("V-02", [U("FixF.FillValueTests")])
row("V-03", [FZ("Mosaic")])
row("V-04", [FZ("Mosaic")])
row("V-05", [FZ("Style")], ["CO-81"])
row("V-06", [FZ("Mosaic")])
row("V-07", [E2E("golden-nodata-build"), RP])
# ---- 6.7 surface
row("S-01", [RP, E2E("build-solid-cleanwalls-off")], note="OBJ topology, every source node a vertex at its exact position and height")
row("S-02", [E2E("sensitivity"), FZ("Surface")])
row("S-03", [E2E("build-adaptive-0.05", "build-adaptive-0.05-walls-off", "golden-adaptive-seam"), ESTIMATE])
row("S-04", [FZ("Surface")], ["CO-34"])
row("S-05", [FZ("Surface")], ["CO-33", "CO-49"])
row("S-06", [FZ("Surface"), U("FixF.PointsCliTests")])
row("S-07", [E2E("build-nurbs"), FZ("Surface")], ["CO-59"], "the NURBS patch plan is headless; the NURBS surface itself is Rhino")
row("S-08", [FZ("Surface")])
row("S-09", [FZ("Surface")])
row("S-10", [FZ("Surface")])
row("S-11", [FZ("Surface")])
row("S-12", [RP, E2E("build-solid-cleanwalls-off")], note="vertex heights in the OBJ equal the float32 source heights exactly")
row("S-13", [FZ("Pipeline")])
row("S-14", [FZ("Pipeline"), ESTIMATE])
# ---- 6.8 solid
row("L-01", [RP, E2E("build-solid-cleanwalls-off", "build-solid-default")])
row("L-02", [], ["CO-5", "CO-18"])
row("L-03", [RP, E2E("build-solid-cleanwalls-off")])
row("L-04", [FZ("Surface")], ["CO-5"])
row("L-05", [FZ("Surface")])
row("L-06", [FZ("Surface")])
row("L-07", [E2E("build-solid-default", "build-solid-cleanwalls-off")], note="80,806 faces with clean walls, 82,398 without: the two counts differ by the wall rule")
row("L-08", [FZ("Surface")])
row("L-09", [FZ("Surface", "Pipeline")])
row("L-10", [RP, E2E("build-solid-cleanwalls-off")], note="the volume of the OBJ by the divergence theorem equals the prism volume of the source grid")
row("L-11", [FZ("Surface", "Pipeline")], ["CO-50"])
row("L-12", [U("FixK.BaseLabelCrsTests")])
row("L-13", [E2E("build-solid-cleanwalls-off", "build-solid-default"), FZ("Pipeline")], note="every report prints the terrain-only line")
# ---- 6.9 colour
row("C-01", [FZ("Style")], ["CO-39"])
for i in ("C-02", "C-03", "C-04", "C-05", "C-06", "C-07"):
    row(i, [FZ("Style")], ["CO-38"])
row("C-08", [FZ("Style")], ["CO-25"])
row("C-09", [], ["CO-84"])
row("C-10", [FZ("Style")], ["CO-84"])
row("C-11", [], ["CO-51"])
row("C-12", [FZ("Style")], ["CO-84", "CO-95"])
row("C-13", [FZ("Style")], ["CO-40", "CO-41"])
row("C-14", [E2E("options"), FZ("Style")], ["CO-13"])
# ---- 6.10 derived geometry
row("DG-01", [RP, E2E("contours")], ["CO-11"], "total contour length per level between the two diagonal choices of a numpy marching-triangles reference")
row("DG-02", [E2E("contours"), FZ("Style")], ["CO-11"])
row("DG-03", [RP, FZ("Style")], ["CO-11"], "profile heights equal the TIN of the source grid; the section area above a datum equals the reference's")
row("DG-04", [FZ("Style")])
row("DG-05", [FZ("Style")])
row("DG-06", [FZ("Surface", "Pipeline")], ["CO-35"])
row("DG-07", [FZ("Surface", "Pipeline")], ["CO-35"])
# ---- 6.11 preview
row("P-01", [], ["CO-7", "CO-30", "CO-93"])
row("P-02", [ESTIMATE, E2E("estimate")], ["CO-48"])
row("P-03", [], ["CO-12"])
row("P-04", [], ["CO-36"])
row("P-05", [], ["CO-37"])
row("P-06", [], ["CO-11"])
row("P-07", [], ["CO-85"])
# ---- 6.12 fine-tuning in Rhino
row("F-01", [], ["CO-82", "CO-8"])
row("F-02", [], ["CO-82"])
row("F-03", [U("Fix.HistoryReplayTests", "Fix.PlanUndoTests")], ["CO-30", "CO-25"], "the replay and undo POLICY is tested headless; the document update is Rhino")
row("F-04", [FZ("Pipeline")], ["CO-49"])
row("F-05", [], ["CO-83"])
row("F-06", [], ["CO-38"])
row("F-07", [], ["CO-42", "CO-43"])
row("F-08", [U("Fix.HistoryReplayTests")], ["CO-5", "CO-30"])
row("F-09", [], ["CO-5"], "the self-test runs Boolean unions and differences on the result")
row("F-10", [FZ("Pipeline")], ["CO-25", "CO-57"])
# ---- 6.13 export
row("X-01", [], ["CO-10"])
row("X-02", [E2E("export-all-formats", "contours")], ["CO-10"], "the DXF writer is headless; DWG is Rhino")
row("X-03", [E2E("export-all-formats")], ["CO-10"])
row("X-04", [E2E("export-all-formats", "build-solid-cleanwalls-off")], ["CO-10"])
row("X-05", [E2E("export-all-formats")], ["CO-91"])
row("X-06", [E2E("contours"), RP])
row("X-07", [E2E("build-solid-cleanwalls-off", "export-all-formats"), RP], note="the OBJ is read back and every node compared")
row("X-08", [E2E("build-solid-cleanwalls-off"), U("FixK.ProvenancePathTests")])
row("X-09", [U("Diff.CreditConsistencyTests")], ["CO-10"])
# ---- 6.14 verification
row("Q-01", [RP, E2E("build-solid-cleanwalls-off", "build-adaptive-0.05")], note="AC-1: every source node is a vertex at its exact height")
row("Q-02", [RP, E2E("build-solid-cleanwalls-off")], note="AC-6 topology: every edge in two faces, Euler 2")
row("Q-03", [RP, E2E("build-solid-cleanwalls-off")], note="AC-6 volume: independent calculation")
row("Q-04", [E2E("golden-seam-build", "golden-adaptive-seam")])
row("Q-05", [E2E("build-solid-cleanwalls-off", "build-solid-default"), U("FixK.ReproducibleBuildTests")], note="AC-8: a second build with another thread count gives the same hash in every verified build")
row("Q-06", [E2E("export-all-formats", "build-solid-cleanwalls-off")], ["CO-92"])
row("Q-07", [E2E("build-solid-cleanwalls-off")])
row("Q-08", [E2E("build-solid-cleanwalls-off", "build-solid-default")])
row("Q-09", [COV + "TheBuiltInSelfTestPassesOnThePlansAnalyticSurfaces"], ["CO-5"], "the headless self-test; the Rhino half is CO-5")
row("Q-10", [E2E("known-answer"), COV + "TheKnownAnswerLibraryPassesOnItsAnalyticSurfaces"])
# ---- 6.15 performance
row("Z-01", [E2E("build-solid-cleanwalls-off"), FZ("Core")], note="AC-8 rebuilds with 1 thread and with 4 and compares hashes in every verified build")
row("Z-02", [FZ("Pipeline"), ESTIMATE], ["CO-48"])
row("Z-03", [CANCEL, U("Fix.ThreadingAndDisposeTests")], ["CO-7", "CO-18"], "cancel latency at most 1 s (the median of four cancel moments; the benchmark project is strict)")
row("Z-04", [FZ("Core")], ["CO-13", "CO-55"])
row("Z-05", [], ["CO-86"])
row("Z-06", [FZ("Surface")])
row("Z-07", [FZ("Pipeline"), ESTIMATE], ["CO-53"])
row("Z-08", [FZ("IO", "Pipeline"), U("FixAA.Jp2HostileTests")])
# ---- 6.16 integration
row("N-01", [U("Fix.OptionNamesTests", "Fix.OptionCycleTests")], ["CO-19", "CO-24", "CO-27", "CO-107", "CO-108", "CO-109", "CO-110"])
row("N-02", [U("Fix.ScriptSyncTests")])
row("N-03", [], ["CO-16"])
row("N-04", [U("FixI.ServerRootTests", "FixF.ServerSurfaceTests")])
row("Y-01", [U("Qc4.SettingsCommandTests"), E2E("options")], ["CO-13", "CO-55"])
row("Y-02", [U("Install.InstallTests", "FixG.PackageLayoutTests", "FixW.FixWFolderTests")], ["CO-2", "CO-3", "CO-4", "CO-96", "CO-97"])
row("Y-03", [U("Qc1.TutorialTests"), E2E("manual-en")], ["CO-8", "CO-62"])
row("Y-04", [U("Global.GlobalLocalisationGuardTests", "FixG.FrenchOutputTests", "Ux.LiteralEnglishGuardTests")], ["CO-17"])
row("Y-05", [FZ("Style")], ["CO-17", "CO-40", "CO-41"], "the colour-vision and grayscale maths is headless; keyboard use and 150 % scaling are Rhino")
row("Y-06", [U("FixA.FixNetworkTests", "Env.EnvServiceTests")], ["CO-54"])


# ---- fix round U (QC-7 m-10): the tests that exist in FixM, Golden, Property and FixU and that this map did not name. Names are found by scanning the test sources, so a renamed test breaks the generator, not the gate.
def _scan(rel_glob, cls):
    import glob
    for f in glob.glob(os.path.join(ROOT, rel_glob), recursive=True):
        text = open(f, encoding="utf-8").read()
        m = re.search(r"namespace ([\w.]+);", text)
        for c in re.finditer(r"public (?:sealed )?class (\w+)", text):
            if c.group(1) == cls:
                body = text[c.end():]
                nxt = re.search(r"public (?:sealed )?class \w+", body)
                body = body[:nxt.start()] if nxt else body
                found = []
                for mm in re.finditer(r"public void (\w+)\(", body):
                    before = re.sub(r"//[^\n]*", "", body[:mm.start()])
                    k = max(before.rfind("}"), before.rfind(";"))
                    attrs = before[k + 1:]
                    if "[Fact" in attrs or "[Theory" in attrs or "[SkippableFact" in attrs:
                        found.append(mm.group(1))
                return m.group(1), found
    raise SystemExit("no test class " + cls)


def named(project_glob, cls, *subs):
    """Tests of a class whose method name contains one of the words (every method of the class when none is given); at least one must exist."""
    ns, methods = _scan(project_glob, cls)
    out = [ns + "." + cls + "." + m for m in methods if not subs or any(x in m for x in subs)]
    if not out:
        raise SystemExit("no test of %s matches %s" % (cls, subs))
    return out


def FM(cls, *subs):
    return named("tests/Terra.Tests.Unit/FixM/*.cs", cls, *subs)


def FU(cls, *subs):
    return named("tests/Terra.Tests.Unit/FixU/*.cs", cls, *subs)


def GD(cls, *subs):
    return named("tests/Terra.Tests.Golden/*.cs", cls, *subs)


def PR(cls, *subs):
    return named("tests/Terra.Tests.Property/*.cs", cls, *subs)


TM = "FixUTerrainMapsTests"
SE = "FixUSurfaceExtrasTests"
SS = "FixUStyleStoreTests"
AU = "FixUAuditTests"
AR = "FixUAreaTests"
MX = "FixUMixedSystemsTests"
MI = "FixUMiscTests"
NU = "FixUNurbsTests"

EXTRA = {
    "I-01": FU(AU, "AFolderIsScanned"),
    "I-02": GD("Gd1Tests", "T_I02"),
    "I-04": FU(SS, "TheTileNameParser"),
    "I-05": FM("MosaicTests", "TileMetadata_"),
    "I-06": FU(AU, "TheProductGuard"),
    "S-06": FU(MI, "PointCloudInput", "ATerrainBuiltFromTheGroundPoints"),
    "L-07": FM("SurfaceCoreTests", "Solid_FlatBase", "Solid_VolumeDoesNotDepend"),
    "I-08": FU(MI, "PointCloudInput", "ATerrainBuiltFromTheGroundPoints"),
    "I-10": FU(SS, "TheChecksum") + FU(AU, "EveryFileIsChecksummed"),
    "I-11": FM("MosaicTests", "AWindowReadOfTheMosaic") + GD("Gd8LargeMosaicTests"),
    "I-12": FM("SessionToolsTests", "Recent_"),
    "I-13": FM("MosaicTests", "OverlapWithNoRule_") + GD("Gd9Gd10Tests", "AOneNodeOverlap"),
    "A-01": FU(AU, "ATruncatedFile"),
    "A-02": GD("Gd5MosaicTraps", "TilesInDifferentZones") + FU(MX, "E1210", "CoordinateSystems"),
    "A-03": GD("Gd5MosaicTraps", "TilesInDifferentVerticalDatums") + FU(MX, "NavdAgainst", "WorldGeoid", "TwoTilesOfTheSameName", "ThreeSystems", "ATileThatStatesNoHeightSystem", "TheSameHeightSystem", "TheFrenchText", "AMessageWithNoNames", "TheAuditOfTwoGeoTiffs", "TheBuildOfTwoGeoTiffs") + FU("FixUNeutralityTests"),
    "A-04": GD("Gd5MosaicTraps", "ATileOnAnotherStep"),
    "A-05": FU(AU, "PlacementAgreement"),
    "A-06": GD("Gd9Gd10Tests"),
    "A-07": GD("Gd5MosaicTraps", "ATileOffTheGrid"),
    "A-08": GD("FixQAuditTests") + FM("MosaicTests", "AMissingTile_") + GD("Gd8LargeMosaicTests", "AMosaicWithMissingTiles"),
    "A-09": FM("MosaicTests", "OverlapWithNoRule_"),
    "A-10": GD("FixQAuditTests", "ASeam", "AJump", "ASmoothShortSeam") + FM("MosaicTests", "SeamStatistics_"),
    "A-11": FM("Original100SampleTests", "TheNodataCensus") + GD("Gd4NodataTests"),
    "A-13": GD("Gd3CliffTests", "ATallThinWall"),
    "A-14": FU(AU, "TheWaterCheck"),
    "A-15": FU(AU, "TheCaptureCensus"),
    "A-21": FU(AU, "TilesOfTwoTerritories"),
    "A-23": FU(AU, "EveryFileIsChecksummed"),
    "A-24": FU(AU, "TheAuditSheet"),
    "G-06": PR("GeometryPropertyTests", "RotationScaleAndOffset") + FM("VerifierFaultTests", "ARotatedAndScaledModel"),
    "G-08": FU(MI, "TheModelTransform", "AnExaggeratedModel") + FU(TM, "LayerNames_") + FM("VerifierFaultTests", "AC7_"),
    "B-04": FU(AR, "TheWholeMosaicArea"),
    "B-05": FU(AR, "ABuffer_", "TheColoursAtTheEdge"),
    "B-07": FU(AR, "ADetailZone"),
    "B-09": FU(AR, "TheAreaStatistics"),
    "B-10": FU(AR, "SavedAreas_"),
    "T-01": FM("MosaicTests", "FourAdjacentTiles_") + PR("GeometryPropertyTests", "AMosaicOfAnyTiling"),
    "T-02": FM("MosaicTests", "ResamplePolicies_") + PR("GeometryPropertyTests", "ResamplingOntoTheSameLattice") + GD("Gd5MosaicTraps"),
    "T-03": FM("MosaicTests", "OverlapRules_"),
    "T-04": FU(AU, "TheProductGuard"),
    "T-05": FM("MosaicTests", "SeamBlending_"),
    "T-06": FM("MosaicTests", "FourAdjacentTiles_"),
    "V-01": FM("SurfaceCoreTests", "ExactGrid_ANodataNode") + GD("Gd4NodataTests"),
    "V-03": FM("GapFillTests", "Nodata_Interpolate_", "Idw_", "TinAndMinimumCurvature_"),
    "V-04": FM("GapFillTests", "FillFromAnotherSource_"),
    "V-06": FU(SE, "SeaLevelDetection"),
    "V-07": GD("Gd4NodataTests"),
    "S-01": FM("SurfaceCoreTests", "ExactGrid_") + PR("GeometryPropertyTests", "TheExactGrid_") + GD("Gd2AnalyticTests"),
    "S-02": GD("Gd2AnalyticTests", "TheThreeDiagonalRules") + GD("Gd3CliffTests", "ADiagonalCliff"),
    "S-03": FM("SurfaceCoreTests", "Tin_") + PR("GeometryPropertyTests", "TheAdaptiveTin_") + GD("Gd2AnalyticTests", "TheAdaptiveSolid"),
    "S-04": FU(SS, "ABreakLine_"),
    "S-05": FM("TileSplitTests", "Redetail_"),
    "S-07": FU(NU),
    "S-08": FU(SE, "TheControlSurface_"),
    "S-09": FU(SE, "TheQuadMesh"),
    "S-10": FU(SE, "Smoothing_", "GaussianSmoothing", "MedianSmoothing", "LaplacianSmoothing", "TheSmoothingReport"),
    "S-11": FU(SE, "MeshQuality_"),
    "S-13": FU(SE, "TheLodSet", "ALodSet"),
    "S-14": FM("SurfaceCoreTests", "ExactGrid_RefusesAMeshAboveTheFaceBudget"),
    "L-01": FM("SurfaceCoreTests", "Solid_FlatBase") + GD("Gd2AnalyticTests"),
    "L-03": FM("SurfaceCoreTests", "Solid_DefaultBase", "Solid_BaseElevationAtOrAbove"),
    "L-04": FU(SE, "AShell_"),
    "L-05": FU(SE, "APlinth_"),
    "L-06": FU(SE, "ASteppedBase_"),
    "L-08": FM("TileSplitTests", "Partition_", "TileSolids_", "Keys_"),
    "L-09": FM("PrinterReadinessTests") + FU("FixUCliTests", "AScalePercent", "AThirtyMetre"),
    "L-10": FM("VerifierFaultTests", "AC6_"),
    "L-11": FU(SE, "CutAndFill_"),
    "L-13": FM("VerifierFaultTests", "AC9_"),
    "C-01": FM("ColorRampTests", "Ramp_", "Presets_", "RampDefinition_"),
    "C-02": FM("ColorRampTests", "Ramp_Banded") + FU(TM, "HypsometricVertexColours"),
    "C-03": FU(TM, "SlopeOfATiltedPlane", "SlopeClasses_", "TheSlopeMap"),
    "C-04": FU(TM, "AspectOfATiltedPlane", "AspectOfFlatGround", "TheAspectMap", "TheFourCardinalAspects"),
    "C-05": FU(TM, "HillshadeOf", "MultiDirectionalHillshade", "HypsometricColoursWithHillshade"),
    "C-06": FU(TM, "ABowl_", "ASaddle_", "ACylinderRoof_", "ACone_", "CurvatureOfAPlane_", "CurvatureColours_", "TheCurvatureMapOf", "TheRecolourPath"),
    "C-07": FU(TM, "HypsometricVertexColours", "TheColourOfEveryMode", "TheRecolourPath", "TheAspectMap", "TheSlopeMap"),
    "C-08": FU(SS, "ThePlanarUv", "SamplingATexture", "DrapingATexture", "AGreatTerrain"),
    "C-10": FU(TM, "WaterNearTheLevel", "WaterColouring"),
    "C-12": FU(TM, "LayerNames_", "TheStandardLayerTree", "ACustomLayerTree"),
    "C-13": FM("ColorRampTests", "ColourVision", "RampCheck_"),
    "C-14": FU(SS, "AStylePreset_", "EveryBundledPreset"),
    "DG-01": FM("DerivedGeometryTests", "Contours_") + PR("DerivedPropertyTests"),
    "DG-02": FU(SS, "ContourLabels_", "ContourLabelText_"),
    "DG-03": FM("DerivedGeometryTests", "Section_"),
    "DG-04": FM("DerivedGeometryTests", "Summits_", "SpotHeights_", "UserSpotHeights_"),
    "DG-05": FM("DerivedGeometryTests", "Grid_", "GridInterval_"),
    "DG-06": FU(SS, "AFootprintOn", "AFootprintPartly"),
    "DG-07": FU("FixUCoverageTests"),
    "F-04": FM("TileSplitTests", "Redetail_"),
    "F-10": FU("FixUSnapshotTests"),
    "X-02": PR("ExchangePropertyTests", "SingleAndTextFormats"),
    "X-03": FM("WriterRoundTripTests", "Step_", "Iges_"),
    "X-04": FM("WriterRoundTripTests", "ThreeMf_", "Fbx_") + PR("ExchangePropertyTests"),
    "X-05": PR("ExchangePropertyTests", "TheElevationFile_"),
    "X-07": PR("ExchangePropertyTests", "LosslessFormats"),
    "Q-01": FM("VerifierFaultTests", "AC1_") + PR("GeometryPropertyTests", "AnySingleDamagedTopVertex"),
    "Q-02": FM("VerifierFaultTests", "AFlippedFace_", "ADroppedVertex_", "ADuplicatedNode_"),
    "Q-03": FM("VerifierFaultTests", "AC6_") + FM("Original100SampleTests", "TheSampleSolid"),
    "Q-04": FM("VerifierFaultTests", "AC3_"),
    "Q-05": FM("VerifierFaultTests", "AC8_") + PR("GeometryPropertyTests", "AnySingleCoordinateChange"),
    "Q-06": PR("ExchangePropertyTests", "ARoundTrippedFile"),
    "Z-01": FU(MI, "ParallelLoops_", "TheSurfaceTheColours"),
    "Z-06": FU(SE, "TheChunkPlan", "AnExactBuildInBlocks", "AnAdaptiveBuildInBlocks"),
}

for _id, _names in EXTRA.items():
    _tests, _rhino, _note = M[_id]
    M[_id] = (list(_tests) + [n for n in _names if n not in _tests], _rhino, _note)

# the matrix named estimate tests for S-03 (adaptive TIN) and the printer's size rule: they do not test those; the named tests above do
for _id in ("S-03",):
    _t, _r, _n = M[_id]
    M[_id] = ([t for t in _t if "Estimate" not in t and "estimate" not in t], _r, "adaptive TIN: the error bound at every node is tested directly (FixM, Golden, Property); the differential scenarios prove it is unchanged")


# ------------------------------------------------------------------ read the plan matrix
def plan_ids():
    rows = []
    with open(MATRIX, encoding="utf-8") as f:
        for line in f:
            m = re.match(r"^\| ([A-Z]{1,2}-\d{2}) \| ([MSC]) \| ([^|]+) \| ([^|]*) \| [TCPN] \|", line)
            if m:
                rows.append((m.group(1), m.group(2), m.group(3).strip()))
    return rows


SECTIONS = [("I", "6.1"), ("A", "6.2"), ("G", "6.3"), ("B", "6.4"), ("T", "6.5"), ("V", "6.6"), ("S", "6.7"), ("L", "6.8"), ("C", "6.9"), ("DG", "6.10"), ("P", "6.11"),
            ("F", "6.12"), ("X", "6.13"), ("Q", "6.14"), ("Z", "6.15"), ("N", "6.16"), ("Y", "6.16")]


def section(i):
    p = i.split("-")[0]
    return dict(SECTIONS)[p]


def basis_of(tests, rhino):
    b = []
    if any(t.startswith("Terra.Tests.") and not t.startswith("Terra.Tests.Differential.") and "RefPyTests" not in t for t in tests):
        b.append("unit")
    if any("RefPyTests" in t for t in tests):
        b.append("reference")
    if any(t.startswith("Terra.Tests.Differential.") for t in tests):
        b.append("differential")
    if rhino:
        b.append("rhino")
    return b


def build():
    ids = plan_ids()
    assert len(ids) == 174, len(ids)
    missing = [i for i, _, _ in ids if i not in M]
    extra = [i for i in M if i not in {x for x, _, _ in ids}]
    if missing or extra:
        raise SystemExit("mapping differs from the plan: missing %s, extra %s" % (missing, extra))
    out = []
    for i, pri, title in ids:
        tests, rhino, note = M[i]
        seen = []
        for t in tests:
            if t not in seen:
                seen.append(t)
        b = basis_of(seen, rhino)
        entry = {"id": i, "section": section(i), "priority": pri, "title": title, "basis": b, "tests": seen, "rhino": rhino}
        if not seen:
            entry["rhinoOnly"] = True
        if note:
            entry["note"] = note
        out.append(entry)
    doc = {"version": 1, "schema": 1,
           "source": "docs/plan/Terrain_Plugin_Plan_1.pdf, feature tables of sections 6.1 to 6.16 (174 IDs; the IDs, priorities and titles are those of docs/recovered_1.0.0/PLAN_REQUIREMENTS_MATRIX.md)",
           "gate": "tests/Terra.Tests.Unit/FixN/PlanTraceabilityGateTests.cs",
           "ids": out}
    return doc


def markdown(doc):
    ids = doc["ids"]
    n = len(ids)
    has = lambda e, k: k in e["basis"]
    unit_ref = [e for e in ids if has(e, "unit") or has(e, "reference")]
    diff_only = [e for e in ids if not (has(e, "unit") or has(e, "reference")) and has(e, "differential")]
    rhino_only = [e for e in ids if e.get("rhinoOnly")]
    L = []
    L.append("# Plan traceability: every requirement of the plan, the tests that protect it")
    L.append("")
    L.append("Generated by `scripts/gen_plan_traceability.py` into `docs/traceability.json` (the matrix, read by the gate test `PlanTraceabilityGateTests`) and this page. The gate fails the build when a named test does not exist, when an")
    L.append("owner-run step (`CO-n` of `docs/RHINO_VERIFICATION.md`) does not exist, when an [M] requirement has no test and no owner-run step, when a requirement is missing, duplicated or has a different priority than the plan, and when this page's totals are stale.")
    L.append("")
    L.append("Totals: **%d** plan IDs. With a unit or reference test: **%d**. Only the differential comparison with the recovered 1.0.0 binaries (it proves \"unchanged\", not \"right\"): **%d**. Owner-run Rhino step only: **%d**." % (n, len(unit_ref), len(diff_only), len(rhino_only)))
    L.append("")
    L.append("Basis legend: **unit** a unit test of the behaviour; **reference** the independent numpy reference (`tests/Terra.RefPy`); **differential** `tests/Terra.Tests.Differential` (the recovered 1.0.0 binaries and the rebuilt tree run side by side: a regression net); **rhino** a numbered step the owner runs in Rhino 8.")
    L.append("")
    L.append("## Owner-run Rhino steps with no automated test (%d)" % len(rhino_only))
    L.append("")
    for e in rhino_only:
        L.append("- %s [%s] %s: %s" % (e["id"], e["priority"], e["title"], ", ".join(e["rhino"])))
    L.append("")
    L.append("## Differential-only IDs: a unit-level test is wanted (%d)" % len(diff_only))
    L.append("")
    L.append(", ".join("%s [%s]" % (e["id"], e["priority"]) for e in diff_only))
    L.append("")
    L.append("## Every ID")
    L.append("")
    L.append("| ID | Pri | Title | Basis | Owner-run steps |")
    L.append("|---|---|---|---|---|")
    for e in ids:
        L.append("| %s | %s | %s | %s | %s |" % (e["id"], e["priority"], e["title"].replace("|", "/"), ", ".join(e["basis"]) or "-", ", ".join(e["rhino"]) or "-"))
    L.append("")
    return "\n".join(L)


def main():
    doc = build()
    js = json.dumps(doc, indent=1, ensure_ascii=False) + "\n"
    md = markdown(doc)
    if "--check" in sys.argv:
        ok = os.path.exists(OUT_JSON) and open(OUT_JSON, encoding="utf-8").read() == js and os.path.exists(OUT_MD) and open(OUT_MD, encoding="utf-8").read() == md
        print("up to date" if ok else "OUT OF DATE: run python3 scripts/gen_plan_traceability.py")
        return 0 if ok else 1
    with open(OUT_JSON, "w", encoding="utf-8", newline="\n") as f:
        f.write(js)
    with open(OUT_MD, "w", encoding="utf-8", newline="\n") as f:
        f.write(md)
    print("wrote %s and %s (%d IDs)" % (OUT_JSON, OUT_MD, len(doc["ids"])))
    return 0


if __name__ == "__main__":
    sys.exit(main())
