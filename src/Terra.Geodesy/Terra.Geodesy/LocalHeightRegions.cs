using System;

namespace Terra.Geodesy;

/// <summary>
/// Where a national height model that comes with Terra is the right choice. Outlines are Natural Earth 1:50m (public domain) quantised to 0.01 degree,
/// widened by a coast tolerance so that a shore is inside; everything else is served by the world geoid (<see cref="HeightModels.World"/>).
/// </summary>
internal static class LocalHeightRegions
{
	/// <summary>About 5 km: a point this close to an outline counts as inside.</summary>
	internal const double ToleranceDeg = 0.05;

	/// <summary>The vertical CRS id of the national model for the place ("EPSG:5720" mainland France, "EPSG:5721" Corsica), or null when the world model serves it.</summary>
	internal static string ModelIdAt(double lonDeg, double latDeg)
	{
		if (Inside(LocalHeightRegionData.Corsica, lonDeg, latDeg))
		{
			return "EPSG:5721";
		}
		if (Inside(LocalHeightRegionData.MainlandFrance, lonDeg, latDeg))
		{
			return "EPSG:5720";
		}
		return null;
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

	internal static bool Inside(double[] ring, double lon, double lat)
	{
		if (double.IsNaN(lon) || double.IsNaN(lat))
		{
			return false;
		}
		bool inside = false;
		int n = ring.Length / 2;
		for (int i = 0, j = n - 1; i < n; j = i++)
		{
			double xi = ring[2 * i], yi = ring[2 * i + 1], xj = ring[2 * j], yj = ring[2 * j + 1];
			if ((yi > lat) != (yj > lat) && lon < (xj - xi) * (lat - yi) / (yj - yi) + xi)
			{
				inside = !inside;
			}
		}
		if (inside)
		{
			return true;
		}
		for (int i = 0, j = n - 1; i < n; j = i++)
		{
			if (SegmentDistance(lon, lat, ring[2 * j], ring[2 * j + 1], ring[2 * i], ring[2 * i + 1]) <= ToleranceDeg)
			{
				return true;
			}
		}
		return false;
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
