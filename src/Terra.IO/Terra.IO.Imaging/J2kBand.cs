using System;

namespace Terra.IO.Imaging;

internal sealed class J2kBand
{
	public int Orient;

	public int X0;

	public int Y0;

	public int X1;

	public int Y1;

	public int Mb;

	public double Step = 1.0;

	public J2kPrecBand[] Prec = Array.Empty<J2kPrecBand>();
}
