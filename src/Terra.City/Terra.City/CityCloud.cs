using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.City;

/// <summary>ASPRS LAS point classes used by the city module (plus the national extensions it knows).</summary>
public static class LasClass
{
	public const byte NeverClassified = 0;

	public const byte Unclassified = 1;

	public const byte Ground = 2;

	public const byte LowVegetation = 3;

	public const byte MediumVegetation = 4;

	public const byte HighVegetation = 5;

	public const byte Building = 6;

	public const byte LowPoint = 7;

	public const byte Water = 9;

	public const byte Rail = 10;

	public const byte Road = 11;

	public const byte WireGuard = 13;

	public const byte WireConductor = 14;

	public const byte TransmissionTower = 15;

	public const byte WireConnector = 16;

	public const byte BridgeDeck = 17;

	public const byte HighNoise = 18;

	/// <summary>IGN LiDAR HD: permanent over-ground structure (walls, fences, pylons).</summary>
	public const byte PermanentOverground = 64;

	/// <summary>IGN LiDAR HD: virtual points added under water and buildings, never real returns.</summary>
	public const byte Virtual = 66;

	public static bool IsVegetation(byte c)
	{
		return c == LowVegetation || c == MediumVegetation || c == HighVegetation;
	}

	public static bool IsNoise(byte c)
	{
		return c == LowPoint || c == HighNoise;
	}

	/// <summary>Points that carry no real return and never take part in a roof, wall or fence.</summary>
	public static bool IsSynthetic(byte c)
	{
		return c == Virtual;
	}

	public static bool IsGroundLike(byte c)
	{
		return c == Ground || c == Virtual || c == Road || c == Rail;
	}
}

/// <summary>
/// A point cloud prepared for the city module: metres, local coordinates (the origin is subtracted so
/// every value is small), parallel arrays. The conversion from the file's units is recorded.
/// </summary>
public sealed class CityCloud
{
	public double[] X;

	public double[] Y;

	public double[] Z;

	public byte[] Class;

	public byte[] ReturnNumber;

	public byte[] NumberOfReturns;

	public ushort[] Intensity;

	public int Count { get; private set; }

	/// <summary>Horizontal origin (metres, in the source CRS axes) that was subtracted from X and Y.</summary>
	public double OriginX { get; set; }

	public double OriginY { get; set; }

	/// <summary>Vertical origin (metres) subtracted from Z.</summary>
	public double OriginZ { get; set; }

	/// <summary>Metres per horizontal unit of the source CRS (1 for metres, 0.3048 for feet).</summary>
	public double HorizontalToMetre { get; set; } = 1.0;

	/// <summary>Metres per vertical unit of the source CRS.</summary>
	public double VerticalToMetre { get; set; } = 1.0;

	/// <summary>The CRS the points were given in (an EPSG code or a definition), "" when none was known.</summary>
	public string Crs { get; set; } = "";

	public string VerticalCrs { get; set; } = "";

	public CityCloud(int capacity = 1024)
	{
		capacity = Math.Max(16, capacity);
		X = new double[capacity];
		Y = new double[capacity];
		Z = new double[capacity];
		Class = new byte[capacity];
		ReturnNumber = new byte[capacity];
		NumberOfReturns = new byte[capacity];
		Intensity = new ushort[capacity];
	}

	public void Add(double x, double y, double z, byte cls = 1, byte rn = 1, byte nr = 1, ushort intensity = 0)
	{
		if (Count == X.Length)
		{
			int n = Count * 2;
			Array.Resize(ref X, n);
			Array.Resize(ref Y, n);
			Array.Resize(ref Z, n);
			Array.Resize(ref Class, n);
			Array.Resize(ref ReturnNumber, n);
			Array.Resize(ref NumberOfReturns, n);
			Array.Resize(ref Intensity, n);
		}
		X[Count] = x;
		Y[Count] = y;
		Z[Count] = z;
		Class[Count] = cls;
		ReturnNumber[Count] = rn;
		NumberOfReturns[Count] = nr;
		Intensity[Count] = intensity;
		Count++;
	}

	/// <summary>Number of bytes the arrays of this cloud hold.</summary>
	public long Bytes => (long)X.Length * (8 + 8 + 8 + 1 + 1 + 1 + 2);

