using System;
using System.Collections.Generic;

namespace Terra.Sun;

/// <summary>The geometry that blocks the Sun: a set of triangle meshes in one model, with a BVH for ray queries. Thread-safe once built.</summary>
public sealed class ShadowScene
{
	private readonly Bvh _bvh;

	/// <summary>The meshes in the order given.</summary>
	public IReadOnlyList<TriMesh> Casters { get; }
	/// <summary>Diagonal of the bounding box, in model units.</summary>
	public double Diagonal { get; }
	/// <summary>Lower corner of the bounding box.</summary>
	public Vec3 Min { get; }
	/// <summary>Upper corner of the bounding box.</summary>
	public Vec3 Max { get; }
	/// <summary>Distance by which a ray start is moved off its surface, in model units. 1e-6 of the scene diagonal, at least 1e-9.</summary>
	public double Offset { get; }

	public ShadowScene(IReadOnlyList<TriMesh> casters)
	{
		Casters = casters ?? throw new ArgumentNullException("casters");
		_bvh = new Bvh(casters);
		_bvh.Bounds(out Vec3 mn, out Vec3 mx);
		Min = mn;
		Max = mx;
		Diagonal = (mx - mn).Length;
		Offset = Math.Max(1e-9, 1e-6 * Diagonal);
	}

	/// <summary>Number of triangles in the scene.</summary>
	public int TriangleCount => _bvh.TriangleCount;

	/// <summary>True when the straight line from the point towards the Sun is free of geometry. The start is moved off the surface along the normal (when given) and along the ray so that the surface the point lies on never shadows itself.</summary>
	public bool IsLit(Vec3 point, Vec3 normal, Vec3 sunDirection)
	{
		Vec3 start = point + normal * Offset + sunDirection * Offset;
		double reach = Diagonal * 2.0 + 1.0;
		if (start.Z > Max.Z + Offset && sunDirection.Z > 0.0)
		{
			return true; // above everything and heading up
		}
		return !_bvh.AnyHit(start, sunDirection, 0.0, reach);
	}

	/// <summary>True when a ray from the point in the direction hits nothing within the distance.</summary>
	public bool IsClear(Vec3 point, Vec3 direction, double distance)
	{
		return !_bvh.AnyHit(point + direction * Offset, direction, 0.0, distance);
	}

	/// <summary>Distance to the first surface along a ray, or null.</summary>
	public double? Distance(Vec3 origin, Vec3 direction, double maxDistance)
	{
		if (_bvh.Nearest(origin, direction, 0.0, maxDistance, out double t, out _, out _))
		{
			return t;
		}
		return null;
	}

	/// <summary>The first hit along a ray: distance, mesh index, triangle index.</summary>
	public bool Hit(Vec3 origin, Vec3 direction, double maxDistance, out double t, out int mesh, out int triangle)
	{
		return _bvh.Nearest(origin, direction, 0.0, maxDistance, out t, out mesh, out triangle);
	}
}
