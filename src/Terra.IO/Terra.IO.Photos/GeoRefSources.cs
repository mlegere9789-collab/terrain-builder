using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.IO.Imaging;

namespace Terra.IO.Photos;

public static class GeoRefSources
{
	private static readonly (string needle, string epsg)[] NameTable = new(string, string)[12]
	{
		("rgf93_lambert_93", "EPSG:2154"),
		("rgf_1993_lambert_93", "EPSG:2154"),
		("rgf93 / lambert-93", "EPSG:2154"),
		("lambert-93", "EPSG:2154"),
		("lambert_93", "EPSG:2154"),
		("lambert 93", "EPSG:2154"),
		("wgs_1984_web_mercator", "EPSG:3857"),
		("pseudo-mercator", "EPSG:3857"),
		("web_mercator", "EPSG:3857"),
		("gcs_rgf_1993", "EPSG:4171"),
		("gcs_etrs_1989", "EPSG:4258"),
		("gcs_wgs_1984", "EPSG:4326")
	};

	public static IEnumerable<string> WorldFiles(string imagePath)
	{
		string path = Path.GetDirectoryName(Path.GetFullPath(imagePath)) ?? ".";
		string fileName = Path.GetFileName(imagePath);
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(imagePath);
		string text = Path.GetExtension(imagePath).TrimStart('.').ToLowerInvariant();
		List<string> list = new List<string>();
		if (text.Length >= 3)
		{
			string[] obj = new string[5]
			{
				fileNameWithoutExtension,
				".",
				text[0].ToString(),
				null,
				null
			};
			obj[3] = text[text.Length - 1].ToString();
			obj[4] = "w";
			list.Add(string.Concat(obj));
		}
		if (text.Length > 0)
		{
			list.Add(fileNameWithoutExtension + "." + text + "w");
		}
		if (text == "jpeg")
		{
			list.Add(fileNameWithoutExtension + ".jgw");
		}
		if (text == "tiff")
		{
			list.Add(fileNameWithoutExtension + ".tifw");
		}
		switch (text)
		{
		case "jp2":
		case "j2k":
		case "jpx":
			list.Add(fileNameWithoutExtension + ".j2w");
			list.Add(fileNameWithoutExtension + ".jp2w");
			break;
		}
		list.Add(fileNameWithoutExtension + ".wld");
		list.Add(fileName + ".wld");
		list.Add(fileName + "w");
		string[] files;
		try
		{
			files = Directory.GetFiles(path);
		}
		catch (IOException)
		{
			yield break;
		}
		Dictionary<string, string> byLower = files.ToDictionary<string, string, string>((string f) => Path.GetFileName(f).ToLowerInvariant(), (string f) => f, StringComparer.Ordinal);
		foreach (string item in list)
		{
			if (byLower.TryGetValue(item.ToLowerInvariant(), out var value))
			{
				yield return value;
			}
		}
	}

