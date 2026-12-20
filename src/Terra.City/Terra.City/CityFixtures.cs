using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.City;

/// <summary>What a synthetic object is (the answer the tests compare against).</summary>
public sealed class TruthObject
{
	public CityKind Kind;

	public Polygon Footprint;

	/// <summary>Centre line (walls, fences).</summary>
	public Pt[] Line;

	public double Thickness;

	public double BaseZ;

	public double EaveZ;

	public double TopZ;

	public RoofType Roof;

	public double SlopeDeg;

	public string Name = "";

	/// <summary>Set for rectangular buildings: centre, ridge axis (degrees), length along the ridge, width across it.</summary>
	public bool IsRect;

	public Pt Center;

	public double AxisDeg;

	public double Len;

	public double Wid;
}

/// <summary>A synthetic city: buildings with known roofs, trees, other structures on a gently sloping ground, with the answer attached.</summary>
public sealed class SynthScene
{
	public double X0;

	public double Y0;

	public double X1;

	public double Y1;

	public double GroundZ0 = 10.0;

	public double SlopeX;

	public double SlopeY;

	public double Wave;

	public List<TruthObject> Truth = new List<TruthObject>();

	public List<double[]> Trees = new List<double[]>();

	public List<double[]> Cars = new List<double[]>();

	/// <summary>Rectangles (x0, y0, x1, y1, depth) where the ground is dug out (canals under bridges).</summary>
	public List<double[]> Trenches = new List<double[]>();

	public double Ground(double x, double y)
	{
		double z = GroundZ0 + SlopeX * (x - X0) + SlopeY * (y - Y0) + Wave * Math.Sin((x - X0) / 23.0) * Math.Cos((y - Y0) / 31.0);
		foreach (double[] t in Trenches)
		{
			if (x >= t[0] && x <= t[2] && y >= t[1] && y <= t[3])
			{
				z -= t[4];
			}
		}
		return z;
	}
}

/// <summary>How a synthetic scene is turned into a point cloud.</summary>
public sealed class SynthOptions
{
	/// <summary>Points per square metre of ground and roof.</summary>
	public double Density = 8.0;

	/// <summary>Standard deviation of the height noise (metres).</summary>
	public double NoiseZ = 0.03;

	public double NoiseXY = 0.02;

	/// <summary>Write the true class of each point (ground 2, building 6, vegetation 5/4, bridge deck 17, structure 64) instead of "unclassified" (1).</summary>
	public bool Classified = true;

	/// <summary>When not classified, still mark the ground points with class 2 (as many surveys do).</summary>
	public bool GroundOnly;

	/// <summary>Share of facade points relative to roof points (aerial LiDAR sees walls only from the side).</summary>
	public double Facade = 0.12;

	public int Seed = 7;

	/// <summary>Number of stray low and high points (noise) added.</summary>
	public int Outliers;

	public double HorizontalToMetre = 1.0;

	public double VerticalToMetre = 1.0;

	public double OffsetX;

	public double OffsetY;

	public string Crs = "";
}

/// <summary>A place of the test matrix: where it is, how its data is delivered, and what its synthetic city looks like.</summary>
public sealed class PlaceFixture
{
	public string Id = "";

	public string Name = "";

	public string Country = "";

	public string Crs = "";

	/// <summary>Metres per horizontal unit of the CRS.</summary>
	public double UnitToMetre = 1.0;

	public double OriginE;

	public double OriginN;

	public string Style = "";

	public double Density;

	public bool Classified;

	public double SlopeX;

	public double SlopeY;

	public int Seed;

	public override string ToString()
	{
		return Id;
	}
}

