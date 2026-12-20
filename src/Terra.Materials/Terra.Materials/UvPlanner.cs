using System;
using Terra.Core;

namespace Terra.Materials;

/// <summary>
/// Chooses the UV mapping of a surface from its orientation and its size in model units. Pure geometry on arrays; the
/// Rhino shell turns the plan into a Rhino texture mapping (plane or box) with exactly the same frame and tile size.
/// </summary>
public static class UvPlanner
{
	/// <summary>Plan the mapping of a surface for a material.</summary>
	/// <param name="a">The analysis of the surface triangles.</param>
	/// <param name="m">The material (gives the real size of one tile).</param>
	/// <param name="unitsPerMetre">Model units in one metre (1000 for a model in millimetres, 3.28084 for feet).</param>
	/// <param name="style">The user's scale, rotation and variation.</param>
	/// <param name="objectKey">Any stable text of the object (its id); used to start the pattern at a different place on each object.</param>
	public static MappingPlan Plan(SurfaceAnalysis a, PbrMaterial m, double unitsPerMetre, MaterialStyle style, string objectKey)
	{
		if (a == null)
		{
			throw new ArgumentNullException("a");
		}
		if (m == null)
		{
			throw new ArgumentNullException("m");
		}
		if (!Mx.Finite(unitsPerMetre) || unitsPerMetre <= 0.0)
		{
			throw new ArgumentOutOfRangeException("unitsPerMetre", "Model units per metre must be a positive number.");
		}
		MaterialStyle st = (style ?? new MaterialStyle()).Sanitised();
		double w = m.TileWidthM * unitsPerMetre * st.Scale;
		double h = m.TileHeightM * unitsPerMetre * st.Scale;
		MappingPlan p = new MappingPlan { WidthUnits = w, HeightUnits = h, Orientation = a.Orientation };
		Vec3 up = Vec3.UnitZ;
		SurfaceOrientation o = a.Orientation;
		if (o == SurfaceOrientation.Wall && a.WallNormal.Length > 0.5)
		{
			p.Kind = MappingKind.Planar;
			p.Normal = a.WallNormal;
			p.U = up.Cross(a.WallNormal).Unit();
			p.V = up;
			p.Why = "wall: texture runs along the wall, up is up";
		}
		else if (o == SurfaceOrientation.Slope && a.SlopeNormal.Length > 0.5)
		{
			p.Kind = MappingKind.Planar;
			p.Normal = a.SlopeNormal;
			p.U = up.Cross(a.SlopeNormal).Unit();
			p.V = a.SlopeNormal.Cross(p.U).Unit();
			p.Why = "roof slope: rows run along the eaves, courses climb the slope";
		}
		else if (o == SurfaceOrientation.Floor)
		{
			p.Kind = MappingKind.Planar;
			p.Normal = Vec3.UnitZ;
			p.U = Vec3.UnitX;
			p.V = Vec3.UnitY;
			p.Why = "level surface: texture laid on the XY plane";
		}
		else if (o == SurfaceOrientation.Ceiling)
		{
			p.Kind = MappingKind.Planar;
			p.Normal = new Vec3(0, 0, -1);
			p.U = Vec3.UnitX;
			p.V = new Vec3(0, -1, 0);
			p.Why = "downward facing surface: texture seen from below";
		}
		else
		{
			double yaw = a.DominantYawDeg * Math.PI / 180.0;
			p.Kind = MappingKind.Box;
			p.U = new Vec3(Math.Cos(yaw), Math.Sin(yaw), 0);
			p.V = new Vec3(-Math.Sin(yaw), Math.Cos(yaw), 0);
			p.Normal = Vec3.UnitZ;
			p.Why = "several orientations: box mapping aligned with the walls";
		}
		if (Math.Abs(st.RotationDeg) > 1e-9)
		{
			double r = st.RotationDeg * Math.PI / 180.0;
			Vec3 u0 = p.U;
			Vec3 v0 = p.V;
			double c = Math.Cos(r);
			double s = Math.Sin(r);
			p.U = (u0 * c + v0 * s).Unit();
			p.V = (v0 * c - u0 * s).Unit();
		}
		// start the texture at the lower left corner of the surface so a wall begins with a whole brick
		Vec3 cen = a.Centroid;
		double minU = double.MaxValue;
		double minV = double.MaxValue;
		double minN = double.MaxValue;
		for (int ix = 0; ix < 2; ix++)
		{
			for (int iy = 0; iy < 2; iy++)
			{
				for (int iz = 0; iz < 2; iz++)
				{
					Vec3 c = new Vec3(ix == 0 ? a.Min.X : a.Max.X, iy == 0 ? a.Min.Y : a.Max.Y, iz == 0 ? a.Min.Z : a.Max.Z) - cen;
					minU = Math.Min(minU, c.Dot(p.U));
					minV = Math.Min(minV, c.Dot(p.V));
					minN = Math.Min(minN, c.Dot(p.Normal));
				}
			}
		}
		Vec3 origin = cen + p.U * minU + p.V * minV + p.Normal * minN;
		// hilly ground (up-facing faces of every slope, no walls) is ground too: it must line up with its neighbours
		bool ground = o == SurfaceOrientation.Floor || o == SurfaceOrientation.Ceiling || (o == SurfaceOrientation.Mixed && a.AreaFloor + a.AreaSlope >= 0.9 * a.Area);
		if (ground)
		{
			// level and hilly ground keep one pattern across neighbouring objects: anchor on the model origin
			origin = new Vec3(0, 0, 0);
		}
		if (st.VaryPerObject && !ground)
		{
			double ou;
			double ov;
			Offset(objectKey, out ou, out ov);
			origin = origin - p.U * (ou * w) - p.V * (ov * h);
		}
		p.Origin = origin;
		return p;
	}

	/// <summary>A stable offset in tile units (0..1) for an object key; empty keys give 0.</summary>
	public static void Offset(string key, out double u, out double v)
	{
		if (string.IsNullOrEmpty(key))
		{
			u = 0.0;
			v = 0.0;
			return;
		}
		uint h = 2166136261U;
		for (int i = 0; i < key.Length; i++)
		{
			h = unchecked((h ^ key[i]) * 16777619U);
		}
		uint a = Noise.Mix(h);
		uint b = Noise.Mix(h ^ 0x9E3779B9U);
		u = (a >> 8) / 16777216.0;
		v = (b >> 8) / 16777216.0;
	}
}
