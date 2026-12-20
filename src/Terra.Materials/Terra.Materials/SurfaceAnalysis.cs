using System;

namespace Terra.Materials;

public enum SurfaceOrientation
{
	/// <summary>Faces up and is nearly level: ground, floor, terrain, flat roof.</summary>
	Floor,

	/// <summary>Nearly vertical.</summary>
	Wall,

	/// <summary>Faces up and is inclined: a pitched roof.</summary>
	Slope,

	/// <summary>Faces down: a soffit or ceiling.</summary>
	Ceiling,

	/// <summary>No single orientation takes 70 percent of the area (a whole building, a box).</summary>
	Mixed
}

/// <summary>
/// What a set of triangles looks like: how much of its area is level, vertical, inclined or facing down, the average
/// normal, the dominant wall direction, and the bounds. Computed in one pass; all angles in degrees.
/// </summary>
public sealed class SurfaceAnalysis
{
	/// <summary>Faces within this angle of horizontal count as level.</summary>
	public const double LevelDeg = 10.0;

	/// <summary>Faces steeper than this count as walls.</summary>
	public const double WallDeg = 75.0;

	/// <summary>One orientation must take at least this share of the area to name the whole surface.</summary>
	public const double DominantShare = 0.7;

	public double Area { get; private set; }

	public double AreaFloor { get; private set; }

	public double AreaWall { get; private set; }

	public double AreaSlope { get; private set; }

	public double AreaCeiling { get; private set; }

	public int Triangles { get; private set; }

	public int Skipped { get; private set; }

	/// <summary>Area weighted mean of the unit normals (not normalised if the faces cancel out).</summary>
	public Vec3 MeanNormal { get; private set; }

	/// <summary>Area weighted mean normal of the vertical faces only, projected on the horizontal plane and normalised (zero if none).</summary>
	public Vec3 WallNormal { get; private set; }

	/// <summary>Area weighted mean normal of the inclined up-facing faces, normalised (zero if none).</summary>
	public Vec3 SlopeNormal { get; private set; }

	/// <summary>Direction, in degrees (-45..45], that the walls make with the X axis modulo 90; 0 when there are no walls.</summary>
	public double DominantYawDeg { get; private set; }

	/// <summary>How flat the inclined faces are together: 1 when they all have the same normal (one roof slope), smaller for hillsides.</summary>
	public double SlopeResultant { get; private set; }

	/// <summary>Inclined faces whose normals agree at least this well (cosine of about 12 degrees) form a single roof slope.</summary>
	public const double RoofResultant = 0.978;

	public Vec3 Min { get; private set; }

	public Vec3 Max { get; private set; }

	public Vec3 Centroid { get; private set; }

	public SurfaceOrientation Orientation { get; private set; }

	public SurfaceUse SuggestedUse
	{
		get
		{
			switch (Orientation)
			{
			case SurfaceOrientation.Wall:
				return SurfaceUse.Wall;
			case SurfaceOrientation.Slope:
				return SurfaceUse.Roof;
			case SurfaceOrientation.Ceiling:
				return SurfaceUse.Wall;
			case SurfaceOrientation.Floor:
				return SurfaceUse.Ground;
			default:
				if (AreaFloor + AreaSlope >= 0.9 * Area && AreaWall <= 0.05 * Area)
				{
					return SurfaceUse.Ground;
				}
				return AreaWall >= AreaSlope && AreaWall >= AreaFloor ? SurfaceUse.Wall : (AreaSlope >= AreaFloor ? SurfaceUse.Roof : SurfaceUse.Ground);
			}
		}
	}

	public static SurfaceOrientation Classify(double nz)
	{
		double c = Mx.Clamp(nz, -1.0, 1.0);
		double upDeg = Math.Acos(c) * 180.0 / Math.PI;
		if (upDeg <= LevelDeg)
		{
			return SurfaceOrientation.Floor;
		}
		if (upDeg >= 180.0 - LevelDeg)
		{
			return SurfaceOrientation.Ceiling;
		}
		if (upDeg >= WallDeg && upDeg <= 180.0 - WallDeg)
		{
			return SurfaceOrientation.Wall;
		}
		return upDeg < 90.0 ? SurfaceOrientation.Slope : SurfaceOrientation.Ceiling;
	}

