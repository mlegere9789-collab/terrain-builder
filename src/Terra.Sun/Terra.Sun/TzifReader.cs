using System;
using System.Text;

namespace Terra.Sun;

/// <summary>Reads a TZif (RFC 8536) file, versions 1 to 4, into a ZoneInfo.</summary>
internal static class TzifReader
{
	private static int I32(byte[] b, int p)
	{
		return (b[p] << 24) | (b[p + 1] << 16) | (b[p + 2] << 8) | b[p + 3];
	}

	private static long I64(byte[] b, int p)
	{
		return ((long)(uint)I32(b, p) << 32) | (uint)I32(b, p + 4);
	}

	public static ZoneInfo Read(string id, byte[] b)
	{
		if (b.Length < 44 || b[0] != (byte)'T' || b[1] != (byte)'Z' || b[2] != (byte)'i' || b[3] != (byte)'f')
		{
			throw new FormatException("not a TZif file: " + id);
		}
		int version = b[4] == 0 ? 1 : b[4] - (byte)'0';
		int p = 0;
		int isut = I32(b, 20), isstd = I32(b, 24), leap = I32(b, 28), timecnt = I32(b, 32), typecnt = I32(b, 36), charcnt = I32(b, 40);
		int timeSize = 4;
		if (version >= 2)
		{
			// skip the 32-bit block
			p = 44 + timecnt * 4 + timecnt + typecnt * 6 + charcnt + leap * 8 + isstd + isut;
			isut = I32(b, p + 20);
			isstd = I32(b, p + 24);
			leap = I32(b, p + 28);
			timecnt = I32(b, p + 32);
			typecnt = I32(b, p + 36);
			charcnt = I32(b, p + 40);
			timeSize = 8;
		}
		p += 44;
		var times = new long[timecnt];
		for (int i = 0; i < timecnt; i++)
		{
			times[i] = timeSize == 8 ? I64(b, p + 8 * i) : I32(b, p + 4 * i);
		}
		p += timecnt * timeSize;
		var kinds = new byte[timecnt];
		Array.Copy(b, p, kinds, 0, timecnt);
		p += timecnt;
		int tt = p;
		p += typecnt * 6;
		int chars = p;
		p += charcnt;
		p += leap * (timeSize + 4) + isstd + isut;
		var types = new ZoneInfo.LocalType[typecnt];
		for (int i = 0; i < typecnt; i++)
		{
			int ai = b[tt + 6 * i + 5];
			int e = chars + ai;
			int n = 0;
			while (e + n < chars + charcnt && b[e + n] != 0)
			{
				n++;
			}
			types[i] = new ZoneInfo.LocalType { Offset = I32(b, tt + 6 * i), IsDst = b[tt + 6 * i + 4] != 0, Abbrev = Encoding.ASCII.GetString(b, e, n) };
		}
		PosixRule rule = null;
		if (version >= 2 && p < b.Length && b[p] == (byte)'\n')
		{
			int e = Array.IndexOf(b, (byte)'\n', p + 1);
			if (e > p + 1)
			{
				rule = PosixRule.Parse(Encoding.ASCII.GetString(b, p + 1, e - p - 1));
			}
		}
		return new ZoneInfo(id, times, kinds, types, rule);
	}
}
