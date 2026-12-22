using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Terra.Core;
using Terra.IO.Imaging;
using Terra.IO.Photos;

namespace Terra.IO;

/// <summary>What the value attribute table (.vat.dbf) of an integer raster says.</summary>
public sealed class VatSummary
{
	public int Rows { get; set; }
	public double ValueMin { get; set; }
	public double ValueMax { get; set; }
	/// <summary>Number of whole values between the smallest and the largest that have a row (the table lists every value that occurs).</summary>
	public int DistinctInRange { get; set; }
	/// <summary>True when every whole number from the smallest to the largest value has a row (one row per whole value: a continuous scale of integers, not a few classes).</summary>
	public bool OneRowPerWholeValue { get; set; }
	public List<string> OtherFields { get; } = new List<string>();
	public string ConversionField { get; set; } = "";
	public double? ConversionRatio { get; set; }
}

/// <summary>A sidecar file of a JPEG 2000 raster and what it was used for.</summary>
public sealed record SidecarUse(string Path, string Role, string Detail);

/// <summary>
/// Everything the files that travel with a JPEG 2000 raster say about it (the delivery of an agency is a folder: the .jp2, a .aux.xml of GDAL or an .aux of Esri, an .xml metadata file, a .prj, a world file, the
/// value attribute table, a layer file). Nothing is guessed: each fact carries the file and the words it came from, and a fact that no file states stays empty, so that the audit can say "not stated".
/// </summary>
public sealed class Jp2Sidecars
{
	public List<SidecarUse> Files { get; } = new List<SidecarUse>();
	public List<string> Notes { get; } = new List<string>();

	public string Crs { get; set; } = "";
	public string CrsBasis { get; set; } = "";
	public string CrsWkt { get; set; } = "";
	public Affine? Placement { get; set; }
	public string PlacementBasis { get; set; } = "";

	/// <summary>Values the producer states as "no data" (a stated NoData value, or a statement in the metadata).</summary>
	public List<double> NoData { get; } = new List<double>();
	public string NoDataBasis { get; set; } = "";
	/// <summary>Values the producer excluded from the statistics (not stated as no data, but not heights either); read as no data too, and reported.</summary>
	public List<double> ExcludedFromStatistics { get; } = new List<double>();
	public string ExcludedBasis { get; set; } = "";

	public double? StatMin { get; set; }
	public double? StatMax { get; set; }
	public double? StatMean { get; set; }
	public double? StatStdDev { get; set; }

	public string VerticalUnitName { get; set; } = "";
	public double? VerticalUnitToMetre { get; set; }
	public string VerticalUnitBasis { get; set; } = "";
	public string VerticalDatum { get; set; } = "";
	public string VerticalCrs { get; set; } = "";
	public string VerticalConflict { get; set; } = "";

	public double? Scale { get; set; }
	public double? Offset { get; set; }
	public string ScaleBasis { get; set; } = "";

	/// <summary>"continuous" or "discrete" as the metadata says (empty when it does not).</summary>
	public string SourceType { get; set; } = "";
	public string PixelType { get; set; } = "";
	public string ValueDescription { get; set; } = "";
	/// <summary>True when the metadata describes the values as heights (words such as elevation, height, DEM).</summary>
	public bool DescribedAsHeights { get; set; }
	public VatSummary Vat { get; set; }
	public string LayerFile { get; set; } = "";
	public string HorizontalUnitText { get; set; } = "";

	private static readonly string[] RasterExtensions = { ".jp2", ".j2k", ".j2c", ".jpc", ".jpx", ".jpf" };

	public static bool IsRasterExtension(string path)
	{
		string e = Path.GetExtension(path).ToLowerInvariant();
		return RasterExtensions.Contains(e);
	}

