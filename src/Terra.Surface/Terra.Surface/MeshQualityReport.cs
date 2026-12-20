namespace Terra.Surface;

public sealed record MeshQualityReport(int VerticesIn, int VerticesOut, int WeldedVertices, int TrianglesIn, int TrianglesOut, int RepeatedVertexTriangles, int ZeroAreaTriangles, int NonFiniteTriangles, int Components, int FlippedTriangles, int ComponentsFlippedOutward, int NonManifoldEdges, int InconsistentEdges, int BoundaryEdges)
{
	public int RemovedTriangles => RepeatedVertexTriangles + ZeroAreaTriangles + NonFiniteTriangles;

	public string Describe()
	{
		return System.FormattableString.Invariant($"mesh quality: vertices {VerticesIn:N0} -> {VerticesOut:N0} ({WeldedVertices:N0} welded, exactly coincident only); triangles {TrianglesIn:N0} -> {TrianglesOut:N0} (removed {RemovedTriangles:N0} degenerate: {RepeatedVertexTriangles} repeated vertex, {ZeroAreaTriangles} zero area, {NonFiniteTriangles} non-finite); normals: {FlippedTriangles:N0} triangles flipped in {Components} component(s), {ComponentsFlippedOutward} component(s) turned outward/upward, {NonManifoldEdges} non-manifold edge(s), {InconsistentEdges} unresolvable edge(s)");
	}
}
