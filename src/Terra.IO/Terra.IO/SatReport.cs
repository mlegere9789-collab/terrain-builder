using System.Collections.Generic;

namespace Terra.IO;

public sealed record SatReport(int Bodies, int Lumps, int Shells, int Faces, int Loops, int Coedges, int Edges, int Vertices, int Points, int BoundaryEdges, int NonManifoldEdges, int Euler, bool Closed, double SignedVolume, double MaxPlaneDeviation, IReadOnlyList<string> Errors)
{
	public bool Valid => Errors.Count == 0;
}
