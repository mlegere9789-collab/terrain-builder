using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixS;

/// <summary>
/// QC-11 B-1: a transformation to or from a compound CRS (plan + height) on a legacy datum took the geoid off twice (the 3D shift to the legacy ellipsoid moved the height by 43-50 m and
/// the vertical step applied the geoid again), and a 2D end changed z. The pipeline now follows PROJ: the geoid is applied in the WGS 84-compatible frame, z passes unchanged through a
/// 2D end. Reference: <c>FixS/Data/fixs_vertical_pipeline_proj_reference.csv</c> (PROJ 9.8.1, written by tools/CrsRef/gen_fixs_vertical_reference.py): 30 horizontal systems,
/// every combination of datum shift x EGM96 height x 2D/3D/compound end, 496 rows. EGM96 is the world geoid that comes with Terra, so the sweep needs no downloaded grid; the
/// national-grid case of the audit (NAP / nlgeo2018) is checked by a registered model below.
/// </summary>
[Collection("NetworkGate")]
public sealed class FixSVerticalPipelineTests
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private sealed record Row(string Kind, string Src, string Dst, double X, double Y, double Z, double Ox, double Oy, double Oz);

	private static List<Row> Rows()
	{
		string path = Path.Combine(AppContext.BaseDirectory, "FixS", "Data", "fixs_vertical_pipeline_proj_reference.csv");
		var list = new List<Row>();
		foreach (string line in File.ReadAllLines(path))
		{
			if (line.StartsWith("#") || line.StartsWith("kind,") || line.Trim().Length == 0) { continue; }
			string[] f = line.Split(',');
			list.Add(new Row(f[0], f[1], f[2], D(f[3]), D(f[4]), D(f[5]), D(f[6]), D(f[7]), D(f[8])));
		}
		return list;
	}

	private static double D(string s) => double.Parse(s, Inv);

	[Fact]
	public void TheReferenceHasEveryKindAndEnoughRows()
	{
		List<Row> rows = Rows();
		Assert.True(rows.Count >= 400, "rows: " + rows.Count);
		foreach (string kind in new[] { "4979>cmp", "cmp>4979", "4979>2d", "2d>4979", "cmp>cmp", "cmp>2d" })
		{
			Assert.True(rows.Count(r => r.Kind == kind) >= 20, kind);
		}
		// legacy datums are really in the sweep: the datum names of the horizontal systems
		var datums = new HashSet<string>();
		foreach (Row r in rows)
		{
			foreach (string id in new[] { r.Src, r.Dst })
			{
				if (id.Contains("EPSG:4979")) { continue; }
				datums.Add(CrsParser.Parse(id.Split('+')[0]).Name);
			}
		}
		Assert.True(datums.Count >= 25, "distinct systems: " + datums.Count);
	}

	/// <summary>The height must equal PROJ's to 1 mm (EGM96 is bilinear in both); the plan position to the accuracy of the datum operations (the two programs may pick different, equally valid operations).</summary>
	[Fact]
	public void EveryCombinationOfDatumShiftHeightSystemAndDimension_MatchesProj()
	{
		var bad = new List<string>();
		int n = 0;
		foreach (Row r in Rows())
		{
			CrsTransformer t = CrsTransformer.Create(r.Src, r.Dst);
			(double x, double y, double z) = t.Transform(r.X, r.Y, r.Z);
			n++;
			bool geo = r.Kind == "2d>4979" || r.Kind == "cmp>4979";
			double tolH = geo ? 3e-7 : 3.0;
			// legacy datums: position differs by the choice of operation, the height by the geoid gradient times that: always below 1 mm
			if (Math.Abs(z - r.Oz) > 0.002 || Math.Abs(x - r.Ox) > tolH || Math.Abs(y - r.Oy) > tolH)
			{
				bad.Add($"{r.Kind} {r.Src} -> {r.Dst} at ({r.X:R},{r.Y:R},{r.Z:R}): z {z:F4} PROJ {r.Oz:F4}; x {x - r.Ox:F6} y {y - r.Oy:F6}");
			}
		}
		Assert.True(n >= 400);
		Assert.True(bad.Count == 0, bad.Count + " of " + n + " rows differ from PROJ:\n" + string.Join("\n", bad.Take(25)));
	}

	[Fact]
	public void A2dEnd_NeverChangesZ()
	{
		foreach (Row r in Rows().Where(r => r.Kind == "4979>2d" || r.Kind == "cmp>2d" || r.Kind == "2d>4979"))
		{
			(double _, double _, double z) = CrsTransformer.Create(r.Src, r.Dst).Transform(r.X, r.Y, r.Z);
			Assert.Equal(r.Z, z, 9);
		}
	}

	[Fact]
	public void LegacyDatumCompound_TheAuditsExactCase_Utrecht()
	{
		// QC-11 B-1: EPSG:4979 -> EPSG:28992+5773 at 5.1214 E 52.0907 N, h = 100 m. PROJ 9.8.1 with the EGM96 grid: 136783.7257 455860.1385 / z = 100 - N(EGM96)
		var t = CrsTransformer.Create("EPSG:4979", "EPSG:28992+5773");
		(double x, double y, double z) = t.Transform(5.1214, 52.0907, 100.0);
		double n = HeightModels.World.TryGetSeparation(5.1214, 52.0907, out double sep) ? sep : double.NaN;
		Assert.Equal(100.0 - n, z, 3);
		Assert.InRange(z, 56.0, 57.5);   // N about 43.3 m there (the 3D shift to the Bessel ellipsoid used to make this 13.2 m)
		(double lon, double lat, double h) = t.Inverse.Transform(x, y, z);
		Assert.Equal(5.1214, lon, 7);
		Assert.Equal(52.0907, lat, 7);
		Assert.Equal(100.0, h, 3);
	}

	/// <summary>The national-grid case of the audit: nlgeo2018 on Amersfoort/NAP (the real grid is not shipped; a model that is a pure function of the position stands in for it).</summary>
	private sealed class TiltedGeoid : IHeightModel
	{
		public string VerticalCrsId => "EPSG:5709";
		public string Name => "tilted test geoid";
		public string Description => "N = 43.35 + 0.8 (lat - 52) - 0.5 (lon - 5), metres";
		public bool TryGetSeparation(double lonDeg, double latDeg, out double n)
		{
			n = 43.35 + 0.8 * (latDeg - 52.0) - 0.5 * (lonDeg - 5.0);
			return true;
		}
	}

	[Fact]
	public void NapAndOtherLegacyVerticalSystems_UseTheGridOnceAtTheWgs84Position()
	{
		HeightModels.Clear();
		HeightModels.Register(new TiltedGeoid());
		try
		{
		var t = CrsTransformer.Create("EPSG:4979", "EPSG:28992+5709");
		(double x, double y, double z) = t.Transform(5.1214, 52.0907, 100.0);
		// the grid is evaluated at the ETRS89/WGS 84 position (the input position here): z = 100 - N exactly
		double nAtInput = 43.35 + 0.8 * (52.0907 - 52.0) - 0.5 * (5.1214 - 5.0);
		Assert.Equal(100.0 - nAtInput, z, 3);
		// and the same through the inverse, whatever the horizontal datum
		(double lon, double lat, double h) = t.Inverse.Transform(x, y, z);
		Assert.Equal(100.0, h, 3);
		Assert.Equal(5.1214, lon, 7);
		Assert.Equal(52.0907, lat, 7);
		// the 2D target leaves z as it is
		(double _, double _, double z2) = CrsTransformer.Create("EPSG:4979", "EPSG:28992").Transform(5.1214, 52.0907, 100.0);
		Assert.Equal(100.0, z2, 9);
		// compound of a legacy datum to a compound of another datum: the height in the second system is taken off once
		(double _, double _, double z3) = CrsTransformer.Create("EPSG:28992+5709", "EPSG:32631+5709").Transform(x, y, z);
		Assert.Equal(z, z3, 9);   // same vertical datum: no height change
		}
		finally { HeightModels.Clear(); }
	}

	/// <summary>The world geoid registered for a height system that is NAVD88-like in feet: the expected number is PROJ's metre height (EGM96) divided by the US survey foot, 1200/3937 m, an independent constant.</summary>
	private sealed class AliasModel : IHeightModel
	{
		private readonly IHeightModel _inner;
		public AliasModel(IHeightModel inner, string id) { _inner = inner; VerticalCrsId = id; }
		public string VerticalCrsId { get; }
		public string Name => "alias of " + _inner.Name;
		public string Description => "the world geoid under another id (test)";
		public bool TryGetSeparation(double lonDeg, double latDeg, out double n) => _inner.TryGetSeparation(lonDeg, latDeg, out n);
	}

	[Fact]
	public void HeightsInUsSurveyFeet_AreTheMetreHeightOverTheFootOfTheSurvey_AcrossDatumsAnd2dEnds()
	{
		const double ftUs = 1200.0 / 3937.0;
		IHeightModel world = HeightModels.World;
		HeightModels.Clear();
		HeightModels.Register(new AliasModel(world, "EPSG:5703"));   // the grid is registered for NAVD88 in metres; the ftUS system EPSG:6360 is the same datum (QC-11 m-6)
		try
		{
			int n = 0;
			foreach (Row r in Rows().Where(r => r.Kind == "4979>cmp" && (r.Dst.StartsWith("EPSG:2277") || r.Dst.StartsWith("EPSG:26917") || r.Dst.StartsWith("EPSG:28992") || r.Dst.StartsWith("EPSG:27700"))))
			{
				string dst = r.Dst.Replace("+5773", "+6360");
				var t = CrsTransformer.Create(r.Src, dst);
				(double _, double _, double z) = t.Transform(r.X, r.Y, r.Z);
				Assert.Equal(r.Oz / ftUs, z, 2);
				(double _, double _, double h) = t.Inverse.Transform(r.Ox, r.Oy, z);
				Assert.Equal(r.Z, h, 3);
				n++;
			}
			Assert.True(n >= 3, "cases: " + n);
		}
		finally { HeightModels.Clear(); }
	}

	[Fact]
	public void AGridRegisteredForOneUnitServesTheSameHeightSystemInTheOtherUnits()
	{
		HeightModels.Clear();
		try
		{
			HeightModels.Register(new AliasModel(HeightModels.World, "EPSG:5703"));
			Assert.NotNull(HeightModels.TryFind("EPSG:6360"));    // NAVD88 height (ftUS)
			Assert.NotNull(HeightModels.TryFind("EPSG:8228"));    // NAVD88 height (ft)
			Assert.Null(HeightModels.TryFind("EPSG:5709"));       // another datum: no grid
			var t = CrsTransformer.Create("EPSG:4979", "EPSG:2277+6360");
			(double _, double _, double z) = t.Transform(-97.7431, 30.2672, 100.0);
			(double _, double _, double zm) = CrsTransformer.Create("EPSG:4979", "EPSG:32614+5703").Transform(-97.7431, 30.2672, 100.0);
			Assert.Equal(zm / (1200.0 / 3937.0), z, 6);
		}
		finally { HeightModels.Clear(); }
	}
}