/// <summary>Generates synthetic LiDAR scenes and the test matrix of places.</summary>
public static class CityFixtures
{
	/// <summary>The labelled test matrix: 21 places in 13 countries. A place is only a fixture here; nothing in the module depends on it.</summary>
	public static readonly IReadOnlyList<PlaceFixture> Places = new List<PlaceFixture>
	{
		P("nl-utrecht", "Utrecht", "Netherlands", "EPSG:28992", 1.0, 136500, 456200, "rows", 12, true, 0.0, 0.0, 11),
		P("nl-amsterdam", "Amsterdam", "Netherlands", "EPSG:28992", 1.0, 121000, 487000, "courtyard", 10, true, 0.0, 0.0, 12),
		P("ch-bern", "Bern", "Switzerland", "EPSG:2056", 1.0, 2600500, 1199800, "mansard", 10, true, 0.04, 0.02, 13),
		P("ch-zurich", "Zurich", "Switzerland", "EPSG:2056", 1.0, 2683200, 1248000, "detached", 12, false, 0.03, -0.02, 14),
		P("cl-valparaiso", "Valparaiso", "Chile", "EPSG:32719", 1.0, 258000, 6340000, "hillside", 8, false, 0.12, 0.06, 15),
		P("ke-nairobi", "Nairobi", "Kenya", "EPSG:32737", 1.0, 258000, 9857000, "village", 9, false, 0.01, 0.01, 16),
		P("jp-kyoto", "Kyoto", "Japan", "EPSG:6674", 1.0, -23000, -110000, "rows", 10, true, 0.0, 0.01, 17),
		P("jp-tokyo", "Tokyo", "Japan", "EPSG:6677", 1.0, -5000, -35000, "highrise", 8, true, 0.0, 0.0, 18),
		P("us-austin", "Austin", "United States", "EPSG:2277", 0.30480060960121924, 3110000, 10070000, "detached", 8, true, 0.02, 0.03, 19),
		P("us-philadelphia", "Philadelphia", "United States", "EPSG:2272", 0.30480060960121924, 2690000, 235000, "rows", 10, false, 0.0, 0.0, 20),
		P("us-eugene", "Eugene", "United States", "EPSG:2992", 0.3048, 4270000, 870000, "canal", 9, false, 0.01, 0.0, 21),
		P("us-seattle", "Seattle", "United States", "EPSG:2926", 0.30480060960121924, 1270000, 240000, "hillside", 8, true, 0.08, 0.0, 22),
		P("au-sydney", "Sydney", "Australia", "EPSG:7856", 1.0, 334000, 6252000, "detached", 10, true, 0.03, 0.0, 23),
		P("nz-auckland", "Auckland", "New Zealand", "EPSG:2193", 1.0, 1757000, 5919000, "detached", 9, false, 0.02, 0.04, 24),
		P("de-berlin", "Berlin", "Germany", "EPSG:25833", 1.0, 391000, 5820000, "courtyard", 12, true, 0.0, 0.0, 25),
		P("de-munich", "Munich", "Germany", "EPSG:25832", 1.0, 691000, 5334000, "mansard", 10, false, 0.0, 0.0, 26),
		P("fr-paris", "Paris", "France", "EPSG:2154", 1.0, 652000, 6862000, "mansard", 10, true, 0.0, 0.0, 27),
		P("fr-lyon", "Lyon", "France", "EPSG:2154", 1.0, 842000, 6519000, "rows", 12, true, 0.02, 0.0, 28),
		P("gb-edinburgh", "Edinburgh", "United Kingdom", "EPSG:27700", 1.0, 325000, 673000, "village", 10, true, 0.05, 0.02, 29),
		P("no-oslo", "Oslo", "Norway", "EPSG:25832", 1.0, 598000, 6642000, "detached", 9, false, 0.05, 0.03, 30),
		P("sg-singapore", "Singapore", "Singapore", "EPSG:3414", 1.0, 30000, 31000, "highrise", 8, true, 0.0, 0.0, 31)
	};

	private static PlaceFixture P(string id, string name, string country, string crs, double unit, double e, double n, string style, double density, bool classified, double sx, double sy, int seed)
	{
		return new PlaceFixture
		{
			Id = id,
			Name = name,
			Country = country,
			Crs = crs,
			UnitToMetre = unit,
			OriginE = e,
			OriginN = n,
			Style = style,
			Density = density,
			Classified = classified,
			SlopeX = sx,
			SlopeY = sy,
			Seed = seed
		};
	}

	// ------------------------------------------------------------------ roofs (the analytic truth)

	/// <summary>The roof height above the eave of an axis-aligned rectangular roof: u along the ridge, v across it, half sizes hl and hw.</summary>
	public static double RoofRise(RoofType type, double u, double v, double hl, double hw, double slopeDeg)
	{
		double t = Math.Tan(slopeDeg * Math.PI / 180.0);
		switch (type)
		{
		case RoofType.Flat:
			return 0.0;
		case RoofType.Shed:
			return t * (v + hw);
		case RoofType.Gable:
			return t * (hw - Math.Abs(v));
		case RoofType.Hip:
			return t * Math.Min(hw - Math.Abs(v), hl - Math.Abs(u));
		case RoofType.Mansard:
		{
			double d = Math.Min(hw - Math.Abs(v), hl - Math.Abs(u));
			double steep = Math.Tan(70.0 * Math.PI / 180.0);
			double d1 = Math.Min(1.8, hw * 0.4);
			return Math.Min(steep * d, steep * d1 + t * (d - d1));
		}
		default:
			return 0.0;
		}
	}

	// ------------------------------------------------------------------ scene construction

