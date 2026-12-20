using System.Collections.Generic;

namespace Terra.IO;

public sealed record FbxReport(int Version, bool Binary, double UnitScaleFactor, int UpAxis, int Geometries, int Models, int Materials, bool HasColors, int Vertices, int Triangles, int Connections, IReadOnlyList<string> Errors)
{
	public bool Valid => Errors.Count == 0;
}
