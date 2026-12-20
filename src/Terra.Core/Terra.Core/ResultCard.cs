using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class ResultCard
{
	public static ResultLevel Level(BuildOutcome o)
	{
		if (o.VerificationRan)
		{
			if (!o.Verified || !o.Checks.All((CheckLine c) => !c.Failed))
			{
				return ResultLevel.Amber;
			}
			return ResultLevel.Green;
		}
		return ResultLevel.Red;
	}

	public static int Attention(BuildOutcome o)
	{
		int num = o.Checks.Count((CheckLine c) => c.Failed);
		if (num <= 0)
		{
			if (!o.VerificationRan || o.Verified)
			{
				return 0;
			}
			return 1;
		}
		return num;
	}

	public static string Badge(BuildOutcome o, bool french)
	{
		switch (Level(o))
		{
		case ResultLevel.Green:
		{
			if (o.Exact || !(o.MaxError > 0.0))
			{
				if (!french)
				{
					return "Checked: matches your data exactly";
				}
				return "Vérifié : correspond exactement à vos données";
			}
			string text = ErrorText(o.MaxError, french);
			if (!french)
			{
				return "Checked: within " + text + " of your data";
			}
			return "Vérifié : à moins de " + text + " de vos données";
		}
		case ResultLevel.Amber:
		{
			int num = Attention(o);
			if (french)
			{
				return $"Construit, mais {num} contrôle{((num > 1) ? "s" : "")} à examiner";
			}
			return $"Built, but {num} check{((num > 1) ? "s" : "")} need{((num > 1) ? "" : "s")} attention";
		}
		default:
			if (!french)
			{
				return "Not verified";
			}
			return "Non vérifié";
		}
	}

	public static string Summary(BuildOutcome o, bool french)
	{
		string text = o.Faces.ToString("#,0", CultureInfo.InvariantCulture);
		if (french)
		{
			text = text.Replace(",", "\u00a0");
		}
		double num = o.AreaM2 / 10000.0;
		string text2 = ((num >= 100.0) ? ((num / 100.0).ToString("0.##", CultureInfo.InvariantCulture) + " km²") : (num.ToString("0.##", CultureInfo.InvariantCulture) + " ha"));
		string value = ((!(o.Seconds < 1.0)) ? (((long)Math.Round(o.Seconds)).ToString(CultureInfo.InvariantCulture) + (french ? " s" : " s")) : (french ? "moins d'une seconde" : "under a second"));
		if (french)
		{
			text2 = text2.Replace('.', ',');
		}
		if (french)
		{
			return $"{text} faces, {text2}, construit en {value}.";
		}
		return $"{text} faces, {text2}, built in {value}.";
	}

	public static string SizeLine(BuildOutcome o, bool french)
	{
		return ResultSize.Sentence(o.WidthM, o.HeightM, o.Unit, o.ModelPerMetre, french);
	}

	public static string GapLine(BuildOutcome o, bool french)
	{
		if (!(o.FilledFraction > 0.0))
		{
			return "";
		}
		return GapWording.WasFilled(o.FilledFraction, french);
	}

	public static string ErrorText(double metres, bool french)
	{
		if (metres >= 1.0)
		{
			return N(metres) + " m";
		}
		double num = metres * 100.0;
		if (!(num >= 1.0))
		{
			return N(metres * 1000.0) + " mm";
		}
		return N(num) + " cm";
		string N(double v)
		{
			string text = v.ToString("0.##", CultureInfo.InvariantCulture);
			if (!french)
			{
				return text;
			}
			return text.Replace('.', ',');
		}
	}

	public static IReadOnlyList<string> CheckLines(BuildOutcome o)
	{
		return o.Checks.Select((CheckLine c) => c.Status.PadRight(5) + " " + c.Id + "  " + c.Name + ((c.Detail.Length > 0) ? (": " + c.Detail) : "")).ToList();
	}
}
