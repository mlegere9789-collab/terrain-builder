using System;
using System.Globalization;

namespace Terra.Sun;

/// <summary>Where true north lies in a model, and the conversion between sky angles and model vectors.
/// Convention: the model has +X east-ish, +Y north-ish and +Z up. <see cref="NorthAngleDeg"/> is the counter-clockwise angle, seen from above, from the model +Y axis to true north
/// (0 when +Y is true north). It equals the angle the Rhino document's EarthAnchorPoint.ModelNorth makes with +Y.</summary>
public readonly struct SunFrame
{
	/// <summary>Counter-clockwise angle in degrees from model +Y to true north.</summary>
	public double NorthAngleDeg { get; }

	public SunFrame(double northAngleDeg)
	{
		NorthAngleDeg = Normalize(northAngleDeg);
	}

	private static double Normalize(double a)
	{
		double r = a - 360.0 * Math.Floor((a + 180.0) / 360.0);
		return r;
	}

	/// <summary>Frame from the model-north vector of a Rhino EarthAnchorPoint (x, y components; a zero vector gives 0).</summary>
	public static SunFrame FromModelNorth(double x, double y)
	{
		if (Math.Abs(x) < 1e-12 && Math.Abs(y) < 1e-12)
		{
			return new SunFrame(0.0);
		}
		return new SunFrame(Math.Atan2(-x, y) * 180.0 / Math.PI);
	}

	/// <summary>Frame from a model whose +Y was rotated from grid north by <paramref name="modelRotationDeg"/> (the plug-in's Origin.RotationDeg) in a map projection whose grid convergence at the site is <paramref name="gridConvergenceDeg"/>
	/// (positive when grid north lies east of true north, as ModelCrs.GridConvergenceDeg returns it). This is the same sum the Earth anchor of a Terrain Builder model uses.</summary>
	public static SunFrame FromGrid(double modelRotationDeg, double gridConvergenceDeg)
	{
		return new SunFrame(modelRotationDeg + gridConvergenceDeg);
	}

	/// <summary>Frame from the map projection of a source CRS, found through Terra.Geodesy, at a model origin (projected coordinates).</summary>
	public static SunFrame FromCrs(string crsId, double originX, double originY, double modelRotationDeg)
	{
		return FromGrid(modelRotationDeg, Terra.Geodesy.ModelCrs.GridConvergenceDeg(crsId, originX, originY));
	}

	/// <summary>The angle Rhino's Sun object calls "North": measured from the +X axis counter-clockwise, 90 for +Y.</summary>
	public double RhinoNorthDegrees => (90.0 + NorthAngleDeg) - 360.0 * Math.Floor((90.0 + NorthAngleDeg) / 360.0);

	/// <summary>Unit vector of true north in the model (z = 0).</summary>
	public Vec3 North
	{
		get
		{
			double t = NorthAngleDeg * Math.PI / 180.0;
			return new Vec3(-Math.Sin(t), Math.Cos(t), 0.0);
		}
	}

	/// <summary>Unit vector of true east in the model (z = 0).</summary>
	public Vec3 East
	{
		get
		{
			double t = NorthAngleDeg * Math.PI / 180.0;
			return new Vec3(Math.Cos(t), Math.Sin(t), 0.0);
		}
	}

	/// <summary>Unit vector pointing from the model towards a sky direction (azimuth clockwise from north, elevation above the horizon, both degrees).</summary>
	public Vec3 Direction(double azimuthDeg, double elevationDeg)
	{
		double az = azimuthDeg * Math.PI / 180.0, el = elevationDeg * Math.PI / 180.0;
		Vec3 n = North, e = East;
		double ce = Math.Cos(el);
		return new Vec3(ce * (Math.Sin(az) * e.X + Math.Cos(az) * n.X), ce * (Math.Sin(az) * e.Y + Math.Cos(az) * n.Y), Math.Sin(el));
	}

	/// <summary>Unit vector from the model towards the Sun. The geometric elevation is used: shadows are cast by straight light.</summary>
	public Vec3 SunDirection(SunPosition p)
	{
		return Direction(p.Azimuth, p.ElevationGeometric);
	}

	/// <summary>The sky angles (azimuth, elevation in degrees) of a model direction.</summary>
	public void ToSky(Vec3 dir, out double azimuthDeg, out double elevationDeg)
	{
		Vec3 u = dir.Unit();
		Vec3 n = North, e = East;
		double dn = u.X * n.X + u.Y * n.Y, de = u.X * e.X + u.Y * e.Y;
		azimuthDeg = Math.Atan2(de, dn) * 180.0 / Math.PI;
		if (azimuthDeg < 0.0)
		{
			azimuthDeg += 360.0;
		}
		elevationDeg = Math.Asin(Math.Max(-1.0, Math.Min(1.0, u.Z))) * 180.0 / Math.PI;
	}

	public override string ToString()
	{
		return "north " + NorthAngleDeg.ToString("0.###", CultureInfo.InvariantCulture) + " deg";
	}
}
