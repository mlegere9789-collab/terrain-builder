using System.Globalization;
using Terra.Audit;
using Terra.Core;

namespace Terra.Pipeline;

public static class QuickWording
{
	public static string ErrorText(double metres, bool french)
	{
		if (metres >= 1.0)
		{
			return N(metres) + " m";
		}
		double num = metres * 100.0;
		if (num >= 1.0)
		{
			return N(num) + " cm";
		}
		return N(metres * 1000.0) + " mm";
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

	public static string Scope(Aoi? area, bool wholeData, bool french)
	{
		if (area == null)
		{
			return "";
		}
		string text = AreaFit.SizeSentence(area, french);
		if (!french)
		{
			if (!wholeData)
			{
				return "This estimate is for your area: " + text + ".";
			}
			return "This estimate is for your whole data: " + text + ".";
		}
		if (!wholeData)
		{
			return "Cette estimation concerne votre zone : " + text + ".";
		}
		return "Cette estimation concerne toutes vos données : " + text + ".";
	}

	public static string LevelName(DetailLevel l, bool french)
	{
		switch (l)
		{
		case DetailLevel.Fast:
			if (!french)
			{
				return "Fast";
			}
			return "Rapide";
		case DetailLevel.Balanced:
			if (!french)
			{
				return "Balanced";
			}
			return "Équilibré";
		case DetailLevel.Exact:
			if (french)
			{
				break;
			}
			return "Exact";
		}
		return "Exact";
	}

	public static string Accuracy(DetailLevel effective, double maxError, long faces, double seconds, long memoryBytes, bool french)
	{
		return ((effective != DetailLevel.Exact) ? (french ? ("La surface reste à moins de " + ErrorText(maxError, french: true) + " de vos données.") : ("Surface stays within " + ErrorText(maxError, french: false) + " of your data.")) : (french ? "Chaque point de données est un sommet de la surface (écart nul)." : "Every data point is a corner of the surface (zero difference).")) + " " + QuickPath.EstimateSentence(faces, seconds, memoryBytes, french);
	}

	public static string AccuracyOnly(DetailLevel effective, double maxError, bool french)
	{
		if (effective != DetailLevel.Exact)
		{
			if (!french)
			{
				return "Surface stays within " + ErrorText(maxError, french: false) + " of your data.";
			}
			return "La surface reste à moins de " + ErrorText(maxError, french: true) + " de vos données.";
		}
		if (!french)
		{
			return "Every data point is a corner of the surface (zero difference).";
		}
		return "Chaque point de données est un sommet de la surface (écart nul).";
	}
}