	public static Affine ParseWorldFile(string text, string name = "")
	{
		double result2;
		double[] array = (from l in (from l in text.Split(new char[2] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
				select l.Trim() into l
				where l.Length > 0
				select l).Take(6).ToArray()
			select (!double.TryParse(l.Split(new char[3] { ' ', '\t', ';' }, StringSplitOptions.RemoveEmptyEntries)[0].Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out result2)) ? double.NaN : result2).ToArray();
		if (array.Length < 6 || array.Any((double d) => !Compat.IsFinite(d)))
		{
			throw new TerraException(Messages.E201(name + ": not a valid world file (six numbers expected)"));
		}
		Affine result = new Affine(array[0], array[2], array[4], array[1], array[3], array[5]);
		if (!result.IsInvertible || result.PixelWidth == 0.0 || result.PixelHeight == 0.0)
		{
			throw new TerraException(Messages.E110("world file with a singular pixel transform", name));
		}
		return result;
	}

	public static string? EpsgFromWkt(string wkt)
	{
		if (string.IsNullOrWhiteSpace(wkt))
		{
			return null;
		}
		MatchCollection matchCollection = Regex.Matches(wkt, "AUTHORITY\\s*\\[\\s*\"EPSG\"\\s*,\\s*\"?(\\d+)\"?\\s*\\]\\s*\\]\\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (matchCollection.Count > 0)
		{
			return "EPSG:" + matchCollection[matchCollection.Count - 1].Groups[1].Value;
		}
		Match match = Regex.Match(wkt, "ID\\s*\\[\\s*\"EPSG\"\\s*,\\s*(\\d+)\\s*\\]\\s*\\]\\s*$", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			return "EPSG:" + match.Groups[1].Value;
		}
		string text = wkt.ToLowerInvariant();
		Match match2 = Regex.Match(text, "(wgs_1984|wgs 84|etrs_1989|etrs89)[_ /]+utm[_ ]+zone[_ ]+(\\d+)([ns])", RegexOptions.CultureInvariant);
		if (match2.Success)
		{
			int num = int.Parse(match2.Groups[2].Value, CultureInfo.InvariantCulture);
			bool flag = match2.Groups[3].Value == "s";
			if (match2.Groups[1].Value.StartsWith("etrs"))
			{
				if (!flag)
				{
					return $"EPSG:{25800 + num}";
				}
				return null;
			}
			return $"EPSG:{(flag ? 32700 : 32600) + num}";
		}
		Match match3 = Regex.Match(text, "cc\\s*_?(4[2-9]|50)\\b", RegexOptions.CultureInvariant);
		if (match3.Success && (text.Contains("rgf") || text.Contains("conique")))
		{
			return "EPSG:" + (3942 + int.Parse(match3.Groups[1].Value, CultureInfo.InvariantCulture) - 42);
		}
		(string, string)[] nameTable = NameTable;
		for (int i = 0; i < nameTable.Length; i++)
		{
			var (value, text2) = nameTable[i];
			if (text.Contains(value) && (!(text2 == "EPSG:4326") || !text.Contains("projcs")))
			{
				return text2;
			}
		}
		if (Regex.IsMatch(text, "geogcs\\s*\\[\\s*\"wgs 84\"", RegexOptions.CultureInvariant) && !text.Contains("projcs"))
		{
			return "EPSG:4326";
		}
		return null;
	}

	public static (string? crs, string source) CrsFromSidecars(string imagePath)
	{
		string path = Path.GetDirectoryName(Path.GetFullPath(imagePath)) ?? ".";
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(imagePath);
		string fileName = Path.GetFileName(imagePath);
		string[] files;
		try
		{
			files = Directory.GetFiles(path);
		}
		catch (IOException)
		{
			return (crs: null, source: "");
		}
		string text = Find(fileName + ".aux.xml");
		if (text != null)
		{
			string item = ReadAux(text).crs;
			if (item != null)
			{
				return (crs: item, source: Path.GetFileName(text));
			}
		}
		string[] array = new string[3]
		{
			fileNameWithoutExtension + ".prj",
			fileName + ".prj",
			fileNameWithoutExtension + ".qpj"
		};
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = Find(array[i]);
			if (text2 != null)
			{
				string text3 = EpsgFromWkt(File.ReadAllText(text2));
				if (text3 != null)
				{
					return (crs: text3, source: Path.GetFileName(text2));
				}
			}
		}
		return (crs: null, source: "");
		string? Find(string n)
		{
			string j = n;
			return files.FirstOrDefault((string f) => string.Equals(Path.GetFileName(f), j, StringComparison.OrdinalIgnoreCase));
		}
	}

	public static (string? crs, Affine? placement) ReadAux(string auxPath)
	{
		string input = File.ReadAllText(auxPath);
		string item = null;
		Affine? item2 = null;
		Match match = Regex.Match(input, "<SRS[^>]*>(.*?)</SRS>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (match.Success)
		{
			item = EpsgFromWkt(WebUtility.HtmlDecode(match.Groups[1].Value));
		}
		Match match2 = Regex.Match(input, "<GeoTransform[^>]*>(.*?)</GeoTransform>", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (match2.Success)
		{
			double[] array = (from s in match2.Groups[1].Value.Split(new char[5] { ',', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries)
				select double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture)).ToArray();
			if (array.Length == 6)
			{
				item2 = new Affine(array[1], array[2], array[0] + 0.5 * array[1] + 0.5 * array[2], array[4], array[5], array[3] + 0.5 * array[4] + 0.5 * array[5]);
			}
		}
		return (crs: item, placement: item2);
	}

	public static (Affine? a, string? crs, List<string> notes) FromTags(GeoTags t, int width, int height)
	{
		List<string> list = new List<string>();
		string item = null;
		int projectedEpsg = t.ProjectedEpsg;
		if (projectedEpsg > 0 && projectedEpsg < 32767)
		{
			item = "EPSG:" + t.ProjectedEpsg;
		}
		else
		{
			projectedEpsg = t.GeographicEpsg;
			if (projectedEpsg > 0 && projectedEpsg < 32767)
			{
				item = "EPSG:" + t.GeographicEpsg;
			}
			else if (t.Citation.Length > 0)
			{
				item = EpsgFromWkt(t.Citation);
			}
		}
		double num = (t.PixelIsPoint ? 0.0 : 0.5);
		if (!t.RasterTypeKnown)
		{
			list.Add("GTRasterTypeGeoKey absent: PixelIsArea assumed (GDAL's default)");
		}
		double[] transformation = t.Transformation;
		if (transformation != null && transformation.Length == 16)
		{
			return (a: new Affine(transformation[0], transformation[1], transformation[0] * num + transformation[1] * num + transformation[3], transformation[4], transformation[5], transformation[4] * num + transformation[5] * num + transformation[7]), crs: item, notes: list);
		}
		double[] tiePoints = t.TiePoints;
		if (tiePoints != null && tiePoints.Length >= 6)
		{
			double[] pixelScale = t.PixelScale;
			if (pixelScale != null && pixelScale.Length >= 2)
			{
				double num2 = tiePoints[0];
				double num3 = tiePoints[1];
				double num4 = tiePoints[3];
				double num5 = tiePoints[4];
				return (a: new Affine(pixelScale[0], 0.0, num4 + (num - num2) * pixelScale[0], 0.0, -pixelScale[1], num5 - (num - num3) * pixelScale[1]), crs: item, notes: list);
			}
			int num6 = tiePoints.Length / 6;
			if (num6 >= 3)
			{
				List<Gcp> list2 = new List<Gcp>();
				for (int i = 0; i < num6; i++)
				{
					list2.Add(new Gcp(tiePoints[6 * i] - num, tiePoints[6 * i + 1] - num, tiePoints[6 * i + 3], tiePoints[6 * i + 4]));
				}
				GcpFitResult gcpFitResult = GcpFit.Fit(list2, GcpModel.Affine);
				list.Add(System.FormattableString.Invariant($"affine fitted to {num6} tie points, RMS {gcpFitResult.RmsGround:G3}"));
				return (a: gcpFitResult.Map as Affine?, crs: item, notes: list);
			}
		}
		return (a: null, crs: item, notes: list);
	}
}
