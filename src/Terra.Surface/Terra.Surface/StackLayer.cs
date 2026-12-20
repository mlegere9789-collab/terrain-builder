using System.Collections.Generic;

namespace Terra.Surface;

public sealed record StackLayer(int Index, double Z0, double Z1, double Thickness, int CellCount, double Area, IReadOnlyList<Outline2D> Outlines, double[] Vertices, int[] Triangles)
{
	public double Volume => Area * Thickness;
}
