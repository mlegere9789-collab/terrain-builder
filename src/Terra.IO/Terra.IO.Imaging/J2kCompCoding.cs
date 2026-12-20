using System;

namespace Terra.IO.Imaging;

internal sealed class J2kCompCoding
{
	public int Levels;

	public int Xcb;

	public int Ycb;

	public int Style;

	public int Transform;

	public int[] PPx = Array.Empty<int>();

	public int[] PPy = Array.Empty<int>();

	public J2kCompCoding Clone()
	{
		return new J2kCompCoding
		{
			Levels = Levels,
			Xcb = Xcb,
			Ycb = Ycb,
			Style = Style,
			Transform = Transform,
			PPx = (int[])PPx.Clone(),
			PPy = (int[])PPy.Clone()
		};
	}
}
