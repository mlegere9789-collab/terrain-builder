using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Flora;

public sealed class LawnSpec
{
	public List<Vec2> Outer = new List<Vec2>();

	public List<List<Vec2>> Holes = new List<List<Vec2>>();

	public LawnMix Mix = LawnMix.Single("lolium-perenne");

	public CareSettings Care = new CareSettings();

	public DateTime Date = new DateTime(2024, 6, 15);

	/// <summary>NaN = not given (refused unless the zone or the climate is given: no place is assumed).</summary>
	public double Latitude = double.NaN;

	/// <summary>NaN = not given: the zone is then the one named or none (E1211), never a guess from the latitude.</summary>
	public double Longitude = double.NaN;

	/// <summary>Climate zone used for presets and warnings (empty = the class of the place from the world map, by latitude and longitude).</summary>
	public string Zone = "";

	public MonthlyClimate Climate;

	/// <summary>Ground height at (x, y) in model units; null = flat at 0; NaN = no terrain there.</summary>
	public Func<double, double, double> Ground;

	/// <summary>Lift above the ground to avoid z-fighting, model units.</summary>
	public double Lift = 0.01;

	/// <summary>Target maximum edge length of the lawn mesh, model units.</summary>
	public double MaxEdge = 1.0;

	public int MaxTriangles = 150000;

	/// <summary>Mowing stripes: direction in degrees from the X axis, band width, contrast 0..1.</summary>
	public double StripeAngleDeg = 0.0;

	public double StripeWidth = 1.0;

	public double StripeStrength = 0.5;

	public ulong Seed = 1;

	/// <summary>Blade tufts per square unit for the close-up detail level (0 = none).</summary>
	public double TuftsPerArea = 0.0;

	public int MaxTufts = 20000;

	/// <summary>Steepest slope (degrees) before a warning.</summary>
	public double SteepDegrees = 30.0;
}

public sealed class TuftPlacement
{
	public Vec3 Position;

	public double RotationDeg;

	public double Scale;

	public string GrassId;
}

public sealed class LawnResult
{
	public FMesh Mesh;

	public List<TuftPlacement> Tufts = new List<TuftPlacement>();

	public double Area;

	public double Perimeter;

	public double MeanSlopeDeg;

	public double MaxSlopeDeg;

	public double SteepFraction;

	public double ActualMaxEdge;

	public double Greenness;

	public List<KeyValuePair<string, double>> SeedKg;

	public LawnPlan Plan;

	public List<Msg> Messages = new List<Msg>();

	public int Triangles => Mesh.TriangleCount;
}

public static class LawnBuilder
{
	private static double Noise(ulong seed, double x, double y, double cell)
	{
		double gx = x / cell;
		double gy = y / cell;
		long ix = (long)Math.Floor(gx);
		long iy = (long)Math.Floor(gy);
		double fx = FM.Smooth(gx - ix);
		double fy = FM.Smooth(gy - iy);
		double a = Lat(seed, ix, iy);
		double b = Lat(seed, ix + 1, iy);
		double c = Lat(seed, ix, iy + 1);
		double d = Lat(seed, ix + 1, iy + 1);
		return FM.Lerp(FM.Lerp(a, b, fx), FM.Lerp(c, d, fx), fy);
	}

	private static double Lat(ulong seed, long x, long y)
	{
		ulong z = seed ^ (ulong)(x * 73856093L) ^ (ulong)(y * 19349663L);
		z += 0x9E3779B97F4A7C15UL;
		z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
		z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
		z ^= z >> 31;
		return (z >> 11) * (1.0 / 9007199254740992.0);
	}

	private static readonly Rgb Straw = new Rgb(0xC4, 0xAE, 0x6A);

