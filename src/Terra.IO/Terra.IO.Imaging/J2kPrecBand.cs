using System;

namespace Terra.IO.Imaging;

internal sealed class J2kPrecBand
{
	public int Cw;

	public int Ch;

	public J2kCblk[] Blocks = Array.Empty<J2kCblk>();

	public J2kTagTree? Incl;

	public J2kTagTree? Zbp;
}
