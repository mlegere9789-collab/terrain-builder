"""Drive the plug-in's commands from a Rhino Python script (plan N-01, N-02): every setting is a command option, so a macro is enough.

Run inside Rhino 8 (Script Editor, Python 3).
"""
import rhinoscriptsyntax as rs

# list every setting and its value
rs.Command("-_TerrainSet List Enter", False)
# change settings by name, then build with the current defaults
rs.Command("-_TerrainSet Surface.MaxError=0.02 Solid.CleanWalls=yes Enter", False)
rs.Command("-_TerrainBuild Mode AdaptiveTin Enter", False)
