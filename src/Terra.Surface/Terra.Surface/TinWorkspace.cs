using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public sealed class TinWorkspace
{
	public GridInfo Grid;

	public GridWindow Window;

	public float[] Z = Array.Empty<float>();

	public double ZMin;

	public double ZMax;

	public IReadOnlyList<DetailZone> Zones = Array.Empty<DetailZone>();

	public List<BreakPath> Paths = new List<BreakPath>();

	public int[] Forced = Array.Empty<int>();

	public (int, int)[] Constraints = Array.Empty<(int, int)>();

	public BuildLog Log = new BuildLog();

	public double Relief => ZMax - ZMin;

	public int W => Window.Cols;

	public int H => Window.Rows;
}