	private static TruthObject House(double cx, double cy, double angleDeg, double len, double wid, double eave, RoofType roof, double slope, double baseZ, string name, CityKind kind = CityKind.Building)
	{
		double a = angleDeg * Math.PI / 180.0;
		Pt u = new Pt(Math.Cos(a), Math.Sin(a));
		Pt v = new Pt(-u.Y, u.X);
		Pt[] ring = new Pt[4]
		{
			new Pt(cx - u.X * len / 2.0 - v.X * wid / 2.0, cy - u.Y * len / 2.0 - v.Y * wid / 2.0),
			new Pt(cx + u.X * len / 2.0 - v.X * wid / 2.0, cy + u.Y * len / 2.0 - v.Y * wid / 2.0),
			new Pt(cx + u.X * len / 2.0 + v.X * wid / 2.0, cy + u.Y * len / 2.0 + v.Y * wid / 2.0),
			new Pt(cx - u.X * len / 2.0 + v.X * wid / 2.0, cy - u.Y * len / 2.0 + v.Y * wid / 2.0)
		};
		double rise = RoofRise(roof, 0.0, 0.0, len / 2.0, wid / 2.0, slope);
		if (roof == RoofType.Shed)
		{
			rise = RoofRise(roof, 0.0, wid / 2.0, len / 2.0, wid / 2.0, slope);
		}
		return new TruthObject
		{
			Kind = kind,
			Footprint = new Polygon(ring),
			BaseZ = baseZ,
			EaveZ = baseZ + eave,
			TopZ = baseZ + eave + rise,
			Roof = roof,
			SlopeDeg = (roof == RoofType.Flat) ? 0.0 : slope,
			Name = name
		};
	}

	private static TruthObject Rect(double cx, double cy, double angleDeg, double len, double wid, double eave, RoofType roof, double slope, double baseZ, string name, CityKind kind = CityKind.Building)
	{
		TruthObject t = House(cx, cy, angleDeg, len, wid, eave, roof, slope, baseZ, name, kind);
		t.IsRect = true;
		t.Center = new Pt(cx, cy);
		t.AxisDeg = angleDeg;
		t.Len = len;
		t.Wid = wid;
		return t;
	}

