using System;

namespace Terra.Materials;

public enum MappingKind
{
	/// <summary>One projection plane (a wall, a roof slope, level ground).</summary>
	Planar,

	/// <summary>Three projection directions chosen per face by its normal (a building, a box, anything with several orientations).</summary>
	Box
}

/// <summary>
/// How to map a tiling texture onto a surface: a frame (U, V, normal) and the size of one tile in model units.
/// One tile of the texture covers <see cref="WidthUnits"/> by <see cref="HeightUnits"/> of the surface, so a brick wall has
/// bricks of real size whatever the model unit (mm, m, ft) is. Right handed: U x V = Normal, V points up on walls.
/// </summary>
public sealed class MappingPlan
{
	public MappingKind Kind { get; set; }

	/// <summary>The point of the surface where the texture starts (lower left corner of a tile).</summary>
	public Vec3 Origin { get; set; }

	public Vec3 U { get; set; }

	public Vec3 V { get; set; }

	public Vec3 Normal { get; set; }

	/// <summary>Model units covered by one tile along U.</summary>
	public double WidthUnits { get; set; }

	/// <summary>Model units covered by one tile along V (the vertical on walls).</summary>
	public double HeightUnits { get; set; }

	/// <summary>The orientation this plan was made for.</summary>
	public SurfaceOrientation Orientation { get; set; }

	/// <summary>Human readable reason, for the log and the report.</summary>
	public string Why { get; set; } = "";

	/// <summary>Texture coordinates of a point of the surface. For box mapping the normal (unit) picks the projection.</summary>
	public void Uv(double x, double y, double z, double nx, double ny, double nz, out double u, out double v)
	{
		Vec3 p = new Vec3(x - Origin.X, y - Origin.Y, z - Origin.Z);
		if (Kind == MappingKind.Planar)
		{
			u = p.Dot(U) / WidthUnits;
			v = p.Dot(V) / HeightUnits;
			return;
		}
		Vec3 n = new Vec3(nx, ny, nz);
		double nu = Math.Abs(n.Dot(U));
		double nv = Math.Abs(n.Dot(V));
		double nn = Math.Abs(n.Dot(Normal));
		if (nn >= nu && nn >= nv)
		{
			u = p.Dot(U) / WidthUnits;
			v = p.Dot(V) / WidthUnits;
		}
		else if (nv >= nu)
		{
			u = p.Dot(U) / WidthUnits;
			v = p.Dot(Normal) / HeightUnits;
		}
		else
		{
			u = p.Dot(V) / WidthUnits;
			v = p.Dot(Normal) / HeightUnits;
		}
	}

	/// <summary>Texture coordinates for every vertex of a mesh (packed xyz, with unit vertex normals for box mapping; normals may be null for planar plans).</summary>
	public double[] VertexUvs(double[] xyz, double[] normals)
	{
		int n = xyz.Length / 3;
		double[] uv = new double[n * 2];
		for (int i = 0; i < n; i++)
		{
			double nx = 0, ny = 0, nz = 1;
			if (normals != null && normals.Length >= 3 * (i + 1))
			{
				nx = normals[3 * i];
				ny = normals[3 * i + 1];
				nz = normals[3 * i + 2];
			}
			Uv(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2], nx, ny, nz, out uv[2 * i], out uv[2 * i + 1]);
		}
		return uv;
	}
}
