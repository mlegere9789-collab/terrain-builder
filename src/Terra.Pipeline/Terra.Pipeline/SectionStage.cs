using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO;
using Terra.Style;

namespace Terra.Pipeline;

public static class SectionStage
{
	public static void Run(PipelineResult res)
	{
		List<SectionSpec> sections = res.Job.Derived.Sections;
		if (sections.Count == 0 || res.Parts.Count == 0)
		{
			return;
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (SectionSpec item3 in sections)
		{
			List<string> list = item3.Problems();
			if (list.Count > 0)
			{
				throw new TerraException(StyleMessages.E704(item3.Name + ": " + string.Join("; ", list)));
			}
			if (!hashSet.Add(item3.Name))
			{
				throw new TerraException(StyleMessages.E704("two sections are called '" + item3.Name + "'"));
			}
		}
		(double[] Vertices, int[] Triangles) tuple = Combined(res);
		double[] item = tuple.Vertices;
		int[] item2 = tuple.Triangles;
		TerrainSampler sampler = new TerrainSampler(item, item2);
		foreach (SectionSpec item4 in sections)
		{
			List<(double, double)> list2 = new List<(double, double)>();
			for (int i = 0; i < item4.PointsXY.Length; i += 2)
			{
				list2.Add((item4.PointsXY[i], item4.PointsXY[i + 1]));
			}
			SectionResult sectionResult = SectionBuilder.Cut(item, item2, list2, sampler);
			res.Derived.Sections.Add(new SectionProduct(item4.Name, item4.Kind, sectionResult));
			res.Log.Add("section", $"{item4.Name} ({item4.Kind}): length {sectionResult.PathLength.ToString("F3", CultureInfo.InvariantCulture)} m, {sectionResult.Runs.Count} run(s)" + ((sectionResult.Runs.Count > 0) ? $", z {sectionResult.MinZ.ToString("F3", CultureInfo.InvariantCulture)} to {sectionResult.MaxZ.ToString("F3", CultureInfo.InvariantCulture)} m, ascent {sectionResult.TotalAscent.ToString("F3", CultureInfo.InvariantCulture)} m, descent {sectionResult.TotalDescent.ToString("F3", CultureInfo.InvariantCulture)} m" : ""));
			if (sectionResult.Runs.Count == 0)
			{
				res.Messages.Add(SectionMessages.W392(item4.Name));
			}
			else if (sectionResult.HasGaps)
			{
				res.Messages.Add(SectionMessages.W393(item4.Name, sectionResult.Gaps.Count));
			}
		}
	}

	public static (double[] Vertices, int[] Triangles) Combined(PipelineResult res)
	{
		if (res.Parts.Count == 1)
		{
			return (Vertices: res.Parts[0].Surface.Vertices, Triangles: res.Parts[0].Surface.Triangles);
		}
		List<double> list = new List<double>();
		List<int> list2 = new List<int>();
		foreach (ModelPart part in res.Parts)
		{
			int num = list.Count / 3;
			list.AddRange(part.Surface.Vertices);
			int[] triangles = part.Surface.Triangles;
			foreach (int num2 in triangles)
			{
				list2.Add(num2 + num);
			}
		}
		return (Vertices: list.ToArray(), Triangles: list2.ToArray());
	}

	public static string FileSafe(string name)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string text = name.Trim();
		foreach (char c in text)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			bool flag = char.IsLetterOrDigit(c);
			if (!flag)
			{
				bool flag2 = ((c == '-' || c == '_') ? true : false);
				flag = flag2;
			}
			stringBuilder2.Append(flag ? c : '_');
		}
		if (stringBuilder.Length != 0)
		{
			return stringBuilder.ToString();
		}
		return "section";
	}

	public static List<string> WriteAll(PipelineResult res, string dir, string prefix, double verticalExaggeration = 1.0, IEnumerable<string>? formats = null, DxfVersion dxf = DxfVersion.R2000)
	{
		Directory.CreateDirectory(dir);
		HashSet<string> hashSet = new HashSet<string>((formats ?? new string[3] { "csv", "dxf", "svg" }).Select((string f) => f.ToLowerInvariant()));
		List<string> list = new List<string>();
		string attribution = res.Job.Verify.EffectiveAttribution();
		foreach (SectionProduct section in res.Derived.Sections)
		{
			string text = Path.Combine(dir, prefix + "_" + FileSafe(section.Name));
			Drawing2D drawing2D = SectionExport.ToDrawing(section.Result, verticalExaggeration, section.Name, attribution);
			if (hashSet.Contains("csv"))
			{
				string text2 = text + ".csv";
				File.WriteAllText(text2, SectionExport.ToCsv(section.Result, attribution), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				int num = File.ReadAllLines(text2).Count((string l) => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)) - 1;
				DerivedOutput.Seal(res, text2, "section-csv", (num == section.Result.Profile.Count()) ? 0.0 : double.PositiveInfinity);
				list.Add(text2);
			}
			if (hashSet.Contains("dxf"))
			{
				string text3 = text + ".dxf";
				drawing2D.WriteDxf(text3, dxf);
				DerivedOutput.Seal(res, text3, "section-dxf", (DerivedOutput.CountDxfPolylines(text3, "PROFILE") == section.Result.Runs.Count) ? 0.0 : double.PositiveInfinity);
				list.Add(text3);
			}
			if (hashSet.Contains("svg"))
			{
				string text4 = text + ".svg";
				drawing2D.WriteSvg(text4);
				DerivedOutput.Seal(res, text4, "section-svg", (DerivedOutput.CountSvgPolylines(text4, "PROFILE") == section.Result.Runs.Count) ? 0.0 : double.PositiveInfinity);
				list.Add(text4);
			}
		}
		return list;
	}
}