	/// <summary>Colour of the lawn at a point: share-weighted species colours with patchy variation, mowing stripes and seasonal greenness.</summary>
	public static Rgb ColourAt(LawnSpec s, double x, double y, double greenness)
	{
		double r = 0;
		double g = 0;
		double b = 0;
		double wsum = 0;
		int k = 0;
		foreach (LawnMix.Part p in s.Mix.Parts)
		{
			GrassSpecies gs = GrassLibrary.Get(p.GrassId);
			double n = Noise(s.Seed + (ulong)(k * 101 + 7), x, y, 0.9);
			double w = p.Percent * (0.6 + 0.8 * n);
			r += gs.Colour.R * w;
			g += gs.Colour.G * w;
			b += gs.Colour.B * w;
			wsum += w;
			k++;
		}
		Rgb baseC = wsum <= 0 ? s.Mix.MeanColour() : new Rgb((byte)Math.Round(r / wsum), (byte)Math.Round(g / wsum), (byte)Math.Round(b / wsum));
		Rgb c = Rgb.Lerp(Straw, baseC, Math.Pow(FM.Clamp01(greenness), 0.7));
		double fine = 0.94 + 0.12 * Noise(s.Seed ^ 0x5151UL, x, y, 0.25);
		double stripe = 1.0;
		if (s.StripeStrength > 0 && s.StripeWidth > 0)
		{
			double a = s.StripeAngleDeg * FM.Deg;
			double proj = x * Math.Cos(a + Math.PI / 2.0) + y * Math.Sin(a + Math.PI / 2.0);
			double f = Math.Sin(Math.PI * proj / s.StripeWidth);
			stripe = 1.0 + 0.10 * FM.Clamp01(s.StripeStrength) * FM.Clamp(f * 3.0, -1.0, 1.0);
		}
		return c.Scale(fine * stripe);
	}

