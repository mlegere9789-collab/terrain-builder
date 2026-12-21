using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;

namespace Terra.Geodesy;

/// <summary>One grid of the PROJ-data distribution that turns ellipsoidal heights into heights above a vertical datum.</summary>
public sealed class GeoidGrid
{
	public string File { get; init; } = "";
	public string Url { get; init; } = "";
	public string Sha256 { get; init; } = "";
	public long Bytes { get; init; }
	/// <summary>The height system the grid gives, "EPSG:5703".</summary>
	public string VerticalCrs { get; init; } = "";
	public string VerticalName { get; init; } = "";
	public string SourceCrs { get; init; } = "";
	public string Country { get; init; } = "";
	public string Area { get; init; } = "";
	/// <summary>The accuracy the EPSG dataset states for the operation, in metres; null when it states none.</summary>
	public double? AccuracyM { get; init; }
	/// <summary>1 when PROJ-data flags the licence as open, 0 when not, -1 when unknown.</summary>
	public int OpenFlag { get; init; } = -1;
	/// <summary>ISO 3166 alpha-2 codes of the country and territories that use the height system; empty for a world model.</summary>
	public IReadOnlyList<string> Countries { get; init; } = Array.Empty<string>();

	/// <summary>Outer rings (lon, lat pairs) of the area the grid covers.</summary>
	public IReadOnlyList<double[]> Rings { get; init; } = Array.Empty<double[]>();

