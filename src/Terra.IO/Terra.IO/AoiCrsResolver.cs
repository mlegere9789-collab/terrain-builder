using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Terra.Geodesy;

namespace Terra.IO;

public static class AoiCrsResolver
{
	public static IAoiCrs? FromEpsg(int code, string modelCrs = "")
	{
		ModelCrs.RequireNamed(modelCrs);
		if (ModelCrs.IsLambert93(modelCrs))
		{
			IAoiCrs aoiCrs = code switch
			{
				2154 => Lambert93Crs.Instance, 
				4326 => new GeographicCrs("EPSG:4326 (WGS 84, treated as RGF93: difference below 1 m in France)"), 
				4171 => new GeographicCrs("EPSG:4171 (RGF93 geographic)"), 
				4258 => new GeographicCrs("EPSG:4258 (ETRS89, treated as RGF93)"), 
				_ => null, 
			};
			if (aoiCrs != null)
			{
				return aoiCrs;
			}
		}
		string text = "EPSG:" + code.ToString(CultureInfo.InvariantCulture);
		SourceCrsStatus sourceCrsStatus = ModelCrs.Classify(text);
		if ((uint)sourceCrsStatus <= 1u)
		{
			return null;
		}
		return new RegistryCrs(text, modelCrs, ModelCrs.Describe(text) + " converted to " + modelCrs);
	}