	/// <summary>Builds the scene of a style ("rows", "courtyard", "detached", "highrise", "mansard", "village", "hillside", "canal", "longhall").</summary>
	public static SynthScene BuildScene(string style, int seed, double slopeX = 0.0, double slopeY = 0.0)
	{
		CityRng rng = new CityRng(seed);
		SynthScene s = new SynthScene
		{
			X0 = 0.0,
			Y0 = 0.0,
			X1 = 150.0,
			Y1 = 130.0,
			SlopeX = slopeX,
			SlopeY = slopeY,
			GroundZ0 = 20.0 + rng.Double() * 30.0,
			Wave = 0.4
		};
		double angle = rng.Double() * 80.0 - 40.0;
		Func<double, double, double> g = s.Ground;
		switch (style)
		{
		case "rows":
		{
			// two terraced rows of gable houses, 6 m wide; the ridge runs across the row
			for (int row = 0; row < 2; row++)
			{
				for (int k = 0; k < 7; k++)
				{
					double ax = angle * Math.PI / 180.0;
					double along = 20.0 + k * 7.9;
					double across = 30.0 + row * 45.0;
					Pt c = Rot(new Pt(along, across), angle, new Pt(75.0, 65.0));
					double bz = g(c.X, c.Y);
					double ridgeDeg = angle + 90.0;
					s.Truth.Add(Rect(c.X, c.Y, ridgeDeg, 10.0, 6.0, 5.5 + (k % 3) * 0.0, RoofType.Gable, 35.0 + (row * 5), bz, "row-" + row + "-" + k));
					_ = ax;
				}
			}
			AddTrees(s, rng, 6);
			break;
		}
		case "courtyard":
		{
			// a closed perimeter block with a courtyard (a polygon with a hole) and flat roof, plus two slab blocks
			Pt c = new Pt(60.0, 60.0);
			Pt[] outer = Squareish(c, 40.0, 36.0, angle);
			Pt[] hole = Squareish(c, 16.0, 14.0, angle);
			double bz = g(c.X, c.Y) - 0.3;
			TruthObject block = new TruthObject
			{
				Kind = CityKind.Building,
				Footprint = new Polygon(outer, new List<Pt[]> { hole }),
				BaseZ = bz,
				EaveZ = bz + 16.0,
				TopZ = bz + 16.0,
				Roof = RoofType.Flat,
				Name = "block"
			};
			s.Truth.Add(block);
			Pt c2 = Rot(new Pt(105.0, 40.0), angle, new Pt(75.0, 65.0));
			s.Truth.Add(Rect(c2.X, c2.Y, angle, 28.0, 12.0, 11.0, RoofType.Flat, 0.0, g(c2.X, c2.Y), "slab-a"));
			Pt c3 = Rot(new Pt(110.0, 95.0), angle, new Pt(75.0, 65.0));
			s.Truth.Add(Rect(c3.X, c3.Y, angle, 26.0, 11.0, 8.0, RoofType.Shed, 8.0, g(c3.X, c3.Y), "slab-b"));
			AddTrees(s, rng, 4);
			break;
		}
		case "detached":
		{
			for (int k = 0; k < 8; k++)
			{
				double px = 22.0 + (k % 4) * 34.0 + rng.Double() * 4.0;
				double py = 35.0 + (k / 4) * 55.0 + rng.Double() * 4.0;
				double ang = angle + (rng.Double() - 0.5) * 6.0;
				RoofType rt = (k % 2 == 0) ? RoofType.Hip : RoofType.Gable;
				s.Truth.Add(Rect(px, py, ang, 11.0 + (k % 3), 8.5, 3.2, rt, 28.0 + (k % 3) * 4.0, g(px, py), "house-" + k));
			}
			s.Truth.Add(Shed(30.0, 12.0, angle, g, "shed-a"));
			s.Truth.Add(Shed(120.0, 118.0, angle, g, "shed-b"));
			AddTrees(s, rng, 14);
			AddCars(s, rng, 3);
			break;
		}
		case "highrise":
		{
			s.Truth.Add(Rect(35.0, 40.0, angle, 32.0, 20.0, 38.0, RoofType.Flat, 0.0, g(35.0, 40.0), "tower-block-a"));
			s.Truth.Add(Rect(100.0, 35.0, angle, 28.0, 22.0, 30.0, RoofType.Flat, 0.0, g(100.0, 35.0), "tower-block-b"));
			s.Truth.Add(Rect(40.0, 95.0, angle, 26.0, 18.0, 24.0, RoofType.Flat, 0.0, g(40.0, 95.0), "block-c"));
			s.Truth.Add(Rect(105.0, 95.0, angle, 30.0, 16.0, 20.0, RoofType.Shed, 6.0, g(105.0, 95.0), "block-d"));
			AddTrees(s, rng, 8);
			break;
		}
		case "mansard":
		{
			for (int k = 0; k < 6; k++)
			{
				double px = 30.0 + (k % 3) * 42.0;
				double py = 35.0 + (k / 3) * 60.0;
				s.Truth.Add(Rect(px, py, angle, 16.0, 13.0, 9.0, RoofType.Mansard, 28.0, g(px, py), "mansard-" + k));
			}
			AddTrees(s, rng, 5);
			break;
		}
		case "village":
		{
			s.Truth.Add(Rect(35.0, 40.0, angle, 11.0, 7.0, 3.0, RoofType.Shed, 15.0, g(35.0, 40.0), "hut-a"));
			s.Truth.Add(Rect(75.0, 45.0, angle, 12.0, 8.0, 3.2, RoofType.Gable, 25.0, g(75.0, 45.0), "hut-b"));
			s.Truth.Add(Rect(110.0, 40.0, angle, 9.0, 9.0, 3.0, RoofType.Flat, 0.0, g(110.0, 40.0), "hut-c"));
			s.Truth.Add(Shed(60.0, 90.0, angle, g, "shed-a"));
			s.Truth.Add(Shed(95.0, 95.0, angle, g, "shed-b"));
			Pt w0 = new Pt(15.0, 70.0);
			Pt w1 = new Pt(135.0, 72.0);
			s.Truth.Add(WallLine(w0, w1, 0.4, 2.4, g, "wall-a", CityKind.Wall));
			s.Truth.Add(WallLine(new Pt(20.0, 110.0), new Pt(70.0, 118.0), 0.08, 1.6, g, "fence-a", CityKind.Fence));
			s.Truth.Add(WallLine(new Pt(70.0, 118.0), new Pt(90.0, 105.0), 0.08, 1.6, g, "fence-b", CityKind.Fence));
			AddTrees(s, rng, 9);
			break;
		}
		case "hillside":
		{
			// stepped houses climbing a slope
			for (int k = 0; k < 6; k++)
			{
				double px = 25.0 + (k % 3) * 45.0;
				double py = 30.0 + (k / 3) * 55.0;
				RoofType rt = (k % 3 == 0) ? RoofType.Gable : ((k % 3 == 1) ? RoofType.Shed : RoofType.Hip);
				s.Truth.Add(Rect(px, py, angle, 12.0, 9.0, 3.6, rt, 22.0 + k, g(px, py) - 0.0, "terrace-" + k));
			}
			s.Truth.Add(Shed(120.0, 20.0, angle, g, "shed-a"));
			AddTrees(s, rng, 10);
			break;
		}
		case "canal":
		{
			// a canal crossed by a bridge deck, buildings on both banks
			s.Trenches.Add(new double[5] { 0.0, 58.0, 150.0, 72.0, 3.0 });
			TruthObject deck = new TruthObject
			{
				Kind = CityKind.Bridge,
				Footprint = new Polygon(Squareish(new Pt(75.0, 65.0), 12.0, 24.0, 0.0)),
				BaseZ = g(75.0, 50.0) + 1.2,
				EaveZ = g(75.0, 50.0) + 1.2 + 0.6,
				TopZ = g(75.0, 50.0) + 1.2 + 0.6,
				Roof = RoofType.Flat,
				Name = "bridge"
			};
			deck.Thickness = 0.6;
			s.Truth.Add(deck);
			s.Truth.Add(Rect(35.0, 30.0, 0.0, 22.0, 12.0, 6.0, RoofType.Gable, 33.0, g(35.0, 30.0), "bank-a"));
			s.Truth.Add(Rect(115.0, 30.0, 0.0, 20.0, 11.0, 6.0, RoofType.Hip, 30.0, g(115.0, 30.0), "bank-b"));
			s.Truth.Add(Rect(35.0, 100.0, 0.0, 24.0, 12.0, 8.0, RoofType.Flat, 0.0, g(35.0, 100.0), "bank-c"));
			s.Truth.Add(Rect(115.0, 100.0, 0.0, 18.0, 10.0, 5.0, RoofType.Gable, 30.0, g(115.0, 100.0), "bank-d"));
			AddTrees(s, rng, 5);
			break;
		}
		case "longhall":
		{
			// one industrial hall 260 m long (longer than a tile margin) and a house: the case of an object cut by a tile edge
			s.X1 = 420.0;
			s.Y1 = 120.0;
			s.Truth.Add(Rect(210.0, 60.0, 0.0, 260.0, 36.0, 12.0, RoofType.Flat, 0.0, g(210.0, 60.0), "hall"));
			s.Truth.Add(Rect(30.0, 100.0, 0.0, 11.0, 8.5, 3.2, RoofType.Gable, 30.0, g(30.0, 100.0), "house"));
			break;
		}
		default:
			throw new ArgumentException("unknown fixture style " + style);
		}
		if (style != "canal" && style != "village" && style != "longhall" && rng.Double() < 2.0)
		{
			// a mast or chimney-like tower in every other scene
			double tx = 8.0 + rng.Double() * 8.0;
			double ty = 118.0 + rng.Double() * 4.0;
			if (style == "highrise" || style == "rows" || style == "detached")
			{
				s.Truth.Add(new TruthObject
				{
					Kind = CityKind.Tower,
					Footprint = new Polygon(Squareish(new Pt(tx, ty), 4.0, 4.0, 0.0)),
					BaseZ = g(tx, ty),
					EaveZ = g(tx, ty) + 24.0,
					TopZ = g(tx, ty) + 24.0,
					Roof = RoofType.Flat,
					Name = "tower"
				});
			}
		}
		return s;
	}