	public static LawnResult Build(LawnSpec s)
	{
		LawnResult res = new LawnResult();
		// a closed Rhino curve repeats its first point at the end: that is normal input, not an error
		s.Outer = Poly.Clean(s.Outer);
		s.Holes = s.Holes.Select((List<Vec2> h) => Poly.Clean(h)).ToList();
		IList<IList<Vec2>> holes = s.Holes.Select((List<Vec2> h) => (IList<Vec2>)h).ToList();
		string why = Poly.Validate(s.Outer, holes);
		if (why != null)
		{
			throw FloraErrors.Of(FloraMessages.BadOutline(why));
		}
		string mixWhy = s.Mix.Validate();
		if (mixWhy != null)
		{
			throw FloraErrors.Of(FloraMessages.BadMix(mixWhy));
		}
		if (!(s.MaxEdge > 0) || !FM.Finite(s.MaxEdge))
		{
			throw FloraErrors.Of(FloraMessages.BadSetting("Lawn.MaxEdge", s.MaxEdge, 0.05, 1000));
		}
		if (s.Climate == null && string.IsNullOrEmpty(s.Zone) && (!FM.Finite(s.Latitude) || Math.Abs(s.Latitude) > 90.0))
		{
			throw FloraErrors.Of(FloraMessages.NoLatitude());
		}
		string zone = string.IsNullOrEmpty(s.Zone) ? (s.Climate != null && !string.IsNullOrEmpty(s.Climate.Zone) ? s.Climate.Zone : Koppen.ZoneAt(s.Latitude, s.Longitude)) : s.Zone;
		MonthlyClimate climate = s.Climate ?? ClimatePresets.ForZone(zone, s.Latitude);
		string cw = climate.Validate();
		if (cw != null)
		{
			throw FloraErrors.Of(FloraMessages.BadClimate(cw));
		}
		res.Plan = LawnCare.Plan(s.Mix, climate, s.Care);
		res.Greenness = LawnCare.GreennessOn(res.Plan, s.Date);
		res.Area = Poly.NetArea(s.Outer, holes);
		res.Perimeter = Poly.Perimeter(s.Outer) + s.Holes.Sum((List<Vec2> h) => Poly.Perimeter(h));
		res.SeedKg = s.Mix.SeedKg(res.Area);
		// triangulate and refine
		List<Vec2> verts;
		List<int> tris;
		Poly.Triangulate(s.Outer, holes, out verts, out tris);
		double edge = s.MaxEdge;
		if (s.StripeStrength > 0 && s.StripeWidth > 0)
		{
			edge = Math.Min(edge, s.StripeWidth * 0.5);
		}
		bool limited = Poly.Refine(verts, tris, edge, Math.Max(100, s.MaxTriangles));
		double longest = 0;
		for (int i = 0; i < tris.Count; i += 3)
		{
			for (int e = 0; e < 3; e++)
			{
				longest = Math.Max(longest, Vec2.Distance(verts[tris[i + e]], verts[tris[i + (e + 1) % 3]]));
			}
		}
		res.ActualMaxEdge = longest;
		if (limited || longest > edge * 1.0000001 + 1e-9)
		{
			res.Messages.Add(FloraMessages.TriangleCap(tris.Count / 3, longest, edge));
		}
		// drape
		double[] z = new double[verts.Count];
		int valid = 0;
		double zsum = 0;
		for (int i = 0; i < verts.Count; i++)
		{
			double h = (s.Ground == null) ? 0.0 : s.Ground(verts[i].X, verts[i].Y);
			if (FM.Finite(h))
			{
				z[i] = h;
				valid++;
				zsum += h;
			}
			else
			{
				z[i] = double.NaN;
			}
		}
		if (valid == 0)
		{
			throw FloraErrors.Of(FloraMessages.NoGround("lawn"));
		}
		double zmean = zsum / valid;
		for (int i = 0; i < z.Length; i++)
		{
			if (double.IsNaN(z[i]))
			{
				z[i] = zmean;
			}
		}
		FMesh m = new FMesh();
		for (int i = 0; i < verts.Count; i++)
		{
			Rgb c = ColourAt(s, verts[i].X, verts[i].Y, res.Greenness);
			m.AddVertex(new Vec3(verts[i].X, verts[i].Y, z[i] + s.Lift), new Vec2(verts[i].X / 2.0, verts[i].Y / 2.0), c.Packed);
		}
		for (int i = 0; i < tris.Count; i += 3)
		{
			m.AddTri(tris[i], tris[i + 1], tris[i + 2], Slot.Grass);
		}
		res.Mesh = m;
		// slope statistics
		double slopeSum = 0;
		double areaSum = 0;
		double steepArea = 0;
		double maxSlope = 0;
		for (int i = 0; i < m.T.Count; i += 3)
		{
			Vec3 a = m.V[m.T[i]];
			Vec3 b = m.V[m.T[i + 1]];
			Vec3 c = m.V[m.T[i + 2]];
			Vec3 n = Vec3.Cross(b - a, c - a);
			double len = n.Length;
			if (len < 1e-15)
			{
				continue;
			}
			double slope = Math.Acos(FM.Clamp(Math.Abs(n.Z) / len, 0, 1)) / FM.Deg;
			double ar = 0.5 * len;
			slopeSum += slope * ar;
			areaSum += ar;
			maxSlope = Math.Max(maxSlope, slope);
			if (slope > s.SteepDegrees)
			{
				steepArea += ar;
			}
		}
		res.MeanSlopeDeg = areaSum > 0 ? slopeSum / areaSum : 0;
		res.MaxSlopeDeg = maxSlope;
		res.SteepFraction = areaSum > 0 ? steepArea / areaSum : 0;
		if (res.SteepFraction > 0.05)
		{
			res.Messages.Add(FloraMessages.SteepLawn(res.SteepFraction * 100.0, s.SteepDegrees));
		}
		AddCareWarnings(s, res, climate);
		// tufts
		if (s.TuftsPerArea > 0)
		{
			ScatterTufts(s, res, holes);
		}
		return res;
	}

	private static void AddCareWarnings(LawnSpec s, LawnResult res, MonthlyClimate climate)
	{
		double lo = s.Mix.Weighted((GrassSpecies g) => g.MowMinMm);
		double hi = s.Mix.Weighted((GrassSpecies g) => g.MowMaxMm);
		if (s.Care.MowHeightMm < lo - 1e-9 || s.Care.MowHeightMm > hi + 1e-9)
		{
			res.Messages.Add(FloraMessages.MowRange(s.Care.MowHeightMm, lo, hi));
		}
		double need = res.Plan.AnnualDeficitMm;
		if (s.Care.Irrigation != IrrigationSystem.None && need <= 1.0)
		{
			res.Messages.Add(FloraMessages.IrrigationUnneeded());
		}
		if (s.Care.Irrigation == IrrigationSystem.None)
		{
			int dry = res.Plan.Months.Count((LawnMonth m) => m.WaterFactor < 0.7 && m.MeanTempC > 5.0);
			if (dry > 0)
			{
				res.Messages.Add(FloraMessages.DryMonths(dry));
			}
		}
		foreach (LawnMix.Part p in s.Mix.Parts)
		{
			if (p.Percent < 25)
			{
				continue;
			}
			GrassSpecies g = GrassLibrary.Get(p.GrassId);
			int dormant = climate.TminC.Select((double t, int i) => (t + climate.TmaxC[i]) * 0.5).Count((double t) => LawnCare.TempFactor(g, t) < 0.2);
			if (dormant >= 4)
			{
				res.Messages.Add(FloraMessages.Dormant(g, dormant));
			}
		}
	}

