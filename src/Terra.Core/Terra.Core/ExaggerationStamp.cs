using System;
using System.Globalization;

namespace Terra.Core;

public static class ExaggerationStamp
{
	private const double Eps = 1E-09;

	public static string Format(double exaggeration)
	{
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		string text = exaggeration.ToString("0.###", invariantCulture);
		if (!(Math.Abs(double.Parse(text, invariantCulture) - exaggeration) <= 1E-09 * Math.Max(1.0, Math.Abs(exaggeration))))
		{
			return exaggeration.ToString("R", invariantCulture);
		}
		return text;
	}

	public static bool Matches(string name, double exaggeration)
	{
		if (exaggeration == 1.0)
		{
			return true;
		}
		int num = (name ?? "").IndexOf("EXAG ", StringComparison.Ordinal);
		if (num < 0)
		{
			return false;
		}
		int num2 = num + 5;
		int num3 = num2;
		while (true)
		{
			bool flag = num3 < name.Length;
			if (flag)
			{
				bool flag2 = char.IsDigit(name[num3]);
				if (!flag2)
				{
					bool flag3;
					switch (name[num3])
					{
					case '+':
					case '-':
					case '.':
					case 'E':
					case 'e':
						flag3 = true;
						break;
					default:
						flag3 = false;
						break;
					}
					flag2 = flag3;
				}
				flag = flag2;
			}
			if (!flag)
			{
				break;
			}
			num3++;
		}
		if (Compat.TryParseDouble(name.AsSpan(num2, num3 - num2), NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return Math.Abs(result - exaggeration) <= 1E-09 * Math.Max(1.0, Math.Abs(exaggeration));
		}
		return false;
	}
}