	private static TruthObject Shed(double cx, double cy, double angle, Func<double, double, double> g, string name)
	{
		return Rect(cx, cy, angle, 3.6, 2.8, 2.5, RoofType.Flat, 0.0, g(cx, cy), name, CityKind.Shed);
	}

	private static TruthObject WallLine(Pt a, Pt b, double thick, double height, Func<double, double, double> g, string name, CityKind kind)
	{
		double baseZ = Math.Min(g(a.X, a.Y), g(b.X, b.Y));
		double topZ = Math.Max(g(a.X, a.Y), g(b.X, b.Y)) + height;
		return new TruthObject
		{
			Kind = kind,
			Line = new Pt[2] { a, b },
			Thickness = thick,
			BaseZ = baseZ,
			EaveZ = baseZ + height,
			TopZ = topZ,
			Roof = RoofType.Flat,
			Name = name
		};
	}

	private static Pt[] Squareish(Pt c, double len, double wid, double angleDeg)
	{
		double a = angleDeg * Math.PI / 180.0;
		Pt u = new Pt(Math.Cos(a), Math.Sin(a));
		Pt v = new Pt(-u.Y, u.X);
		return new Pt[4]
		{
			new Pt(c.X - u.X * len / 2.0 - v.X * wid / 2.0, c.Y - u.Y * len / 2.0 - v.Y * wid / 2.0),
			new Pt(c.X + u.X * len / 2.0 - v.X * wid / 2.0, c.Y + u.Y * len / 2.0 - v.Y * wid / 2.0),
			new Pt(c.X + u.X * len / 2.0 + v.X * wid / 2.0, c.Y + u.Y * len / 2.0 + v.Y * wid / 2.0),
			new Pt(c.X - u.X * len / 2.0 + v.X * wid / 2.0, c.Y - u.Y * len / 2.0 + v.Y * wid / 2.0)
		};
	}

	private static Pt Rot(Pt p, double angleDeg, Pt about)
	{
		double a = angleDeg * Math.PI / 180.0;
		double dx = p.X - about.X;
		double dy = p.Y - about.Y;
		return new Pt(about.X + dx * Math.Cos(a) - dy * Math.Sin(a), about.Y + dx * Math.Sin(a) + dy * Math.Cos(a));
	}

	private static void AddTrees(SynthScene s, CityRng rng, int n)
	{
		int tries = 0;
		while (n > 0 && tries++ < 400)
		{
			double x = 6.0 + rng.Double() * (s.X1 - s.X0 - 12.0);
			double y = 6.0 + rng.Double() * (s.Y1 - s.Y0 - 12.0);
			double r = 2.0 + rng.Double() * 1.8;
			bool clear = true;
			foreach (TruthObject t in s.Truth)
			{
				if (Near(t, x, y, r + 3.0))
				{
					clear = false;
					break;
				}
			}
			foreach (double[] t in s.Trees)
			{
				if ((t[0] - x) * (t[0] - x) + (t[1] - y) * (t[1] - y) < 36.0)
				{
					clear = false;
				}
			}
			foreach (double[] tr in s.Trenches)
			{
				if (x > tr[0] - 4.0 && x < tr[2] + 4.0 && y > tr[1] - 4.0 && y < tr[3] + 4.0)
				{
					clear = false;
				}
			}
			if (!clear)
			{
				continue;
			}
			double h = 6.0 + rng.Double() * 6.0;
			s.Trees.Add(new double[4] { x, y, r, h });
			n--;
		}
	}