	private static void ScatterTufts(LawnSpec s, LawnResult res, IList<IList<Vec2>> holes)
	{
		double want = s.TuftsPerArea * res.Area;
		int count = (int)Math.Min(want, s.MaxTufts);
		if (count <= 0)
		{
			return;
		}
		Rng rng = new Rng(s.Seed ^ 0x7F7FUL);
		double cell = Math.Sqrt(res.Area / count);
		double x0 = s.Outer.Min((Vec2 p) => p.X);
		double x1 = s.Outer.Max((Vec2 p) => p.X);
		double y0 = s.Outer.Min((Vec2 p) => p.Y);
		double y1 = s.Outer.Max((Vec2 p) => p.Y);
		List<KeyValuePair<double, string>> cum = new List<KeyValuePair<double, string>>();
		double acc = 0;
		foreach (LawnMix.Part p in s.Mix.Parts)
		{
			acc += p.Percent;
			cum.Add(new KeyValuePair<double, string>(acc, p.GrassId));
		}
		double scale = s.Care.MowHeightMm / 1000.0;
		for (double y = y0; y < y1 && res.Tufts.Count < count; y += cell)
		{
			for (double x = x0; x < x1 && res.Tufts.Count < count; x += cell)
			{
				Vec2 q = new Vec2(x + rng.Next() * cell, y + rng.Next() * cell);
				if (!Poly.Contains(s.Outer, q) || holes.Any((IList<Vec2> h) => Poly.Contains(h, q)))
				{
					continue;
				}
				double h2 = (s.Ground == null) ? 0.0 : s.Ground(q.X, q.Y);
				if (!FM.Finite(h2))
				{
					continue;
				}
				double pick = rng.Next() * acc;
				string gid = cum.First((KeyValuePair<double, string> kv) => pick <= kv.Key).Value;
				TuftPlacement t = new TuftPlacement();
				t.Position = new Vec3(q.X, q.Y, h2 + s.Lift);
				t.RotationDeg = rng.Range(0, 360);
				t.Scale = scale * rng.Range(0.8, 1.2);
				t.GrassId = gid;
				res.Tufts.Add(t);
			}
		}
	}

	/// <summary>One tuft of grass blades (a block definition shared by every tuft of a grass): 5 blades, 1 unit tall.</summary>
	public static FMesh TuftMesh(GrassSpecies g)
	{
		FMesh m = new FMesh();
		Rng rng = new Rng(FM.Hash(g.Id));
		int col = g.Colour.Packed;
		for (int i = 0; i < 5; i++)
		{
			double a = 2.0 * Math.PI * i / 5.0 + rng.Range(-0.2, 0.2);
			double lean = rng.Range(0.1, 0.35);
			Vec3 foot = new Vec3(Math.Cos(a) * 0.03, Math.Sin(a) * 0.03, 0);
			Vec3 tip = new Vec3(Math.Cos(a) * (0.03 + lean * 0.4), Math.Sin(a) * (0.03 + lean * 0.4), rng.Range(0.85, 1.0));
			Vec3 side = new Vec3(-Math.Sin(a), Math.Cos(a), 0) * 0.012;
			int v0 = m.AddVertex(foot - side, new Vec2(0, 0), col);
			int v1 = m.AddVertex(foot + side, new Vec2(1, 0), col);
			int v2 = m.AddVertex(tip, new Vec2(0.5, 1), Rgb.Lerp(g.Colour, new Rgb(255, 255, 200), 0.2).Packed);
			m.AddTri(v0, v1, v2, Slot.Grass);
		}
		return m;
	}
}