	/// <summary>Analyses triangles given as packed xyz vertices and vertex indices (three per triangle). Degenerate and non-finite triangles are skipped and counted.</summary>
	public static SurfaceAnalysis From(double[] xyz, int[] tri)
	{
		if (xyz == null || tri == null)
		{
			throw new ArgumentNullException(xyz == null ? "xyz" : "tri");
		}
		SurfaceAnalysis a = new SurfaceAnalysis();
		int nv = xyz.Length / 3;
		double mnx = double.MaxValue, mny = double.MaxValue, mnz = double.MaxValue, mxx = double.MinValue, mxy = double.MinValue, mxz = double.MinValue;
		double sx = 0, sy = 0, sz = 0, sw = 0;
		double wx = 0, wy = 0, kx = 0, ky = 0, kz = 0, c4 = 0, s4 = 0;
		double cx = 0, cy = 0, cz = 0;
		for (int t = 0; t + 2 < tri.Length; t += 3)
		{
			int i0 = tri[t], i1 = tri[t + 1], i2 = tri[t + 2];
			if (i0 < 0 || i1 < 0 || i2 < 0 || i0 >= nv || i1 >= nv || i2 >= nv)
			{
				a.Skipped++;
				continue;
			}
			double ax = xyz[3 * i0], ay = xyz[3 * i0 + 1], az = xyz[3 * i0 + 2];
			double bx = xyz[3 * i1], by = xyz[3 * i1 + 1], bz = xyz[3 * i1 + 2];
			double ccx = xyz[3 * i2], ccy = xyz[3 * i2 + 1], ccz = xyz[3 * i2 + 2];
			double ux = bx - ax, uy = by - ay, uz = bz - az;
			double vx = ccx - ax, vy = ccy - ay, vz = ccz - az;
			double nx = uy * vz - uz * vy;
			double ny = uz * vx - ux * vz;
			double nzz = ux * vy - uy * vx;
			double len = Math.Sqrt(nx * nx + ny * ny + nzz * nzz);
			if (!Mx.Finite(len) || len < 1e-300)
			{
				a.Skipped++;
				continue;
			}
			double area = 0.5 * len;
			nx /= len;
			ny /= len;
			nzz /= len;
			a.Triangles++;
			a.Area += area;
			sx += nx * area;
			sy += ny * area;
			sz += nzz * area;
			sw += area;
			double tcx = (ax + bx + ccx) / 3.0, tcy = (ay + by + ccy) / 3.0, tcz = (az + bz + ccz) / 3.0;
			cx += tcx * area;
			cy += tcy * area;
			cz += tcz * area;
			mnx = Math.Min(mnx, Math.Min(ax, Math.Min(bx, ccx)));
			mny = Math.Min(mny, Math.Min(ay, Math.Min(by, ccy)));
			mnz = Math.Min(mnz, Math.Min(az, Math.Min(bz, ccz)));
			mxx = Math.Max(mxx, Math.Max(ax, Math.Max(bx, ccx)));
			mxy = Math.Max(mxy, Math.Max(ay, Math.Max(by, ccy)));
			mxz = Math.Max(mxz, Math.Max(az, Math.Max(bz, ccz)));
			switch (Classify(nzz))
			{
			case SurfaceOrientation.Floor:
				a.AreaFloor += area;
				break;
			case SurfaceOrientation.Wall:
				a.AreaWall += area;
				wx += nx * area;
				wy += ny * area;
				{
					double h = Math.Sqrt(nx * nx + ny * ny);
					if (h > 1e-9)
					{
						double th = Math.Atan2(ny, nx);
						c4 += area * Math.Cos(4.0 * th);
						s4 += area * Math.Sin(4.0 * th);
					}
				}
				break;
			case SurfaceOrientation.Slope:
				a.AreaSlope += area;
				kx += nx * area;
				ky += ny * area;
				kz += nzz * area;
				break;
			default:
				a.AreaCeiling += area;
				break;
			}
		}
		if (a.Triangles == 0)
		{
			a.Min = new Vec3(0, 0, 0);
			a.Max = new Vec3(0, 0, 0);
			a.Centroid = new Vec3(0, 0, 0);
			a.MeanNormal = Vec3.UnitZ;
			a.Orientation = SurfaceOrientation.Floor;
			return a;
		}
		a.Min = new Vec3(mnx, mny, mnz);
		a.Max = new Vec3(mxx, mxy, mxz);
		a.Centroid = new Vec3(cx / sw, cy / sw, cz / sw);
		a.MeanNormal = new Vec3(sx / sw, sy / sw, sz / sw);
		Vec3 wn = new Vec3(wx, wy, 0).Unit();
		a.WallNormal = wn;
		a.SlopeNormal = new Vec3(kx, ky, kz).Unit();
		a.SlopeResultant = a.AreaSlope > 0 ? new Vec3(kx, ky, kz).Length / a.AreaSlope : 1.0;
		a.DominantYawDeg = a.AreaWall > 0 && (c4 != 0 || s4 != 0) ? Math.Atan2(s4, c4) * 180.0 / Math.PI / 4.0 : 0.0;
		double best = Math.Max(Math.Max(a.AreaFloor, a.AreaWall), Math.Max(a.AreaSlope, a.AreaCeiling));
		if (best < DominantShare * a.Area)
		{
			a.Orientation = SurfaceOrientation.Mixed;
		}
		else if (best == a.AreaFloor)
		{
			a.Orientation = SurfaceOrientation.Floor;
		}
		else if (best == a.AreaWall)
		{
			a.Orientation = SurfaceOrientation.Wall;
		}
		else if (best == a.AreaSlope)
		{
			// one roof slope has one normal; a hillside has many, and is treated as mixed ground
			a.Orientation = a.SlopeResultant >= RoofResultant ? SurfaceOrientation.Slope : SurfaceOrientation.Mixed;
		}
		else
		{
			a.Orientation = SurfaceOrientation.Ceiling;
		}
		return a;
	}
}
