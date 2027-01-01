using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;
using Terra.Style;
using Xunit;

namespace Terra.Tests.FixI;

/// <summary>
/// QC-5 M1: every coordinate the job carries (not only the area, the origin and the control points) is converted to metres when the data's coordinate system counts in feet: the sections, the user's spot points,
/// the TIN's detail zones, break lines and re-detail regions, the image bounds, the cut/fill plane. A walk over the types of the whole job (like the [JobPath] guard) makes a coordinate that is added later and
/// forgotten impossible: every number is marked [JobCoordinate] or named below as not one, and every marked number is planted, converted and read back on every path that leads to it.
/// </summary>
public sealed class JobCoordinateTests
{
	private const double Foot = 0.3048;

	private const double UsFoot = 1200.0 / 3937.0;

	// ------------------------------------------------------------------ the guard

	private static readonly Dictionary<string, string> NotACoordinate = Build();

	private static Dictionary<string, string> Build()
	{
		var d = new Dictionary<string, string>(StringComparer.Ordinal);
		void Group(string reason, params string[] names)
		{
			foreach (string n in names)
			{
				d.Add(n, reason);
			}
		}
		Group("a pixel position, not a place of the coordinate system", "GcpSpec.Col", "GcpSpec.Row", "CameraSpec.Cx", "CameraSpec.Cy");
		Group("a camera's optics or attitude (millimetres of the sensor, degrees, unitless)", "CameraSpec.FocalMm", "CameraSpec.FocalPx", "CameraSpec.K1", "CameraSpec.K2", "CameraSpec.P1", "CameraSpec.P2", "CameraSpec.PitchDeg", "CameraSpec.RollDeg", "CameraSpec.YawDeg", "CameraSpec.Rotation", "CameraSpec.SensorWidthMm");
		Group("a length of the model (metres by definition): sizes, thresholds, widths, heights above the ground", "BaseLabelOptions.EngraveDepth", "BaseLabelOptions.LineWidthFraction", "BaseLabelOptions.ScaleDenominator", "BaseLabelOptions.TextHeight",
			"CityOptions.CellSize", "CityOptions.FlatSlope", "CityOptions.MemoryBudgetMb", "CityOptions.MergeAngle", "CityOptions.MinArea", "CityOptions.MinHeight", "CityOptions.MinPlaneArea", "CityOptions.PlaneTolerance", "CityOptions.SquareAngle", "CityOptions.TileSize",
			"ContextLayerOptions.MinHeight", "ControlSurfaceOptions.Tolerance", "DataOpsOptions.BufferMeters", "DataOpsOptions.MemoryBudgetMB", "DetailZone.MaxError", "RedetailRegion.FineError", "HeightOptions.Offset", "ModelTransform.ZOffset", "PlaceOptions.AreaSide",
			"SolidExtras.LayerThickness", "SolidExtras.StepMinThickness", "SolidOptions.BaseDepth", "SolidOptions.PlinthHeight", "SolidOptions.PlinthWidth", "SolidOptions.ShellThickness", "SolidOptions.ShellThicknessPrintedMm", "SolidOptions.SplitSize",
			"SurfaceOptions.MaxError", "SurfaceOptions.MaxFillDistance", "SurfaceOptions.Smoothing", "SurfaceOverride.MaxError", "SeaLevelOptions.MinAreaM2", "SeaLevelOptions.ThresholdM", "LodLevel.MaxError", "VerifyOptions.Tolerance", "JobAuditOptions.PlacementTolerance",
			"JobAuditOptions.SpikeThreshold", "JobAuditOptions.WaterFlatArea", "MeshQualityOptions.DegenerateArea", "SpotHeightOptions.MinPeakProminence", "SpotHeightOptions.MinPitProminence", "SpotHeightOptions.MinSeparation", "UnderBuildingOptions.CellSize",
			"UnderBuildingOptions.MinArea", "WaterStyleOptions.MinArea", "WaterStyleOptions.Tolerance", "LabelOptions.Clearance", "LabelOptions.MaxBendDegrees", "LabelOptions.Spacing", "LabelOptions.TextHeight", "GridLineOptions.Interval", "GridLineOptions.TickFraction", "TileKeyOptions.Depth", "TileKeyOptions.HeightFraction",
			"PointCloudOptions.LatticeMm", "PointCloudOptions.Margin", "PointCloudOptions.RasterStep", "PointCloudOptions.ThinningCell", "FillOptions.IdwPower", "FillOptions.MinCurvatureDirectMemoryMB", "FillOptions.MinCurvatureTolerance", "FillOptions.OtherSourceMaxGap",
			"InputFormatOptions.RegridStep", "ResampleOptions.TargetStep", "StyleOptions.ContourInterval", "StyleOptions.BandInterval", "SunOptions.CellSize", "SunOptions.SampleSpacing", "OriginChoice.RoundTo", "RenderOptions.LensRadiusM", "RenderOptions.FocusDistanceM", "RenderOptions.FogVisibilityM", "RenderOptions.TriangleBudgetMillions",
			"TextureOptions.ImageryResolution", "TextureOptions.FeatherPixels", "TextureOptions.TexturePixelSize", "LimitsOptions.TimeBudgetSeconds", "PrinterOptions.UnitsToMm", "FigureCrowdOptions.MinSpacing", "FigureCrowdOptions.DensityPerSquareMetre");
		Group("an elevation that its name states in metres (a site's height for weather and sun)", "EnvOptions.ElevationM", "SunOptions.ElevationM");
		Group("an angle, a fraction, a percentage, a strength, a ratio or another number without a length unit", "CurvatureOptions.ClipPercentile", "Job.PrintScale", "ModelTransform.Exaggeration", "ModelTransform.RotationDeg", "ModelTransform.Scale", "SolidOptions.ModelExaggeration",
			"StyleOptions.HillshadeStrength", "StyleOptions.SlopeThresholds", "StyleOptions.SlopeThresholdsPercent", "StyleOptions.SunAltitude", "StyleOptions.SunAzimuth", "TinJobOptions.PercentOfRelief", "TinJobOptions.TargetFaceTolerance", "LodLevel.ErrorFactor",
			"TextureOptions.CameraBlendPower", "TextureOptions.MinViewCosine", "TextureOptions.Opacity", "WaterStyleOptions.Opacity", "WaterStyleOptions.ShadeStrength", "WaterStyleOptions.Shine", "WaterStyleOptions.Transparency", "UnderBuildingOptions.MinBuildingFraction",
			"SmoothingOptions.Strength", "FillOptions.IdwNeighbours", "MaterialOptions.PatternScale", "MaterialOptions.Relief", "MaterialOptions.Rotation", "MaterialOptions.RoughnessShift", "MaterialOptions.SkyExposure", "MaterialOptions.TintStrength");
		Group("geographic (degrees) or a time, not a coordinate of a projected system", "EnvOptions.BaseTempC", "EnvOptions.Latitude", "EnvOptions.Longitude", "EnvOptions.SeismicMinMagnitude", "EnvOptions.SeismicRadiusKm", "InputFormatOptions.HgtSouthLat", "InputFormatOptions.HgtWestLon", "SunOptions.Latitude", "SunOptions.Longitude",
			"SunOptions.FromHour", "SunOptions.ToHour", "SunOptions.MinElevationDeg", "SunOptions.NorthAngleDeg", "SunOptions.SeriesMinutes", "SunOptions.StepMinutes", "RenderOptions.AnimationFps", "RenderOptions.CloudCover", "RenderOptions.Clouds", "RenderOptions.Bloom", "RenderOptions.Vignette", "RenderOptions.WhiteBalanceK", "RenderOptions.ExposureEv", "RenderOptions.Turbidity", "RenderOptions.ViewAzimuthDeg");
		Group("a figure's own measures (centimetres, degrees, fractions): placed in the model, not in the data's coordinate system", "FigureAnimalOptions.FacingDeg", "FigureAnimalOptions.Maturity", "FigureAnimalOptions.Phase", "FigureAnimalOptions.SizeScale", "FigureCrowdOptions.FlowDeg", "FigureCrowdOptions.GroupShare",
			"FigureCrowdOptions.SkinShadeMax", "FigureCrowdOptions.SkinShadeMin", "FigurePersonOptions.Age", "FigurePersonOptions.BuildPercentile", "FigurePersonOptions.FacingDeg", "FigurePersonOptions.HairGrey", "FigurePersonOptions.HeightCm", "FigurePersonOptions.HeightPercentile",
			"FigurePersonOptions.Intensity", "FigurePersonOptions.Phase", "FigurePersonOptions.PopulationScale", "FigurePersonOptions.Posture", "FigurePersonOptions.SkinShade");
		Group("the colour of a no-data pixel (unitless)", "JobImage.NoDataColor");
		Group("a count, a size in pixels or an index (never a place)", "PointCloudOptions.Classes");
		return d;
	}

