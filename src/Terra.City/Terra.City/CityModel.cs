using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Terra.City;

/// <summary>What a city object is.</summary>
public enum CityKind
{
	Building,
	Shed,
	Tower,
	Wall,
	Fence,
	Bridge
}

/// <summary>The roof form of a building.</summary>
public enum RoofType
{
	Flat,
	Shed,
	Gable,
	Hip,
	Mansard,
	/// <summary>A roof the planes could not describe (cross roofs, domes): the block model is used instead.</summary>
	Complex
}

/// <summary>A roof as a set of planes; the roof height at a point is the lowest of them (a hip, gable, shed, mansard or flat roof).</summary>
public sealed class RoofSpec
{
	public RoofType Type { get; set; }

	public List<Plane3> Planes { get; set; } = new List<Plane3>();

	/// <summary>Root-mean-square distance of the roof points from this roof (metres); 0 for edited or parametric roofs.</summary>
	public double FitRms { get; set; }

	/// <summary>Share (0..1) of the roof points within three plane tolerances of this roof.</summary>
	public double Coverage { get; set; }

	/// <summary>"measured" (fitted to points), "parametric" (made from a form and a slope) or "edited" (changed by the user).</summary>
	public string Source { get; set; } = "measured";

	public double ZAt(double x, double y)
	{
		double z = double.MaxValue;
		foreach (Plane3 p in Planes)
		{
			double v = p.ZAt(x, y);
			if (v < z)
			{
				z = v;
			}
		}
		return Planes.Count == 0 ? double.NaN : z;
	}

	public RoofSpec Clone()
	{
		return new RoofSpec
		{
			Type = Type,
			Planes = new List<Plane3>(Planes),
			FitRms = FitRms,
			Coverage = Coverage,
			Source = Source
		};
	}

	public static RoofSpec Flat(double z, string source = "measured")
	{
		RoofSpec r = new RoofSpec
		{
			Type = RoofType.Flat,
			Source = source
		};
		r.Planes.Add(new Plane3(0.0, 0.0, z));
		return r;
	}

	/// <summary>Moves every plane up by dz.</summary>
	public void Raise(double dz)
	{
		for (int i = 0; i < Planes.Count; i++)
		{
			Planes[i] = Planes[i].Raised(dz);
		}
	}

	/// <summary>Moves every plane in plan by (dx, dy).</summary>
	public void Move(double dx, double dy)
	{
		for (int i = 0; i < Planes.Count; i++)
		{
			Planes[i] = Planes[i].Moved(dx, dy);
		}
	}
}

/// <summary>One building, tower, shed, wall, fence or bridge of the city.</summary>
public sealed class CityObject
{
	public string Id { get; set; } = "";

	public CityKind Kind { get; set; }

	public string Name { get; set; } = "";

	/// <summary>Plan outline (outer ring counter-clockwise, holes clockwise), local metres.</summary>
	public Polygon Footprint { get; set; } = new Polygon();

	/// <summary>Centre line of a wall or fence (the outline is its buffer), local metres.</summary>
	public Pt[] Line { get; set; } = new Pt[0];

	public double Thickness { get; set; }

	/// <summary>Height of the wall bottoms (a bridge: the underside of the deck), local metres.</summary>
	public double BaseZ { get; set; }

	public RoofSpec Roof { get; set; } = RoofSpec.Flat(0.0);

	/// <summary>The detail the geometry is built at (1 = block, 2 = real roof).</summary>
	public int Lod { get; set; } = 2;

	/// <summary>0..1: how well the data supported the result.</summary>
	public double Confidence { get; set; } = 1.0;

	public int PointCount { get; set; }

	/// <summary>Hash of the input points and settings this object was made from.</summary>
	public string Fingerprint { get; set; } = "";

	public bool EditedFootprint { get; set; }

	public bool EditedHeight { get; set; }

	public bool EditedRoof { get; set; }

	public bool Locked { get; set; }

	public List<string> Warnings { get; set; } = new List<string>();

	public SortedDictionary<string, string> Attributes { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);

	public bool Edited => EditedFootprint || EditedHeight || EditedRoof;

	/// <summary>The highest roof point over the outline.</summary>
	public double TopZ
	{
		get
		{
			double z = double.MinValue;
			foreach (Pt p in Footprint.Outer)
			{
				z = Math.Max(z, Roof.ZAt(p.X, p.Y));
			}
			if (Roof.Planes.Count > 0 && Roof.Type != RoofType.Flat && Footprint.Outer.Length > 0)
			{
				// the ridge may lie inside the outline: sample the centroid and the plane crossings
				z = Math.Max(z, RoofMesher.MaxRoofZ(Footprint, Roof));
			}
			return z == double.MinValue ? BaseZ : z;
		}
	}