	public void Bounds(out double x0, out double y0, out double z0, out double x1, out double y1, out double z1)
	{
		x0 = double.MaxValue;
		y0 = double.MaxValue;
		z0 = double.MaxValue;
		x1 = double.MinValue;
		y1 = double.MinValue;
		z1 = double.MinValue;
		for (int i = 0; i < Count; i++)
		{
			if (X[i] < x0)
			{
				x0 = X[i];
			}
			if (X[i] > x1)
			{
				x1 = X[i];
			}
			if (Y[i] < y0)
			{
				y0 = Y[i];
			}
			if (Y[i] > y1)
			{
				y1 = Y[i];
			}
			if (Z[i] < z0)
			{
				z0 = Z[i];
			}
			if (Z[i] > z1)
			{
				z1 = Z[i];
			}
		}
		if (Count == 0)
		{
			x0 = y0 = z0 = x1 = y1 = z1 = 0.0;
		}
	}

	/// <summary>Counts per ASPRS class (index = class).</summary>
	public long[] ClassCounts()
	{
		long[] c = new long[256];
		for (int i = 0; i < Count; i++)
		{
			c[Class[i]]++;
		}
		return c;
	}

	/// <summary>True when the cloud carries a real classification: at least some points are ground AND at least some are something else than 0/1/2.</summary>
	public bool HasClassification()
	{
		return ClassCounts().Summarize().Informative;
	}

	/// <summary>Converts source-unit coordinates to this cloud's local metres.</summary>
	public static CityCloud FromPointSet(PointSet ps, double hToM = 1.0, double vToM = 1.0, string crs = "", bool dropNoise = true, bool dropWithheldClasses = true)
	{
		CityCloud c = new CityCloud(Math.Max(16, ps.Count));
		double ox = double.MaxValue;
		double oy = double.MaxValue;
		double oz = double.MaxValue;
		for (int i = 0; i < ps.Count; i++)
		{
			if (!Compat.IsFinite(ps.X[i]) || !Compat.IsFinite(ps.Y[i]) || !Compat.IsFinite(ps.Z[i]))
			{
				continue;
			}
			ox = Math.Min(ox, ps.X[i] * hToM);
			oy = Math.Min(oy, ps.Y[i] * hToM);
			oz = Math.Min(oz, ps.Z[i] * vToM);
		}
		if (ox == double.MaxValue)
		{
			ox = oy = oz = 0.0;
		}
		// origin rounded down to whole 100 m so that local coordinates of one place do not depend on the order of the points
		ox = Math.Floor(ox / 100.0) * 100.0;
		oy = Math.Floor(oy / 100.0) * 100.0;
		oz = Math.Floor(oz / 10.0) * 10.0;
		c.OriginX = ox;
		c.OriginY = oy;
		c.OriginZ = oz;
		c.HorizontalToMetre = hToM;
		c.VerticalToMetre = vToM;
		c.Crs = crs ?? "";
		// the points enter in one canonical order (by x, y, z, then the other fields): the sums of the fits then run in the same order whichever file came first
		foreach (int i in CanonicalOrder(ps, dropNoise))
		{
			c.Add(ps.X[i] * hToM - ox, ps.Y[i] * hToM - oy, ps.Z[i] * vToM - oz, ps.Class[i], ps.ReturnNumber[i], ps.NumberOfReturns[i], ps.Intensity[i]);
		}
		return c;
	}

	/// <summary>The indices of the usable points (finite, not noise when asked) in the order of x, then y, z, class, intensity, return number, number of returns.</summary>
	internal static int[] CanonicalOrder(PointSet ps, bool dropNoise)
	{
		int[] idx = new int[ps.Count];
		int m = 0;
		for (int i = 0; i < ps.Count; i++)
		{
			if (!Compat.IsFinite(ps.X[i]) || !Compat.IsFinite(ps.Y[i]) || !Compat.IsFinite(ps.Z[i]))
			{
				continue;
			}
			if (dropNoise && LasClass.IsNoise(ps.Class[i]))
			{
				continue;
			}
			idx[m++] = i;
		}
		Array.Resize(ref idx, m);
		double[] keys = new double[m];
		for (int k = 0; k < m; k++)
		{
			keys[k] = ps.X[idx[k]];
		}
		Array.Sort(keys, idx);
		IComparer<int> tie = new PointTie(ps);
		int start = 0;
		while (start < m)
		{
			int end = start + 1;
			while (end < m && keys[end] == keys[start])
			{
				end++;
			}
			if (end - start > 1)
			{
				Array.Sort(idx, start, end - start, tie);
			}
			start = end;
		}
		return idx;
	}

	private sealed class PointTie : IComparer<int>
	{
		private readonly PointSet _p;

		public PointTie(PointSet p)
		{
			_p = p;
		}

