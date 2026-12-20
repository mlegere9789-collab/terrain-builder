using Terra.Core;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;

namespace Terra.Pipeline;

public static class DerivedOutput
{
	public static ExportResult Seal(PipelineResult res, string path, string format, double readBackDifference)
	{
		ModelPart part = res.Parts.FirstOrDefault((ModelPart p) => p.Verification != null) ?? res.Parts.First();
		return ExportService.Finish(res, part, path, format, readBackDifference, 0.0, null, null, derived: true);
	}

	public static string[] Sidecars(string path)
	{
		return new string[2]
		{
			path + ".provenance.json",
			path + ".report.html"
		};
	}

	public static int CountDxfPolylines(string path, string? layer = null)
	{
		string[] array = File.ReadAllLines(path);
		int num = 0;
		for (int i = 0; i + 1 < array.Length; i++)
		{
			bool flag = array[i].Trim() != "0";
			if (!flag)
			{
				string text = array[i + 1].Trim();
				bool flag2 = ((text == "LWPOLYLINE" || text == "POLYLINE") ? true : false);
				flag = !flag2;
			}
			if (flag)
			{
				continue;
			}
			if (layer == null)
			{
				num++;
				continue;
			}
			for (int j = i + 2; j + 1 < array.Length && array[j].Trim() != "0"; j += 2)
			{
				if (array[j].Trim() == "8")
				{
					if (array[j + 1].Trim() == layer)
					{
						num++;
					}
					break;
				}
			}
		}
		return num;
	}

	public static int CountSvgPolylines(string path, string? layer = null)
	{
		XmlDocument xmlDocument = new XmlDocument();
		xmlDocument.Load(path);
		int num = 0;
		foreach (XmlNode item in xmlDocument.GetElementsByTagName("g"))
		{
			if (layer != null && item.Attributes?["data-layer"]?.Value != layer)
			{
				continue;
			}
			foreach (XmlNode childNode in item.ChildNodes)
			{
				string name = childNode.Name;
				if ((name == "polyline" || name == "polygon") ? true : false)
				{
					num++;
				}
			}
		}
		return num;
	}

	public static bool HasCredit(string path, string attribution)
	{
		byte[] bytes = File.ReadAllBytes(path);
		string @string = Encoding.GetEncoding("ISO-8859-1").GetString(bytes);
		if (@string.IndexOf(attribution, StringComparison.Ordinal) >= 0)
		{
			string licence = Credit.LicenceOf(attribution);
			return licence.Length == 0 || @string.IndexOf(licence, StringComparison.Ordinal) >= 0;
		}
		return false;
	}
}
