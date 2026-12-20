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

	/// <summary>The same facts in French (closed, manifold ... as oui/non, the French number format): what the French AC-6 line says.</summary>
	public string ToFrench()
	{
		string Y(bool b) => b ? "oui" : "non";
		return Terra.Core.FrFormat.Invariant($"fermé={Y(Closed)} variété={Y(EdgeManifold)} orienté={Y(Oriented)} composantes={Components} S={Vertices} A={Edges} F={Faces} euler={EulerCharacteristic} dégénérés={DegenerateTriangles} doublons={DuplicateVertices} sommets-pincés={NonManifoldVertices} inutilisés={UnusedVertices} volume={SignedVolume:R}");
	}

	public override string ToString()
	{
		return System.FormattableString.Invariant($"closed={Closed} manifold={EdgeManifold} oriented={Oriented} components={Components} V={Vertices} E={Edges} F={Faces} euler={EulerCharacteristic} degenerate={DegenerateTriangles} duplicates={DuplicateVertices} pinchVertices={NonManifoldVertices} unused={UnusedVertices} volume={SignedVolume:R}");
	}
}
