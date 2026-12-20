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
		string name = ((kind == SectionKind.Plane) ? $"Plane {number}" : $"Curve {number}");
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
			throw new TerraException(StyleMessages.E704("'" + text + "': a plane is x0,y0,x1,y1"));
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
			throw new TerraException(StyleMessages.E704("'" + s + "' is not x,y"));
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
			throw new TerraException(new Msg("E100", Severity.Block, "'" + a[0] + "' needs a job file (.terrajob).", "", "terra " + a[0] + " <job.terrajob> [options]"));
		}
		Job job = Job.FromJson(File.ReadAllText(a[1]));
		string text = Val(a, "--aoi");
		if (text != null)
		{
			double[] array = (from x in text.Split(',')
				select double.Parse(x, Inv)).ToArray();
			if (array.Length != 4)
			{
				throw new TerraException(Messages.E130("--aoi needs xmin,ymin,xmax,ymax"));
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
		o.WriteLine("wrote " + path + (exportResult.Passed ? "" : "  (READ-BACK DID NOT MATCH)"));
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
		o2.WriteLine($"{contours.Count} contour lines, {pipelineResult.Derived.ContourSets.Sum((ContourSet s) => s.TotalLength):F1} m long, interval {pipelineResult.Job.Style.ContourInterval:G6} m, index every {pipelineResult.Job.Style.IndexInterval}, smoothing {pipelineResult.Job.Derived.Contours.Smoothing}");
		if (pipelineResult.Derived.ContoursSmoothed)
		{
			o2.WriteLine(Messages.W308());
		}
		DxfVersion version = ((!(Val(a, "--dxf-version") ?? "r2000").Equals("r12", StringComparison.OrdinalIgnoreCase)) ? DxfVersion.R2000 : DxfVersion.R12);
		string attribution = pipelineResult.Job.Verify.Attribution;
		string text = OutPath(a, "--shp", outDir, "contours.shp");
		if (text != null)
		{
			List<string> list = ContourExport.WriteShapefile(text, contours, DerivedStage.ModelCrsOf(pipelineResult), attribution, delegate(string m)
			{
				o2.WriteLine("note: " + m);
			});
			foreach (string item in list.Skip(1))
			{
				o2.WriteLine("wrote " + item);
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
			o2.WriteLine($"{pipelineResult.Derived.Labels.Count} labels placed");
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
			throw new TerraException(StyleMessages.E704("give --from x,y --to x,y or --path \"x,y;x,y;...\""));
		}
		obj = PathOf(text);
		goto IL_0062;
		IL_0062:
		List<(double, double)> list = (List<(double, double)>)obj;
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		double verticalExaggeration = Num(a, "--vexag", 1.0);
		ModelPart modelPart = pipelineResult.Parts.FirstOrDefault((ModelPart p) => p.Surface.Vertices.Length != 0) ?? throw new TerraException(Messages.E130("no terrain"));
		foreach (ModelPart part in pipelineResult.Parts)
		{
			if (new TerrainSampler(part.Surface.Vertices, part.Surface.Triangles).TrySample(list[0].Item1, list[0].Item2, out var _))
			{
				modelPart = part;
				break;
			}
		}
		SectionResult sectionResult = SectionBuilder.Cut(modelPart.Surface.Vertices, modelPart.Surface.Triangles, list);
		o.WriteLine($"profile length {sectionResult.PathLength:F3} m, z {sectionResult.MinZ:F3} to {sectionResult.MaxZ:F3} m, ascent {sectionResult.TotalAscent:F3} m, descent {sectionResult.TotalDescent:F3} m, surface length {sectionResult.Length3D:F3} m, {sectionResult.Runs.Count} run(s)" + (sectionResult.HasGaps ? $", {sectionResult.Gaps.Count} gap(s) (outside the data)" : ""));
		DxfVersion version = ((!(Val(a, "--dxf-version") ?? "r2000").Equals("r12", StringComparison.OrdinalIgnoreCase)) ? DxfVersion.R2000 : DxfVersion.R12);
		string attribution = pipelineResult.Job.Verify.Attribution;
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
			throw new TerraException(StyleMessages.E704("the job has no sections: give --plane or --curve, or add them to Derived.Sections"));
		}
		foreach (SectionProduct section in pipelineResult.Derived.Sections)
		{
			SectionResult result = section.Result;
			o.WriteLine($"{section.Name} ({section.Kind}): length {result.PathLength.ToString("F3", Inv)} m" + ((result.Runs.Count == 0) ? ", outside the terrain" : ($", z {result.MinZ.ToString("F3", Inv)} to {result.MaxZ.ToString("F3", Inv)} m, ascent {result.TotalAscent.ToString("F3", Inv)} m, descent {result.TotalDescent.ToString("F3", Inv)} m, surface length {result.Length3D.ToString("F3", Inv)} m, {result.Runs.Count} run(s)" + (result.HasGaps ? $", {result.Gaps.Count} gap(s)" : ""))));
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
			o.WriteLine("wrote " + item);
		}
		if (Has(a, "--save"))
		{
			Job job = Job.FromJson(File.ReadAllText(a[1]));
			job.Derived.Sections = pipelineResult.Job.Derived.Sections.Select((SectionSpec s) => new SectionSpec
			{
				Name = s.Name,
				Kind = s.Kind,
				PointsXY = (double[])s.PointsXY.Clone()
			}).ToList();
			File.WriteAllText(a[1], job.ToJson());
			o.WriteLine($"{job.Derived.Sections.Count} section(s) saved in {a[1]}");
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
		o.WriteLine($"{list.Count((SpotHeight s) => s.Kind == SpotKind.Peak)} peaks, {list.Count((SpotHeight s) => s.Kind == SpotKind.Pit)} pits, {list.Count((SpotHeight s) => s.Kind == SpotKind.User)} user points");
		foreach (SpotHeight item in list)
		{
			o.WriteLine($"{item.Kind,-5} {item.X.ToString("F2", Inv)} {item.Y.ToString("F2", Inv)} z {item.Text}" + (double.IsNaN(item.Prominence) ? "" : (" prominence " + item.Prominence.ToString("F2", Inv))));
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
			File.WriteAllText(text2, Credit.CsvComment(stringBuilder.ToString(), pipelineResult.Job.Verify.Attribution), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			Seal(pipelineResult, o, text2, "spot-csv", (File.ReadAllLines(text2).Count((string l) => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)) - 1 == list.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text3 = OutPath(a, "--geojson", outDir, "spot_heights.geojson");
		if (text3 != null)
		{
			StringBuilder stringBuilder2 = new StringBuilder("{\"type\":\"FeatureCollection\",\"attribution\":" + JsonSerializer.Serialize(pipelineResult.Job.Verify.Attribution) + ",\"license\":" + JsonSerializer.Serialize("Licence Ouverte / Etalab 2.0") + ",\"crs\":{\"type\":\"name\",\"properties\":{\"name\":\"urn:ogc:def:crs:EPSG::2154\"}},\"features\":[");
			for (int i = 0; i < list.Count; i++)
			{
				SpotHeight spotHeight = list[i];
				if (i > 0)
				{
					stringBuilder2.Append(',');
				}
				StringBuilder stringBuilder3 = stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(127, 7, stringBuilder3);
				handler.AppendLiteral("{\"type\":\"Feature\",\"properties\":{\"kind\":\"");
				handler.AppendFormatted(spotHeight.Kind);
				handler.AppendLiteral("\",\"elevation\":");
				handler.AppendFormatted(spotHeight.Z.ToString("R", Inv));
				handler.AppendLiteral(",\"text\":\"");
				handler.AppendFormatted(spotHeight.Text);
				handler.AppendLiteral("\",\"prominence\":");
				handler.AppendFormatted(double.IsNaN(spotHeight.Prominence) ? "null" : spotHeight.Prominence.ToString("R", Inv));
				handler.AppendLiteral("},\"geometry\":{\"type\":\"Point\",\"coordinates\":[");
				handler.AppendFormatted(spotHeight.X.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted(spotHeight.Y.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted(spotHeight.Z.ToString("R", Inv));
				handler.AppendLiteral("]}}");
				stringBuilder3.Append(ref handler);
			}
			File.WriteAllText(text3, stringBuilder2.Append("]}").ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(text3));
			Seal(pipelineResult, o, text3, "spot-geojson", (jsonDocument.RootElement.GetProperty("features").GetArrayLength() == list.Count) ? 0.0 : double.PositiveInfinity);
		}
		string text4 = OutPath(a, "--dxf", outDir, "spot_heights.dxf");
		if (text4 != null)
		{
			ContourExport.SpotsToDrawing(list, 1.5, pipelineResult.Job.Verify.Attribution).WriteDxf(text4);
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
			o.WriteLine($"{part.Name}: {kind.ToString().ToLowerInvariant()} curvature ({curvatureMethod}) 1/m: min {array.Min():G5} max {array.Max():G5} mean {array.Average():G5} over {array.Length:N0} nodes");
			GridCurvature.WriteGeoTiff(path2, pipelineResult.Source, part.Surface.Window, kind, curvatureMethod, pipelineResult.Job.Verify.Attribution);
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
			throw new TerraException(new Msg("E100", Severity.Block, "Unknown curvature kind '" + s + "'.", "", "Use profile, plan, tangential, mean, gaussian, total, max or min."));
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
		o.WriteLine($"grid interval {gridOverlayResult.Interval:G6} m, {gridOverlayResult.Lines.Count((GridLine l) => l.IsEasting)} easting lines, {gridOverlayResult.Lines.Count((GridLine l) => !l.IsEasting)} northing lines");
		Drawing2D drawing2D = GridOverlay.ToDrawing(gridOverlayResult);
		drawing2D.Credit = pipelineResult.Job.Verify.Attribution;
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
		string path = Val(a, "--file") ?? throw new TerraException(StyleMessages.E703("give --file <footprints.geojson|.shp>"));
		using PipelineResult pipelineResult = Load(a);
		string outDir = OutDir(a);
		List<FootprintPolygon> list = FootprintReader.Read(path, (pipelineResult.Source.Info.Horizontal.Length > 0) ? pipelineResult.Source.Info.Horizontal : "EPSG:2154");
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
				StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(9, 9, stringBuilder2);
				handler.AppendFormatted(item.Name.Replace(',', ' '));
				handler.AppendLiteral(",");
				handler.AppendFormatted(item2.AreaM2.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted(item2.GroundPoints);
				handler.AppendLiteral(",");
				handler.AppendFormatted(item2.MinZ.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted(item2.MaxZ.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted(item2.MeanZ.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted(item2.MeanSlopeDeg.ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted((item2.Plane?.AspectDeg ?? double.NaN).ToString("R", Inv));
				handler.AppendLiteral(",");
				handler.AppendFormatted((item2.Plane?.RmsResidual ?? double.NaN).ToString("R", Inv));
				handler.AppendLiteral("\n");
				stringBuilder2.Append(ref handler);
			}
			File.WriteAllText(text, Credit.CsvComment(stringBuilder.ToString(), pipelineResult.Job.Verify.Attribution), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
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
			o.WriteLine("wrote " + text2);
		}
		string text3 = Val(a, "--json");
		if (text3 != null)
		{
			File.WriteAllText(text3, rampAccessibilityReport.ToJson(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			o.WriteLine("wrote " + text3);
		}
		if (!rampAccessibilityReport.Passed)
		{
			return 2;
		}
		return 0;
	}

	private static int StyleCmd(string[] a, TextWriter o)
	{
		switch ((a.Length > 1) ? a[1] : "list")
		{
		case "list":
			foreach (StylePreset item in StylePresetLibrary.Bundled)
			{
				o.WriteLine(item.Name + ": " + item.Description);
			}
			return 0;
		case "export":
			(StylePresetLibrary.Find(a[2]) ?? throw new TerraException(StyleMessages.E702("no bundled preset '" + a[2] + "'"))).Save(a[3]);
			o.WriteLine("wrote " + a[3]);
			return 0;
		case "validate":
		{
			StylePreset.ImportResult importResult2 = StylePreset.Load(a[2]);
			o.WriteLine("valid: " + importResult2.Preset.Name);
			if (importResult2.Warning != null)
			{
				o.WriteLine(importResult2.Warning);
			}
			return 0;
		}
		case "apply":
		{
			StylePreset.ImportResult importResult = StylePreset.Load(a[2]);
			Job job = Job.FromJson(File.ReadAllText(a[3]));
			importResult.Preset.ApplyTo(job);
			File.WriteAllText(a[3], job.ToJson());
			o.WriteLine("applied '" + importResult.Preset.Name + "' to " + a[3]);
			if (importResult.Warning != null)
			{
				o.WriteLine(importResult.Warning);
			}
			return 0;
		}
		default:
			throw new TerraException(StyleMessages.E702("use: style list | export <name> <file> | validate <file> | apply <file> <job>"));
		}
	}
}
