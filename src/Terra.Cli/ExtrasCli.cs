using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json;
using Terra.Core;
using Terra.IO;
using Terra.Pipeline;
using Terra.Surface;
using Terra.Verify;

internal static class ExtrasCli
{
	private static string Opt(string[] a, string name, string dflt)
	{
		int num = Array.IndexOf(a, name);
		if (num < 0 || num + 1 >= a.Length)
		{
			return dflt;
		}
		return a[num + 1];
	}

	private static bool Has(string[] a, string name)
	{
		return Array.IndexOf(a, name) >= 0;
	}

	private static double D(string s)
	{
		return double.Parse(s, CultureInfo.InvariantCulture);
	}

	public static int KnownAnswer(string[] a)
	{
		int num = int.Parse(Opt(a, "--nodes", "101"), CultureInfo.InvariantCulture);
		double num2 = D(Opt(a, "--step", "0.5"));
		List<KnownAnswers.Row> list = KnownAnswers.RunAll(num, num, num2);
		Console.WriteLine($"Known-answer check: {num} x {num} nodes, step {num2} m. Bounds are upper limits for the triangulated grid plus float32 rounding.");
		Console.WriteLine($"{"surface",-11}{"diagonal",-10}{"exact volume",16}{"mesh volume",16}{"error",11}{"bound",11}{"area error",12}{"bound",11}  result");
		foreach (KnownAnswers.Row item in list)
		{
			Console.WriteLine(System.FormattableString.Invariant($"{item.Surface,-11}{item.Diagonal,-10}{item.ExactVolume,16:F4}{item.MeshVolume,16:F4}{item.VolumeError,11:E2}{item.VolumeTolerance,11:E2}{item.AreaError,12:E2}{item.AreaTolerance,11:E2}  {(item.Pass ? "PASS" : "FAIL")}"));
		}
		bool num3 = list.All((KnownAnswers.Row r) => r.Pass);
		Console.WriteLine(num3 ? "KNOWN-ANSWER CHECK PASSED" : "KNOWN-ANSWER CHECK FAILED");
		return (!num3) ? 1 : 0;
	}

	public static int Printer(string[] a)
	{
		if (Has(a, "--list"))
		{
			foreach (MachineProfile preset in MachineProfile.Presets)
			{
				Console.WriteLine(System.FormattableString.Invariant($"{preset.Name,-38} {preset.Kind,-13} {preset.BuildX:F0} x {preset.BuildY:F0} x {preset.BuildZ:F0} mm  wall {preset.MinWall} feature {preset.MinFeature} overhang {preset.MaxOverhangDeg:F0} deg layer {preset.LayerHeight} mm  {preset.Notes}"));
			}
			return 0;
		}
		Job job = TerraApi.LoadJob(a[1]);
		job.Extras.Printer.Profile = Opt(a, "--profile", (job.Extras.Printer.Profile.Length > 0) ? job.Extras.Printer.Profile : "Prusa MK4");
		job.Extras.Printer.UnitsToMm = D(Opt(a, "--units-to-mm", job.Extras.Printer.UnitsToMm.ToString(CultureInfo.InvariantCulture)));
		if (Has(a, "--profile-json"))
		{
			job.Extras.Printer.Profile = "custom";
			job.Extras.Printer.CustomProfileJson = File.ReadAllText(Opt(a, "--profile-json", ""));
		}
		job.Verify.AfterBuild = true;
		using PipelineResult pipelineResult = PipelineRunner.Run(job);
		foreach (KeyValuePair<string, ReadinessReport> item in pipelineResult.Extras.Printer)
		{
			Console.WriteLine(item.Value.ToText());
		}
		string text = Opt(a, "--out", "");
		if (text.Length > 0)
		{
			Directory.CreateDirectory(text);
			foreach (KeyValuePair<string, ReadinessReport> item2 in pipelineResult.Extras.Printer)
			{
				File.WriteAllText(Path.Combine(text, item2.Key + ".machine.html"), WithCredit(item2.Value.ToHtml(), job.Verify.EffectiveAttribution()));
			}
		}
		return (!pipelineResult.Extras.Printer.Values.All((ReadinessReport r) => r.Ready)) ? 5 : 0;
	}

