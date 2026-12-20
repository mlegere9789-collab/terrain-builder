using Terra.Core;

namespace Terra.Surface;

public sealed record SolidResult(double[] Vertices, int[] Triangles, double BaseElevation, int TopTriangleCount, int TopVertexCount, BuildLog Log, string BaseKind, double ShellThickness = 0.0, bool ShellNormal = false, int ShellSmoothing = 0)
{
	public bool IsShell => BaseKind == "SHELL";
}
