using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Flora;
using Terra.Plants;

namespace Terra.Tests.Plants;

internal static class PRepo
{
	private static string _root;

	public static string Root
	{
		get
		{
			if (_root == null)
			{
				string d = AppContext.BaseDirectory;
				while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
				{
					d = Path.GetDirectoryName(d);
				}
				_root = d ?? throw new InvalidOperationException("repository root (Terrain.sln) not found above " + AppContext.BaseDirectory);
			}
			return _root;
		}
	}

	public static string Path_(params string[] parts)
	{
		return Path.Combine(new string[] { Root }.Concat(parts).ToArray());
	}

	public static string Read(params string[] parts)
	{
		return File.ReadAllText(Path_(parts));
	}

	public static IEnumerable<string> SourceFiles(string dir, string pattern = "*.cs")
	{
		return Directory.GetFiles(Path_(dir), pattern, SearchOption.AllDirectories).Where((string f) => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)).OrderBy((string f) => f, StringComparer.Ordinal);
	}
}

/// <summary>A place used as a labelled case of the test matrix. The cities are only labels: no code or text depends on any of them.</summary>
internal sealed class Place
{
	public string Name;

	public double Lat;

	public double Lon;

	public string Koppen;

	public string Region;

	public Place(string name, double lat, double lon, string koppen, string region)
	{
		Name = name;
		Lat = lat;
		Lon = lon;
		Koppen = koppen;
		Region = region;
	}

	public override string ToString()
	{
		return Name;
	}

	public ISiteClimate Climate()
	{
		return new KoppenPresetClimate(Koppen, Lat, Lon);
	}

	public SiteBrief Brief()
	{
		SiteBrief b = new SiteBrief();
		b.Climate = Climate();
		b.Region = Region;
		return b;
	}
}

internal static class Places
{
	public static readonly Place[] All =
	{
		new Place("Utrecht", 52.09, 5.12, "Cfb", "EUR"),
		new Place("Kyoto", 35.01, 135.77, "Cfa", "EAS"),
		new Place("Nairobi", -1.29, 36.82, "Cwb", "AFE"),
		new Place("Valparaiso", -33.05, -71.62, "Csb", "SAN"),
		new Place("Austin", 30.27, -97.74, "Cfa", "NAM"),
		new Place("Bern", 46.95, 7.45, "Cfb", "EUR"),
		new Place("Cairo", 30.04, 31.24, "BWh", "MED"),
		new Place("Perth", -31.95, 115.86, "Csa", "AUS"),
		new Place("Auckland", -36.85, 174.76, "Cfb", "NZL"),
		new Place("Singapore", 1.35, 103.82, "Af", "SEA"),
		new Place("Reykjavik", 64.15, -21.94, "Cfc", "EUR"),
		new Place("Ulaanbaatar", 47.92, 106.92, "BSk", "EAS"),
		new Place("Mumbai", 19.08, 72.88, "Aw", "SAS"),
		new Place("Montreal", 45.50, -73.57, "Dfb", "NAM"),
		new Place("Johannesburg", -26.20, 28.05, "Cwb", "AFS"),
		new Place("Lima", -12.05, -77.04, "BWh", "SAT")
	};

	public static IEnumerable<object[]> Data()
	{
		return All.Select((Place p) => new object[] { p });
	}
}

internal static class Shapes
{
	public static List<Vec2> Rect(double w, double h, double x0 = 0, double y0 = 0)
	{
		return new List<Vec2> { new Vec2(x0, y0), new Vec2(x0 + w, y0), new Vec2(x0 + w, y0 + h), new Vec2(x0, y0 + h) };
	}

	public static List<Vec2> LShape()
	{
		return new List<Vec2> { new Vec2(0, 0), new Vec2(12, 0), new Vec2(12, 5), new Vec2(5, 5), new Vec2(5, 12), new Vec2(0, 12) };
	}

	public static List<Vec2> Rotated(List<Vec2> p, double deg)
	{
		double a = deg * Math.PI / 180.0;
		return p.Select((Vec2 v) => new Vec2(v.X * Math.Cos(a) - v.Y * Math.Sin(a), v.X * Math.Sin(a) + v.Y * Math.Cos(a))).ToList();
	}

	public static List<Vec2> Circle(double r, int n, double cx = 0, double cy = 0)
	{
		List<Vec2> p = new List<Vec2>();
		for (int i = 0; i < n; i++)
		{
			double a = 2 * Math.PI * i / n;
			p.Add(new Vec2(cx + r * Math.Cos(a), cy + r * Math.Sin(a)));
		}
		return p;
	}
}