	private static bool HoldsFloatingPoint(Type t)
	{
		t = Nullable.GetUnderlyingType(t) ?? t;
		if (t.IsArray)
		{
			t = t.GetElementType();
		}
		else if (t.IsGenericType && typeof(IEnumerable).IsAssignableFrom(t) && t.GetGenericArguments().Length == 1)
		{
			t = t.GetGenericArguments()[0];
		}
		t = Nullable.GetUnderlyingType(t) ?? t;
		return t == typeof(double) || t == typeof(float) || t == typeof(decimal);
	}

	[Fact]
	public void EveryNumberOfTheJobIsMarkedAsACoordinateOrListedAsNotOne()
	{
		var all = JobTypeWalk.EveryPath(out List<string> foreign);
		Assert.True(all.Count > 300, "paths found: " + all.Count);
		Assert.True(foreign.Count == 0, "types of the job that the walk cannot see into: " + string.Join(", ", foreign));
		var problems = new List<string>();
		var existing = new HashSet<string>(StringComparer.Ordinal);
		int marked = 0;
		foreach (var (chain, p) in all)
		{
			string name = JobTypeWalk.Name(p);
			existing.Add(name);
			if (!HoldsFloatingPoint(p.PropertyType) || p.GetIndexParameters().Length != 0 || !p.CanWrite && p.GetSetMethod(true) == null)
			{
				continue;
			}
			bool isMarked = p.GetCustomAttribute<JobCoordinateAttribute>() != null;
			bool listed = NotACoordinate.ContainsKey(name);
			if (isMarked && listed)
			{
				problems.Add(name + " is both marked [JobCoordinate] and listed as not a coordinate");
			}
			else if (!isMarked && !listed)
			{
				problems.Add(name + " (" + p.PropertyType.Name + ") is a number of the job: mark it [JobCoordinate] if it is a place or an elevation in the data's coordinate system (and convert it in JobUnits.ToMetres), or add it to NotACoordinate with the reason");
			}
			if (isMarked)
			{
				marked++;
			}
		}
		foreach (string n in NotACoordinate.Keys)
		{
			if (!existing.Contains(n))
			{
				problems.Add("NotACoordinate names a property that does not exist: " + n);
			}
		}
		Assert.True(marked >= 20, "marked coordinates: " + marked);
		Assert.True(problems.Count == 0, string.Join("\n", problems));
	}

