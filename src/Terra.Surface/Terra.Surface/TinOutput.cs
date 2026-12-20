using System;
using System.Collections.Generic;

namespace Terra.Surface;

internal sealed class TinOutput
{
	public byte[] State = Array.Empty<byte>();

	public int[] Triangles = Array.Empty<int>();

	public long Faces;

	public int Vertices;

	public double NextExcess;

	public double NextError;

	public bool Converged;

	public List<(int a, int b)> SkippedConstraints = new List<(int, int)>();

	public int InsertedByGreedy;

	public long InitialFaces;
}