	/// <summary>
	/// When <paramref name="path"/> is a sidecar of a JPEG 2000 raster that sits beside it, the path of that raster and the role of the file; false otherwise. A layer file (.lyr, .lyrx) has no name tied to the raster:
	/// it belongs to the raster of its folder when the folder holds exactly one.
	/// </summary>
	public static bool TryGetOwner(string path, out string raster, out string role)
	{
		raster = null;
		role = null;
		string dir = Path.GetDirectoryName(Path.GetFullPath(path));
		if (dir == null || !Directory.Exists(dir)) return false;
		string name = Path.GetFileName(path);
		string lower = name.ToLowerInvariant();
		string[] files;
		try
		{
			files = Directory.GetFiles(dir);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			return false;
		}
		string[] rasters = files.Where(IsRasterExtension).ToArray();
		if (rasters.Length == 0) return false;
		(string suffix, string r)[] tied =
		{
			(".vat.dbf.xml", "value table metadata"), (".aux.xml", "GDAL auxiliary file (coordinate system, statistics)"), (".vat.dbf", "value attribute table"), (".vat.cpg", "value table code page"),
			(".aux", "Esri auxiliary file"), (".xml", "metadata"), (".prj", "coordinate system"), (".ovr", "overviews"), (".msk", "mask")
		};
		foreach (string rp in rasters)
		{
			string rn = Path.GetFileName(rp);
			string rl = rn.ToLowerInvariant();
			string rbase = Path.GetFileNameWithoutExtension(rn).ToLowerInvariant();
			foreach ((string suffix, string r) in tied)
			{
				if (lower == rl + suffix || lower == rbase + suffix)
				{
					raster = rp;
					role = r;
					return true;
				}
			}
			foreach (string wf in new[] { ".j2w", ".jp2w", ".jgw", ".wld", ".tfw", ".jpw" })
			{
				if (lower == rbase + wf || lower == rl + "w")
				{
					raster = rp;
					role = "world file (placement)";
					return true;
				}
			}
		}
		if ((lower.EndsWith(".lyr", StringComparison.Ordinal) || lower.EndsWith(".lyrx", StringComparison.Ordinal)) && rasters.Length == 1)
		{
			raster = rasters[0];
			role = "layer file (display style)";
			return true;
		}
		return false;
	}

	public static Jp2Sidecars Load(string rasterPath, bool readVat = true)
	{
		Jp2Sidecars s = new Jp2Sidecars();
		string dir = Path.GetDirectoryName(Path.GetFullPath(rasterPath)) ?? ".";
		string name = Path.GetFileName(rasterPath);
		string rbase = Path.GetFileNameWithoutExtension(rasterPath);
		Dictionary<string, string> byLower = new Dictionary<string, string>(StringComparer.Ordinal);
		try
		{
			foreach (string f in Directory.GetFiles(dir)) byLower[Path.GetFileName(f).ToLowerInvariant()] = f;
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			s.Notes.Add("the folder could not be listed: " + ex.Message);
			return s;
		}
		string Find(params string[] names)
		{
			foreach (string n in names)
			{
				if (byLower.TryGetValue(n.ToLowerInvariant(), out string p)) return p;
			}
			return null;
		}
		string auxXml = Find(name + ".aux.xml", rbase + ".aux.xml");
		string aux = Find(name + ".aux", rbase + ".aux");
		string xml = Find(name + ".xml", rbase + ".xml");
		string prj = Find(name + ".prj", rbase + ".prj");
		string vat = Find(name + ".vat.dbf", rbase + ".vat.dbf");
		string cpg = Find(name + ".vat.cpg", rbase + ".vat.cpg");
		string vatXml = Find(name + ".vat.dbf.xml", rbase + ".vat.dbf.xml");
		if (auxXml != null) s.ReadPam(auxXml, "GDAL auxiliary file");
		if (aux != null)
		{
			string head = ReadHead(aux, 64);
			if (head.TrimStart().StartsWith("<", StringComparison.Ordinal)) s.ReadPam(aux, "Esri auxiliary file");
			else s.Files.Add(new SidecarUse(aux, "Esri auxiliary file", "binary, not read"));
		}
		if (xml != null) s.ReadEsriMetadata(xml);
		if (prj != null) s.ReadPrj(prj);
		if (s.Placement == null)
		{
			foreach (string wf in GeoRefSources.WorldFiles(rasterPath))
			{
				try
				{
					Affine a = GeoRefSources.ParseWorldFile(File.ReadAllText(wf), wf);
					s.Placement = a;
					s.PlacementBasis = Path.GetFileName(wf) + " (world file)";
					s.Files.Add(new SidecarUse(wf, "world file", "placement of the grid"));
					break;
				}
				catch (TerraException ex)
				{
					s.Notes.Add(Path.GetFileName(wf) + ": " + ex.Msg.Text);
				}
			}
		}
		if (vat != null && readVat) s.ReadVat(vat);
		if (cpg != null) s.Files.Add(new SidecarUse(cpg, "value table code page", "not needed"));
		if (vatXml != null) s.Files.Add(new SidecarUse(vatXml, "value table metadata", "history of the table; not read"));
		foreach (string lf in byLower.Values.Where(p => p.EndsWith(".lyr", StringComparison.OrdinalIgnoreCase) || p.EndsWith(".lyrx", StringComparison.OrdinalIgnoreCase)))
		{
			s.LayerFile = Path.GetFileName(lf);
			s.Files.Add(new SidecarUse(lf, "layer file (display style)", "colours for a map; not used for heights"));
		}
		return s;
	}

