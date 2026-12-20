using System;

namespace Terra.IO.Imaging;

internal sealed class J2kTileComp
{
	public int X0;

	public int Y0;

	public int X1;

	public int Y1;

	public J2kCompCoding Cc;

	public J2kQuant Q;

	public int Roi;

	public J2kRes[] Res = Array.Empty<J2kRes>();
}