	public static IAoiCrs? FromName(string s, string modelCrs = "")
	{
		ModelCrs.RequireNamed(modelCrs);
		if (string.IsNullOrWhiteSpace(s))
		{
			return null;
		}
		string text = s.Trim();
		if (text.Equals("CRS84", StringComparison.OrdinalIgnoreCase) || text.EndsWith("CRS84", StringComparison.OrdinalIgnoreCase))
		{
			return FromEpsg(4326, modelCrs);
		}
		Match match = Regex.Match(text, "(?:EPSG)(?:::?|:)(\\d{4,5})\\s*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (!match.Success)
		{
			match = Regex.Match(text, "EPSG\\D+(\\d{4,5})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		}
		if (!match.Success)
		{
			return null;
		}
		return FromEpsg(int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), modelCrs);
	}

	public static IAoiCrs? FromPrj(string wkt, string modelCrs = "")
	{
		ModelCrs.RequireNamed(modelCrs);
		IAoiCrs aoiCrs = FromPrjBuiltIn(wkt, modelCrs);
		if (ModelCrs.IsLambert93(modelCrs) && aoiCrs != null)
		{
			return aoiCrs;
		}
		if (aoiCrs is Lambert93Crs)
		{
			return FromEpsg(2154, modelCrs);
		}
		if (aoiCrs is GeographicCrs)
		{
			return FromEpsg(4326, modelCrs);
		}
		if (aoiCrs != null)
		{
			return aoiCrs;
		}
		bool flag = string.IsNullOrWhiteSpace(wkt);
		if (!flag)
		{
			SourceCrsStatus sourceCrsStatus = ModelCrs.Classify(wkt);
			bool flag2 = (((uint)sourceCrsStatus <= 1u || sourceCrsStatus == SourceCrsStatus.NotMetric) ? true : false);
			flag = flag2;
		}
		if (flag)
		{
			return null;
		}
		return new RegistryCrs(wkt, modelCrs, ModelCrs.Describe(wkt) + " converted to " + modelCrs);
	}

	private static IAoiCrs? FromPrjBuiltIn(string wkt, string modelCrs)
	{
		if (string.IsNullOrWhiteSpace(wkt))
		{
			return null;
		}
		string text = wkt.Trim();
		MatchCollection matchCollection = Regex.Matches(text, "(?:AUTHORITY\\[\"EPSG\",\\s*\"?(\\d+)\"?\\]|ID\\[\"EPSG\",\\s*(\\d+)\\])", RegexOptions.CultureInvariant);
		if (matchCollection.Count > 0)
		{
			Match match = matchCollection[matchCollection.Count - 1];
			IAoiCrs aoiCrs = FromEpsg(int.Parse(match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value, CultureInfo.InvariantCulture), modelCrs);
			if (aoiCrs != null)
			{
				return aoiCrs;
			}
		}
		string text2 = text.ToUpperInvariant();
		if (text2.StartsWith("PROJCS") || text2.StartsWith("PROJCRS") || text2.StartsWith("PROJECTEDCRS"))
		{
			bool num = text2.Contains("LAMBERT_93") || text2.Contains("LAMBERT-93") || text2.Contains("LAMBERT 93") || text2.Contains("LAMBERT93");
			bool flag = text2.Contains("LAMBERT_CONFORMAL_CONIC") && Near(text2, "STANDARD_PARALLEL_1", 44.0) && Near(text2, "STANDARD_PARALLEL_2", 49.0) && Near(text2, "LATITUDE_OF_ORIGIN", 46.5) && Near(text2, "CENTRAL_MERIDIAN", 3.0) && Near(text2, "FALSE_EASTING", 700000.0) && Near(text2, "FALSE_NORTHING", 6600000.0);
			if (!(num || flag))
			{
				return null;
			}
			return Lambert93Crs.Instance;
		}
		if (text2.StartsWith("GEOGCS") || text2.StartsWith("GEOGCRS") || text2.StartsWith("GEODCRS") || text2.StartsWith("GEOGRAPHICCRS"))
		{
			bool num2 = text2.Contains("WGS_1984") || text2.Contains("WGS 84") || text2.Contains("WGS84") || text2.Contains("RGF93") || text2.Contains("ETRS89") || text2.Contains("ETRS_1989");
			bool flag2 = text2.Contains("DEGREE") || text2.Contains("0.0174532925");
			if (!(num2 && flag2))
			{
				return null;
			}
			return new GeographicCrs("geographic (" + FirstQuoted(text) + ")");
		}
		return null;
	}

	private static string FirstQuoted(string s)
	{
		int num = s.IndexOf('"');
		int num2 = ((num < 0) ? (-1) : s.IndexOf('"', num + 1));
		if (num < 0 || num2 <= num)
		{
			return s;
		}
		return s.Substring(num + 1, num2 - num - 1);
	}

	private static bool Near(string u, string key, double v)
	{
		Match match = Regex.Match(u, "\"?" + key + "\"?\\s*,\\s*(-?[0-9.]+)", RegexOptions.CultureInvariant);
		if (match.Success && double.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var result))
		{
			return Math.Abs(result - v) < 1E-06;
		}
		return false;
	}

	public static IAoiCrs? Guess(IEnumerable<(double a, double b)> pts, string modelCrs = "")
	{
		ModelCrs.RequireNamed(modelCrs);
		bool flag = true;
		bool flag2 = true;
		int num = 0;
		foreach (var pt in pts)
		{
			double item = pt.a;
			double item2 = pt.b;
			num++;
			if (!(Math.Abs(item) <= 180.0) || !(Math.Abs(item2) <= 90.0))
			{
				flag = false;
			}
			if (!(item >= 0.0) || !(item <= 1300000.0) || !(item2 >= 6000000.0) || !(item2 <= 7200000.0))
			{
				flag2 = false;
			}
		}
		if (num == 0)
		{
			return null;
		}
		if (!ModelCrs.IsLambert93(modelCrs))
		{
			if (flag)
			{
				return FromEpsg(4326, modelCrs);
			}
			return new RegistryCrs(modelCrs, modelCrs, "the model coordinate system " + modelCrs + " (assumed: the numbers are not degrees)");
		}
		if (flag2)
		{
			return Lambert93Crs.Instance;
		}
		if (flag)
		{
			return new GeographicCrs("geographic (assumed WGS 84 from the coordinate ranges)");
		}
		return null;
	}
}