		public int Compare(int a, int b)
		{
			int r = _p.Y[a].CompareTo(_p.Y[b]);
			if (r != 0)
			{
				return r;
			}
			r = _p.Z[a].CompareTo(_p.Z[b]);
			if (r != 0)
			{
				return r;
			}
			r = _p.Class[a].CompareTo(_p.Class[b]);
			if (r != 0)
			{
				return r;
			}
			r = _p.Intensity[a].CompareTo(_p.Intensity[b]);
			if (r != 0)
			{
				return r;
			}
			r = _p.ReturnNumber[a].CompareTo(_p.ReturnNumber[b]);
			return r != 0 ? r : _p.NumberOfReturns[a].CompareTo(_p.NumberOfReturns[b]);
		}
	}

	/// <summary>Source-unit X of a local metre value (the reverse of <see cref="FromPointSet"/>).</summary>
	public double ToSourceX(double localX)
	{
		return (localX + OriginX) / HorizontalToMetre;
	}

	public double ToSourceY(double localY)
	{
		return (localY + OriginY) / HorizontalToMetre;
	}

	public double ToSourceZ(double localZ)
	{
		return (localZ + OriginZ) / VerticalToMetre;
	}

	/// <summary>Re-expresses the points relative to another origin (the same world position, a different local origin).</summary>
	public void Rebase(double ox, double oy, double oz)
	{
		double dx = OriginX - ox;
		double dy = OriginY - oy;
		double dz = OriginZ - oz;
		if (dx == 0.0 && dy == 0.0 && dz == 0.0)
		{
			return;
		}
		for (int i = 0; i < Count; i++)
		{
			X[i] += dx;
			Y[i] += dy;
			Z[i] += dz;
		}
		OriginX = ox;
		OriginY = oy;
		OriginZ = oz;
	}

	/// <summary>A copy of the points inside a rectangle (local metres).</summary>
	public CityCloud Crop(double x0, double y0, double x1, double y1)
	{
		CityCloud o = Empty();
		for (int i = 0; i < Count; i++)
		{
			if (X[i] >= x0 && X[i] <= x1 && Y[i] >= y0 && Y[i] <= y1)
			{
				o.Add(X[i], Y[i], Z[i], Class[i], ReturnNumber[i], NumberOfReturns[i], Intensity[i]);
			}
		}
		return o;
	}

	public CityCloud Empty()
	{
		CityCloud o = new CityCloud(16);
		o.OriginX = OriginX;
		o.OriginY = OriginY;
		o.OriginZ = OriginZ;
		o.HorizontalToMetre = HorizontalToMetre;
		o.VerticalToMetre = VerticalToMetre;
		o.Crs = Crs;
		o.VerticalCrs = VerticalCrs;
		return o;
	}

	public CityCloud Clone()
	{
		CityCloud o = Empty();
		for (int i = 0; i < Count; i++)
		{
			o.Add(X[i], Y[i], Z[i], Class[i], ReturnNumber[i], NumberOfReturns[i], Intensity[i]);
		}
		return o;
	}

	public override string ToString()
	{
		return Count.ToString(CultureInfo.InvariantCulture) + " points";
	}
}

/// <summary>What the class histogram of a cloud says about its classification.</summary>
public sealed class ClassSummary
{
	public long Total;

	public long Ground;

	public long Building;

	public long Vegetation;

	public long BridgeDeck;

	public long Unclassified;

	public long Other;

	/// <summary>True when the file separates ground from non-ground and says more than "ground / everything else".</summary>
	public bool Informative;

	/// <summary>True when the file separates at least ground from the rest.</summary>
	public bool HasGround;
}

public static class ClassSummaryExtensions
{
	public static ClassSummary Summarize(this long[] counts)
	{
		ClassSummary s = new ClassSummary();
		for (int c = 0; c < 256; c++)
		{
			long n = counts[c];
			s.Total += n;
			if (c == LasClass.Ground)
			{
				s.Ground += n;
			}
			else if (c == LasClass.Building)
			{
				s.Building += n;
			}
			else if (LasClass.IsVegetation((byte)c))
			{
				s.Vegetation += n;
			}
			else if (c == LasClass.BridgeDeck)
			{
				s.BridgeDeck += n;
			}
			else if (c == LasClass.NeverClassified || c == LasClass.Unclassified)
			{
				s.Unclassified += n;
			}
			else
			{
				s.Other += n;
			}
		}
		s.HasGround = s.Total > 0 && s.Ground * 50 >= s.Total;
		// "informative": ground is separated AND buildings or vegetation or deck exist as classes
		s.Informative = s.HasGround && (s.Building + s.Vegetation + s.BridgeDeck) * 200 >= s.Total;
		return s;
	}
}
