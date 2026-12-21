using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.City;

/// <summary>A sentence of the city module in a chosen language, independent of the interface language setting.</summary>
public static class CityText
{
	public static string Get(string key, bool french, params object[] args)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table(french ? "fr" : "en");
		string s = t.TryGetValue(key, out string v) && v.Length > 0 ? v : (Localization.Table("en").TryGetValue(key, out string e) ? e : key);
		// the numbers follow the language asked for (French: "110\u00a0000", "1,8"), whatever the language of the interface is; "(s)" and [[a|b]] follow the count
		return Plurals.Resolve(args.Length == 0 ? s : string.Format(french ? FrFormat.Culture : CultureInfo.InvariantCulture, s, args), french);
	}
}

/// <summary>The plain-text report of a city run, in English or French.</summary>
public static class CityReportText
{
	private static string N(double v, int d, bool french)
	{
		return v.ToString("N" + d.ToString(CultureInfo.InvariantCulture), french ? FrFormat.Culture : CultureInfo.InvariantCulture);
	}

	public static string Render(CityResult r, bool french)
	{
		CityReport p = r.Report;
		StringBuilder sb = new StringBuilder();
		sb.AppendLine(CityText.Get("city.report.title", french));
		sb.AppendLine(CityText.Get("city.report.counts", french, p.Buildings, p.Sheds, p.Towers, p.Walls, p.Fences, p.Bridges));
		sb.AppendLine(CityText.Get("city.report.points", french, N(p.Points, 0, french), N(p.AreaM2, 0, french), N(p.PointsPerM2, 1, french), N(p.CellSize, 2, french)));
		if (r.Classes != null)
		{
			sb.AppendLine(CityText.Get("city.report.classes", french, french ? FrenchPhrases.Translate(r.Classes.ToString()) : r.Classes.ToString()));
		}
		string roofs = string.Join(", ", p.Roofs.OrderBy((KeyValuePair<RoofType, int> kv) => kv.Key).Select((KeyValuePair<RoofType, int> kv) => CityText.Get("city.report.roofline", french, CityText.Get("city.roof." + kv.Key, french), kv.Value)));
		sb.AppendLine(CityText.Get("city.report.roofs", french, roofs.Length == 0 ? CityText.Get("city.report.none", french) : roofs));
		sb.AppendLine(CityText.Get("city.report.coverage", french, N(p.MeanCoverage * 100.0, 0, french), p.Lod1Fallbacks));
		sb.AppendLine(CityText.Get("city.report.volume", french, N(p.TotalFootprintArea, 0, french), N(p.TotalVolume, 0, french)));
		if (!string.IsNullOrEmpty(r.Model?.Credit))
		{
			sb.AppendLine(CityText.Get("city.report.credit", french, r.Model.Credit));
		}
		sb.AppendLine(CityText.Get("city.report.hash", french, p.Hash));
		sb.AppendLine(CityText.Get("city.report.messages", french));
		if (r.Messages.Count == 0)
		{
			sb.AppendLine("  " + CityText.Get("city.report.none", french));
		}
		foreach (Msg m in r.Messages)
		{
			bool was = Localization.French;
			Localization.French = french;
			try
			{
				sb.AppendLine("  " + m.ToString());
			}
			finally
			{
				Localization.French = was;
			}
		}
		return sb.ToString();
	}
}
