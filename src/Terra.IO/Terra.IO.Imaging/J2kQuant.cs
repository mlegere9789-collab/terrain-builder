using System;

namespace Terra.IO.Imaging;

internal sealed class J2kQuant
{
	public int Style;

	public int Guard;

	public int[] Exp = Array.Empty<int>();

	public int[] Mant = Array.Empty<int>();

	public J2kQuant Clone()
	{
		return new J2kQuant
		{
			Style = Style,
			Guard = Guard,
			Exp = (int[])Exp.Clone(),
			Mant = (int[])Mant.Clone()
		};
	}
}
