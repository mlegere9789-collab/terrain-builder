using System;
using System.Globalization;
using Terra.Geodesy;

namespace Terra.AnyPlace;

/// <summary>Conversions between longitude/latitude and UTM / UPS grid coordinates (WGS 84), through the CRS library.</summary>
public static class UtmGrid
{
	/// <summary>Grid position: zone 1..60 (0 for UPS), hemisphere, easting, northing in metres.</summary>
	public readonly struct Position
	{
		public int Zone { get; }

		public bool South { get; }

		public double Easting { get; }

		public double Northing { get; }

		public Position(int zone, bool south, double e, double n)
		{
			Zone = zone;
			South = south;
			Easting = e;
			Northing = n;
		}
	}

	public static string EpsgFor(int zone, bool south)
	{
		return CrsRegistry.UtmCode(zone, south, "WGS84");
	}

	public static Position FromLonLat(double lat, double lon, int forceZone = 0)
	{
		int zone = forceZone > 0 ? forceZone : UtmZones.ZoneFor(lat, lon);
		if (zone == 0)
		{
			bool north = lat > 0.0;
			CrsTransformer tu = CrsTransformer.Create("OGC:CRS84", north ? CrsResolver.UpsNorth : CrsResolver.UpsSouth);
			(double ux, double uy, double _) = tu.Transform(lon, lat);
			return new Position(0, !north, ux, uy);
		}
		bool south = lat < 0.0;
		CrsTransformer t = CrsTransformer.Create("OGC:CRS84", EpsgFor(zone, south));
		(double x, double y, double _z) = t.Transform(lon, lat);
		return new Position(zone, south, x, y);
	}

	public static (double Lat, double Lon) ToLonLat(Position p)
	{
		string epsg = p.Zone == 0 ? (p.South ? CrsResolver.UpsSouth : CrsResolver.UpsNorth) : EpsgFor(p.Zone, p.South);
		CrsTransformer t = CrsTransformer.Create(epsg, "OGC:CRS84");
		(double lon, double lat, double _) = t.Transform(p.Easting, p.Northing);
		return (lat, lon);
	}

	public static string Format(Position p)
	{
		if (p.Zone == 0)
		{
			return (p.South ? "UPS South " : "UPS North ") + p.Easting.ToString("F0", CultureInfo.InvariantCulture) + " " + p.Northing.ToString("F0", CultureInfo.InvariantCulture);
		}
		return "UTM " + p.Zone.ToString(CultureInfo.InvariantCulture) + (p.South ? "S " : "N ") + p.Easting.ToString("F0", CultureInfo.InvariantCulture) + " " + p.Northing.ToString("F0", CultureInfo.InvariantCulture);
	}
}
