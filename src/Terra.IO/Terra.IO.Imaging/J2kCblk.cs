using System.Collections.Generic;

namespace Terra.IO.Imaging;

internal sealed class J2kCblk
{
	public int X0;

	public int Y0;

	public int X1;

	public int Y1;

	public bool Included;

	public int NumBps;

	public int Lblock = 3;

	public readonly List<J2kSeg> Segs = new List<J2kSeg>();
}
