using System;
using System.Threading;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.IO;

/// <summary>
/// A point cloud whose coordinate system uses a length unit other than the metre, presented in METRES (see <see cref="UnitScaledSource"/>): the points, the bounds and the census come out multiplied by the unit
/// factors, and a query given in metres is converted back to the file's own unit before it reaches the reader, so the same points are selected as for the same survey in metres.
/// </summary>
public sealed class UnitScaledPointCloud : IPointCloudSource
{
	private readonly IPointCloudSource _inner;

	private readonly double _h;

	private readonly double _v;

	private readonly string _crs;

	/// <param name="crs">The coordinate system the file's coordinates are in (the file's own, or the one the job names when the file states none).</param>
	public UnitScaledPointCloud(IPointCloudSource inner, CrsUnitFactors factors, string crs)
	{
		_crs = crs;
		_inner = inner;
		_h = factors.Horizontal;
		_v = factors.Vertical;
	}

	public string Path => _inner.Path;

	public string FormatName => _inner.FormatName;

	public long PointCount => _inner.PointCount;

	public PointBounds Bounds
	{
		get
		{
			PointBounds b = _inner.Bounds;
			return new PointBounds(b.MinX * _h, b.MaxX * _h, b.MinY * _h, b.MaxY * _h, b.MinZ * _v, b.MaxZ * _v);
		}
	}

	public string Crs => LengthUnits.MetreEquivalent(_crs);

	public string Vertical => LengthUnits.MetreEquivalent(_inner.Vertical);

	public string CrsBasis => _inner.CrsBasis;

	public bool HasClassification => _inner.HasClassification;

	public bool HasIntensity => _inner.HasIntensity;

	public bool HasRgb => _inner.HasRgb;

	/// <summary>The query in the file's own unit.</summary>
	private PointQuery ToFile(PointQuery? q)
	{
		if (q == null)
		{
			return new PointQuery();
		}
		double h = _h;
		Func<double, double, bool>? inside = q.Inside;
		return new PointQuery
		{
			XMin = q.XMin / h,
			XMax = q.XMax / h,
			YMin = q.YMin / h,
			YMax = q.YMax / h,
			Classes = q.Classes,
			ExcludeWithheld = q.ExcludeWithheld,
			MaxCopcLevel = q.MaxCopcLevel,
			MaxPoints = q.MaxPoints,
			Inside = inside == null ? null : (Func<double, double, bool>)((x, y) => inside(x * h, y * h))
		};
	}

	public PointSet Read(PointQuery? q = null, CancellationToken ct = default(CancellationToken))
	{
		PointSet set = _inner.Read(ToFile(q), ct);
		for (int i = 0; i < set.Count; i++)
		{
			set.X[i] *= _h;
			set.Y[i] *= _h;
			set.Z[i] *= _v;
		}
		return set;
	}

	public PointCensus Census(PointQuery? q = null, CancellationToken ct = default(CancellationToken))
	{
		PointCensus c = _inner.Census(q == null ? null : ToFile(q), ct);
		if (c.Total > 0)
		{
			c.MinX *= _h;
			c.MaxX *= _h;
			c.MinY *= _h;
			c.MaxY *= _h;
			c.MinZ *= _v;
			c.MaxZ *= _v;
		}
		c.AreaM2 *= _h * _h;
		return c;
	}

	public void Dispose()
	{
		_inner.Dispose();
	}
}
