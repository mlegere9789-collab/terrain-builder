"""Build and verify the E-1027 example from Python (plan N-02).

Works in Rhino 8's Python 3 script editor (CPython with pythonnet) and in any Python that has pythonnet:
    python build_e1027.py <package folder> [<output folder> [<elevation file>]]

<package folder> is the unzipped offline folder (the one that holds net7.0/, cli/, tutorial/ and terra.exe): the script takes the libraries from its net7.0 folder (or cli/)
and the sample elevation file from its tutorial folder. The folder can also be given in the variable TERRAIN_BUILDER_DIR.
    python build_e1027.py --where <package folder>      prints the two files it would use and exits (0 when both exist), without loading anything

Only simple types cross the boundary, so IronPython 2.7 works the same way.
"""
import os
import sys


def locate(package_dir):
    """The library folder and the tutorial file of an unzipped package, or of a plug-in folder that holds both."""
    candidates = [os.path.join(package_dir, "net7.0"), os.path.join(package_dir, "cli"), package_dir]
    lib_dir = next((d for d in candidates if os.path.isfile(os.path.join(d, "Terra.Pipeline.dll"))), candidates[0])
    tutorials = [os.path.join(package_dir, "tutorial", "E-1027_MNT_300m.tif"), os.path.join(lib_dir, "tutorial", "E-1027_MNT_300m.tif")]
    tif = next((t for t in tutorials if os.path.isfile(t)), tutorials[0])
    return lib_dir, tif


if len(sys.argv) > 1 and sys.argv[1] == "--where":
    where_lib, where_tif = locate(sys.argv[2] if len(sys.argv) > 2 else os.environ.get("TERRAIN_BUILDER_DIR", "."))
    print(os.path.join(where_lib, "Terra.Pipeline.dll"))
    print(where_tif)
    sys.exit(0 if os.path.isfile(os.path.join(where_lib, "Terra.Pipeline.dll")) and os.path.isfile(where_tif) else 1)

package_dir = sys.argv[1] if len(sys.argv) > 1 else os.environ.get("TERRAIN_BUILDER_DIR", ".")
out_dir = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.expanduser("~"), "terrain-out")
plugin_dir, default_tiff = locate(package_dir)

try:
    from pythonnet import load
    load("coreclr")                       # not needed inside Rhino, where the runtime is already loaded
except Exception:
    pass
import clr
sys.path.append(plugin_dir)
clr.AddReference(os.path.join(plugin_dir, "Terra.Pipeline.dll"))
from Terra.Pipeline import TerraApi

tiff = sys.argv[3] if len(sys.argv) > 3 else default_tiff
job = TerraApi.NewJob()
TerraApi.AddSource(job, tiff)
TerraApi.SetRectangle(job, 1059242.0, 6305757.0, 1059342.0, 6305857.0)   # Lambert-93, the 100 m square around the villa
err = TerraApi.Set(job, "Surface.Mode=ExactGrid;Solid.Enabled=true;AcknowledgeAllWarnings=true;Style.ContourInterval=0")
if err:
    raise SystemExit(err)

for line in TerraApi.Audit(job):
    print(line)
summary = TerraApi.Build(job, out_dir, "obj,stl")
print("status:", summary.Status, "| verified:", summary.Verified, "| faces:", summary.Faces, "| hash:", summary.GeometryHash)
for f in summary.Files:
    print("wrote", f)
print("report:", summary.ReportPath)
sys.exit(0 if summary.Verified else 1)