	private static string ReadHead(string path, int n)
	{
		try
		{
			using (FileStream fs = File.OpenRead(path))
			{
				byte[] b = new byte[n];
				int k = fs.Read(b, 0, n);
				return Encoding.UTF8.GetString(b, 0, k);
			}
		}
		catch (IOException)
		{
			return "";
		}
	}

	private static XDocument LoadXml(string path, out string text)
	{
		FileInfo fi = new FileInfo(path);
		if (fi.Length > 32L << 20) throw new InvalidDataException("the file is larger than 32 MB");
		text = File.ReadAllText(path);
		XmlReaderSettings st = new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = 64L << 20 };
		using (StringReader sr = new StringReader(text))
		using (XmlReader xr = XmlReader.Create(sr, st))
		{
			return XDocument.Load(xr);
		}
	}

	private static string Local(XElement e) => e.Name.LocalName;

	private static IEnumerable<XElement> Named(XContainer c, string local) => c.Descendants().Where(e => string.Equals(Local(e), local, StringComparison.OrdinalIgnoreCase));

	private static bool TryNum(string t, out double v)
	{
		return double.TryParse((t ?? "").Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out v) && !double.IsNaN(v) && !double.IsInfinity(v);
	}

	// ---- GDAL PAM (.aux.xml) and Esri .aux written as the same XML ----

	private void ReadPam(string path, string role)
	{
		XDocument doc;
		string text;
		try
		{
			doc = LoadXml(path, out text);
		}
		catch (Exception ex) when (ex is XmlException || ex is IOException || ex is InvalidDataException)
		{
			Notes.Add(Path.GetFileName(path) + ": not read (" + ex.Message.Split('\n')[0] + ")");
			Files.Add(new SidecarUse(path, role, "not readable"));
			return;
		}
		List<string> used = new List<string>();
		XElement root = doc.Root;
		// coordinate system
		XElement srs = Named(root, "SRS").FirstOrDefault();
		if (srs != null && string.IsNullOrEmpty(Crs))
		{
			string wkt = srs.Value.Trim();
			string epsg = GeoRefSources.EpsgFromWkt(wkt) ?? CrsText.ToEpsg(wkt);
			if (!string.IsNullOrEmpty(epsg))
			{
				Crs = epsg;
				CrsBasis = Path.GetFileName(path) + " (SRS)";
				CrsWkt = wkt;
				used.Add("coordinate system " + epsg);
			}
		}
		// GMLJP2 carried in the PAM file
		if (Placement == null && text.IndexOf("origin", StringComparison.OrdinalIgnoreCase) >= 0 && text.IndexOf("gml", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			GeoTags tags = Gmljp2.Parse(text);
			if (tags != null)
			{
				(Affine? a, string crs, List<string> notes) = GeoRefSources.FromTags(tags, 0, 0);
				if (a.HasValue)
				{
					Placement = a;
					PlacementBasis = Path.GetFileName(path) + " (GML RectifiedGrid: origin and offset vectors)";
					used.Add("placement of the grid (GMLJP2)");
				}
				if (!string.IsNullOrEmpty(crs) && string.IsNullOrEmpty(Crs))
				{
					Crs = crs;
					CrsBasis = Path.GetFileName(path) + " (GML srsName)";
					used.Add("coordinate system " + crs);
				}
			}
		}
		XElement gt = Named(root, "GeoTransform").FirstOrDefault();
		if (gt != null && Placement == null)
		{
			double[] v = gt.Value.Split(new[] { ',', ' ', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries).Select(x => double.TryParse(x, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : double.NaN).ToArray();
			if (v.Length == 6 && v.All(d => !double.IsNaN(d)))
			{
				Placement = new Affine(v[1], v[2], v[0] + 0.5 * v[1] + 0.5 * v[2], v[4], v[5], v[3] + 0.5 * v[4] + 0.5 * v[5]);
				PlacementBasis = Path.GetFileName(path) + " (GeoTransform)";
				used.Add("placement of the grid (GeoTransform)");
			}
		}
		// band facts
		foreach (XElement band in Named(root, "PAMRasterBand").Take(1))
		{
			XElement nd = Named(band, "NoDataValue").FirstOrDefault();
			if (nd != null && TryNum(nd.Value, out double ndv) && NoData.Count == 0)
			{
				NoData.Add(ndv);
				NoDataBasis = Path.GetFileName(path) + " (NoDataValue " + nd.Value.Trim() + ")";
				used.Add("no-data value " + nd.Value.Trim());
			}
			XElement ut = Named(band, "UnitType").FirstOrDefault();
			if (ut != null && VerticalUnitToMetre == null) ApplyUnit(ut.Value, Path.GetFileName(path) + " (UnitType " + ut.Value.Trim() + ")", used);
			XElement sc = Named(band, "Scale").FirstOrDefault();
			XElement of = Named(band, "Offset").FirstOrDefault();
			if (sc != null && TryNum(sc.Value, out double scv) && scv != 0 && Scale == null)
			{
				Scale = scv;
				Offset = of != null && TryNum(of.Value, out double ofv) ? ofv : 0.0;
				ScaleBasis = Path.GetFileName(path) + " (Scale " + sc.Value.Trim() + ", Offset " + (of?.Value.Trim() ?? "0") + ")";
				used.Add("scale and offset of the heights");
			}
			foreach (XElement mdi in Named(band, "MDI"))
			{
				string key = (string)mdi.Attribute("key") ?? "";
				string val = mdi.Value.Trim();
				switch (key.ToUpperInvariant())
				{
					case "STATISTICS_MINIMUM": if (TryNum(val, out double mn)) StatMin = mn; break;
					case "STATISTICS_MAXIMUM": if (TryNum(val, out double mx)) StatMax = mx; break;
					case "STATISTICS_MEAN": if (TryNum(val, out double me)) StatMean = me; break;
					case "STATISTICS_STDDEV": if (TryNum(val, out double sd)) StatStdDev = sd; break;
					case "STATISTICS_EXCLUDEDVALUES":
						foreach (string part in val.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
						{
							if (TryNum(part, out double ev) && !ExcludedFromStatistics.Contains(ev)) ExcludedFromStatistics.Add(ev);
						}
						if (ExcludedFromStatistics.Count > 0) ExcludedBasis = Path.GetFileName(path) + " (STATISTICS_EXCLUDEDVALUES " + val + ")";
						break;
					case "SCALE": case "OFFSET": break;
				}
			}
		}
		if (StatMin.HasValue) used.Add("statistics (minimum, maximum, mean, standard deviation)");
		if (ExcludedFromStatistics.Count > 0) used.Add("values excluded from the statistics");
		Files.Add(new SidecarUse(path, role, used.Count > 0 ? string.Join("; ", used) : "nothing needed"));
	}

	// ---- Esri / FGDC / ISO metadata (.xml) ----

	private void ReadEsriMetadata(string path)
	{
		XDocument doc;
		string text;
		try
		{
			doc = LoadXml(path, out text);
		}
		catch (Exception ex) when (ex is XmlException || ex is IOException || ex is InvalidDataException)
		{
			Notes.Add(Path.GetFileName(path) + ": not read (" + ex.Message.Split('\n')[0] + ")");
			Files.Add(new SidecarUse(path, "metadata", "not readable"));
			return;
		}
		List<string> used = new List<string>();
		string fn = Path.GetFileName(path);
		XElement root = doc.Root;
		// coordinate system: the spatial reference of Esri (peXml holds the WKT and the WKID, escaped)
		XElement pe = Named(root, "peXml").FirstOrDefault();
		if (pe != null && string.IsNullOrEmpty(Crs))
		{
			try
			{
				XDocument inner = XDocument.Parse(pe.Value);
				string wkt = Named(inner, "WKT").Select(e => e.Value.Trim()).FirstOrDefault() ?? "";
				string latest = Named(inner, "LatestWKID").Select(e => e.Value.Trim()).FirstOrDefault() ?? "";
				string wkid = Named(inner, "WKID").Select(e => e.Value.Trim()).FirstOrDefault() ?? "";
				string epsg = wkt.Length > 0 ? (GeoRefSources.EpsgFromWkt(wkt) ?? CrsText.ToEpsg(wkt)) : "";
				if (string.IsNullOrEmpty(epsg) && int.TryParse(latest.Length > 0 ? latest : wkid, NumberStyles.Integer, CultureInfo.InvariantCulture, out int code) && code >= 2000 && code < 33000) epsg = "EPSG:" + code.ToString(CultureInfo.InvariantCulture);
				if (!string.IsNullOrEmpty(epsg))
				{
					Crs = epsg;
					CrsWkt = wkt;
					CrsBasis = fn + " (spatial reference " + epsg + ")";
					used.Add("coordinate system " + epsg);
				}
			}
			catch (XmlException)
			{
			}
		}
		XElement cu = Named(root, "csUnits").FirstOrDefault();
		if (cu != null) HorizontalUnitText = cu.Value.Trim();
		// pixel and source type
		XElement pt = Named(root, "PixelType").FirstOrDefault();
		if (pt != null) PixelType = pt.Value.Trim();
		XElement st = Named(root, "SourceType").FirstOrDefault();
		if (st != null) SourceType = st.Value.Trim().ToLowerInvariant();
		XElement ndEl = Named(root, "NoDataValue").FirstOrDefault();
		if (ndEl != null && TryNum(ndEl.Value, out double ndv) && NoData.Count == 0)
		{
			NoData.Add(ndv);
			NoDataBasis = fn + " (NoDataValue " + ndEl.Value.Trim() + ")";
			used.Add("no-data value " + ndEl.Value.Trim());
		}
		// the producer's own words: "NoData set to 1099"
		if (NoData.Count == 0)
		{
			foreach (XElement e in Named(root, "stepDesc").Concat(Named(root, "supplinf")).Concat(Named(root, "idAbs")).Concat(Named(root, "abstract")))
			{
				Match m = Regex.Match(e.Value, "no[\\s-]?data(?:\\s+value)?\\s*(?:is|are|was|=|:|set\\s+to|of)\\s*(-?\\d+(?:\\.\\d+)?)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
				if (m.Success && TryNum(m.Groups[1].Value, out double v))
				{
					NoData.Add(v);
					NoDataBasis = fn + " (lineage: \"" + Regex.Match(e.Value, "[^.]*" + Regex.Escape(m.Value) + "[^.]*", RegexOptions.CultureInvariant).Value.Trim().Replace("\n", " ") + "\")";
					NoDataBasis = fn + " (lineage text: \"" + m.Value.Trim() + "\")";
					used.Add("no-data value " + m.Groups[1].Value);
					break;
				}
			}
		}
		// the description of the values: ISO attDesc, the attribute definition of the Value field of the table
		List<string> descs = new List<string>();
		foreach (XElement e in Named(root, "attDesc")) descs.Add(e.Value.Trim());
		foreach (XElement attr in Named(root, "attr"))
		{
			string label = Named(attr, "attrlabl").Select(e => e.Value.Trim()).FirstOrDefault() ?? "";
			if (label.Equals("Value", StringComparison.OrdinalIgnoreCase)) foreach (XElement d in Named(attr, "attrdef")) descs.Add(d.Value.Trim());
		}
		foreach (string d in descs.Where(x => x.Length > 0))
		{
			if (ValueDescription.Length == 0) ValueDescription = d;
			if (Regex.IsMatch(d, "elevation|height|altitude|\\bDEM\\b|\\bDTM\\b|\\bDSM\\b|terrain", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)) DescribedAsHeights = true;
			if (VerticalUnitToMetre == null && ApplyUnitFromText(d, fn + " (\"" + d + "\")", used)) break;
		}
		// FGDC vertical definition
		foreach (XElement vd in Named(root, "vertdef"))
		{
			string dat = Named(vd, "altdatum").Select(e => e.Value.Trim()).FirstOrDefault();
			if (!string.IsNullOrEmpty(dat) && VerticalDatum.Length == 0) VerticalDatum = dat;
			string un = Named(vd, "altunits").Select(e => e.Value.Trim()).FirstOrDefault();
			if (!string.IsNullOrEmpty(un) && VerticalUnitToMetre == null) ApplyUnit(un, fn + " (altunits " + un + ")", used);
		}
		// ISO reference system of the heights
		foreach (XElement rs in Named(root, "RefSystem").Where(e => string.Equals((string)e.Attribute("dimension"), "vertical", StringComparison.OrdinalIgnoreCase)))
		{
			string code = Named(rs, "identCode").Select(e => (string)e.Attribute("code")).FirstOrDefault();
			if (!string.IsNullOrEmpty(code) && VerticalDatum.Length == 0) VerticalDatum = code;
		}
		if (VerticalDatum.Length > 0) used.Add("height datum " + VerticalDatum);
		string datumUp = Regex.Replace(VerticalDatum.ToUpperInvariant(), "[^A-Z0-9]", "");
		if (datumUp.Contains("NAVD88") || datumUp.Contains("NORTHAMERICANVERTICALDATUMOF1988")) VerticalCrs = "EPSG:5703";
		else if (datumUp.Contains("NGVD29") || datumUp.Contains("NATIONALGEODETICVERTICALDATUMOF1929")) VerticalCrs = "EPSG:5702";
		XElement ne = Named(root, "nativeExtBox").FirstOrDefault();
		Files.Add(new SidecarUse(path, "metadata", used.Count > 0 ? string.Join("; ", used) : "nothing needed"));
	}

	// ---- .prj ----

	private void ReadPrj(string path)
	{
		string wkt;
		try
		{
			wkt = File.ReadAllText(path);
		}
		catch (IOException ex)
		{
			Notes.Add(Path.GetFileName(path) + ": " + ex.Message);
			return;
		}
		List<string> used = new List<string>();
		if (string.IsNullOrEmpty(Crs))
		{
			string epsg = CrsText.ToEpsg(wkt);
			if (string.IsNullOrEmpty(epsg)) epsg = GeoRefSources.EpsgFromWkt(wkt) ?? "";
			if (!string.IsNullOrEmpty(epsg))
			{
				Crs = epsg;
				CrsWkt = wkt.Trim();
				CrsBasis = Path.GetFileName(path) + " (WKT)";
				used.Add("coordinate system " + epsg);
			}
		}
		Match m = Regex.Match(wkt, "VERT_CS\\[.*?UNIT\\[\"([^\"]+)\"\\s*,\\s*([0-9.eE+-]+)", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		if (m.Success && VerticalUnitToMetre == null && TryNum(m.Groups[2].Value, out double f) && f > 0)
		{
			VerticalUnitName = m.Groups[1].Value;
			VerticalUnitToMetre = f;
			VerticalUnitBasis = Path.GetFileName(path) + " (VERT_CS UNIT " + m.Groups[1].Value + ")";
			used.Add("height unit " + m.Groups[1].Value);
		}
		Files.Add(new SidecarUse(path, "coordinate system", used.Count > 0 ? string.Join("; ", used) : "nothing needed"));
	}

	// ---- units ----

	private void ApplyUnit(string text, string basis, List<string> used)
	{
		ApplyUnitFromText(text, basis, used);
	}

	/// <summary>Reads a unit name; a text that names the metre AND the foot is ambiguous and states nothing.</summary>
	public static bool TryParseUnit(string text, out string name, out double toMetre)
	{
		name = "";
		toMetre = 0;
		if (string.IsNullOrWhiteSpace(text)) return false;
		string t = text.ToLowerInvariant();
		bool metre = Regex.IsMatch(t, "\\bmet(?:er|re)s?\\b|^\\s*m\\s*$|\\(m\\)");
		bool usft = Regex.IsMatch(t, "u\\.?s\\.?\\s*(?:survey\\s*)?(?:feet|foot|ft)|survey\\s*(?:feet|foot)|\\bftus\\b|foot_us|us_foot");
		bool foot = Regex.IsMatch(t, "\\b(?:feet|foot|ft)\\b|^\\s*ft\\s*$");
		if (metre && (foot || usft)) return false;
		if (metre) { name = "metre"; toMetre = 1.0; return true; }
		if (usft) { name = "US survey foot"; toMetre = 1200.0 / 3937.0; return true; }
		if (foot) { name = "international foot"; toMetre = 0.3048; return true; }
		return false;
	}

	private bool ApplyUnitFromText(string text, string basis, List<string> used)
	{
		if (VerticalUnitToMetre != null) return true;
		if (!TryParseUnit(text, out string n, out double f)) return false;
		VerticalUnitName = n;
		VerticalUnitToMetre = f;
		VerticalUnitBasis = basis;
		used.Add("height unit " + n);
		return true;
	}

	// ---- value attribute table ----

	private void ReadVat(string path)
	{
		try
		{
			DbfTable t = DbfTable.Read(path);
			VatSummary v = new VatSummary { Rows = t.Rows };
			if (t.TryGetNumeric("Value", out double[] values) && values.Length > 0)
			{
				double min = double.MaxValue, max = double.MinValue;
				foreach (double d in values) if (!double.IsNaN(d)) { min = Math.Min(min, d); max = Math.Max(max, d); }
				// the rows of a no-data value that sits outside the real range (1099 above 1064) do not count as a gap
				List<double> sorted = values.Where(d => !double.IsNaN(d)).OrderBy(d => d).ToList();
				double lo = sorted[0], hi = sorted[sorted.Count - 1];
				v.ValueMin = lo;
				v.ValueMax = hi;
				HashSet<double> set = new HashSet<double>(sorted);
				bool whole = sorted.All(d => d == Math.Floor(d));
				// longest run of consecutive whole values
				int best = 0, run = 0;
				double prev = double.NaN;
				foreach (double d in sorted)
				{
					run = (!double.IsNaN(prev) && d == prev + 1) ? run + 1 : 1;
					best = Math.Max(best, run);
					prev = d;
				}
				v.DistinctInRange = best;
				v.OneRowPerWholeValue = whole && sorted.Count > 8 && best >= sorted.Count - 3;
			}
			foreach (string f in t.Fields)
			{
				if (!f.Equals("Value", StringComparison.OrdinalIgnoreCase) && !f.Equals("Count", StringComparison.OrdinalIgnoreCase) && !f.Equals("OID", StringComparison.OrdinalIgnoreCase) && !f.Equals("OBJECTID", StringComparison.OrdinalIgnoreCase)) v.OtherFields.Add(f);
			}
			// a column that is the value times a constant (FEET = Value * 3.28084) says the values are measures, with a unit
			if (t.TryGetNumeric("Value", out double[] val) && val.Length > 20)
			{
				foreach (string f in v.OtherFields)
				{
					if (!t.TryGetNumeric(f, out double[] col) || col.Length != val.Length) continue;
					List<double> ratios = new List<double>();
					for (int i = 0; i < val.Length && ratios.Count < 200; i++) if (Math.Abs(val[i]) > 5 && !double.IsNaN(col[i]) && col[i] != 0) ratios.Add(col[i] / val[i]);
					if (ratios.Count >= 20 && ratios.Max() - ratios.Min() < 1e-3 * Math.Abs(ratios.Average()))
					{
						v.ConversionField = f;
						v.ConversionRatio = ratios.Average();
						break;
					}
				}
			}
			Vat = v;
			Files.Add(new SidecarUse(path, "value attribute table", System.FormattableString.Invariant($"{v.Rows:N0} rows, values {v.ValueMin:G} to {v.ValueMax:G}") + (v.OneRowPerWholeValue ? ", one row per whole value" : "") + (v.ConversionField.Length > 0 ? ", field " + v.ConversionField + " = value x " + v.ConversionRatio.Value.ToString("0.#####", CultureInfo.InvariantCulture) : "")));
		}
		catch (Exception ex) when (ex is InvalidDataException || ex is IOException)
		{
			Notes.Add(Path.GetFileName(path) + ": not read (" + ex.Message + ")");
			Files.Add(new SidecarUse(path, "value attribute table", "not readable"));
		}
	}
}