	public static IEnumerable<object[]> MarkedPaths()
	{
		foreach (var (chain, p) in JobTypeWalk.EveryPath(out _))
		{
			if (p.GetCustomAttribute<JobCoordinateAttribute>() == null)
			{
				continue;
			}
			string where = string.Join(".", chain.Select(c => c.Name).Concat(new[] { p.Name }));
			yield return new object[] { where };
		}
	}

	private static (List<PropertyInfo> chain, PropertyInfo prop) Find(string where)
	{
		foreach (var (chain, p) in JobTypeWalk.EveryPath(out _))
		{
			if (string.Join(".", chain.Select(c => c.Name).Concat(new[] { p.Name })) == where)
			{
				return (chain, p);
			}
		}
		throw new InvalidOperationException(where);
	}

	/// <summary>Every marked number is planted on its path, the job is converted with a horizontal factor of 0.3048 and a different vertical one of 0.5, and the number is read back converted by exactly its kind of factor.</summary>
	[Theory]
	[MemberData(nameof(MarkedPaths))]
	public void EveryMarkedCoordinateIsConvertedOnEveryPathThatLeadsToIt(string where)
	{
		var (chain, p) = Find(where);
		JobCoordinateKind kind = p.GetCustomAttribute<JobCoordinateAttribute>().Kind;
		const double h = Foot;
		const double v = 0.5;
		Job job = new Job();
		object holder = JobTypeWalk.Holder(job, chain);
		double[] planted;
		object value;
		Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
		if (t == typeof(double[]))
		{
			planted = kind == JobCoordinateKind.Xyz ? new[] { 1000.0, 2000.0, 300.0 } : new[] { 1000.0, 2000.0, 3000.0, 4000.0, 5000.0, 6000.0 };
			value = planted.ToArray();
		}
		else
		{
			planted = new[] { 1234.5 };
			value = 1234.5;
		}
		p.SetValue(holder, value);
		bool done = JobUnits.ToMetres(job, h, v);
		Assert.True(done);
		object after = JobTypeWalk.Read(job, chain, p);
		Assert.NotNull(after);
		double[] got = after is double[] arr ? arr : new[] { (double)after };
		Assert.Equal(planted.Length, got.Length);
		for (int i = 0; i < planted.Length; i++)
		{
			double factor = kind switch
			{
				JobCoordinateKind.Horizontal => h,
				JobCoordinateKind.HorizontalPairs => h,
				JobCoordinateKind.Vertical => v,
				JobCoordinateKind.Slope => v / h,
				JobCoordinateKind.Xyz => i == 2 ? v : h,
				_ => throw new InvalidOperationException()
			};
			Assert.Equal(planted[i] * factor, got[i], 9);
		}
	}

