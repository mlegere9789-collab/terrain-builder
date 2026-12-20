using Terra.Core;

namespace Terra.Surface;

public sealed record SurfaceResult(double[] Vertices, int[] Triangles, NodeMap NodeToVertex, BuildLog Log, GridWindow Window, bool[]? FilledMask, DiagonalSensitivity? Sensitivity, double AchievedMaxError, string ModeLabel, TinBuildInfo? Tin = null)
{
	public int VertexCount => Vertices.Length / 3;

	public int TriangleCount => Triangles.Length / 3;
}
