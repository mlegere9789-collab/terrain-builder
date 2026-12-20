using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;
using Terra.Tests.City;
using Xunit;

namespace Terra.Tests.FixG;

/// <summary>
/// QC-2 F-06: a data set whose coordinate system counts in feet builds the same terrain as the same ground in metres. The unit comes from the coordinate system (international foot and US survey foot differ),
/// the grid, the points and the job's own coordinates are converted at the boundary, and nothing is blocked with E207.
/// </summary>
public sealed class FootCrsTests
{
	private const double IntlFoot = 0.3048;

	private const double UsFoot = 1200.0 / 3937.0;

	private static string NewDir()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-foot-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		return dir;
	}

	/// <summary>A hilly grid of 61 x 61 nodes whose ground surface is the same whatever the unit: node (i, j) is at (x0 + i * step, y0 - j * step) in the unit of the file, height in the unit of the file.</summary>
	private static void WriteGrid(string path, string crs, double unit, double x0Unit, double y0Unit, double stepUnit)
	{
		int n = 61;
		float[] z = new float[n * n];
		for (int j = 0; j < n; j++)
		{
			for (int i = 0; i < n; i++)
			{
				double metres = 30.0 + 6.0 * Math.Sin(i * 0.19) * Math.Cos(j * 0.13) + 0.05 * i + 0.02 * j;
				z[j * n + i] = (float)(metres / unit);
			}
		}
		GridInfo info = new GridInfo(x0Unit, y0Unit, stepUnit, -stepUnit, n, n, -9999f, crs, "");
		GeoTiffWriter.Write(path, new ArraySource(info, z), info.Full, pixelIsArea: true, 0, null);
	}

	private static Job GridJob(string file, double aoiScaleToUnit, double x0m, double y0m, double stepM)
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = file });
		// the area covers nodes 10 to 50 in both directions, written in the unit the caller asks for
		job.Aoi = Aoi.Rect((x0m + 10 * stepM) * aoiScaleToUnit, (y0m - 50 * stepM) * aoiScaleToUnit, (x0m + 50 * stepM) * aoiScaleToUnit, (y0m - 10 * stepM) * aoiScaleToUnit);
		job.Surface.Mode = SurfaceMode.ExactGrid;
		job.Solid.Enabled = true;
		job.AcknowledgeAllWarnings = true;
		job.Style.ContourInterval = 0;
		return job;
	}

	private static (double Volume, int Faces, int Vertices, double[] Verts) Build(Job job)
	{
		using PipelineResult res = PipelineRunner.Run(job);
		ModelPart part = res.Parts[0];
		Assert.True(part.Verification.VolumeApplicable);
		return (part.Verification.VolumeMesh, part.Triangles.Length / 3, part.Vertices.Length / 3, part.Vertices);
	}

	[Theory]
	[InlineData("EPSG:2994", "EPSG:2993", IntlFoot)]
	[InlineData("EPSG:2926", "EPSG:2855", UsFoot)]
	public void AFootGridBuildsTheSameTerrainAsTheSameGroundInMetres(string footCrs, string metreCrs, double unit)
	{
		ICrs foot = CrsRegistry.Get(footCrs);
		ProjectedCrs fp = (ProjectedCrs)foot;
		Assert.Equal(unit, fp.UnitToMetre, 12);
		double x0Ft = 1312000.0;
		double y0Ft = 800000.0;
		double stepFt = 2.0;
		string dir = NewDir();
		try
		{
			string ft = Path.Combine(dir, "pieds.tif");
			string m = Path.Combine(dir, "metres.tif");
			WriteGrid(ft, footCrs, unit, x0Ft, y0Ft, stepFt);
			WriteGrid(m, metreCrs, 1.0, x0Ft * unit, y0Ft * unit, stepFt * unit);
			Job jobM = GridJob(m, 1.0, x0Ft * unit, y0Ft * unit, stepFt * unit);
			Job jobFt = GridJob(ft, 1.0 / unit, x0Ft * unit, y0Ft * unit, stepFt * unit);
			var metres = Build(jobM);
			var feet = Build(jobFt);
			Assert.Equal(metres.Faces, feet.Faces);
			Assert.Equal(metres.Vertices, feet.Vertices);
			Assert.InRange(feet.Volume / metres.Volume, 1.0 - 1E-5, 1.0 + 1E-5);
			Assert.True(metres.Volume > 1000.0);
			for (int i = 0; i < metres.Verts.Length; i++)
			{
				Assert.InRange(feet.Verts[i] - metres.Verts[i], -1E-3, 1E-3);
			}
			// the job that was built carries its coordinates in metres now, marked, and reading it again does not convert twice
			Assert.True(jobFt.CoordinatesInMetres == true);
			Assert.Null(jobM.CoordinatesInMetres);
			Assert.Equal(jobM.Aoi.XMin, jobFt.Aoi.XMin, 6);
			var again = Build(jobFt);
			Assert.Equal(feet.Faces, again.Faces);
			Assert.InRange(again.Volume / feet.Volume, 1.0 - 1E-9, 1.0 + 1E-9);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ARunThatReusesAPreparationConvertsItsOwnCopyOfTheJob()
	{
		// the wizard prepares on a snapshot of the job and runs another copy of it with the preparation (RunPrepared)
		string dir = NewDir();
		try
		{
			string ft = Path.Combine(dir, "pieds.tif");
			string m = Path.Combine(dir, "metres.tif");
			WriteGrid(ft, "EPSG:2994", IntlFoot, 1312000.0, 800000.0, 2.0);
			WriteGrid(m, "EPSG:2993", 1.0, 1312000.0 * IntlFoot, 800000.0 * IntlFoot, 2.0 * IntlFoot);
			var metres = Build(GridJob(m, 1.0, 1312000.0 * IntlFoot, 800000.0 * IntlFoot, 2.0 * IntlFoot));
			Job snapshot = Job.FromJson(GridJob(ft, 1.0 / IntlFoot, 1312000.0 * IntlFoot, 800000.0 * IntlFoot, 2.0 * IntlFoot).ToJson());
			Job live = Job.FromJson(snapshot.ToJson());
			var prepared = PipelineRunner.Prepare(snapshot);
			Assert.True(snapshot.CoordinatesInMetres == true);
			Assert.Null(live.CoordinatesInMetres);
			using PipelineResult res = PipelineRunner.RunPrepared(live, prepared);
			Assert.True(live.CoordinatesInMetres == true);
			Assert.InRange(res.Parts[0].Verification.VolumeMesh / metres.Volume, 1.0 - 1E-5, 1.0 + 1E-5);
			Assert.Equal(metres.Faces, res.Parts[0].Triangles.Length / 3);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheAuditSaysWhatWasConvertedAndNeverRefusesAFootSystemWithE207()
	{
		string dir = NewDir();
		try
		{
			string ft = Path.Combine(dir, "pieds.tif");
			WriteGrid(ft, "EPSG:2994", IntlFoot, 1312000.0, 800000.0, 2.0);
			Job job = GridJob(ft, 1.0 / IntlFoot, 1312000.0 * IntlFoot, 800000.0 * IntlFoot, 2.0 * IntlFoot);
			var (source, audit, handles) = PipelineRunner.Prepare(job);
			try
			{
				Assert.NotNull(source);
				Assert.DoesNotContain(audit.Items, i => i.Message?.Code == "E207");
				Assert.False(audit.HasBlock, string.Join("; ", audit.Items.Where(i => i.Status == "BLOCK").Select(i => i.Id + " " + i.Evidence)));
				AuditItem note = audit.Items.Single(i => i.Name.StartsWith("Length unit converted", StringComparison.Ordinal));
				Assert.Equal("INFO", note.Status);
				Assert.Contains("international foot (0.3048 m)", note.Evidence);
				Assert.Contains("EPSG:2994", note.Name);
				// the grid the pipeline works on is in metres, in the metre version of the same system
				Assert.Equal(1312000.0 * IntlFoot, source.Info.X0, 6);
				Assert.Equal(2.0 * IntlFoot, source.Info.Step, 9);
				Assert.Equal("EPSG:2994@m", source.Info.Horizontal);
				var unit = LengthUnits.FactorsOf(source.Info.Horizontal);
				Assert.Equal(1.0, unit.Horizontal);
			}
			finally
			{
				foreach (IDisposable h in handles)
				{
					h.Dispose();
				}
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheUnitIsReadFromTheCoordinateSystemSoTheTwoFeetDiffer()
	{
		Assert.Equal(IntlFoot, LengthUnits.FactorsOf("EPSG:2994").Horizontal, 15);
		Assert.Equal(UsFoot, LengthUnits.FactorsOf("EPSG:2926").Horizontal, 15);
		Assert.NotEqual(LengthUnits.FactorsOf("EPSG:2994").Horizontal, LengthUnits.FactorsOf("EPSG:2926").Horizontal);
		Assert.Equal(1.0, LengthUnits.FactorsOf("EPSG:32610").Horizontal);
		Assert.False(LengthUnits.FactorsOf("EPSG:32610").NeedsConversion);
		// heights: the vertical system's own unit when one is stated, else the unit of the plan coordinates
		var plain = LengthUnits.FactorsOf("EPSG:2926");
		Assert.False(plain.VerticalStated);
		Assert.Equal(UsFoot, plain.Vertical, 15);
		var withNavd88Metres = LengthUnits.FactorsOf("EPSG:2926", "EPSG:5703");
		Assert.True(withNavd88Metres.VerticalStated);
		Assert.Equal(1.0, withNavd88Metres.Vertical);
		var withNavd88Feet = LengthUnits.FactorsOf("EPSG:2994", "EPSG:6360");
		Assert.Equal(UsFoot, withNavd88Feet.Vertical, 15);
		Assert.Equal(IntlFoot, withNavd88Feet.Horizontal, 15);
		var compound = LengthUnits.FactorsOf("EPSG:2926+6360");
		Assert.Equal(UsFoot, compound.Vertical, 15);
	}

	[Fact]
	public void TheMetreVersionOfASystemIsTheSameProjectionCountedInMetres()
	{
		Assert.Equal("EPSG:2994@m", LengthUnits.MetreEquivalent("EPSG:2994"));
		Assert.Equal("EPSG:32610", LengthUnits.MetreEquivalent("EPSG:32610"));
		Assert.Equal("EPSG:2994@m", LengthUnits.MetreEquivalent("EPSG:2994@m"));
		Assert.Equal("EPSG:5703", LengthUnits.MetreEquivalent("EPSG:5703"));
		Assert.Equal("EPSG:6360@m", LengthUnits.MetreEquivalent("EPSG:6360"));
		double xFt = 1313000.0;
		double yFt = 801234.5;
		var (lon, lat) = ModelCrs.ToLonLat("EPSG:2994", xFt, yFt);
		var (lonM, latM) = ModelCrs.ToLonLat("EPSG:2994@m", xFt * IntlFoot, yFt * IntlFoot);
		Assert.Equal(lon, lonM, 10);
		Assert.Equal(lat, latM, 10);
		var (x, y) = ModelCrs.FromLonLat("EPSG:2994@m", lon, lat);
		Assert.Equal(xFt * IntlFoot, x, 4);
		Assert.Equal(yFt * IntlFoot, y, 4);
		// a foot-based system is described as one, and refuses nothing it cannot honour
		Assert.Equal(SourceCrsStatus.NotMetric, ModelCrs.Classify("EPSG:2994"));
		Assert.Equal(SourceCrsStatus.KnownOther, ModelCrs.Classify("EPSG:2994@m"));
	}

	[Fact]
	public void ACustomMetreSystemWrittenAsUserDefinedGeoKeysReadsBackTheSameProjection()
	{
		string dir = NewDir();
		try
		{
			// no EPSG number for "EPSG:2994@m": the writer must carry the definition, the reader must give the same projection back
			string path = Path.Combine(dir, "custom.tif");
			WriteGrid(path, "EPSG:2994@m", 1.0, 1312000.0 * IntlFoot, 800000.0 * IntlFoot, 2.0 * IntlFoot);
			using GeoTiffSource back = new GeoTiffSource(path);
			string crs = back.Info.Horizontal;
			Assert.False(string.IsNullOrEmpty(crs));
			Assert.NotEqual("EPSG:0", crs);
			var (lon, lat) = ModelCrs.ToLonLat("EPSG:2994@m", 400123.456, 54321.0);
			var (x, y) = ModelCrs.FromLonLat(crs, lon, lat);
			Assert.Equal(400123.456, x, 3);
			Assert.Equal(54321.0, y, 3);
		}
		finally { Directory.Delete(dir, true); }
	}

	// ---- point clouds ------------------------------------------------------------------------------------------------------------------------------------

	private static PointSet Cloud(double unit)
	{
		// scattered ground points over 60 m x 60 m (metres), given in the unit of the file
		Random rnd = new Random(20260101);
		PointSet ps = new PointSet();
		double x0 = 1312000.0 * IntlFoot;
		double y0 = 800000.0 * IntlFoot;
		for (int k = 0; k < 4500; k++)
		{
			double mx = Math.Round((x0 + rnd.NextDouble() * 60.0) / 0.001) * 0.001;
			double my = Math.Round((y0 + rnd.NextDouble() * 60.0) / 0.001) * 0.001;
			double mz = 40.0 + 5.0 * Math.Sin((mx - x0) * 0.11) * Math.Cos((my - y0) * 0.09) + 0.04 * (mx - x0);
			ps.Add(mx / unit, my / unit, mz / unit, 2, 1, 1, 100);
		}
		return ps;
	}

	private const string OregonFeetWkt = "PROJCS[\"NAD_1983_HARN_Lambert_Conformal_Conic\",GEOGCS[\"GCS_North_American_1983_HARN\",DATUM[\"NAD83_High_Accuracy_Regional_Network\",SPHEROID[\"GRS_1980\",6378137,298.257222101,AUTHORITY[\"EPSG\",\"7019\"]],AUTHORITY[\"EPSG\",\"6152\"]],PRIMEM[\"Greenwich\",0],UNIT[\"degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic_2SP\"],PARAMETER[\"standard_parallel_1\",43],PARAMETER[\"standard_parallel_2\",45.5],PARAMETER[\"latitude_of_origin\",41.75],PARAMETER[\"central_meridian\",-120.5],PARAMETER[\"false_easting\",1312335.958005249],PARAMETER[\"false_northing\",0],UNIT[\"foot\",0.3048,AUTHORITY[\"EPSG\",\"9002\"]]]";

	[Fact]
	public void AFootPointCloudWhoseWktHasNoEpsgNumberBuildsTheSameTerrainAsTheSameGroundInMetres()
	{
		string dir = NewDir();
		try
		{
			string ft = Path.Combine(dir, "nuage pieds.las");
			string m = Path.Combine(dir, "nuage metres.las");
			// the ESRI-style WKT of the QC report (no EPSG number on the projection) and the metre twin with its EPSG GeoKey
			LasTestWriter.Write(ft, Cloud(IntlFoot), epsg: null, wkt: OregonFeetWkt, scale: 0.001 / IntlFoot);
			LasTestWriter.Write(m, Cloud(1.0), epsg: 2993);
			double cx = 1312000.0 * IntlFoot + 30.0;
			double cy = 800000.0 * IntlFoot + 30.0;
			Job Make(string file, double toUnit)
			{
				Job j = new Job();
				j.Sources.Add(new JobSource { Path = file });
				j.Aoi = Aoi.Rect((cx - 20) * toUnit, (cy - 20) * toUnit, (cx + 20) * toUnit, (cy + 20) * toUnit);
				j.Surface.Mode = SurfaceMode.PointCloudTin;
				j.Solid.Enabled = true;
				j.AcknowledgeAllWarnings = true;
				j.Style.ContourInterval = 0;
				return j;
			}
			var metres = Build(Make(m, 1.0));
			var feet = Build(Make(ft, 1.0 / IntlFoot));
			Assert.Equal(metres.Faces, feet.Faces);
			Assert.InRange(feet.Volume / metres.Volume, 1.0 - 2E-3, 1.0 + 2E-3);
			Assert.True(metres.Volume > 1000.0);
			// the file reader says what it found, the same in `terra points`, `terra audit` and `terra build`
			using PointCloudFile file = PointCloudFile.Open(ft);
			Assert.Equal("EPSG:2994", file.Crs);
			var set = PointCloudSet.Open(new[] { ft });
			try
			{
				CloudInfo info = set.Infos[0];
				Assert.Equal("EPSG:2994@m", info.Crs);
				CloudUnits units = Assert.Single(set.Conversions);
				Assert.Equal("EPSG:2994", units.OriginalCrs);
				Assert.Equal(IntlFoot, units.Horizontal, 12);
				Assert.Equal(IntlFoot, units.Vertical, 12);
				Assert.Contains("converted from international foot (0.3048 m) to metres", info.CrsBasis);
				// the extent is in metres
				Assert.InRange(info.Bounds.Value.MinX, 1312000.0 * IntlFoot - 0.01, 1312000.0 * IntlFoot + 1.0);
				Assert.InRange(info.Bounds.Value.MinZ, 30.0, 40.0);
			}
			finally { set.Dispose(); }
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheCliGivesTheSameCoordinateSystemForTheSameFileInPointsAndAudit()
	{
		string dir = CliHarness.NewFolder("same");
		try
		{
			File.Copy(CliHarness.AutzenLas, Path.Combine(dir, "oregon.las"));
			var points = CliHarness.Run(dir, "points", "oregon.las");
			Assert.Equal(0, points.Code);
			Assert.Contains("CRS EPSG:2994@m", points.Out);
			Assert.DoesNotContain("assumed", points.Out);
			var audit = CliHarness.Run(dir, "audit", "oregon.las");
			Assert.DoesNotContain("BLOCK", audit.Out);
			Assert.Contains("EPSG:2994", audit.Out);
			Assert.DoesNotContain("IGN69", audit.Out + audit.Err);
			Assert.DoesNotContain("E201", audit.Out + audit.Err);
			Assert.DoesNotContain("E207", audit.Out + audit.Err);
			// and the build of the same file, the area given in feet as the file counts them
			File.WriteAllText(Path.Combine(dir, "oregon.terrajob"), "{\"Sources\":[{\"Path\":\"oregon.las\"}],\"Aoi\":{\"Shape\":\"Rectangle\",\"XMin\":636300,\"YMin\":849000,\"XMax\":636500,\"YMax\":849200},\"Surface\":{\"Mode\":\"PointCloudTin\"},\"Solid\":{\"Enabled\":true},\"AcknowledgeAllWarnings\":true,\"Style\":{\"ContourInterval\":0}}");
			var build = CliHarness.Run(dir, "build", "oregon.terrajob", "--out", "sortie");
			Assert.True(build.Code == 0, build.Out + build.Err);
			Assert.DoesNotContain("E201", build.Out + build.Err);
			Assert.DoesNotContain("E207", build.Out + build.Err);
			Assert.Contains("VERIFIED", build.Out);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AGeographicSystemIsStillRefusedBecauseDegreesAreNotAPlane()
	{
		Assert.Equal(SourceCrsStatus.NotMetric, ModelCrs.Classify("EPSG:4326"));
		string dir = NewDir();
		try
		{
			string tif = Path.Combine(dir, "degres.tif");
			WriteGrid(tif, "EPSG:4326", 1.0, 5.0, 52.0, 0.001);
			Job job = GridJob(tif, 1.0, 5.0, 52.0, 0.001);
			var (source, audit, handles) = PipelineRunner.Prepare(job);
			foreach (IDisposable h in handles)
			{
				h.Dispose();
			}
			Assert.Contains(audit.Items, i => i.Message?.Code == "E207");
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void EveryCoordinateOfAJobIsConvertedOnceAndMarked()
	{
		Job job = new Job();
		job.Aoi = Aoi.Circle(1000, 2000, 50);
		job.Origin = new ModelTransform(OriginX: 1000, OriginY: 2000, ZOffset: 5);
		job.OriginChoice = new OriginChoice { Mode = OriginMode.Custom, X = 10, Y = 20, Z = 30 };
		job.DataOps.Areas.Add(new AreaSpec { Name = "a", Aoi = Aoi.Rect(0, 0, 100, 200) });
		job.DataOps.SavedAois.Add(new NamedAoi { Name = "n", Aoi = Aoi.Polygon(new double[] { 0, 0, 100, 0, 100, 100 }) });
		job.Extras.CutFill.X0 = 10;
		job.Extras.CutFill.Y0 = 20;
		job.Extras.CutFill.C = 3;
		job.Images.Add(new JobImage { Gcps = new List<GcpSpec> { new GcpSpec { X = 1, Y = 2, Z = 3 } }, Camera = new CameraSpec { Position = new double[] { 4, 5, 6 }, Gcps = new List<GcpSpec> { new GcpSpec { X = 7, Y = 8, Z = 9 } } } });
		Assert.True(JobUnits.ToMetres(job, 0.5, 0.25));
		Assert.Equal(500, job.Aoi.CenterX);
		Assert.Equal(1000, job.Aoi.CenterY);
		Assert.Equal(25, job.Aoi.Radius);
		Assert.Equal(500, job.Origin.OriginX);
		Assert.Equal(1000, job.Origin.OriginY);
		Assert.Equal(5, job.Origin.ZOffset);
		Assert.Equal(5, job.OriginChoice.X);
		Assert.Equal(7.5, job.OriginChoice.Z);
		Assert.Equal(50, job.DataOps.Areas[0].Aoi.XMax);
		Assert.Equal(100, job.DataOps.Areas[0].Aoi.YMax);
		Assert.Equal(50, job.DataOps.SavedAois[0].Aoi.PolygonXY[2]);
		Assert.Equal(5, job.Extras.CutFill.X0);
		// C is a gradient of the design plane (a height per distance), not a level: it follows vertical / horizontal (QC-5 M1, the older test multiplied it by the vertical factor alone)
		Assert.Equal(1.5, job.Extras.CutFill.C);
		Assert.Equal(0.5, job.Images[0].Gcps[0].X);
		Assert.Equal(0.75, job.Images[0].Gcps[0].Z);
		Assert.Equal(2, job.Images[0].Camera.Position[0]);
		Assert.Equal(1.5, job.Images[0].Camera.Position[2]);
		Assert.Equal(3.5, job.Images[0].Camera.Gcps[0].X);
		Assert.True(job.CoordinatesInMetres);
		// a second call does nothing; metres need nothing; the marker travels in the job file
		Assert.False(JobUnits.ToMetres(job, 0.5, 0.25));
		Assert.Equal(500, job.Aoi.CenterX);
		Job plain = new Job { Aoi = Aoi.Rect(0, 0, 10, 10) };
		Assert.False(JobUnits.ToMetres(plain, 1.0, 1.0));
		Assert.Null(plain.CoordinatesInMetres);
		Assert.DoesNotContain("CoordinatesInMetres", plain.ToJson());
		Assert.Contains("\"CoordinatesInMetres\": true", job.ToJson());
		Assert.True(Job.FromJson(job.ToJson()).CoordinatesInMetres);
	}

	[Fact]
	public void TheAreaAroundAPlaceInAFootSystemIsLaidOutInFeet()
	{
		Terra.AnyPlace.PlaceFix fix = new Terra.AnyPlace.PlaceFix(44.0, -121.0, Terra.AnyPlace.PlaceKind.Online, "test place", 1.0);
		var area = Terra.AnyPlace.PlaceWorkflow.AreaFor(fix, 300.0, "EPSG:2994", "", false);
		Assert.Equal(300.0 / IntlFoot, area.Aoi.XMax - area.Aoi.XMin, 6);
		var metre = Terra.AnyPlace.PlaceWorkflow.AreaFor(fix, 300.0, "EPSG:2993", "", false);
		Assert.Equal(300.0, metre.Aoi.XMax - metre.Aoi.XMin, 6);
		Assert.Throws<TerraException>(() => Terra.AnyPlace.PlaceWorkflow.AreaFor(fix, 300.0, "EPSG:4326", "", false));
	}
}