	public bool Covers(double lonDeg, double latDeg)
	{
		foreach (double[] ring in Rings)
		{
			if (LocalHeightRegions.InsideExact(ring, lonDeg, latDeg) || LocalHeightRegions.InsideExact(ring, lonDeg + 360.0, latDeg) || LocalHeightRegions.InsideExact(ring, lonDeg - 360.0, latDeg))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>Area of the outline in square degrees (the smaller one is the more specific grid).</summary>
	public double AreaDeg2
	{
		get
		{
			double total = 0.0;
			foreach (double[] r in Rings)
			{
				double s = 0.0;
				int n = r.Length / 2;
				for (int i = 0, j = n - 1; i < n; j = i++)
				{
					s += r[2 * j] * r[2 * i + 1] - r[2 * i] * r[2 * j + 1];
				}
				total += Math.Abs(s) / 2.0;
			}
			return total;
		}
	}
}

/// <summary>
/// The grids of the PROJ-data distribution (https://github.com/OSGeo/PROJ-data, the files behind https://cdn.proj.org) that give a national or regional height system, with their area of use,
/// size and SHA-256, embedded as a table (<c>geoid_catalog.tsv.gz</c>, made by tools/geoid/gen_geoid_catalog.py). The table holds no grid: a grid is downloaded when a place needs it
/// (<see cref="GeoidStore"/>, consent-gated, hash-checked, cached).
/// </summary>
public static class GeoidCatalog
{
	private static readonly object Sync = new object();
	private static IReadOnlyList<GeoidGrid> _all;

	public static IReadOnlyList<GeoidGrid> All
	{
		get
		{
			lock (Sync)
			{
				return _all ?? (_all = Load());
			}
		}
	}

	private static IReadOnlyList<GeoidGrid> Load()
	{
		var list = new List<GeoidGrid>();
		using (Stream raw = typeof(GeoidCatalog).Assembly.GetManifestResourceStream("geoid_catalog.tsv.gz"))
		{
			if (raw == null)
			{
				throw new InvalidOperationException("Missing embedded resource geoid_catalog.tsv.gz");
			}
			using (var gz = new GZipStream(raw, CompressionMode.Decompress))
			using (var rd = new StreamReader(gz, new UTF8Encoding(false)))
			{
				string line;
				while ((line = rd.ReadLine()) != null)
				{
					if (line.Length == 0 || line[0] == '#')
					{
						continue;
					}
					string[] f = line.Split('\t');
					if (f.Length < 13)
					{
						continue;
					}
					var rings = new List<double[]>();
					foreach (string ring in f[11].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
					{
						var pts = new List<double>();
						foreach (string pt in ring.Split(','))
						{
							string[] xy = pt.Split(' ');
							pts.Add(double.Parse(xy[0], CultureInfo.InvariantCulture));
							pts.Add(double.Parse(xy[1], CultureInfo.InvariantCulture));
						}
						rings.Add(pts.ToArray());
					}
					list.Add(new GeoidGrid
					{
						File = f[0], Url = f[1], Sha256 = f[2], Bytes = long.Parse(f[3], CultureInfo.InvariantCulture), VerticalCrs = f[4].Length == 0 ? "" : "EPSG:" + f[4], VerticalName = f[5], SourceCrs = f[6],
						Country = f[7], Area = f[8], AccuracyM = f[9].Length == 0 ? (double?)null : double.Parse(f[9], CultureInfo.InvariantCulture),
						OpenFlag = int.Parse(f[10], CultureInfo.InvariantCulture), Rings = rings, Countries = f[12].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries)
					});
				}
			}
		}
		return list;
	}

	/// <summary>The grids that cover the place and give the height system (or another vertical CRS of the same vertical datum), the best first: stated accuracy (smaller first, unknown last), then the smaller area, then the newer file name.</summary>
	public static IReadOnlyList<GeoidGrid> For(string verticalCrsId, double lonDeg, double latDeg)
	{
		HashSet<string> ids = HeightMethods.SameDatumIds(verticalCrsId);
		return Rank(All.Where(g => ids.Contains(g.VerticalCrs) && g.Covers(lonDeg, latDeg)));
	}

	/// <summary>
	/// The country at a place, as an ISO 3166 alpha-2 code ("" when unknown or in open sea). Set by the host; by default the country outlines of Terra.AnyPlace are used when that assembly is present
	/// (found by name, so that this library does not depend on it).
	/// </summary>
	public static Func<double, double, string> CountryResolver { get; set; }

	private static Func<double, double, string> _auto;

	/// <summary>The country at a place (see <see cref="CountryResolver"/>), "" when unknown.</summary>
	internal static string CountryOf(double lonDeg, double latDeg)
	{
		return CountryAt(lonDeg, latDeg);
	}

	/// <summary>
	/// Finds the country locator of Terra.AnyPlace without a project reference: among the assemblies already loaded, then by name, then next to this assembly (a host such as Rhino
	/// loads a plug-in's libraries from the plug-in folder, which is not the folder the default probing searches).
	/// </summary>
	internal static Func<double, double, string> DiscoverLocator()
	{
		System.Reflection.MethodInfo m = null;
		try
		{
			Type t = null;
			foreach (System.Reflection.Assembly a in AppDomain.CurrentDomain.GetAssemblies())
			{
				if (string.Equals(a.GetName().Name, "Terra.AnyPlace", StringComparison.Ordinal))
				{
					t = a.GetType("Terra.AnyPlace.CountryLocator", false);
					break;
				}
			}
			if (t == null)
			{
				t = Type.GetType("Terra.AnyPlace.CountryLocator, Terra.AnyPlace", false);
			}
			if (t == null)
			{
				string dir = Path.GetDirectoryName(typeof(GeoidCatalog).Assembly.Location);
				string file = string.IsNullOrEmpty(dir) ? null : Path.Combine(dir, "Terra.AnyPlace.dll");
				if (file != null && System.IO.File.Exists(file))
				{
					t = System.Reflection.Assembly.LoadFrom(file).GetType("Terra.AnyPlace.CountryLocator", false);
				}
			}
			m = t == null ? null : t.GetMethod("Locate", new[] { typeof(double), typeof(double) });
		}
		catch (Exception)
		{
			m = null;
		}
		if (m == null)
		{
			return null;
		}
		return (lo, la) => (string)m.Invoke(null, new object[] { la, lo }) ?? "";
	}

	private static string CountryAt(double lonDeg, double latDeg)
	{
		Func<double, double, string> f = CountryResolver;
		if (f == null)
		{
			if (_auto == null)
			{
				_auto = DiscoverLocator();
			}
			f = _auto;
			if (f == null)
			{
				return "";
			}
		}
		try
		{
			return f(lonDeg, latDeg) ?? "";
		}
		catch (Exception)
		{
			return "";
		}
	}

	/// <summary>
	/// Every grid that covers the place and belongs to the place's country (the height system of a neighbour's grid is not the place's own, even where its rectangle reaches over the border),
	/// plus the world models; when the country is not known, every grid that covers the place.
	/// </summary>
	public static IReadOnlyList<GeoidGrid> At(double lonDeg, double latDeg)
	{
		string country = CountryAt(lonDeg, latDeg);
		return Rank(All.Where(g => g.Covers(lonDeg, latDeg) && (country.Length == 0 || g.Countries.Count == 0 || g.Countries.Contains(country))));
	}

	private static IReadOnlyList<GeoidGrid> Rank(IEnumerable<GeoidGrid> grids)
	{
		return grids.OrderBy(g => g.AccuracyM.HasValue ? 0 : 1).ThenBy(g => g.AccuracyM ?? 0.0).ThenBy(g => g.AreaDeg2).ThenByDescending(g => g.File, StringComparer.Ordinal).ToList();
	}

	public static GeoidGrid ByFile(string file)
	{
		return All.FirstOrDefault(g => string.Equals(g.File, file, StringComparison.OrdinalIgnoreCase));
	}
}
