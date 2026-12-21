using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using Terra.Core;

namespace Terra.IO;

public static class ThreeMfFormat
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private const string CoreNs = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";

	private const string MatNs = "http://schemas.microsoft.com/3dmanufacturing/material/2015/02";

	public const long MaxPartBytes = 268435456L;

	private static string D(double v)
	{
		return v.ToString("R", Inv);
	}

	public static void Write(string path, MeshData mesh, ThreeMfOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new ThreeMfOptions();
		}
		(double volume, bool closedOriented, int edges) tuple = MeshWeld.VolumeAndClosure(mesh);
		double item = tuple.volume;
		bool item2 = tuple.closedOriented;
		int[] array = mesh.Triangles;
		if (item2 && item < 0.0)
		{
			array = (int[])array.Clone();
			for (int i = 0; i < array.Length; i += 3)
			{
				ref int reference = ref array[i + 1];
				ref int reference2 = ref array[i + 2];
				int num = array[i + 2];
				int num2 = array[i + 1];
				reference = num;
				reference2 = num2;
			}
		}
		int num3 = mesh.Vertices.Length / 3;
		StringBuilder sb = new StringBuilder(mesh.Vertices.Length * 24);
		sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n");
		StringBuilder stringBuilder = sb;
		stringBuilder.Append($"<model unit=\"{opt.Units.ThreeMfUnit}\" xml:lang=\"en-US\" xmlns=\"{("http://schemas.microsoft.com/3dmanufacturing/core/2015/02")}\" xmlns:m=\"{("http://schemas.microsoft.com/3dmanufacturing/material/2015/02")}\">\n");
		Meta("Title", opt.Title);
		Meta("Designer", "Terrain Builder");
		Meta("Description", (opt.Description.Length > 0) ? (opt.Description + " | " + opt.Units.Stamp) : opt.Units.Stamp);
		Meta("Copyright", opt.Copyright);
		Meta("Application", "Terrain Builder");
		Meta("TerrainBuilder:UnitName", opt.Units.Name);
		Meta("TerrainBuilder:ModelScale", D(opt.Units.ModelScale));
		Meta("TerrainBuilder:VerticalExaggeration", D(opt.Units.Exaggeration));
		foreach (KeyValuePair<string, string> item3 in opt.Metadata.OrderBy<KeyValuePair<string, string>, string>((KeyValuePair<string, string> k) => k.Key, StringComparer.Ordinal))
		{
			Meta(item3.Key, item3.Value);
		}
		sb.Append("  <resources>\n");
		bool flag = opt.VertexColorsArgb != null && opt.VertexColorsArgb.Length >= num3;
		if (flag)
		{
			sb.Append("    <m:colorgroup id=\"1\">\n");
			for (int j = 0; j < num3; j++)
			{
				uint num4 = (uint)opt.VertexColorsArgb[j];
				sb.Append("      <m:color color=\"#").Append(((num4 >> 16) & 0xFFu).ToString("X2", Inv)).Append(((num4 >> 8) & 0xFFu).ToString("X2", Inv))
					.Append((num4 & 0xFFu).ToString("X2", Inv))
					.Append(((num4 >> 24) & 0xFFu).ToString("X2", Inv))
					.Append("\"/>\n");
			}
			sb.Append("    </m:colorgroup>\n");
		}
		sb.Append(flag ? "    <object id=\"2\" type=\"model\" pid=\"1\" pindex=\"0\" name=\"" : "    <object id=\"2\" type=\"model\" name=\"").Append(Esc(opt.Title)).Append("\">\n      <mesh>\n        <vertices>\n");
		for (int l = 0; l < num3; l++)
		{
			sb.Append("          <vertex x=\"").Append(D(mesh.Vertices[3 * l])).Append("\" y=\"")
				.Append(D(mesh.Vertices[3 * l + 1]))
				.Append("\" z=\"")
				.Append(D(mesh.Vertices[3 * l + 2]))
				.Append("\"/>\n");
		}
		sb.Append("        </vertices>\n        <triangles>\n");
		for (int m = 0; m < array.Length; m += 3)
		{
			sb.Append("          <triangle v1=\"").Append(array[m]).Append("\" v2=\"")
				.Append(array[m + 1])
				.Append("\" v3=\"")
				.Append(array[m + 2])
				.Append('"');
			if (flag)
			{
				sb.Append(" pid=\"1\" p1=\"").Append(array[m]).Append("\" p2=\"")
					.Append(array[m + 1])
					.Append("\" p3=\"")
					.Append(array[m + 2])
					.Append('"');
			}
			sb.Append("/>\n");
		}
		sb.Append("        </triangles>\n      </mesh>\n    </object>\n  </resources>\n  <build>\n    <item objectid=\"2\"/>\n  </build>\n</model>\n");
		ZipArchive zip;
		using (FileStream stream = File.Create(path))
		{
			zip = new ZipArchive(stream, ZipArchiveMode.Create);
			try
			{
				Add("[Content_Types].xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">\n  <Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>\n  <Default Extension=\"model\" ContentType=\"application/vnd.ms-package.3dmanufacturing-3dmodel+xml\"/>\n</Types>\n");
				Add("_rels/.rels", "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">\n  <Relationship Target=\"/3D/3dmodel.model\" Id=\"rel0\" Type=\"http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel\"/>\n</Relationships>\n");
				Add("3D/3dmodel.model", sb.ToString());
			}
			finally
			{
				if (zip != null)
				{
					((IDisposable)zip).Dispose();
				}
			}
		}
		void Add(string name, string text)
		{
			ZipArchiveEntry zipArchiveEntry = zip.CreateEntry(name, CompressionLevel.Optimal);
			zipArchiveEntry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
			using Stream stream2 = zipArchiveEntry.Open();
			byte[] bytes = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false).GetBytes(text);
			stream2.Write(bytes, 0, bytes.Length);
		}
		void Meta(string n, string v)
		{
			if (v.Length > 0)
			{
				sb.Append("  <metadata name=\"").Append(Esc(n)).Append("\">")
					.Append(Esc(v))
					.Append("</metadata>\n");
			}
		}
	}

	/// <summary>The deepest nesting a 3MF part may have: a model is 7 levels deep (model, resources, object, mesh, vertices, vertex), so 64 is generous.</summary>
	private const int MaxXmlDepth = 64;

	/// <summary>XDocument.Parse, after a linear pass that refuses a part nested deeper than <see cref="MaxXmlDepth"/> (building 100,000 nested elements takes the LINQ to XML parser longer than anyone waits).</summary>
	private static XDocument ParseBounded(string xml)
	{
		XmlReaderSettings settings = new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
		using (XmlReader reader = XmlReader.Create(new StringReader(xml), settings))
		{
			while (reader.Read())
			{
				if (reader.Depth > MaxXmlDepth)
				{
					throw new InvalidDataException("the XML part is nested more than " + MaxXmlDepth + " levels deep");
				}
			}
		}
		return XDocument.Parse(xml);
	}

	private static string Esc(string s)
	{
		return SecurityElement.Escape(s) ?? "";
	}

	public static ThreeMfModel Read(string path)
	{
		return Read(path, 268435456L);
	}

	internal static ThreeMfModel Read(string path, long maxPartBytes)
	{
		string path2 = path;
		return ReaderGuard.Run("3MF", path2, () => ReadCore(path2, maxPartBytes));
	}

	private static ThreeMfModel ReadCore(string path, long maxPartBytes)
	{
		List<string> list = new List<string>();
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		ZipArchive zip = ZipFile.OpenRead(path);
		try
		{
			string text = Text("[Content_Types].xml");
			string text2 = Text("_rels/.rels");
			if (text == null)
			{
				list.Add("missing [Content_Types].xml");
			}
			else if (!text.Contains("3dmanufacturing-3dmodel+xml"))
			{
				list.Add("content types do not declare the 3dmodel part");
			}
			string text3 = "3D/3dmodel.model";
			if (text2 == null)
			{
				list.Add("missing _rels/.rels");
			}
			else
			{
				XElement xElement = ParseBounded(text2).Root.Elements().FirstOrDefault((XElement e) => (string?)e.Attribute("Type") == "http://schemas.microsoft.com/3dmanufacturing/2013/01/3dmodel");
				if (xElement == null)
				{
					list.Add("no 3dmodel relationship");
				}
				else
				{
					text3 = (((string?)xElement.Attribute("Target")) ?? text3).TrimStart('/');
				}
			}
			string text4 = Text(text3);
			if (text4 == null)
			{
				list.Add("missing model part " + text3);
				return new ThreeMfModel(new MeshData(Array.Empty<double>(), Array.Empty<int>()), null, new ThreeMfReport("", 0, 0, 0, 0, 0, 0, list, dictionary));
			}
			XElement root = ParseBounded(text4).Root;
			XNamespace xNamespace = "http://schemas.microsoft.com/3dmanufacturing/core/2015/02";
			XNamespace xNamespace2 = "http://schemas.microsoft.com/3dmanufacturing/material/2015/02";
			if (root.Name != xNamespace + "model")
			{
				list.Add("root element is not a 3MF model");
			}
			string text5 = ((string?)root.Attribute("unit")) ?? "millimeter";
			if (!new string[6] { "micron", "millimeter", "centimeter", "inch", "foot", "meter" }.Contains(text5))
			{
				list.Add("invalid unit '" + text5 + "'");
			}
			foreach (XElement item3 in root.Elements(xNamespace + "metadata"))
			{
				dictionary[((string?)item3.Attribute("name")) ?? ""] = item3.Value;
			}
			XElement xElement2 = root.Element(xNamespace + "resources");
			XElement xElement3 = root.Element(xNamespace + "build");
			if (xElement2 == null)
			{
				list.Add("no resources");
			}
			if (xElement3 == null)
			{
				list.Add("no build");
			}
			List<double> list2 = new List<double>();
			List<int> list3 = new List<int>();
			int num = 0;
			int num2 = 0;
			int num3 = 0;
			int num4 = 0;
			int[] array = null;
			HashSet<string> hashSet = new HashSet<string>();
			Dictionary<string, List<int>> dictionary2 = new Dictionary<string, List<int>>();
			if (xElement2 != null)
			{
				foreach (XElement item4 in xElement2.Elements(xNamespace2 + "colorgroup"))
				{
					num3++;
					string text6 = ((string?)item4.Attribute("id")) ?? "";
					if (!hashSet.Add(text6))
					{
						list.Add("duplicate resource id " + text6);
					}
					List<int> list4 = new List<int>();
					foreach (XElement item5 in item4.Elements(xNamespace2 + "color"))
					{
						string text7 = (((string?)item5.Attribute("color")) ?? "").TrimStart('#');
						if (text7.Length == 6)
						{
							text7 += "FF";
						}
						if (text7.Length != 8 || !uint.TryParse(text7, NumberStyles.HexNumber, Inv, out var result))
						{
							list.Add("bad color value " + text7);
						}
						else
						{
							list4.Add((int)(((result & 0xFF) << 24) | (result >> 8)));
						}
					}
					dictionary2[text6] = list4;
					num4 += list4.Count;
				}
				foreach (XElement item6 in xElement2.Elements(xNamespace + "object"))
				{
					num++;
					string text8 = ((string?)item6.Attribute("id")) ?? "";
					if (!hashSet.Add(text8))
					{
						list.Add("duplicate resource id " + text8);
					}
					XElement xElement4 = item6.Element(xNamespace + "mesh");
					if (xElement4 == null)
					{
						continue;
					}
					int num5 = list2.Count / 3;
					int num6 = 0;
					foreach (XElement item7 in xElement4.Element(xNamespace + "vertices")?.Elements(xNamespace + "vertex") ?? Enumerable.Empty<XElement>())
					{
						list2.Add(double.Parse((string?)item7.Attribute("x"), Inv));
						list2.Add(double.Parse((string?)item7.Attribute("y"), Inv));
						list2.Add(double.Parse((string?)item7.Attribute("z"), Inv));
						num6++;
					}
					int[] array2 = new int[num6];
					bool flag = false;
					string text9 = (string?)item6.Attribute("pid");
					foreach (XElement item8 in xElement4.Element(xNamespace + "triangles")?.Elements(xNamespace + "triangle") ?? Enumerable.Empty<XElement>())
					{
						int num7 = int.Parse((string?)item8.Attribute("v1"), Inv);
						int num8 = int.Parse((string?)item8.Attribute("v2"), Inv);
						int num9 = int.Parse((string?)item8.Attribute("v3"), Inv);
						if (num7 < 0 || num8 < 0 || num9 < 0 || num7 >= num6 || num8 >= num6 || num9 >= num6)
						{
							list.Add($"triangle index out of range ({num7},{num8},{num9}) with {num6} vertices");
							continue;
						}
						if (num7 == num8 || num8 == num9 || num7 == num9)
						{
							list.Add($"degenerate triangle ({num7},{num8},{num9})");
						}
						list3.Add(num5 + num7);
						list3.Add(num5 + num8);
						list3.Add(num5 + num9);
						string text10 = ((string?)item8.Attribute("pid")) ?? text9;
						if (text10 == null || !dictionary2.TryGetValue(text10, out var value))
						{
							continue;
						}
						(int, string)[] array3 = new(int, string)[3]
						{
							(num7, "p1"),
							(num8, "p2"),
							(num9, "p3")
						};
						for (int i = 0; i < array3.Length; i++)
						{
							(int, string) tuple = array3[i];
							int item = tuple.Item1;
							string item2 = tuple.Item2;
							int num10 = int.Parse(((string?)item8.Attribute(item2)) ?? "0", Inv);
							if (num10 >= value.Count)
							{
								list.Add("color index out of range");
								continue;
							}
							array2[item] = value[num10];
							flag = true;
						}
					}
					if (flag)
					{
						if (array == null)
						{
							array = Array.Empty<int>();
						}
						array = array.Concat(array2).ToArray();
					}
				}
			}
			if (xElement3 != null)
			{
				foreach (XElement item9 in xElement3.Elements(xNamespace + "item"))
				{
					num2++;
					string text11 = ((string?)item9.Attribute("objectid")) ?? "";
					if (!hashSet.Contains(text11))
					{
						list.Add("build item refers to missing object " + text11);
					}
				}
			}
			if (num == 0)
			{
				list.Add("no object");
			}
			return new ThreeMfModel(new MeshData(list2.ToArray(), list3.ToArray()), array, new ThreeMfReport(text5, num, num2, num3, num4, list2.Count / 3, list3.Count / 3, list, dictionary));
		}
		finally
		{
			if (zip != null)
			{
				((IDisposable)zip).Dispose();
			}
		}
		string? Text(string name)
		{
			ZipArchiveEntry entry = zip.GetEntry(name);
			if (entry == null)
			{
				return null;
			}
			// a part may not expand beyond a bounded multiple of its own compressed size either (QC10-05): the text is held as a string and parsed into a tree
			long partLimit = Math.Min(maxPartBytes, InflateBudget.PartLimit(entry.CompressedLength));
			if (entry.Length > partLimit)
			{
				throw new InflateLimitException(System.FormattableString.Invariant($"{name} declares {entry.Length:N0} bytes in {entry.CompressedLength:N0} compressed bytes (limit {partLimit:N0})"));
			}
			using MemoryStream memoryStream = new MemoryStream();
			using (Stream stream = entry.Open())
			{
				byte[] array4 = new byte[65536];
				int num11;
				while ((num11 = stream.Read(array4, 0, array4.Length)) > 0)
				{
					if (memoryStream.Length + num11 > partLimit)
					{
						throw new InflateLimitException(System.FormattableString.Invariant($"{name} expands beyond {partLimit:N0} bytes"));
					}
					memoryStream.Write(array4, 0, num11);
				}
			}
			using StreamReader streamReader = new StreamReader(new MemoryStream(memoryStream.GetBuffer(), 0, (int)memoryStream.Length), Encoding.UTF8);
			return streamReader.ReadToEnd();
		}
	}
}
