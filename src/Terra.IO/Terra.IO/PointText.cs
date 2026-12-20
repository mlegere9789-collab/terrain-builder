using System;
using System.Globalization;
using Terra.Core;

namespace Terra.IO;

internal static class PointText
{
	public const int MaxLineChars = 1048576;

	public static bool TryParse(string? s, out double v)
	{
		v = 0.0;
		if (s == null)
		{
			return false;
		}
		s = s.Trim();
		if (s.Length == 0)
		{
			return false;
		}
		string text = s.TrimStart('+', '-').ToLowerInvariant();
		bool flag = s[0] == '-';
		switch (text)
		{
		case "nan":
		case "1.#qnan":
		case "1.#ind":
			v = double.NaN;
			return true;
		case "inf":
		case "infinity":
		case "1.#inf":
			v = (flag ? double.NegativeInfinity : double.PositiveInfinity);
			return true;
		default:
			return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v);
		}
	}

	public static double Parse(string s, string path, string what)
	{
		if (!TryParse(s, out var v))
		{
			throw new TerraException(Messages.E101($"{path}: {what} '{((s.Length > 24) ? s.Substring(0, 24) : s)}' is not a number"));
		}
		return v;
	}

	public static int ToInt(double v)
	{
		if (double.IsNaN(v))
		{
			return 0;
		}
		double num = Math.Round(v);
		if (!(num >= 2147483647.0))
		{
			if (!(num <= -2147483648.0))
			{
				return (int)num;
			}
			return int.MinValue;
		}
		return int.MaxValue;
	}
}
