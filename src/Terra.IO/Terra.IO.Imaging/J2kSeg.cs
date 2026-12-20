using System.Collections.Generic;

namespace Terra.IO.Imaging;

internal sealed class J2kSeg
{
	public int Passes;

	public int MaxPasses;

	public readonly List<(int off, int len)> Pieces = new List<(int, int)>();
}
