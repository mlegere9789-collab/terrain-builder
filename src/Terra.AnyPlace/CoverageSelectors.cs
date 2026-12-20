using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.AnyPlace;

/// <summary>Providers that answer one request for a box or a block of raster: web coverage services and box APIs.</summary>
internal static class CoverageSelectors
{
	public static TileSelection Wcs(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, SelectionContext ctx)
	{
		string crs = p.Crs;
		double pixel = Dbl(p, "pixelM", 1.0);
		double maxPixels = Dbl(p, "maxPixels", 2000.0);
		string[] axes = p.Param("axes", "x,y").Split(',');
		string version = p.Param("version", "2.0.1");
		string format = p.Param("format", "image/tiff");
		string coverage = p.Param("coverage");
		string subsetCrs = p.Param("subsetCrs");
		int maxRequests = (int)Dbl(p, "maxRequests", 100);
		if (coverage.Length == 0 || axes.Length != 2 || !(pixel > 0.0))
		{
			throw new TerraException(AnyPlaceMessages.E1045(p.Id, "the web coverage settings are incomplete in the provider record"));
		}
		Projector proj = new Projector(crs);
		double block = pixel * maxPixels;
		List<TileRef> list = new List<TileRef>();
		bool truncated = false;
		foreach (double[] b in proj.BoxesOf(area))
		{
			double x0 = Math.Floor(b[0] / pixel) * pixel;
			double y0 = Math.Floor(b[1] / pixel) * pixel;
			double x1 = Math.Ceiling(b[2] / pixel) * pixel;
			double y1 = Math.Ceiling(b[3] / pixel) * pixel;
			if (x1 <= x0)
			{
				x1 = x0 + pixel;
			}
			if (y1 <= y0)
			{
				y1 = y0 + pixel;
			}
			long nx = (long)Math.Ceiling((x1 - x0) / block);
			long ny = (long)Math.Ceiling((y1 - y0) / block);
			for (long i = 0; i < nx; i++)
			{
				for (long j = 0; j < ny; j++)
				{
					if (list.Count >= maxRequests)
					{
						truncated = true;
						break;
					}
					double bx0 = x0 + i * block;
					double by0 = y0 + j * block;
					double bx1 = Math.Min(x1, bx0 + block);
					double by1 = Math.Min(y1, by0 + block);
					string url = p.Endpoint + "?SERVICE=WCS&VERSION=" + version + "&REQUEST=GetCoverage&COVERAGEID=" + Uri.EscapeDataString(coverage)
						+ "&FORMAT=" + Uri.EscapeDataString(format)
						+ "&SUBSET=" + axes[0] + "(" + N(bx0) + "," + N(bx1) + ")&SUBSET=" + axes[1] + "(" + N(by0) + "," + N(by1) + ")"
						+ (subsetCrs.Length > 0 ? "&SUBSETTINGCRS=" + Uri.EscapeDataString(subsetCrs) : "");
					string id = coverage + "_" + N(bx0) + "_" + N(by0);
					list.Add(new TileRef(id, url, p.Id, kind, proj.FootprintOf(bx0, by0, bx1, by1), -1, "", "", crs));
				}
			}
		}
		if (truncated)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "more than " + maxRequests.ToString(CultureInfo.InvariantCulture) + " requests are needed; choose a smaller area"));
		}
		return new TileSelection(p, area, list, warnings, 0, truncated);
	}

	public static TileSelection BoxRequest(Provider p, GeoBox area, ProviderKind kind, List<Msg> warnings, SelectionContext ctx)
	{
		double maxKm2 = Dbl(p, "maxAreaKm2", 0.0);
		double km2 = ApproxAreaKm2(area);
		if (maxKm2 > 0.0 && km2 > maxKm2)
		{
			warnings.Add(AnyPlaceMessages.E1045(p.Name, "the area is about " + Num.F(km2, 1) + " km2, the service allows " + Num.F(maxKm2, 0) + " km2; choose a smaller area"));
			return new TileSelection(p, area, new TileRef[0], warnings, 0, true, "", p.KeyRequired);
		}
		string key;
		bool haveKey = ctx != null && ctx.ApiKeys.TryGetValue(p.Id, out key) && !string.IsNullOrEmpty(key);
		key = haveKey ? ctx.ApiKeys[p.Id] : "";
		List<TileRef> list = new List<TileRef>();
		int n = 0;
		foreach (GeoBox part in area.Parts())
		{
			n++;
			Dictionary<string, double> nums = new Dictionary<string, double>
			{
				["west"] = Math.Round(part.West, 6),
				["south"] = Math.Round(part.South, 6),
				["east"] = Math.Round(part.East, 6),
				["north"] = Math.Round(part.North, 6)
			};
			Dictionary<string, string> texts = new Dictionary<string, string>();
			foreach (KeyValuePair<string, string> kv in p.Params)
			{
				texts[kv.Key] = Uri.EscapeDataString(kv.Value);
			}
			if (haveKey)
			{
				// the key itself never goes into an address that is stored or printed: the downloader puts it in at the moment of the request
				texts["key"] = TileDownloader.KeyPlaceholder;
			}
			string url = TileSelector.Expand(p.Endpoint, nums, texts);
			list.Add(new TileRef(p.Id + (area.CrossesAntimeridian ? "_part" + n.ToString(CultureInfo.InvariantCulture) : ""), url, p.Id, kind, part, -1, "", "", p.Crs));
		}
		return new TileSelection(p, area, list, warnings, 0, false, "", p.KeyRequired && !haveKey);
	}

	internal static double ApproxAreaKm2(GeoBox b)
	{
		double r = 6371.0088;
		double w = Num.Rad(b.Width);
		double s = Math.Sin(Num.Rad(b.North)) - Math.Sin(Num.Rad(b.South));
		return Math.Abs(r * r * w * s);
	}

	private static double Dbl(Provider p, string key, double fallback)
	{
		double v;
		return double.TryParse(p.Param(key), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : fallback;
	}

	private static string N(double v)
	{
		return v.ToString("0.######", CultureInfo.InvariantCulture);
	}
}
