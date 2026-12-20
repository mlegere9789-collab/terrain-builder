using Rhino.Geometry;

namespace Terra.RhinoBuild;

public sealed record RhinoExportObject(string Part, GeometryBase Geometry, int TopTriangles, double EffectiveError);
