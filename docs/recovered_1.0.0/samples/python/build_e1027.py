"""Build and verify the E-1027 example from Python (plan N-02).

Works in Rhino 8's Python 3 script editor (CPython with pythonnet) and in any Python that has pythonnet:
    import clr
    clr.AddReference("<folder with the plug-in>/Terra.Pipeline.dll")
Only simple types cross the boundary, so IronPython 2.7 works the same way.
"""
import os
import sys

plugin_dir = sys.argv[1] if len(sys.argv) > 1 else os.environ.get("TERRAIN_BUILDER_DIR", ".")
out_dir = sys.argv[2] if len(sys.argv) > 2 else os.path.join(os.path.expanduser("~"), "terrain-out")

try:
    from pythonnet import load
    load("coreclr")                       # not needed inside Rhino, where the runtime is already loaded
except Exception:
    pass
import clr
sys.path.append(plugin_dir)
clr.AddReference(os.path.join(plugin_dir, "Terra.Pipeline.dll"))
from Terra.Pipeline import TerraApi

tiff = sys.argv[3] if len(sys.argv) > 3 else os.path.join(plugin_dir, "tutorial", "E-1027_MNT_300m.tif")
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
