using System;
using System.Collections.Generic;

namespace Terra.AnyPlace;

/// <summary>
/// A longitude/latitude rectangle on the WGS 84 / ETRS89 sphere. West greater than East means the box crosses the
/// antimeridian (for example 170 .. -170 is a 20 degree wide box). Latitudes are clamped to -90 .. 90.
/// </summary>
public readonly struct GeoBox : IEquatable<GeoBox>
{
	public double West { get; }

	public double South { get; }

	public double East { get; }

	public double North { get; }

	public GeoBox(double west, double south, double east, double north)
	{
		if (!Num.Finite(west) || !Num.Finite(south) || !Num.Finite(east) || !Num.Finite(north))
		{
			throw new ArgumentException("A box needs finite coordinates.");
		}
		if (south > north)
		{
			double t = south;
			south = north;
			north = t;
		}
		West = (west >= -180.0 && west <= 180.0) ? west : Num.WrapLon(west);
		East = (east >= -180.0 && east <= 180.0) ? east : Num.WrapLon(east);
		South = Num.Clamp(south, -90.0, 90.0);
		North = Num.Clamp(north, -90.0, 90.0);
	}

	public bool CrossesAntimeridian => West > East;

	/// <summary>True for a box that covers all longitudes (360 degrees).</summary>
	public bool IsGlobalWidth => Width >= 359.999999;

	public double Width => CrossesAntimeridian ? (East - West + 360.0) : (East - West);

	public double Height => North - South;

	public double CenterLat => (South + North) / 2.0;

	public double CenterLon => Num.WrapLon(West + Width / 2.0);

	public bool ContainsPoint(double lat, double lon)
	{
		if (lat < South || lat > North)
		{
			return false;
		}
		lon = Num.WrapLon(lon);
		return CrossesAntimeridian ? (lon >= West || lon <= East) : (lon >= West && lon <= East);
	}

	/// <summary>The one or two non-crossing parts (west part first).</summary>
	public IReadOnlyList<GeoBox> Parts()
	{
		if (!CrossesAntimeridian)
		{
			return new GeoBox[1] { this };
		}
		return new GeoBox[2]
		{
			new GeoBox(West, South, 180.0, North),
			new GeoBox(-180.0, South, East, North)
		};
	}

	public bool Intersects(GeoBox o)
	{
		if (o.South > North || o.North < South)
		{
			return false;
		}
		foreach (GeoBox a in Parts())
		{
			foreach (GeoBox b in o.Parts())
			{
				if (a.West <= b.East && b.West <= a.East)
				{
					return true;
				}
			}
		}
		return false;
	}

	/// <summary>Box of the given size in metres around a point (spherical approximation, exact enough for choosing data).</summary>
	public static GeoBox Around(double lat, double lon, double widthM, double heightM)
	{
		if (!(widthM > 0.0) || !(heightM > 0.0))
		{
			throw new ArgumentException("Width and height must be positive.");
		}
		const double metresPerDegree = 111319.4908;
		double dLat = heightM / 2.0 / metresPerDegree;
		double south = lat - dLat;
		double north = lat + dLat;
		double cos = Math.Cos(Num.Rad(Num.Clamp(lat, -89.0, 89.0)));
		double dLon = widthM / 2.0 / (metresPerDegree * cos);
		if (dLon >= 180.0 || north >= 90.0 || south <= -90.0)
		{
			// the pole: the box covers every longitude
			return new GeoBox(-180.0, Math.Max(south, -90.0), 180.0, Math.Min(north, 90.0));
		}
		return new GeoBox(lon - dLon, south, lon + dLon, north);
	}

	public GeoBox Expand(double degrees)
	{
		double w = Width + 2.0 * degrees;
		if (w >= 360.0)
		{
			return new GeoBox(-180.0, South - degrees, 180.0, North + degrees);
		}
		return new GeoBox(West - degrees, South - degrees, East + degrees, North + degrees);
	}

	public bool Equals(GeoBox other)
	{
		return West == other.West && South == other.South && East == other.East && North == other.North;
	}

	public override bool Equals(object obj)
	{
		return obj is GeoBox b && Equals(b);
	}

	public override int GetHashCode()
	{
		return (((West.GetHashCode() * 397) ^ South.GetHashCode()) * 397 ^ East.GetHashCode()) * 397 ^ North.GetHashCode();
	}

	public override string ToString()
	{
		return string.Format(Num.Inv, "{0:0.#####},{1:0.#####},{2:0.#####},{3:0.#####}", West, South, East, North);
	}
}