	public static int CutFillCmd(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		CutFillOptions cutFill = job.Extras.CutFill;
		if (Has(a, "--plane"))
		{
			cutFill.Design = CutFillDesign.Plane;
			cutFill.A = D(Opt(a, "--plane", "0"));
		}
		else if (Has(a, "--tilt"))
		{
			double[] array = Opt(a, "--tilt", "").Split(',').Select(D).ToArray();
			cutFill.Design = CutFillDesign.TiltedPlane;
			cutFill.A = array[0];
			cutFill.B = array[1];
			cutFill.C = array[2];
			cutFill.X0 = array[3];
			cutFill.Y0 = array[4];
		}
		else if (Has(a, "--design"))
		{
			cutFill.Design = CutFillDesign.Surface;
			cutFill.DesignFile = Opt(a, "--design", "");
		}
		if (cutFill.Design == CutFillDesign.None)
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + Localization.T("cli.err.cutfill"));
			return 2;
		}
		job.Verify.AfterBuild = false;
		job.Solid.Enabled = false;
		using PipelineResult pipelineResult = PipelineRunner.Run(job);
		foreach (KeyValuePair<string, CutFillResult> item in pipelineResult.Extras.CutFill)
		{
			Console.WriteLine($"{item.Key}: {item.Value}");
		}
		Console.WriteLine("TOTAL " + pipelineResult.Extras.CutFillTotal);
		string text = Opt(a, "--map", "");
		if (text.Length > 0)
		{
			StringBuilder stringBuilder = new StringBuilder("part,col,row,cut_m3,fill_m3\n");
			foreach (KeyValuePair<string, CutFillResult> item2 in pipelineResult.Extras.CutFill)
			{
				CutFillResult value = item2.Value;
				int num = value.Window.Cols - 1;
				for (int i = 0; i < value.CutMap.Length; i++)
				{
					if (value.CutMap[i] != 0.0 || value.FillMap[i] != 0.0)
					{
						stringBuilder.Append(item2.Key).Append(',').Append(value.Window.Col0 + i % num)
							.Append(',')
							.Append(value.Window.Row0 + i / num)
							.Append(',')
							.Append(value.CutMap[i].ToString("R", CultureInfo.InvariantCulture))
							.Append(',')
							.Append(value.FillMap[i].ToString("R", CultureInfo.InvariantCulture))
							.Append('\n');
					}
				}
			}
			File.WriteAllText(text, stringBuilder.ToString());
			Console.WriteLine("per-cell map: " + text);
		}
		return 0;
	}

	public static int Snapshot(string[] a)
	{
		if (Has(a, "--check"))
		{
			byte[] data = File.ReadAllBytes(Opt(a, "--check", ""));
			SnapshotSource snapshotSource = SourceSnapshot.Decode(data);
			SnapshotInfo snapshotInfo = SourceSnapshot.Describe(data);
			Console.WriteLine(System.FormattableString.Invariant($"snapshot OK: {snapshotInfo.Cols} x {snapshotInfo.Rows} nodes, {snapshotInfo.RawBytes:N0} bytes raw, {snapshotInfo.CompressedBytes:N0} packed ({snapshotInfo.Ratio:P1}), base64 {snapshotInfo.Base64Length:N0} characters in {snapshotInfo.Chunks} user-text entries, sha256 {snapshotInfo.Sha256}"));
			Console.WriteLine(System.FormattableString.Invariant($"grid origin {snapshotSource.Info.X0:F2}, {snapshotSource.Info.Y0:F2}; step {snapshotSource.Info.Dx}; {snapshotSource.OriginalSourceHashes.Count} original source hash(es)"));
			return 0;
		}
		Job job = TerraApi.LoadJob(a[1]);
		job.Extras.Snapshot.Enabled = true;
		job.Solid.Enabled = false;
		job.Verify.AfterBuild = false;
		using PipelineResult pipelineResult = PipelineRunner.Run(job);
		SnapshotResult snapshot = pipelineResult.Extras.Snapshot;
		string text = Opt(a, "--out", "snapshot.tsnp");
		File.WriteAllBytes(text, snapshot.Data);
		Console.WriteLine(System.FormattableString.Invariant($"{text}: {snapshot.Info.Cols} x {snapshot.Info.Rows} nodes, {snapshot.Info.RawBytes:N0} -> {snapshot.Info.CompressedBytes:N0} bytes ({snapshot.Info.Ratio:P1}), {snapshot.Info.Chunks} user-text entries; decodes bit-identical to the source heights"));
		return 0;
	}

	public static int Stack(string[] a)
	{
		Job job = TerraApi.LoadJob(a[1]);
		job.Solid.Base = BaseType.Stepped;
		job.Solid.Enabled = true;
		job.Verify.AfterBuild = true;
		using PipelineResult pipelineResult = PipelineRunner.Run(job);
		string text = Opt(a, "--out", "stack");
		Directory.CreateDirectory(text);
		double unitsToMm = D(Opt(a, "--units-to-mm", "1000"));
		foreach (KeyValuePair<string, StackResult> stack in pipelineResult.Extras.Stacks)
		{
			Console.WriteLine(System.FormattableString.Invariant($"{stack.Key}: {stack.Value.Layers.Count} sheets of {stack.Value.Sheet:G4} model units"));
			foreach (StackLayer layer in stack.Value.Layers)
			{
				File.WriteAllText(Path.Combine(text, System.FormattableString.Invariant($"{stack.Key}_sheet{layer.Index:D3}.svg")), Credit.SvgDesc(StackBuilder.ToSvg(layer, unitsToMm), job.Verify.EffectiveAttribution()));
				Console.WriteLine(System.FormattableString.Invariant($"   sheet {layer.Index,3}: z {layer.Z0:F3}..{layer.Z1:F3}, {layer.CellCount} cells, area {layer.Area:F3}, {layer.Outlines.Count((Outline2D o) => !o.IsHole)} outer outline(s), {layer.Outlines.Count((Outline2D o) => o.IsHole)} hole(s)"));
			}
		}
		return (!pipelineResult.Verified) ? 4 : 0;
	}

	public static void ApplyOverrides(Job job, string[] a)
	{
		if (Has(a, "--base"))
		{
			job.Solid.Base = Compat.EnumParse<BaseType>(Opt(a, "--base", "flat"), ignoreCase: true);
		}
		if (Has(a, "--plinth"))
		{
			double[] array = Opt(a, "--plinth", "2,1").Split(',').Select(D).ToArray();
			job.Solid.Base = BaseType.Plinth;
			job.Solid.PlinthWidth = array[0];
			job.Solid.PlinthHeight = array[1];
		}
		if (Has(a, "--sheet"))
		{
			double[] array2 = Opt(a, "--sheet", "1,1").Split(',').Select(D).ToArray();
			job.Solid.Base = BaseType.Stepped;
			job.Solid.Extras.LayerThickness = array2[0];
			job.Solid.Extras.StepMinThickness = ((array2.Length > 1) ? array2[1] : array2[0]);
		}
		if (Has(a, "--clean-walls"))
		{
			job.Solid.CleanWalls = true;
		}
		if (Has(a, "--no-clean-walls"))
		{
			job.Solid.CleanWalls = false;
		}
		if (Has(a, "--split"))
		{
			string[] array3 = Opt(a, "--split", "1x1").Split('x');
			job.Solid.SplitCols = int.Parse(array3[0], CultureInfo.InvariantCulture);
			job.Solid.SplitRows = int.Parse(array3[1], CultureInfo.InvariantCulture);
		}
		if (Has(a, "--keys"))
		{
			job.Solid.Extras.Keys.Mode = TileKeyMode.PinsAndSlots;
			job.Solid.Extras.Keys.CountPerEdge = int.Parse(Opt(a, "--keys", "1"), CultureInfo.InvariantCulture);
		}
		if (Has(a, "--label"))
		{
			job.Solid.Extras.Labels.Enabled = true;
			job.Solid.Extras.Labels.SiteName = Opt(a, "--label", "");
		}
		if (Has(a, "--engrave"))
		{
			job.Solid.Extras.Labels.Enabled = true;
			job.Solid.Extras.Labels.Engrave = true;
		}
		if (Has(a, "--printer"))
		{
			job.Extras.Printer.Profile = Opt(a, "--printer", "");
		}
		if (Has(a, "--snapshot"))
		{
			job.Extras.Snapshot.Enabled = true;
		}
		if (Has(a, "--quad"))
		{
			job.Extras.QuadMesh.Enabled = true;
		}
		if (Has(a, "--control"))
		{
			job.Extras.ControlSurface.Enabled = true;
			job.Extras.ControlSurface.Tolerance = D(Opt(a, "--control", "0.05"));
		}
		if (Has(a, "--cutfill-plane"))
		{
			job.Extras.CutFill.Design = CutFillDesign.Plane;
			job.Extras.CutFill.A = D(Opt(a, "--cutfill-plane", "0"));
		}
		if (Has(a, "--context"))
		{
			job.Extras.Context.Enabled = true;
			job.Extras.Context.Sources = Opt(a, "--context", "").Split(',', StringSplitOptions.RemoveEmptyEntries).ToList();
		}
	}

	private static string WithCredit(string html, string attribution)
	{
		string text = "<p>" + WebUtility.HtmlEncode(Credit.Line(attribution)) + "</p>";
		int num = html.LastIndexOf("</body>", StringComparison.Ordinal);
		if (num >= 0)
		{
			return html.Substring(0, num) + text + html.Substring(num);
		}
		return html + text;
	}

	public static void Report(PipelineResult res, string outDir)
	{
		ExtrasResult extras = res.Extras;
		if (extras.TerrainOnly != null)
		{
			Console.WriteLine(Bi.T("terrain-only: ", "terrain seul : ") + (extras.TerrainOnly.Holds ? Bi.T("holds", "respecté") : Bi.T("DOES NOT HOLD", "NON RESPECTÉ")) + " - " + extras.TerrainOnly.Detail);
		}
		foreach (KeyValuePair<string, ReadinessReport> item in extras.Printer)
		{
			Console.WriteLine(item.Value.ToText());
			File.WriteAllText(Path.Combine(outDir, item.Key + ".machine.html"), WithCredit(item.Value.ToHtml(), res.Job.Verify.EffectiveAttribution()));
		}
		foreach (KeyValuePair<string, StackResult> stack in extras.Stacks)
		{
			foreach (StackLayer layer in stack.Value.Layers)
			{
				File.WriteAllText(Path.Combine(outDir, System.FormattableString.Invariant($"{stack.Key}_sheet{layer.Index:D3}.svg")), Credit.SvgDesc(StackBuilder.ToSvg(layer), res.Job.Verify.EffectiveAttribution()));
			}
		}
		foreach (KeyValuePair<string, LabelSet> label in extras.Labels)
		{
			Console.WriteLine($"labels {label.Key}: {string.Join(" | ", label.Value.Lines)}{(extras.Engraved.TryGetValue(label.Key, out EngraveSummary value) ? $" (engraved: {value.PocketPixels:N0} pixels, {value.RemovedVolume:G4} model units3 removed)" : "")}");
			StringBuilder stringBuilder = new StringBuilder("<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 1 1\">\n");
			List<IReadOnlyList<(double, double, double)>> list = label.Value.AllPolylines.ToList();
			if (list.Count > 0)
			{
				double num = list.Min((IReadOnlyList<(double x, double y, double z)> p) => p.Min(((double x, double y, double z) q) => q.x));
				double num2 = list.Max((IReadOnlyList<(double x, double y, double z)> p) => p.Max(((double x, double y, double z) q) => q.x));
				double num3 = list.Min((IReadOnlyList<(double x, double y, double z)> p) => p.Min(((double x, double y, double z) q) => q.y));
				double num4 = list.Max((IReadOnlyList<(double x, double y, double z)> p) => p.Max(((double x, double y, double z) q) => q.y));
				StringBuilder stringBuilder2 = stringBuilder.Clear();
				stringBuilder2.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{num.ToString("R", CultureInfo.InvariantCulture)} {(-num4).ToString("R", CultureInfo.InvariantCulture)} {(num2 - num).ToString("R", CultureInfo.InvariantCulture)} {(num4 - num3).ToString("R", CultureInfo.InvariantCulture)}\">\n");
				foreach (IReadOnlyList<(double, double, double)> item2 in list)
				{
					stringBuilder.Append("<polyline fill=\"none\" stroke=\"black\" stroke-width=\"" + label.Value.StrokeWidth.ToString("R", CultureInfo.InvariantCulture) + "\" points=\"" + string.Join(" ", item2.Select<(double, double, double), string>(((double x, double y, double z) q) => q.x.ToString("R", CultureInfo.InvariantCulture) + "," + (-q.y).ToString("R", CultureInfo.InvariantCulture))) + "\"/>\n");
				}
			}
			File.WriteAllText(Path.Combine(outDir, label.Key + ".labels.svg"), Credit.SvgDesc(stringBuilder.Append("</svg>\n").ToString(), res.Job.Verify.EffectiveAttribution()));
		}
		if (extras.CutFillTotal != null)
		{
			Console.WriteLine("cut and fill: " + extras.CutFillTotal);
		}
		foreach (ContextModelPart item3 in extras.Context)
		{
			MeshFormats.WriteObj(Path.Combine(outDir, item3.Name + ".obj"), new MeshData(item3.Vertices, item3.Triangles), item3.Label + "\n" + Credit.Line(res.Job.Verify.EffectiveAttribution()));
		}
		if (extras.Context.Count > 0)
		{
			Console.WriteLine($"context layer: {extras.Context.Count} separate solid(s) written as Context_N.obj ({"CONTEXT (MNS-derived: buildings and vegetation, not terrain)"})");
		}
		foreach (KeyValuePair<string, ControlSurface> controlSurface in extras.ControlSurfaces)
		{
			Console.WriteLine(controlSurface.Value.Description);
			ControlSurface cs = controlSurface.Value;
			File.WriteAllText(Path.Combine(outDir, controlSurface.Key + ".controlsurface.json"), JsonSerializer.Serialize(new
			{
				label = "APPROXIMATING",
				attribution = res.Job.Verify.EffectiveAttribution(),
				license = Credit.LicenceOf(res.Job.Verify.EffectiveAttribution()),
				degreeU = cs.DegreeU,
				degreeV = cs.DegreeV,
				countU = cs.CountU,
				countV = cs.CountV,
				knotsU = cs.KnotsU,
				knotsV = cs.KnotsV,
				maxDeviation = cs.MaxDeviation,
				rmsDeviation = cs.RmsDeviation,
				tolerance = cs.Tolerance,
				controlPoints = (from i in Enumerable.Range(0, cs.CountU)
					select (from j in Enumerable.Range(0, cs.CountV)
						select new double[3]
						{
							cs.ControlPoints[i, j, 0],
							cs.ControlPoints[i, j, 1],
							cs.ControlPoints[i, j, 2]
						}).ToArray()).ToArray()
			}, new JsonSerializerOptions
			{
				WriteIndented = true
			}));
		}
		if (extras.Snapshot != null)
		{
			File.WriteAllBytes(Path.Combine(outDir, "source.tsnp"), extras.Snapshot.Data);
			Console.WriteLine(System.FormattableString.Invariant($"snapshot: {extras.Snapshot.Info.RawBytes:N0} -> {extras.Snapshot.Info.CompressedBytes:N0} bytes ({extras.Snapshot.Info.Ratio:P1}), {extras.Snapshot.Info.Chunks} user-text entries"));
		}
	}
}
