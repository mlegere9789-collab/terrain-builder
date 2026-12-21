using System;

namespace Terra.Geodesy;

/// <summary>
/// Where a national height model that comes with Terra is the right choice. Outlines are Natural Earth 1:50m (public domain) quantised to 0.01 degree;
/// everything else is served by the world geoid (<see cref="HeightModels.World"/>).
/// A shore is inside (the coast tolerance <see cref="ToleranceDeg"/> applies to COAST segments of the outline only); a LAND BORDER is exact: the land of a neighbour
/// (Geneva, Basel, Kehl, Luxembourg, Irun, Monaco, Andorra, Brussels outskirts ...) is never served by the model of the country beside it (QC10-03).
/// </summary>
internal static class LocalHeightRegions
{
	/// <summary>About 5 km: a point this close to a COAST segment of an outline counts as inside (a shore, a harbour, a point a few kilometres out at sea). Never applied to a land border.</summary>
	internal const double ToleranceDeg = 0.05;

	/// <summary>One region where a shipped national model is the right choice.</summary>
	internal sealed class Region
	{
		internal string ModelId;
		internal string Name;
		/// <summary>ISO 3166 alpha-2 code of the country the model belongs to.</summary>
		internal string Country;
		internal double[] Ring;
		/// <summary>One character per segment: '1' = land border of another country, '0' = coast.</summary>
		internal string Border;
	}

	internal static readonly Region[] Regions =
	{
		new Region { ModelId = "EPSG:5721", Name = "Corsica", Country = "FR", Ring = LocalHeightRegionData.Corsica, Border = LocalHeightRegionData.CorsicaBorder },
		new Region { ModelId = "EPSG:5720", Name = "Mainland France", Country = "FR", Ring = LocalHeightRegionData.MainlandFrance, Border = LocalHeightRegionData.MainlandFranceBorder }
	};

	/// <summary>The vertical CRS id of the national model for the place ("EPSG:5720" mainland France, "EPSG:5721" Corsica), or null when the world model serves it.</summary>
	internal static string ModelIdAt(double lonDeg, double latDeg)
	{
		foreach (Region r in Regions)
		{
			if (Contains(r, lonDeg, latDeg))
			{
				return r.ModelId;
			}
		}
		return null;
	}

	/// <summary>True when the place lies in the region: strictly inside its outline, or within the coast tolerance of a COAST segment and not on the land of another country.</summary>
	internal static bool Contains(Region r, double lonDeg, double latDeg)
	{
		if (InsideExact(r.Ring, lonDeg, latDeg))
		{
			return true;
		}
		if (!NearCoast(r, lonDeg, latDeg))
		{
			return false;
		}
		// a coast segment that ends at a border has the land of the neighbour within reach: the country of the place (when known) must be the region's own
		string country = GeoidCatalog.CountryOf(lonDeg, latDeg);
		return country.Length == 0 || string.Equals(country, r.Country, StringComparison.Ordinal);
	}

	private static bool NearCoast(Region r, double lon, double lat)
	{
		if (double.IsNaN(lon) || double.IsNaN(lat))
		{
			return false;
		}
		double[] ring = r.Ring;
		int n = ring.Length / 2;
		for (int i = 0, j = n - 1; i < n; j = i++)
		{
			if (r.Border[i] == '1')
			{
				continue;
			}
			if (SegmentDistance(lon, lat, ring[2 * j], ring[2 * j + 1], ring[2 * i], ring[2 * i + 1]) <= ToleranceDeg)
			{
				return true;
			}
		}
		return false;
	}

	internal static bool InsideExact(double[] ring, double lon, double lat)
	{
		if (double.IsNaN(lon) || double.IsNaN(lat))
		{
			return false;
		}
		double lo = lon;
		bool inside = false;
		int n = ring.Length / 2;
		for (int i = 0, j = n - 1; i < n; j = i++)
		{
			double xi = ring[2 * i], yi = ring[2 * i + 1], xj = ring[2 * j], yj = ring[2 * j + 1];
			if ((yi > lat) != (yj > lat) && lo < (xj - xi) * (lat - yi) / (yj - yi) + xi)
			{
				inside = !inside;
			}
		}
		return inside;
	}

	private static double SegmentDistance(double px, double py, double ax, double ay, double bx, double by)
	{
		double dx = bx - ax, dy = by - ay;
		double l2 = dx * dx + dy * dy;
		double t = l2 <= 0.0 ? 0.0 : Math.Max(0.0, Math.Min(1.0, ((px - ax) * dx + (py - ay) * dy) / l2));
		double qx = ax + t * dx - px, qy = ay + t * dy - py;
		return Math.Sqrt(qx * qx + qy * qy);
	}
}
