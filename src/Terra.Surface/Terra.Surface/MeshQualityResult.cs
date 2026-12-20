namespace Terra.Surface;

public sealed record MeshQualityResult(double[] Vertices, int[] Triangles, int[] VertexMap, int[] TriangleMap, MeshQualityReport Report);
