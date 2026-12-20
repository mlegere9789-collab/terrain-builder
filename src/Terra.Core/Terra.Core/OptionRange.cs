using System.Globalization;

namespace Terra.Core;

public sealed record OptionRange(double Min, double Max, string Unit = "", bool ZeroMeansOff = false, string? Note = null)
{
	public bool Allows(double v)
	{
		if (Compat.IsFinite(v))
		{
			if (!ZeroMeansOff || v != 0.0)
			{
				if (v >= Min)
				{
					return v <= Max;
				}
				return false;
			}
			return true;
		}
		return false;
	}

	public string Describe()
	{
		string text = ((Unit.Length > 0) ? (" " + Unit) : "");
		string text2 = Fmt(Min) + " to " + Fmt(Max) + text;
		return (ZeroMeansOff ? ("0 (off) or " + text2) : text2) + ((Note != null) ? (" (" + Note + ")") : "");
	}

	private static string Fmt(double v)
	{
		return v.ToString("#,0.#########", CultureInfo.InvariantCulture);
	}
}
