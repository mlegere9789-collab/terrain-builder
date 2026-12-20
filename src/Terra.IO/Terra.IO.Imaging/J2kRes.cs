using System;

namespace Terra.IO.Imaging;

internal sealed class J2kRes
{
	public int X0;

	public int Y0;

	public int X1;

	public int Y1;

	public int PPx;

	public int PPy;

	public int Pw;

	public int Ph;

	public J2kBand[] Bands = Array.Empty<J2kBand>();
}