	// ------------------------------------------------------------------ the job a user writes in feet builds the same as in metres

	private static string NewDir()
	{
		string dir = Path.Combine(Path.GetTempPath(), "terra-fixi-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(dir);
		return dir;
	}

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

	/// <summary>The place of node (i, j) of the grid, in the unit the job is written in (k = 1 for metres, 1 / unit for feet).</summary>
	private static (double x, double y) Node(double x0m, double y0m, double stepM, int i, int j, double k)
	{
		return ((x0m + i * stepM) * k, (y0m - j * stepM) * k);
	}

	private static Job TinJob(string file, double x0m, double y0m, double stepM, double k)
	{
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = file });
		var a = Node(x0m, y0m, stepM, 10, 50, k);
		var b = Node(x0m, y0m, stepM, 50, 10, k);
		job.Aoi = Aoi.Rect(a.x, a.y, b.x, b.y);
		job.Surface.Mode = SurfaceMode.AdaptiveTin;
		job.Surface.MaxError = 0.3;
		job.Solid.Enabled = true;
		job.AcknowledgeAllWarnings = true;
		job.Style.ContourInterval = 0;
		// a section across the area, two points of the user, a break line, a zone and a re-detailed region: all written in the unit of the data
		var s0 = Node(x0m, y0m, stepM, 15, 30, k);
		var s1 = Node(x0m, y0m, stepM, 45, 30, k);
		job.Derived.Sections.Add(SectionSpec.Plane("Section", s0.x, s0.y, s1.x, s1.y));
		var u0 = Node(x0m, y0m, stepM, 25, 25, k);
		var u1 = Node(x0m, y0m, stepM, 35, 40, k);
		job.Derived.Spot.Enabled = true;
		job.Derived.Spot.UserPointsXY = new[] { u0.x, u0.y, u1.x, u1.y };
		var l0 = Node(x0m, y0m, stepM, 12, 20, k);
		var l1 = Node(x0m, y0m, stepM, 48, 45, k);
		job.Tin.BreakLines.Add(BreakLine.Of("ridge", l0.x, l0.y, l1.x, l1.y));
		var z0 = Node(x0m, y0m, stepM, 20, 45, k);
		var z1 = Node(x0m, y0m, stepM, 40, 28, k);
		job.Tin.Zones.Add(DetailZone.Rect("fine", z0.x, z0.y, z1.x, z1.y, 0.05));
		return job;
	}

	private sealed record Outcome(int Faces, int SectionPoints, bool SectionGaps, double SectionMinZ, int UserSpots, double UserZ0, double UserZ1, int BreakEdges, long ZoneNodes);

	private static Outcome Run(Job job)
	{
		using PipelineResult res = PipelineRunner.Run(job);
		ModelPart part = res.Parts[0];
		SectionProduct sec = res.Derived.Sections.Single();
		var users = res.Derived.Spots.Where(s => s.Kind == SpotKind.User).OrderBy(s => s.X).ToList();
		var tin = part.Surface.Tin;
		return new Outcome(part.Triangles.Length / 3, sec.Result.Profile.Count(), sec.Result.HasGaps, sec.Result.MinZ, users.Count,
			users.Count > 0 ? users[0].Z : double.NaN, users.Count > 1 ? users[1].Z : double.NaN, tin?.BreakLines.Sum(b => b.Edges) ?? -1, tin?.Zones.Sum(z => z.Nodes) ?? -1);
	}

	[Theory]
	[InlineData("EPSG:2994", "EPSG:2993", Foot)]
	[InlineData("EPSG:2926", "EPSG:2855", UsFoot)]
	public void AJobInFeetCarriesItsSectionsSpotPointsBreakLinesAndZonesLikeTheSameJobInMetres(string footCrs, string metreCrs, double unit)
	{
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
			Outcome metres = Run(TinJob(m, x0Ft * unit, y0Ft * unit, stepFt * unit, 1.0));
			Job jobFt = TinJob(ft, x0Ft * unit, y0Ft * unit, stepFt * unit, 1.0 / unit);
			Outcome feet = Run(jobFt);
			// the things the walk of the job used to miss
			Assert.True(metres.SectionPoints > 10 && !metres.SectionGaps, "the metre job's section is empty");
			Assert.Equal(metres.SectionPoints, feet.SectionPoints);
			Assert.False(feet.SectionGaps);
			Assert.Equal(metres.SectionMinZ, feet.SectionMinZ, 4);
			Assert.Equal(2, metres.UserSpots);
			Assert.Equal(2, feet.UserSpots);
			Assert.Equal(metres.UserZ0, feet.UserZ0, 4);
			Assert.Equal(metres.UserZ1, feet.UserZ1, 4);
			Assert.True(metres.BreakEdges > 0 && metres.ZoneNodes > 0);
			Assert.Equal(metres.BreakEdges, feet.BreakEdges);
			Assert.Equal(metres.ZoneNodes, feet.ZoneNodes);
			Assert.Equal(metres.Faces, feet.Faces);
			// and the job itself is in metres now, marked
			Assert.True(jobFt.CoordinatesInMetres == true);
			Assert.Equal(x0Ft * unit + 15 * stepFt * unit, jobFt.Derived.Sections[0].PointsXY[0], 6);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheCutFillPlaneIsConvertedByWhatEachNumberIs()
	{
		// z = A + B (x - X0) + C (y - Y0): A is a level (vertical), B and C are gradients (vertical per horizontal), X0 and Y0 are places
		Job job = new Job();
		job.Extras.CutFill.Design = CutFillDesign.TiltedPlane;
		job.Extras.CutFill.A = 100.0;
		job.Extras.CutFill.B = 0.02;
		job.Extras.CutFill.C = -0.01;
		job.Extras.CutFill.X0 = 1000.0;
		job.Extras.CutFill.Y0 = 2000.0;
		Assert.True(JobUnits.ToMetres(job, UsFoot, 0.3048));
		CutFillOptions o = job.Extras.CutFill;
		Assert.Equal(30.48, o.A, 9);
		Assert.Equal(0.02 * 0.3048 / UsFoot, o.B, 12);
		Assert.Equal(-0.01 * 0.3048 / UsFoot, o.C, 12);
		Assert.Equal(1000.0 * UsFoot, o.X0, 9);
		Assert.Equal(2000.0 * UsFoot, o.Y0, 9);
		// a gradient of a terrain in feet over feet is the same in metres over metres
		Job same = new Job();
		same.Extras.CutFill.B = 0.02;
		JobUnits.ToMetres(same, Foot, Foot);
		Assert.Equal(0.02, same.Extras.CutFill.B, 12);
	}

	[Fact]
	public void AJobInMetresIsNotTouchedAndAJobConvertedOnceIsNotConvertedTwice()
	{
		Job job = new Job();
		job.Derived.Sections.Add(SectionSpec.Plane("S", 1000, 2000, 3000, 4000));
		job.Tin.BreakLines.Add(BreakLine.Of("b", 1, 2, 3, 4));
		Assert.False(JobUnits.ToMetres(job, 1.0, 1.0));
		Assert.Equal(1000.0, job.Derived.Sections[0].PointsXY[0]);
		Assert.True(JobUnits.ToMetres(job, Foot, Foot));
		Assert.False(JobUnits.ToMetres(job, Foot, Foot));
		Assert.Equal(304.8, job.Derived.Sections[0].PointsXY[0], 9);
		Assert.Equal(0.3048, job.Tin.BreakLines[0].XY[0], 9);
	}
}
