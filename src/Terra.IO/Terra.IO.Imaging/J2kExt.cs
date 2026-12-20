namespace Terra.IO.Imaging;

internal static class J2kExt
{
	public static int TotalPassesDecoded(this J2kCblk cb)
	{
		int num = 0;
		foreach (J2kSeg seg in cb.Segs)
		{
			num += seg.Passes;
		}
		return num;
	}
}