	private static void AddCars(SynthScene s, CityRng rng, int n)
	{
		int tries = 0;
		while (n > 0 && tries++ < 200)
		{
			double x = 10.0 + rng.Double() * 130.0;
			double y = 10.0 + rng.Double() * 110.0;
			bool clear = true;
			foreach (TruthObject t in s.Truth)
			{
				if (Near(t, x, y, 5.0))
				{
					clear = false;
					break;
				}
			}
			foreach (double[] t in s.Trees)
			{
				if ((t[0] - x) * (t[0] - x) + (t[1] - y) * (t[1] - y) < 36.0)
				{
					clear = false;
				}
			}
			if (clear)
			{
				s.Cars.Add(new double[3] { x, y, rng.Double() * 90.0 });
				n--;
			}
		}
	}

	private static bool Near(TruthObject t, double x, double y, double d)
	{
		if (t.Footprint != null)
		{
			if (t.Footprint.Contains(x, y))
			{
				return true;
			}
			return Poly.DistToRing(new Pt(x, y), t.Footprint.Outer) < d;
		}
		return Poly.DistToSegment(new Pt(x, y), t.Line[0], t.Line[1]) < d;
	}

	// ------------------------------------------------------------------ point sampling

	/// <summary>Samples the scene as an aerial LiDAR would: ground, roofs, a few facade returns, tree crowns, cars, structures.</summary>
	public static CityCloud ToCloud(SynthScene s, SynthOptions o)
	{
		CityRng rng = new CityRng(o.Seed);
		CityCloud c = new CityCloud(1 << 16);
		double dens = o.Density;
		double step = 1.0 / Math.Sqrt(dens);
		byte groundClass = (o.Classified || o.GroundOnly) ? LasClass.Ground : LasClass.Unclassified;
		byte bClass = o.Classified ? LasClass.Building : LasClass.Unclassified;
		byte vClass = o.Classified ? LasClass.HighVegetation : LasClass.Unclassified;
		byte sClass = o.Classified ? LasClass.PermanentOverground : LasClass.Unclassified;
		byte deckClass = o.Classified ? LasClass.BridgeDeck : LasClass.Unclassified;
		double w = s.X1 - s.X0;
		double hgt = s.Y1 - s.Y0;
		long nGround = (long)(w * hgt * dens);
		for (long i = 0; i < nGround; i++)
		{
			double x = s.X0 + rng.Double() * w;
			double y = s.Y0 + rng.Double() * hgt;
			bool covered = false;
			foreach (TruthObject t in s.Truth)
			{
				if (t.Footprint != null && t.Footprint.Contains(x, y) && t.Kind != CityKind.Bridge)
				{
					covered = true;
					break;
				}
				if (t.Footprint == null && Poly.DistToSegment(new Pt(x, y), t.Line[0], t.Line[1]) < t.Thickness / 2.0 + 0.1)
				{
					covered = true;
					break;
				}
			}
			if (covered)
			{
				continue;
			}
			bool under = false;
			foreach (TruthObject t in s.Truth)
			{
				if (t.Kind == CityKind.Bridge && t.Footprint.Contains(x, y))
				{
					under = true;
				}
			}
			if (under)
			{
				continue;
			}
			Add(c, rng, o, s.X0, s.Y0, x, y, s.Ground(x, y), groundClass, 1, 1);
		}
		foreach (TruthObject t in s.Truth)
		{
			SampleObject(s, t, c, rng, o, dens, bClass, sClass, deckClass);
		}
		foreach (double[] t in s.Trees)
		{
			int n = (int)(Math.PI * t[2] * t[2] * dens * 2.2);
			double gz = s.Ground(t[0], t[1]);
			for (int k = 0; k < n; k++)
			{
				double a = rng.Double() * Math.PI * 2.0;
				double rr = t[2] * Math.Sqrt(rng.Double());
				double x = t[0] + rr * Math.Cos(a);
				double y = t[1] + rr * Math.Sin(a);
				double top = t[3];
				double lo = top * 0.45;
				double zr = lo + (top - lo) * Math.Pow(rng.Double(), 0.6);
				double shape = Math.Sqrt(Math.Max(0.0, 1.0 - Math.Pow((zr - (lo + top) / 2.0) / ((top - lo) / 2.0), 2.0)));
				if (rr > t[2] * shape)
				{
					continue;
				}
				byte nr = 2;
				byte rn = (byte)(rng.Double() < 0.5 ? 1 : 2);
				Add(c, rng, o, s.X0, s.Y0, x, y, gz + zr, vClass, rn, nr);
			}
			// the few ground returns below the crown
			for (int k = 0; k < n / 6; k++)
			{
				double a = rng.Double() * Math.PI * 2.0;
				double rr = t[2] * Math.Sqrt(rng.Double());
				double x = t[0] + rr * Math.Cos(a);
				double y = t[1] + rr * Math.Sin(a);
				Add(c, rng, o, s.X0, s.Y0, x, y, s.Ground(x, y), groundClass, 2, 2);
			}
		}
		foreach (double[] car in s.Cars)
		{
			double a = car[2] * Math.PI / 180.0;
			double gz = s.Ground(car[0], car[1]);
			int n = (int)(4.5 * 1.8 * dens);
			for (int k = 0; k < n; k++)
			{
				double u = (rng.Double() - 0.5) * 4.5;
				double v = (rng.Double() - 0.5) * 1.8;
				double x = car[0] + u * Math.Cos(a) - v * Math.Sin(a);
				double y = car[1] + u * Math.Sin(a) + v * Math.Cos(a);
				Add(c, rng, o, s.X0, s.Y0, x, y, gz + 1.45, o.Classified ? LasClass.Unclassified : LasClass.Unclassified, 1, 1);
			}
		}
		for (int k = 0; k < o.Outliers; k++)
		{
			double x = s.X0 + rng.Double() * w;
			double y = s.Y0 + rng.Double() * hgt;
			bool low = (k % 2) == 0;
			double z = s.Ground(x, y) + (low ? -(3.0 + rng.Double() * 4.0) : (60.0 + rng.Double() * 30.0));
			CityCloudAdd(c, o, s.X0, s.Y0, x, y, z, LasClass.Unclassified, 1, 1);
		}
		_ = step;
		return c;
	}

