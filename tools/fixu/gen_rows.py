#!/usr/bin/env python3
"""Writes the rows FFIXU-01.. of docs/traceability_expansion.json from the tests of tests/Terra.Tests.Unit/FixU (every public test method belongs to exactly one row). Idempotent.
Run from the repository root:  python3 tools/fixu/gen_rows.py"""
import glob
import json
import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
PATH = os.path.join(ROOT, "docs", "traceability_expansion.json")
FOLDER = os.path.join(ROOT, "tests", "Terra.Tests.Unit", "FixU")


def methods():
    out = []
    for f in sorted(glob.glob(os.path.join(FOLDER, "*Tests.cs"))):
        text = open(f, encoding="utf-8").read()
        for m in re.finditer(r"public void (\w+)\(", text):
            cls = re.findall(r"public (?:sealed )?class (\w+)", text[:m.start()])[-1]
            out.append((cls, m.group(1)))
    return out


# (id, feature, predicate(class, method))
ROWS = [
    ("FFIXU-01", "QC-7 M-1: the error for tiles in different height systems names the systems that were found (code and name), the tiles that carry each, in English and French, for any country; no French or Corsican word reaches another country's user; the guards that would have seen it",
     lambda c, m: c == "FixUNeutralityTests" or (c == "FixUMixedSystemsTests" and "E1210" not in m and "CoordinateSystems" not in m)),
    ("FFIXU-02", "QC-7 m-1: terra audit writes its sheet to the current folder (named after the data) or where --out says, never to a fixed name in the temporary folder",
     lambda c, m: c == "FixUCliTests" and m.startswith("Audit_")),
    ("FFIXU-03", "QC-7 m-2: tiles in different coordinate systems are refused with E1210 (naming both systems), in the mosaic and on the Mosaic row of the audit, in the language of the run",
     lambda c, m: c == "FixUMixedSystemsTests" and ("E1210" in m or "CoordinateSystems" in m)),
    ("FFIXU-04", "QC-7 m-4 to m-8: the style usage is a form the command accepts, contours at an interval of 0 are refused (E1282) and list --interval, the printer scale keeps two significant digits, the datumnotes help names no country, the plan of a plant request is French in a French run",
     lambda c, m: c == "FixUCliTests" and not m.startswith("Audit_")),
    ("FFIXU-05", "QC-7 m-9: every command refuses an unknown option with its usage (E1280), no command makes a file or folder named like an option (E1281), materials bake and sky take --out, the option vocabulary is the source's",
     lambda c, m: c == "FixUOptionSweepTests"),
    ("FFIXU-06", "QC-7 M-2: known-answer tests of slope, aspect, hillshade, curvature, vertex colours, water and layer names (planes, paraboloids, cylinders and cones with hand-derived values); the recolour path no longer swaps convex and concave",
     lambda c, m: c == "FixUTerrainMapsTests"),
    ("FFIXU-07", "QC-7 M-2: known-answer tests of the surface and solid extras: quad mesh, control surface, smoothing, mesh quality, shell, plinth, stepped base, cut and fill, sea level, chunked build, LOD set, NURBS patches, terrain under buildings",
     lambda c, m: c in ("FixUSurfaceExtrasTests", "FixUNurbsTests", "FixUCoverageTests")),
    ("FFIXU-08", "QC-7 M-2: known-answer tests of texture draping and UV, style presets, contour labels, footprints, break lines, the tile-name parser and the SHA-256 checksum",
     lambda c, m: c == "FixUStyleStoreTests"),
    ("FFIXU-09", "QC-7 M-2: audit rules with real GeoTIFF tiles and sidecars: placement agreement, product guard, territories, water check, capture dates, integrity, hashes, folder import, the audit sheet",
     lambda c, m: c == "FixUAuditTests"),
    ("FFIXU-10", "QC-7 M-2: area tools: whole tiles, buffer, detail zones, preview statistics, saved areas",
     lambda c, m: c == "FixUAreaTests"),
    ("FFIXU-11", "QC-7 m-10: vertical exaggeration, deterministic parallel loops, point-cloud input by area and class, the snapshot of the source heights",
     lambda c, m: c in ("FixUMiscTests", "FixUSnapshotTests")),
    ("FFIXU-12", "Fix round U records: message codes, manual, differences against 1.0.0, the round document, the rows of this file",
     lambda c, m: c == "FixUDocsTests"),
]


def main():
    ms = methods()
    d = json.load(open(PATH, encoding="utf-8"))
    d["rows"] = [r for r in d["rows"] if not r["id"].startswith("FFIXU-")]
    used = set()
    for rid, feature, pred in ROWS:
        tests = sorted("Terra.Tests.FixU.%s.%s" % (c, m) for c, m in ms if pred(c, m))
        assert tests, rid
        for t in tests:
            assert t not in used, "named twice: " + t
            used.add(t)
        d["rows"].append({"id": rid, "module": "FIX-U", "feature": feature, "tests": tests})
    missing = ["%s.%s" % x for x in ms if "Terra.Tests.FixU.%s.%s" % x not in used]
    assert not missing, missing
    open(PATH, "w", encoding="utf-8", newline="").write(json.dumps(d, ensure_ascii=False, indent=1))
    print("wrote", len(ROWS), "rows,", len(used), "tests")


if __name__ == "__main__":
    main()
