#!/usr/bin/env python3
"""Opens the city exports with independent readers (one-off check, not part of the test suite).

pip install ezdxf trimesh ifcopenshell cjio
Usage: python3 scripts/validate_city_exports.py DIR
DIR holds city.dxf, city.obj, city.glb, city.gltf, city.ifc and city.city.json written by TerrainCityExport (or by the test
`CityExportTests`). Prints one line per format and exits 1 on any failure.
"""
import json, os, sys

d = sys.argv[1] if len(sys.argv) > 1 else '.'
bad = 0

def report(ok, text):
    global bad
    print(('OK   ' if ok else 'FAIL ') + text)
    bad += 0 if ok else 1

try:
    import ezdxf
    doc = ezdxf.readfile(os.path.join(d, 'city.dxf'))
    audit = doc.audit()
    faces = [e for e in doc.modelspace() if e.dxftype() == '3DFACE']
    report(len(audit.errors) == 0 and len(faces) > 0, 'DXF (ezdxf): %d faces, %d audit errors' % (len(faces), len(audit.errors)))
except Exception as e:
    report(False, 'DXF: %s' % e)
try:
    import trimesh
    for f in ('city.obj', 'city.glb', 'city.gltf'):
        scene = trimesh.load(os.path.join(d, f), force='scene')
        n = sum(len(g.faces) for g in scene.geometry.values())
        report(n > 0, '%s (trimesh): %d triangles in %d meshes' % (f, n, len(scene.geometry)))
except Exception as e:
    report(False, 'OBJ/glTF: %s' % e)
try:
    import ifcopenshell, ifcopenshell.geom
    ifc = ifcopenshell.open(os.path.join(d, 'city.ifc'))
    settings = ifcopenshell.geom.settings()
    n = 0
    for el in ifc.by_type('IfcProduct'):
        if el.Representation:
            ifcopenshell.geom.create_shape(settings, el)
            n += 1
    report(ifc.schema == 'IFC4' and n > 0, 'IFC (IfcOpenShell): schema %s, %d buildings, geometry of %d products' % (ifc.schema, len(ifc.by_type('IfcBuilding')), n))
except Exception as e:
    report(False, 'IFC: %s' % e)
try:
    cj = json.load(open(os.path.join(d, 'city.city.json')))
    import subprocess
    out = subprocess.run(['cjio', os.path.join(d, 'city.city.json'), 'info'], capture_output=True, text=True)
    report(cj['version'] == '1.1' and 'CityObjects' in out.stdout, 'CityJSON (cjio info): %d objects' % len(cj['CityObjects']))
except Exception as e:
    report(False, 'CityJSON: %s' % e)
sys.exit(1 if bad else 0)
