using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.IO;
using Terra.Style;

namespace Terra.Pipeline;

public static class DerivedCommands
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	/// <summary>A line of the command in the language of the run (fix round Q: the derived-geometry verbs print French with --lang fr, numbers included).</summary>
	private static string L(string key, params object[] args)
	{
		return Localization.F(key, args);
	}

	public static readonly string[] Commands = new string[10] { "contours", "profile", "section", "spot", "curvature", "grid", "footprint", "rampcheck", "style", "underbuilding" };

	public static int Run(string[] a, TextWriter o)
	{
		try
		{
			return a[0] switch
			{
				"contours" => Contours(a, o), 
				"profile" => Profile(a, o), 
				"section" => Sections(a, o), 
				"spot" => Spot(a, o), 
				"curvature" => Curvature(a, o), 
				"grid" => Grid(a, o), 
				"footprint" => Footprint(a, o), 
				"rampcheck" => RampCheck(a, o), 
				"style" => StyleCmd(a, o), 
				"underbuilding" => UnderBuildingCommand.Run(a, o), 
				_ => throw new ArgumentException("unknown command " + a[0]), 
			};
		}
		catch (TerraException ex)
		{
			o.WriteLine(ex.Msg);
			return 2;
		}
	}

	private static bool Has(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static string? Val(string[] a, string name)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length || a[num + 1].StartsWith("--"))
		{
			return null;
		}
		return a[num + 1];
	}

	private static double Num(string[] a, string name, double dflt)
	{
		string text = Val(a, name);
		if (text == null)
		{
			return dflt;
		}
		return double.Parse(text, Inv);
	}

	private static string? OutPath(string[] a, string flag, string outDir, string dflt)
	{
		object obj;
		if (Has(a, flag))
		{
			obj = Val(a, flag);
			if (obj == null)
			{
				return Path.Combine(outDir, dflt);
			}
		}
		else
		{
			obj = null;
		}
		return (string?)obj;
	}

	private static List<string> All(string[] a, string name)
	{
		List<string> list = new List<string>();
		for (int i = 0; i + 1 < a.Length; i++)
		{
			if (a[i] == name && !a[i + 1].StartsWith("--"))
			{
				list.Add(a[i + 1]);
			}
		}
		return list;
	}

	private static SectionSpec SectionOf(string text, SectionKind kind, int number)
	{
		string name = L((kind == SectionKind.Plane) ? "cli.derived.section.plane" : "cli.derived.section.curve", number);
		string text2 = text;
		int num = text.IndexOf(':');
		if (num > 0)
		{
			name = text.Substring(0, num).Trim();
			text2 = text.Substring(num + 1);
		}
		List<double> list = ((kind == SectionKind.Plane) ? (from s in Compat.SplitTrimmed(text2, ',', removeEmpty: false)
			select double.Parse(s, Inv)).ToList() : PathOf(text2).SelectMany(((double x, double y) p) => new double[2] { p.x, p.y }).ToList());
		if (kind == SectionKind.Plane && list.Count != 4)
		{
			throw new TerraException(StyleMessages.E704(L("cli.derived.err.plane", text)));
		}
		return new SectionSpec
		{
			Name = name,
			Kind = kind,
			PointsXY = list.ToArray()
		};
	}

	private static (double x, double y) Pair(string s)
	{
		string[] array = Compat.SplitTrimmed(s, ',', removeEmpty: false);
		if (array.Length != 2)
		{
			throw new TerraException(StyleMessages.E704(L("cli.derived.err.pair", s)));
		}
		return (x: double.Parse(array[0], Inv), y: double.Parse(array[1], Inv));
	}

	private static List<(double x, double y)> PathOf(string s)
	{
		return Compat.SplitTrimmed(s, ';', removeEmpty: true).Select(Pair).ToList();
	}

	public static PipelineResult Load(string[] a)
	{
		if (a.Length < 2 || a[1].StartsWith("--"))
		{
			throw new TerraException(new Msg("E100", Severity.Block, L("cli.derived.err.needjob", a[0]), "", "terra " + a[0] + " <job.terrajob> [options]"));
		}
		Job job = TerraApi.LoadJob(a[1]);
		string text = Val(a, "--aoi");
		if (text != null)
		{
			double[] array = (from x in text.Split(',')
				select double.Parse(x, Inv)).ToArray();
			if (array.Length != 4)
			{
				throw new TerraException(Messages.E130(L("cli.derived.err.aoi")));
			}
			job.Aoi = Aoi.Rect(array[0], array[1], array[2], array[3]);
		}
		if (a[0] == "section")
		{
			int num = job.Derived.Sections.Count;
			foreach (string item in All(a, "--plane"))
			{
				job.Derived.Sections.Add(SectionOf(item, SectionKind.Plane, ++num));
			}
			foreach (string item2 in All(a, "--curve"))
			{
				job.Derived.Sections.Add(SectionOf(item2, SectionKind.Curve, ++num));
			}
		}
		job.Solid.Enabled = false;
		job.Verify.AfterBuild = true;
		string text2 = Val(a, "--interval");
		if (text2 != null)
		{
			job.Style.ContourInterval = double.Parse(text2, Inv);
		}
		if (a[0] == "contours" && (!(job.Style.ContourInterval > 0.0) || double.IsInfinity(job.Style.ContourInterval)))
		{
			// no line can be drawn at an interval of 0 or less (the job's own interval may be 0): say so before the build, not after writing empty files
			throw new TerraException(CliUsageMessages.E1282(job.Style.ContourInterval));
		}
		string text3 = Val(a, "--index");
		if (text3 != null)
		{
			job.Style.IndexInterval = int.Parse(text3, Inv);
		}
		string text4 = Val(a, "--start");
		if (text4 != null)
		{
			job.Derived.Contours.Start = double.Parse(text4, Inv);
		}
		string text5 = Val(a, "--smooth");
		if (text5 != null)
		{
			job.Derived.Contours.Smoothing = Compat.EnumParse<ContourSmoothing>(text5, ignoreCase: true);
		}
		string text6 = Val(a, "--smooth-method");
		if (text6 != null)
		{
			job.Derived.Contours.SmoothingMethod = (text6.StartsWith("cat", StringComparison.OrdinalIgnoreCase) ? ContourSmoothingMethod.CatmullRom : ContourSmoothingMethod.Chaikin);
		}
		if (Has(a, "--labels"))
		{
			job.Derived.Labels.Enabled = true;
		}
		string text7 = Val(a, "--label-spacing");
		if (text7 != null)
		{
			job.Derived.Labels.Spacing = double.Parse(text7, Inv);
		}
		string text8 = Val(a, "--label-height");
		if (text8 != null)
		{
			job.Derived.Labels.TextHeight = double.Parse(text8, Inv);
		}
		if (Has(a, "--all-labels"))
		{
			job.Derived.Labels.IndexOnly = false;
		}
		job.AcknowledgeAllWarnings = job.AcknowledgeAllWarnings || Has(a, "--ack-all");
		return PipelineRunner.Run(job);
	}

	private static void Seal(PipelineResult res, TextWriter o, string path, string format, double diff)
	{
		ExportResult exportResult = DerivedOutput.Seal(res, path, format, diff);
		o.WriteLine(L(exportResult.Passed ? "cli.derived.wrote" : "cli.derived.wrote.bad", path));
	}

	private static string OutDir(string[] a)
	{
		string? obj = Val(a, "--out") ?? "out";
		Directory.CreateDirectory(obj);
		return obj;
	}

	private static int Contours(string[] a, TextWriter o)
	{
		TextWriter o2 = o;
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		List<Polyline> contours = pipelineResult.Contours;
		o2.WriteLine(L("cli.derived.contours", contours.Count, pipelineResult.Derived.ContourSets.Sum((ContourSet s) => s.TotalLength), pipelineResult.Job.Style.ContourInterval, pipelineResult.Job.Style.IndexInterval, L("cli.derived.smoothing." + pipelineResult.Job.Derived.Contours.Smoothing)));
		if (pipelineResult.Derived.ContoursSmoothed)
		{
			o2.WriteLine(Messages.W308());
		}
		DxfVersion version = ((!(Val(a, "--dxf-version") ?? "r2000").Equals("r12", StringComparison.OrdinalIgnoreCase)) ? DxfVersion.R2000 : DxfVersion.R12);
		string attribution = pipelineResult.Job.Verify.EffectiveAttribution();
		string text = OutPath(a, "--shp", outDir, "contours.shp");
		if (text != null)
		{
			List<string> list = ContourExport.WriteShapefile(text, contours, DerivedStage.ModelCrsOf(pipelineResult), attribution, delegate(string m)
			{
				o2.WriteLine(L("cli.derived.note", m));
			});
			foreach (string item in list.Skip(1))
			{
				o2.WriteLine(L("cli.derived.wrote", item));
			}
			List<GisLine> list2 = GisExport.ReadShapefile(text);
			Seal(pipelineResult, o2, list[0], "shp", (list2.Count == contours.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text2 = OutPath(a, "--geojson", outDir, "contours.geojson");
		if (text2 != null)
		{
			ContourExport.WriteGeoJson(text2, contours, attribution, DerivedStage.ModelCrsOf(pipelineResult));
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(text2));
			Seal(pipelineResult, o2, text2, "geojson", (jsonDocument.RootElement.GetProperty("features").GetArrayLength() == contours.Count) ? 0.0 : double.PositiveInfinity);
		}
		// on request only: the coordinates of the model with the old crs member, named as not RFC 7946 in its file name and in the file
		string text2n = OutPath(a, "--geojson-native", outDir, "contours.native.geojson");
		if (text2n != null)
		{
			ContourExport.WriteGeoJson(text2n, contours, attribution, DerivedStage.ModelCrsOf(pipelineResult), GeoJsonCoordinates.Native);
			using JsonDocument jsonDocument2 = JsonDocument.Parse(File.ReadAllText(text2n));
			Seal(pipelineResult, o2, text2n, "geojson-native", (jsonDocument2.RootElement.GetProperty("features").GetArrayLength() == contours.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text3 = OutPath(a, "--dxf", outDir, "contours.dxf");
		if (text3 != null)
		{
			ContourExport.WriteDxf(text3, contours, pipelineResult.Derived.Labels, version, attribution);
			Seal(pipelineResult, o2, text3, "contour-dxf", (DerivedOutput.CountDxfPolylines(text3) == contours.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text4 = OutPath(a, "--svg", outDir, "contours.svg");
		if (text4 != null)
		{
			ContourExport.ToDrawing(contours, pipelineResult.Derived.Labels, attribution).WriteSvg(text4);
			Seal(pipelineResult, o2, text4, "contour-svg", (DerivedOutput.CountSvgPolylines(text4) == contours.Count) ? 0.0 : double.PositiveInfinity);
		}
		if (pipelineResult.Derived.Labels.Count > 0)
		{
			o2.WriteLine(L("cli.derived.labels", pipelineResult.Derived.Labels.Count));
		}
		return 0;
	}

	private static int Profile(string[] a, TextWriter o)
	{
		string text = Val(a, "--path");
		object obj;
		if (text == null)
		{
			string text2 = Val(a, "--from");
			if (text2 != null)
			{
				string text3 = Val(a, "--to");
				if (text3 != null)
				{
					obj = new List<(double, double)>
					{
						Pair(text2),
						Pair(text3)
					};
					goto IL_0062;
				}
			}
			throw new TerraException(StyleMessages.E704(L("cli.derived.err.profile")));
		}
		obj = PathOf(text);
		goto IL_0062;
		IL_0062:
		List<(double, double)> list = (List<(double, double)>)obj;
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		double verticalExaggeration = Num(a, "--vexag", 1.0);
		ModelPart modelPart = pipelineResult.Parts.FirstOrDefault((ModelPart p) => p.Surface.Vertices.Length != 0) ?? throw new TerraException(Messages.E130(L("cli.derived.err.noterrain")));
		foreach (ModelPart part in pipelineResult.Parts)
		{
			if (new TerrainSampler(part.Surface.Vertices, part.Surface.Triangles).TrySample(list[0].Item1, list[0].Item2, out var _))
			{
				modelPart = part;
				break;
			}
		}
		SectionResult sectionResult = SectionBuilder.Cut(modelPart.Surface.Vertices, modelPart.Surface.Triangles, list);
		o.WriteLine(L("cli.derived.profile", sectionResult.PathLength, sectionResult.MinZ, sectionResult.MaxZ, sectionResult.TotalAscent, sectionResult.TotalDescent, sectionResult.Length3D, sectionResult.Runs.Count) + (sectionResult.HasGaps ? L("cli.derived.profile.gaps", sectionResult.Gaps.Count) : ""));
		DxfVersion version = ((!(Val(a, "--dxf-version") ?? "r2000").Equals("r12", StringComparison.OrdinalIgnoreCase)) ? DxfVersion.R2000 : DxfVersion.R12);
		string attribution = pipelineResult.Job.Verify.EffectiveAttribution();
		string text4 = OutPath(a, "--csv", outDir, "profile.csv");
		if (text4 != null)
		{
			File.WriteAllText(text4, SectionExport.ToCsv(sectionResult, attribution), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			Seal(pipelineResult, o, text4, "section-csv", (File.ReadAllLines(text4).Count((string l) => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)) - 1 == sectionResult.Profile.Count()) ? 0.0 : double.PositiveInfinity);
		}
		Drawing2D drawing2D = SectionExport.ToDrawing(sectionResult, verticalExaggeration, "Profile", attribution);
		string text5 = OutPath(a, "--svg", outDir, "profile.svg");
		if (text5 != null)
		{
			drawing2D.WriteSvg(text5);
			Seal(pipelineResult, o, text5, "section-svg", (DerivedOutput.CountSvgPolylines(text5, "PROFILE") == sectionResult.Runs.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text6 = OutPath(a, "--dxf", outDir, "profile.dxf");
		if (text6 != null)
		{
			drawing2D.WriteDxf(text6, version);
			Seal(pipelineResult, o, text6, "section-dxf", (DerivedOutput.CountDxfPolylines(text6, "PROFILE") == sectionResult.Runs.Count) ? 0.0 : double.PositiveInfinity);
		}
		return 0;
	}

	private static int Sections(string[] a, TextWriter o)
	{
		using PipelineResult pipelineResult = Load(a);
		string dir = OutDir(a);
		if (pipelineResult.Derived.Sections.Count == 0)
		{
			throw new TerraException(StyleMessages.E704(L("cli.derived.err.nosections")));
		}
		foreach (SectionProduct section in pipelineResult.Derived.Sections)
		{
			SectionResult result = section.Result;
			o.WriteLine(L("cli.derived.section.head", section.Name, L("cli.derived.kind." + section.Kind), result.PathLength) + ((result.Runs.Count == 0) ? L("cli.derived.section.outside") : (L("cli.derived.section.stats", result.MinZ, result.MaxZ, result.TotalAscent, result.TotalDescent, result.Length3D, result.Runs.Count) + (result.HasGaps ? L("cli.derived.section.gaps", result.Gaps.Count) : ""))));
		}
		List<string> list = new List<string>();
		string[] array = new string[3] { "csv", "svg", "dxf" };
		foreach (string text in array)
		{
			if (Has(a, "--" + text))
			{
				list.Add(text);
			}
		}
		if (list.Count == 0)
		{
			list.AddRange(new string[3] { "csv", "dxf", "svg" });
		}
		DxfVersion dxf = ((!(Val(a, "--dxf-version") ?? "r2000").Equals("r12", StringComparison.OrdinalIgnoreCase)) ? DxfVersion.R2000 : DxfVersion.R12);
		foreach (string item in SectionStage.WriteAll(pipelineResult, dir, "section", Num(a, "--vexag", 1.0), list, dxf))
		{
			o.WriteLine(L("cli.derived.wrote", item));
		}
		if (Has(a, "--save"))
		{
			Job job = TerraApi.LoadJob(a[1]);
			job.Derived.Sections = pipelineResult.Job.Derived.Sections.Select((SectionSpec s) => new SectionSpec
			{
				Name = s.Name,
				Kind = s.Kind,
				PointsXY = (double[])s.PointsXY.Clone()
			}).ToList();
			File.WriteAllText(a[1], job.ToJson());
			o.WriteLine(L("cli.derived.section.saved", job.Derived.Sections.Count, a[1]));
		}
		return 0;
	}

	private static int Spot(string[] a, TextWriter o)
	{
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		SpotHeightOptions spot = pipelineResult.Job.Derived.Spot;
		spot.Enabled = true;
		spot.MinPeakProminence = Num(a, "--prominence", spot.MinPeakProminence);
		spot.MinPitProminence = Num(a, "--pit-prominence", Num(a, "--prominence", spot.MinPitProminence));
		spot.MinSeparation = Num(a, "--separation", spot.MinSeparation);
		spot.MaxPerKind = (int)Num(a, "--max", spot.MaxPerKind);
		string text = Val(a, "--user");
		if (text != null)
		{
			spot.UserPointsXY = PathOf(text).SelectMany(((double x, double y) p) => new double[2] { p.x, p.y }).ToArray();
		}
		List<SpotHeight> list = new List<SpotHeight>();
		foreach (ModelPart part in pipelineResult.Parts)
		{
			list.AddRange(SpotHeightFinder.Find(pipelineResult.Source, part.Surface.Window, spot, new TerrainSampler(part.Surface.Vertices, part.Surface.Triangles)).Spots);
		}
		o.WriteLine(L("cli.derived.spot.summary", list.Count((SpotHeight s) => s.Kind == SpotKind.Peak), list.Count((SpotHeight s) => s.Kind == SpotKind.Pit), list.Count((SpotHeight s) => s.Kind == SpotKind.User)));
		foreach (SpotHeight item in list)
		{
			o.WriteLine(L("cli.derived.spot.line", L("cli.derived.spotkind." + item.Kind).PadRight(5), item.X, item.Y, Localization.French ? FrFormat.FromInvariantNumber(item.Text) : item.Text) + (double.IsNaN(item.Prominence) ? "" : L("cli.derived.spot.prominence", item.Prominence)));
		}
		string text2 = OutPath(a, "--csv", outDir, "spot_heights.csv");
		if (text2 != null)
		{
			StringBuilder stringBuilder = new StringBuilder("kind,x,y,z,prominence,text\n");
			foreach (SpotHeight item2 in list)
			{
				stringBuilder.Append(item2.Kind).Append(',').Append(item2.X.ToString("R", Inv))
					.Append(',')
					.Append(item2.Y.ToString("R", Inv))
					.Append(',')
					.Append(item2.Z.ToString("R", Inv))
					.Append(',')
					.Append(double.IsNaN(item2.Prominence) ? "" : item2.Prominence.ToString("R", Inv))
					.Append(',')
					.Append(item2.Text)
					.Append('\n');
			}
			File.WriteAllText(text2, Credit.CsvComment(stringBuilder.ToString(), pipelineResult.Job.Verify.EffectiveAttribution()), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			Seal(pipelineResult, o, text2, "spot-csv", (File.ReadAllLines(text2).Count((string l) => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)) - 1 == list.Count) ? 0.0 : double.PositiveInfinity);
		}
		foreach ((string flag, string name, GeoJsonCoordinates mode, string kind) in new[]
		{
			("--geojson", "spot_heights.geojson", GeoJsonCoordinates.Wgs84, "spot-geojson"),
			("--geojson-native", "spot_heights.native.geojson", GeoJsonCoordinates.Native, "spot-geojson-native"),
		})
		{
			string text3 = OutPath(a, flag, outDir, name);
			if (text3 == null)
			{
				continue;
			}
			string spotCrs = DerivedStage.ModelCrsOf(pipelineResult);
			GeoJsonSpace.Require(spotCrs, mode);
			StringBuilder stringBuilder2 = new StringBuilder("{\"type\":\"FeatureCollection\"" + GeoJsonSpace.Members(spotCrs, mode) + ",\"attribution\":" + JsonSerializer.Serialize(pipelineResult.Job.Verify.EffectiveAttribution()) + ",\"license\":" + JsonSerializer.Serialize(Credit.LicenceOf(pipelineResult.Job.Verify.EffectiveAttribution())) + ",\"features\":[");
			for (int i = 0; i < list.Count; i++)
			{
				SpotHeight spotHeight = list[i];
				if (i > 0)
				{
					stringBuilder2.Append(',');
				}
				StringBuilder stringBuilder3 = stringBuilder2;
				stringBuilder3.Append($"{{\"type\":\"Feature\",\"properties\":{{\"kind\":\"{spotHeight.Kind}\",\"elevation\":{spotHeight.Z.ToString("R", Inv)},\"text\":{JsonSerializer.Serialize(spotHeight.Text)},\"prominence\":{((double.IsNaN(spotHeight.Prominence) ? "null" : spotHeight.Prominence.ToString("R", Inv)))}}},\"geometry\":{{\"type\":\"Point\",\"coordinates\":{GeoJsonSpace.Position(spotCrs, mode, spotHeight.X, spotHeight.Y, spotHeight.Z)}}}}}");
			}
			File.WriteAllText(text3, stringBuilder2.Append("]}").ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(text3));
			Seal(pipelineResult, o, text3, kind, (jsonDocument.RootElement.GetProperty("features").GetArrayLength() == list.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text4 = OutPath(a, "--dxf", outDir, "spot_heights.dxf");
		if (text4 != null)
		{
			ContourExport.SpotsToDrawing(list, 1.5, pipelineResult.Job.Verify.EffectiveAttribution()).WriteDxf(text4);
			Seal(pipelineResult, o, text4, "spot-dxf", 0.0);
		}
		return 0;
	}

	private static int Curvature(string[] a, TextWriter o)
	{
		using PipelineResult pipelineResult = Load(a);
		string path = OutDir(a);
		CurvatureKind kind = ParseKind(Val(a, "--kind") ?? pipelineResult.Job.Derived.Curvature.Kind.ToString());
		CurvatureMethod curvatureMethod = ((Val(a, "--method") ?? "").StartsWith("ev", StringComparison.OrdinalIgnoreCase) ? CurvatureMethod.Evans : ((Val(a, "--method") == null) ? pipelineResult.Job.Derived.Curvature.Method : CurvatureMethod.ZevenbergenThorne));
		string text = Val(a, "--tif") ?? Path.Combine(path, "curvature_" + kind.ToString().ToLowerInvariant() + ".tif");
		int num = 0;
		foreach (ModelPart part in pipelineResult.Parts)
		{
			string path2 = ((pipelineResult.Parts.Count == 1) ? text : Path.Combine(Path.GetDirectoryName(text) ?? ".", Path.GetFileNameWithoutExtension(text) + $"_{++num}.tif"));
			double[] array = GridCurvature.ComputeWindow(pipelineResult.Source, part.Surface.Window, kind, curvatureMethod).values.Where(Compat.IsFinite).ToArray();
			o.WriteLine(L("cli.derived.curvature", part.Name, L("cli.derived.curvkind." + kind.ToString().ToLowerInvariant()), curvatureMethod, array.Min(), array.Max(), array.Average(), array.Length));
			GridCurvature.WriteGeoTiff(path2, pipelineResult.Source, part.Surface.Window, kind, curvatureMethod, pipelineResult.Job.Verify.EffectiveAttribution());
			using GeoTiffSource geoTiffSource = new GeoTiffSource(path2);
			Seal(pipelineResult, o, path2, "curvature-geotiff", (geoTiffSource.Info.Cols == part.Surface.Window.Cols && geoTiffSource.Info.Rows == part.Surface.Window.Rows) ? 0.0 : double.PositiveInfinity);
		}
		return 0;
	}

	public static CurvatureKind ParseKind(string s)
	{
		switch (s.ToLowerInvariant())
		{
		case "profile":
			return CurvatureKind.Profile;
		case "plan":
			return CurvatureKind.Plan;
		case "tangential":
			return CurvatureKind.Tangential;
		case "mean":
			return CurvatureKind.Mean;
		case "gauss":
		case "gaussian":
			return CurvatureKind.Gaussian;
		case "total":
		case "laplacian":
			return CurvatureKind.Total;
		case "max":
		case "maxprincipal":
			return CurvatureKind.MaxPrincipal;
		case "min":
		case "minprincipal":
			return CurvatureKind.MinPrincipal;
		default:
			throw new TerraException(new Msg("E100", Severity.Block, L("cli.derived.err.curvkind", s), "", L("cli.derived.err.curvkind.fix")));
		}
	}

	private static int Grid(string[] a, TextWriter o)
	{
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		GridLineOptions grid = pipelineResult.Job.Derived.Grid;
		grid.Enabled = true;
		grid.Interval = Num(a, "--grid-interval", grid.Interval);
		grid.Crosses |= Has(a, "--crosses");
		if (Has(a, "--km"))
		{
			grid.LabelStyle = GridLabelStyle.Kilometres;
		}
		GridInfo info = pipelineResult.Source.Info;
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		foreach (ModelPart part in pipelineResult.Parts)
		{
			GridWindow window = part.Surface.Window;
			num = Math.Min(num, info.X(window.Col0));
			num3 = Math.Max(num3, info.X(window.Col1 - 1));
			num2 = Math.Min(num2, info.Y(window.Row1 - 1));
			num4 = Math.Max(num4, info.Y(window.Row0));
		}
		GridOverlayResult gridOverlayResult = GridOverlay.Build(num, num2, num3, num4, grid);
		o.WriteLine(L("cli.derived.grid", gridOverlayResult.Interval, gridOverlayResult.Lines.Count((GridLine l) => l.IsEasting), gridOverlayResult.Lines.Count((GridLine l) => !l.IsEasting)));
		Drawing2D drawing2D = GridOverlay.ToDrawing(gridOverlayResult);
		drawing2D.Credit = pipelineResult.Job.Verify.EffectiveAttribution();
		string text = OutPath(a, "--svg", outDir, "grid.svg");
		if (text != null)
		{
			drawing2D.WriteSvg(text);
			Seal(pipelineResult, o, text, "grid-svg", 0.0);
		}
		string text2 = OutPath(a, "--dxf", outDir, "grid.dxf");
		if (text2 != null)
		{
			drawing2D.WriteDxf(text2);
			Seal(pipelineResult, o, text2, "grid-dxf", 0.0);
		}
		return 0;
	}

	private static int Footprint(string[] a, TextWriter o)
	{
		string path = Val(a, "--file") ?? throw new TerraException(StyleMessages.E703(L("cli.derived.err.footfile")));
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		List<FootprintPolygon> list = FootprintReader.Read(path, DerivedStage.ModelCrsOf(pipelineResult));
		List<(FootprintPolygon, FootprintReport)> list2 = new List<(FootprintPolygon, FootprintReport)>();
		foreach (FootprintPolygon item3 in list)
		{
			FootprintReport footprintReport = null;
			foreach (ModelPart part in pipelineResult.Parts)
			{
				FootprintReport footprintReport2 = FootprintAnalyzer.Analyze(item3, part.Surface.Vertices, part.Surface.Triangles);
				if (footprintReport == null || footprintReport2.GroundPoints > footprintReport.GroundPoints)
				{
					footprintReport = footprintReport2;
				}
			}
			if (footprintReport != null)
			{
				list2.Add((item3, footprintReport));
				o.Write(footprintReport.ToText());
			}
		}
		string text = OutPath(a, "--csv", outDir, "footprints.csv");
		if (text != null)
		{
			StringBuilder stringBuilder = new StringBuilder("name,area_m2,ground_points,z_min,z_max,z_mean,slope_deg,aspect_deg,rms_m\n");
			foreach (var item4 in list2)
			{
				FootprintPolygon item = item4.Item1;
				FootprintReport item2 = item4.Item2;
				StringBuilder stringBuilder2 = stringBuilder;
				stringBuilder2.Append($"{item.Name.Replace(',', ' ')},{item2.AreaM2.ToString("R", Inv)},{item2.GroundPoints},{item2.MinZ.ToString("R", Inv)},{item2.MaxZ.ToString("R", Inv)},{item2.MeanZ.ToString("R", Inv)},{item2.MeanSlopeDeg.ToString("R", Inv)},{((item2.Plane?.AspectDeg ?? double.NaN).ToString("R", Inv))},{((item2.Plane?.RmsResidual ?? double.NaN).ToString("R", Inv))}\n");
			}
			File.WriteAllText(text, Credit.CsvComment(stringBuilder.ToString(), pipelineResult.Job.Verify.EffectiveAttribution()), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			Seal(pipelineResult, o, text, "footprint-csv", (File.ReadAllLines(text).Count((string l) => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)) - 1 == list2.Count) ? 0.0 : double.PositiveInfinity);
		}
		return 0;
	}

	private static int RampCheck(string[] a, TextWriter o)
	{
		double zmin = Num(a, "--zmin", 0.0);
		double zmax = Num(a, "--zmax", 100.0);
		string text = Val(a, "--ramp-json");
		RampAccessibilityReport rampAccessibilityReport = RampAccessibility.Check((text != null) ? RampDefinition.FromJson(File.ReadAllText(text)).ToRamp(zmin, zmax) : ColorRamp.Preset(Val(a, "--ramp") ?? "terrain", zmin, zmax), (int)Num(a, "--classes", 10.0));
		o.Write(rampAccessibilityReport.ToText());
		string text2 = Val(a, "--svg");
		if (text2 != null)
		{
			File.WriteAllText(text2, rampAccessibilityReport.ToSvg(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			o.WriteLine(L("cli.derived.wrote", text2));
		}
		string text3 = Val(a, "--json");
		if (text3 != null)
		{
			File.WriteAllText(text3, rampAccessibilityReport.ToJson(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			o.WriteLine(L("cli.derived.wrote", text3));
		}
		if (!rampAccessibilityReport.Passed)
		{
			return 2;
		}
		return 0;
	}

	private static void RequireArgs(string[] a, int count)
	{
		if (a.Length < count || a.Skip(2).Take(count - 2).Any((string x) => x.StartsWith("--", StringComparison.Ordinal)))
		{
			throw new TerraException(StyleMessages.E702(L("cli.derived.err.styleusage")));
		}
	}

	private static int StyleCmd(string[] a, TextWriter o)
	{
		switch ((a.Length > 1) ? a[1] : "list")
		{
		case "list":
			foreach (StylePreset item in StylePresetLibrary.Bundled)
			{
				o.WriteLine(StylePresetLibrary.DisplayName(item, Localization.French) + ": " + StylePresetLibrary.DisplayDescription(item, Localization.French));
			}
			return 0;
		case "export":
			RequireArgs(a, 4);
			(StylePresetLibrary.Find(a[2]) ?? throw new TerraException(StyleMessages.E702(L("cli.derived.err.preset", a[2])))).Save(a[3]);
			o.WriteLine(L("cli.derived.wrote", a[3]));
			return 0;
		case "validate":
		{
			RequireArgs(a, 3);
			StylePreset.ImportResult importResult2 = StylePreset.Load(a[2]);
			o.WriteLine(L("cli.derived.style.valid", importResult2.Preset.Name));
			if (importResult2.Warning != null)
			{
				o.WriteLine(importResult2.Warning);
			}
			return 0;
		}
		case "apply":
		{
			RequireArgs(a, 4);
			StylePreset.ImportResult importResult = StylePreset.Load(a[2]);
			Job job = TerraApi.LoadJob(a[3]);
			importResult.Preset.ApplyTo(job);
			File.WriteAllText(a[3], job.ToJson());
			o.WriteLine(L("cli.derived.style.applied", importResult.Preset.Name, a[3]));
			if (importResult.Warning != null)
			{
				o.WriteLine(importResult.Warning);
			}
			return 0;
		}
		default:
			throw new TerraException(StyleMessages.E702(L("cli.derived.err.styleusage")));
		}
	}
}
