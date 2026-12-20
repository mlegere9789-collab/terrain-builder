using System;
using Terra.Core;

namespace Terra.Surface;

internal sealed class TinInput
{
	public float[] Z = Array.Empty<float>();

	public int W;

	public int H;

	public double E;

	public ushort[]? ClassOf;

	public double[]? ClassLimit;

	public int[] ForcedNodes = Array.Empty<int>();

	public (int a, int b)[] Constraints = Array.Empty<(int, int)>();

	public int[]? SeedTris;

	public bool[]? Eligible;

	public long FaceLimit = long.MaxValue;

	public bool StopAtFaceLimit;

	public long FaceBudgetForMessage = long.MaxValue;

	public Progress? Progress;

	public bool UseSimd = true;
}
