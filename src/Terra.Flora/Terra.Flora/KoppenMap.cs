using System;
using System.IO;
using System.IO.Compression;

namespace Terra.Flora;

/// <summary>
/// The Koppen-Geiger climate class of a place from a bundled world map (0.5 degree cells; the 100 arc-second map of Rubel et al. 2016, reduced by tools/koppen/gen_koppen_map.py). It replaces the latitude-only guess:
/// a place is classified by where it is, not by how far from the equator. A cell near a class boundary may belong to the neighbouring class: the map is coarse and says so.
/// </summary>
public static class KoppenMap
{
	/// <summary>Class names by code 1..31 (0 = open ocean).</summary>
	public static readonly string[] Names =
	{
		"", "Af", "Am", "As", "Aw", "BSh", "BSk", "BWh", "BWk", "Cfa", "Cfb", "Cfc", "Csa", "Csb", "Csc", "Cwa", "Cwb", "Cwc", "Dfa", "Dfb", "Dfc", "Dfd", "Dsa", "Dsb", "Dsc", "Dsd", "Dwa", "Dwb", "Dwc", "Dwd", "EF", "ET"
	};

	private const int Cols = 720;
	private const int Rows = 360;

	private static readonly object Sync = new object();
	private static byte[] _cells;

	private static byte[] Cells
	{
		get
		{
			lock (Sync)
			{
				if (_cells == null)
				{
					using (Stream raw = typeof(KoppenMap).Assembly.GetManifestResourceStream("koppen_geiger_0p5deg.bin.gz"))
					{
						if (raw == null)
						{
							throw new InvalidOperationException("Missing embedded resource koppen_geiger_0p5deg.bin.gz");
						}
						using (var gz = new GZipStream(raw, CompressionMode.Decompress))
						using (var ms = new MemoryStream())
						{
							gz.CopyTo(ms);
							byte[] b = ms.ToArray();
							if (b.Length != Cols * Rows)
							{
								throw new InvalidOperationException("The Koppen map has the wrong size.");
							}
							_cells = b;
						}
					}
				}
				return _cells;
			}
		}
	}

	private static byte Cell(double lat, double lon)
	{
		double l = lon - Math.Floor((lon + 180.0) / 360.0) * 360.0;   // -180 .. 180 -> keeps +180 as -180
		int c = (int)Math.Floor((l + 180.0) * 2.0);
		int r = (int)Math.Floor((90.0 - lat) * 2.0);
		c = ((c % Cols) + Cols) % Cols;
		r = Math.Max(0, Math.Min(Rows - 1, r));
		return Cells[r * Cols + c];
	}

	/// <summary>The class of the cell the place is in ("Csb" for Valparaiso); "" for open ocean, an invalid place or polar sea.</summary>
	public static string Lookup(double latitude, double longitude)
	{
		if (double.IsNaN(latitude) || double.IsNaN(longitude) || double.IsInfinity(latitude) || double.IsInfinity(longitude) || Math.Abs(latitude) > 90.0)
		{
			return "";
		}
		return Names[Cell(latitude, longitude)];
	}

	/// <summary>The class of the place; for a coast or small island whose cell is sea, the class of the nearest land cell within one degree (the same answer a person reading the map would give). "" when there is none.</summary>
	public static string LookupNear(double latitude, double longitude)
	{
		string z = Lookup(latitude, longitude);
		if (z.Length > 0)
		{
			return z;
		}
		if (double.IsNaN(latitude) || double.IsNaN(longitude) || Math.Abs(latitude) > 90.0)
		{
			return "";
		}
		double best = double.MaxValue;
		string bestZone = "";
		for (int dr = -2; dr <= 2; dr++)
		{
			for (int dc = -2; dc <= 2; dc++)
			{
				double la = latitude + dr * 0.5;
				double lo = longitude + dc * 0.5;
				if (Math.Abs(la) > 90.0)
				{
					continue;
				}
				string n = Lookup(la, lo);
				if (n.Length > 0)
				{
					double d = dr * dr + dc * dc;
					if (d < best)
					{
						best = d;
						bestZone = n;
					}
				}
			}
		}
		return bestZone;
	}
}
