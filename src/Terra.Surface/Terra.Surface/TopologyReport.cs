namespace Terra.Surface;

public sealed record TopologyReport(bool EdgeManifold, bool Oriented, bool Closed, int Components, long Vertices, long Edges, long Faces, long EulerCharacteristic, long DegenerateTriangles, long DuplicateVertices, long UnusedVertices, double SignedVolume, long NonManifoldVertices = 0L)
{
	public bool IsValidSolid
	{
		get
		{
			if (Closed && EdgeManifold && Oriented && Components >= 1 && DegenerateTriangles == 0L && DuplicateVertices == 0L && NonManifoldVertices == 0L)
			{
				return SignedVolume > 0.0;
			}
			return false;
		}
	}

	public override string ToString()
	{
		return System.FormattableString.Invariant($"closed={Closed} manifold={EdgeManifold} oriented={Oriented} components={Components} V={Vertices} E={Edges} F={Faces} euler={EulerCharacteristic} degenerate={DegenerateTriangles} duplicates={DuplicateVertices} pinchVertices={NonManifoldVertices} unused={UnusedVertices} volume={SignedVolume:R}");
	}
}