	/// <summary>The lowest roof point on the outline (the eave).</summary>
	public double EaveZ
	{
		get
		{
			double z = double.MaxValue;
			foreach (Pt p in Footprint.Outer)
			{
				z = Math.Min(z, Roof.ZAt(p.X, p.Y));
			}
			return z == double.MaxValue ? BaseZ : z;
		}
	}

	public double Height => TopZ - BaseZ;

	public double EaveHeight => EaveZ - BaseZ;

	public double Area => Footprint.Area;

	public CityObject Clone()
	{
		CityObject o = (CityObject)MemberwiseClone();
		o.Footprint = Footprint.Clone();
		o.Line = (Pt[])Line.Clone();
		o.Roof = Roof.Clone();
		o.Warnings = new List<string>(Warnings);
		o.Attributes = new SortedDictionary<string, string>(Attributes, StringComparer.Ordinal);
		return o;
	}
}

/// <summary>A whole city: the objects and what is needed to put them back in the world.</summary>
public sealed class CityModel
{
	public int Schema { get; set; } = 1;

	public string Name { get; set; } = "City";

	/// <summary>The CRS of the source points (an EPSG code or definition).</summary>
	public string Crs { get; set; } = "";

	public string VerticalCrs { get; set; } = "";

	/// <summary>Metres per horizontal unit of <see cref="Crs"/>.</summary>
	public double HorizontalToMetre { get; set; } = 1.0;

	public double VerticalToMetre { get; set; } = 1.0;

	/// <summary>Source-CRS metres of the local origin (local = source * unit - origin).</summary>
	public double OriginX { get; set; }

	public double OriginY { get; set; }

	public double OriginZ { get; set; }

	/// <summary>Where the data came from (credit text shown in reports and exports).</summary>
	public string Credit { get; set; } = "";

	public string Licence { get; set; } = "";

	public string Generator { get; set; } = "Terrain Builder City";

	public List<CityObject> Objects { get; set; } = new List<CityObject>();

	public CityObject Find(string id)
	{
		foreach (CityObject o in Objects)
		{
			if (o.Id == id)
			{
				return o;
			}
		}
		return null;
	}

	public IEnumerable<CityObject> OfKind(CityKind k)
	{
		return Objects.Where((CityObject o) => o.Kind == k);
	}

	public CityModel Clone()
	{
		CityModel m = (CityModel)MemberwiseClone();
		m.Objects = Objects.Select((CityObject o) => o.Clone()).ToList();
		return m;
	}

	/// <summary>Source-CRS x (in CRS units) of a local x.</summary>
	public double ToSourceX(double lx)
	{
		return (lx + OriginX) / HorizontalToMetre;
	}

	public double ToSourceY(double ly)
	{
		return (ly + OriginY) / HorizontalToMetre;
	}

	public double ToSourceZ(double lz)
	{
		return (lz + OriginZ) / VerticalToMetre;
	}

	/// <summary>The next free id for an object of a kind ("B-0001" ...).</summary>
	public string NextId(CityKind kind)
	{
		string prefix = IdPrefix(kind);
		int n = 1;
		HashSet<string> used = new HashSet<string>(Objects.Select((CityObject o) => o.Id), StringComparer.Ordinal);
		while (used.Contains(prefix + n.ToString("D4", CultureInfo.InvariantCulture)))
		{
			n++;
		}
		return prefix + n.ToString("D4", CultureInfo.InvariantCulture);
	}

	public static string IdPrefix(CityKind k)
	{
		switch (k)
		{
		case CityKind.Building:
			return "B-";
		case CityKind.Shed:
			return "S-";
		case CityKind.Tower:
			return "T-";
		case CityKind.Wall:
			return "W-";
		case CityKind.Fence:
			return "F-";
		case CityKind.Bridge:
			return "R-";
		default:
			return "X-";
		}
	}

	/// <summary>A stable id from the position of an object: the same place always gets the same id, whatever order the objects were found in.</summary>
	public static string PositionId(CityKind k, double x, double y)
	{
		string key = IdPrefix(k) + Math.Round(x * 10.0).ToString("R", CultureInfo.InvariantCulture) + "," + Math.Round(y * 10.0).ToString("R", CultureInfo.InvariantCulture);
		using (SHA256 sha = SHA256.Create())
		{
			byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(key));
			return IdPrefix(k) + BitConverter.ToString(h, 0, 3).Replace("-", "").ToLowerInvariant();
		}
	}
}
