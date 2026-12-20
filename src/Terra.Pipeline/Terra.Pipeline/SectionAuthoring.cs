using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Style;

namespace Terra.Pipeline;

public static class SectionAuthoring
{
	public static string NextName(IEnumerable<SectionSpec> existing)
	{
		HashSet<string> hashSet = new HashSet<string>(existing.Select((SectionSpec s) => s.Name), StringComparer.OrdinalIgnoreCase);
		int num = 1;
		string text;
		while (true)
		{
			text = "Section " + num.ToString(CultureInfo.InvariantCulture);
			if (!hashSet.Contains(text))
			{
				break;
			}
			num++;
		}
		return text;
	}

	public static SectionSpec FromModelPoints(string name, SectionKind kind, IEnumerable<(double x, double y)> modelXY, ModelTransform xf)
	{
		List<double> list = new List<double>();
		double num = double.NaN;
		double num2 = double.NaN;
		foreach (var (mx, my) in modelXY)
		{
			var (num3, num4, _) = xf.Invert(mx, my, 0.0);
			if (list.Count <= 0 || num3 != num || num4 != num2)
			{
				list.Add(num3);
				list.Add(num4);
				num = num3;
				num2 = num4;
			}
		}
		SectionSpec obj = new SectionSpec
		{
			Name = name,
			Kind = kind,
			PointsXY = list.ToArray()
		};
		List<string> list2 = obj.Problems();
		if (list2.Count > 0)
		{
			throw new TerraException(StyleMessages.E704(name + ": " + string.Join("; ", list2)));
		}
		return obj;
	}

	public static SectionSpec FromSourceXY(string name, IReadOnlyList<double> xy)
	{
		SectionSpec obj = new SectionSpec
		{
			Name = name,
			Kind = ((xy.Count != 4) ? SectionKind.Curve : SectionKind.Plane),
			PointsXY = xy.ToArray()
		};
		List<string> list = obj.Problems();
		if (list.Count > 0)
		{
			throw new TerraException(StyleMessages.E704(name + ": " + string.Join("; ", list)));
		}
		return obj;
	}

	public static bool TryParse(string name, string text, out SectionSpec? spec, out string error)
	{
		spec = null;
		error = "";
		string[] array = (text ?? "").Split(new char[6] { ' ', '\t', ',', ';', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
		List<double> list = new List<double>();
		string[] array2 = array;
		foreach (string text2 in array2)
		{
			if (!double.TryParse(text2, NumberStyles.Float, CultureInfo.InvariantCulture, out var result) || !Compat.IsFinite(result))
			{
				error = "'" + text2 + "' is not a number";
				return false;
			}
			list.Add(result);
		}
		if (list.Count < 4 || list.Count % 2 != 0)
		{
			error = "the coordinates are not x y pairs, at least two points";
			return false;
		}
		SectionSpec sectionSpec = new SectionSpec
		{
			Name = (name ?? "").Trim(),
			Kind = ((list.Count != 4) ? SectionKind.Curve : SectionKind.Plane),
			PointsXY = list.ToArray()
		};
		List<string> list2 = sectionSpec.Problems();
		if (list2.Count > 0)
		{
			error = string.Join("; ", list2);
			return false;
		}
		spec = sectionSpec;
		return true;
	}

	public static List<string> WriteProfileFiles(string stem, IReadOnlyList<(double d, double z)> profile, Job job, ModelTransform xf, IReadOnlyList<RhinoExportPart> parts, string exporter, string title = "Terrain profile")
	{
		string stem2 = stem;
		IReadOnlyList<(double d, double z)> profile2 = profile;
		ModelTransform xf2 = xf;
		IReadOnlyList<RhinoExportPart> parts2 = parts;
		string exporter2 = exporter;
		string credit = job.Verify.EffectiveAttribution();
		string json = job.ToJson();
		List<string> written = new List<string>();
		One("csv", ProfileExport.ToCsv(profile2, credit), "section-csv", (string p) => File.ReadAllLines(p).Count((string l) => l.Length > 0 && !l.StartsWith("#", StringComparison.Ordinal)) - 1);
		One("dxf", ProfileExport.ToDxf(profile2, "PROFILE", credit), "section-dxf", (string p) => File.ReadAllLines(p).Count((string l) => l.Trim() == "VERTEX"));
		One("svg", ProfileExport.ToSvg(profile2, title, credit), "section-svg", delegate(string p)
		{
			Match match = Regex.Match(File.ReadAllText(p), "<polyline points=\"([^\"]*)\"", RegexOptions.CultureInvariant);
			return (match.Success && match.Groups[1].Value.Length != 0) ? match.Groups[1].Value.Split(' ').Length : 0;
		});
		return written;
		void One(string ext, string text, string format, Func<string, int> countBack)
		{
			string text2 = stem2 + "." + ext;
			File.WriteAllText(text2, text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
			int num = countBack(text2);
			bool flag = (string.IsNullOrWhiteSpace(credit) || DerivedOutput.HasCredit(text2, credit.Trim()));
			bool flag2 = num == profile2.Count && flag;
			string detail = $"{profile2.Count} profile point(s) written, {num} read back, source credit {(flag ? "inside the file" : "MISSING")}";
			RhinoExportReport.Write(text2, json, xf2, parts2, format, exporter2, reverified: true, flag2 ? "PASS" : "FAIL", detail);
			written.Add(text2);
		}
	}
}