	private static void CityCloudAdd(CityCloud c, SynthOptions o, double ox, double oy, double x, double y, double z, byte cls, byte rn, byte nr)
	{
		c.Add(x, y, z, cls, rn, nr, 100);
	}

	private static void Add(CityCloud c, CityRng rng, SynthOptions o, double ox, double oy, double x, double y, double z, byte cls, byte rn, byte nr)
	{
		c.Add(x + rng.Gauss() * o.NoiseXY, y + rng.Gauss() * o.NoiseXY, z + rng.Gauss() * o.NoiseZ, cls, rn, nr, 100);
	}

	private static void SampleObject(SynthScene s, TruthObject t, CityCloud c, CityRng rng, SynthOptions o, double dens, byte bClass, byte sClass, byte deckClass)
	{
		if (t.Footprint == null)
		{
			SampleLine(s, t, c, rng, o, dens, sClass);
			return;
		}
		t.Footprint.Bounds(out double x0, out double y0, out double x1, out double y1);
		Func<double, double, double> roofZ;
		if (t.IsRect)
		{
			double a = t.AxisDeg * Math.PI / 180.0;
			double ca = Math.Cos(a);
			double sa = Math.Sin(a);
			roofZ = delegate(double x, double y)
			{
				double dx = x - t.Center.X;
				double dy = y - t.Center.Y;
				double u = dx * ca + dy * sa;
				double v = -dx * sa + dy * ca;
				return t.BaseZ + (t.EaveZ - t.BaseZ) + RoofRise(t.Roof, u, v, t.Len / 2.0, t.Wid / 2.0, t.SlopeDeg);
			};
		}
		else
		{
			roofZ = (double x, double y) => t.TopZ;
		}
		byte cls = (t.Kind == CityKind.Bridge) ? deckClass : ((t.Kind == CityKind.Tower) ? bClass : bClass);
		double area = t.Footprint.Area;
		int n = (int)(area * dens * 1.15);
		int made = 0;
		int tries = 0;
		while (made < n && tries++ < n * 20)
		{
			double x = x0 + rng.Double() * (x1 - x0);
			double y = y0 + rng.Double() * (y1 - y0);
			if (!t.Footprint.Contains(x, y))
			{
				continue;
			}
			Add(c, rng, o, s.X0, s.Y0, x, y, roofZ(x, y), cls, 1, 1);
			made++;
		}
		if (t.Kind == CityKind.Bridge)
		{
			// the underside of the deck is not seen from above; nothing else to sample
			return;
		}
		// facade returns
		foreach (Pt[] ring in t.Footprint.Rings())
		{
			for (int i = 0; i < ring.Length; i++)
			{
				Pt p = ring[i];
				Pt q = ring[(i + 1) % ring.Length];
				double len = p.Dist(q);
				int m = (int)(len * (t.EaveZ - t.BaseZ) * dens * o.Facade * 0.6);
				for (int k = 0; k < m; k++)
				{
					double f = rng.Double();
					double x = p.X + (q.X - p.X) * f;
					double y = p.Y + (q.Y - p.Y) * f;
					double zTop = roofZ(x, y);
					double z = t.BaseZ + rng.Double() * (zTop - t.BaseZ);
					// push the return a hair out of the wall (the outward normal of a counter-clockwise ring points right)
					double nx = (q.Y - p.Y) / Math.Max(1E-9, len);
					double ny = -(q.X - p.X) / Math.Max(1E-9, len);
					Add(c, rng, o, s.X0, s.Y0, x + nx * 0.03, y + ny * 0.03, z, bClass, 1, 1);
				}
			}
		}
	}

	private static void SampleLine(SynthScene s, TruthObject t, CityCloud c, CityRng rng, SynthOptions o, double dens, byte sClass)
	{
		Pt a = t.Line[0];
		Pt b = t.Line[1];
		double len = a.Dist(b);
		double h = t.EaveZ - t.BaseZ;
		bool wall = t.Kind == CityKind.Wall;
		// top returns (a wall is solid; a fence returns only here and there)
		double rate = wall ? dens * Math.Max(t.Thickness, 0.3) * 1.5 : dens * 0.5;
		int n = (int)(len * rate * (wall ? 1.0 : 1.0));
		for (int k = 0; k < n; k++)
		{
			double f = rng.Double();
			double x = a.X + (b.X - a.X) * f;
			double y = a.Y + (b.Y - a.Y) * f;
			double side = (rng.Double() - 0.5) * Math.Max(t.Thickness, 0.05);
			double nx = -(b.Y - a.Y) / len;
			double ny = (b.X - a.X) / len;
			double z = s.Ground(x, y) + h;
			Add(c, rng, o, s.X0, s.Y0, x + nx * side, y + ny * side, z, sClass, 1, wall ? (byte)1 : (byte)2);
		}
		// side returns from both faces
		int m = (int)(len * h * dens * (wall ? 0.5 : 0.18));
		for (int k = 0; k < m; k++)
		{
			double f = rng.Double();
			double x = a.X + (b.X - a.X) * f;
			double y = a.Y + (b.Y - a.Y) * f;
			double nx = -(b.Y - a.Y) / len;
			double ny = (b.X - a.X) / len;
			double sgn = (k % 2 == 0) ? 1.0 : -1.0;
			double off = sgn * (t.Thickness / 2.0 + 0.02);
			double zz = s.Ground(x, y) + 0.2 + rng.Double() * (h - 0.2);
			Add(c, rng, o, s.X0, s.Y0, x + nx * off, y + ny * off, zz, sClass, 1, wall ? (byte)1 : (byte)2);
		}
		if (!wall)
		{
			// fence posts every 2.5 m with a rail near the top
			int posts = (int)(len / 2.5);
			for (int k = 0; k <= posts; k++)
			{
				double f = (double)k / Math.Max(1, posts);
				double x = a.X + (b.X - a.X) * f;
				double y = a.Y + (b.Y - a.Y) * f;
				for (int j = 0; j < 4; j++)
				{
					Add(c, rng, o, s.X0, s.Y0, x, y, s.Ground(x, y) + 0.3 + j * (h - 0.3) / 3.0, sClass, 1, 2);
				}
			}
		}
	}

	/// <summary>The full point set of a place of the matrix: scene, sampling, and the file's own coordinate units and origin.</summary>
	public static CityCloud PlaceCloud(PlaceFixture p, out SynthScene scene, double? densityOverride = null)
	{
		scene = BuildScene(p.Style, p.Seed, p.SlopeX, p.SlopeY);
		SynthOptions o = new SynthOptions
		{
			Density = densityOverride ?? p.Density,
			Classified = p.Classified,
			GroundOnly = !p.Classified && (p.Seed % 2 == 0),
			Seed = p.Seed * 101 + 3,
			Outliers = p.Classified ? 0 : 6
		};
		return ToCloud(scene, o);
	}

	/// <summary>Turns a local cloud (metres from an origin) into a <see cref="PointSet"/> in the units and coordinates the place's file would hold.</summary>
	public static PointSet ToFilePoints(CityCloud c, PlaceFixture p)
	{
		PointSet ps = new PointSet();
		for (int i = 0; i < c.Count; i++)
		{
			double e = (p.OriginE * p.UnitToMetre + c.X[i]) / p.UnitToMetre;
			double n = (p.OriginN * p.UnitToMetre + c.Y[i]) / p.UnitToMetre;
			double z = c.Z[i] / p.UnitToMetre;
			ps.Add(e, n, z, c.Class[i], c.ReturnNumber[i], c.NumberOfReturns[i], c.Intensity[i]);
		}
		return ps;
	}

	/// <summary>Flat summary of a scene's truth for messages.</summary>
	public static string Describe(SynthScene s)
	{
		return string.Join(", ", s.Truth.GroupBy((TruthObject t) => t.Kind).OrderBy((IGrouping<CityKind, TruthObject> grp) => grp.Key).Select((IGrouping<CityKind, TruthObject> grp) => grp.Key.ToString() + "=" + grp.Count().ToString(CultureInfo.InvariantCulture)));
	}
}
