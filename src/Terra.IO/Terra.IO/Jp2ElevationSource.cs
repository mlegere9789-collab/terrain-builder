using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;
using Terra.IO.Imaging;
using Terra.IO.Jp2;
using Terra.IO.Photos;

namespace Terra.IO;

/// <summary>What the product concluded about the values of a JPEG 2000 raster.</summary>
public enum Jp2ValueKind
{
	/// <summary>Heights (a continuous scale of values).</summary>
	Heights,
	/// <summary>Not enough in the file or beside it to tell heights from classes.</summary>
	Uncertain,
	/// <summary>Classes (land cover, an index into a palette): not heights.</summary>
	Classes
}

/// <summary>What is asked of a JPEG 2000 raster when it is opened: the area wanted (in the coordinates of the raster), a limit on the cells read, an optional forced reduction.</summary>
public sealed class Jp2OpenOptions
{
	public string JobCrs { get; set; } = "";
	public string JobVertical { get; set; } = "";
	/// <summary>The area wanted, in the coordinate system of the raster: xmin, ymin, xmax, ymax. Null = the whole raster.</summary>
	public double[] Area { get; set; }
	/// <summary>Cells added around the area on every side (for the surface build's neighbourhood).</summary>
	public int MarginCells { get; set; } = 8;
	/// <summary>The most cells a view may have; a larger area or raster is read at a lower detail (every second cell, every fourth ...).</summary>
	public long CellBudget { get; set; } = 64L * 1000 * 1000;
	/// <summary>The same limit when no area is chosen (the audit of a whole raster).</summary>
	public long WholeRasterCellBudget { get; set; } = 16L * 1000 * 1000;
	/// <summary>0 = full detail unless the budget asks for less; n = at least n levels of reduction (each halves the cell count in both directions).</summary>
	public int MinReduction { get; set; }
	public int Band { get; set; }
	public Action<double> Progress { get; set; }
	public string IndexCacheFolder { get; set; }
	public string Sha256 { get; set; }
	/// <summary>Only describe: boxes and main header, no pass over the file.</summary>
	public bool Probe { get; set; }
	public int Threads { get; set; } = Math.Min(4, Environment.ProcessorCount);

	public Jp2OpenOptions Copy() => (Jp2OpenOptions)MemberwiseClone();
	}

/// <summary>One finding about a JPEG 2000 raster for the audit.</summary>
public sealed record Jp2Finding(string Id, string Name, string Status, string Text);

/// <summary>The facts about a JPEG 2000 raster that the audit and the file list report, each with the file or the words it came from.</summary>
public sealed class Jp2Facts
{
	public string Path { get; set; } = "";
	public int Width { get; set; }
	public int Height { get; set; }
	public int Bands { get; set; }
	public int BitDepth { get; set; }
	public bool Signed { get; set; }
	public double CellX { get; set; }
	public double CellY { get; set; }
	public string Crs { get; set; } = "";
	public string CrsBasis { get; set; } = "";
	public bool CrsAssumed { get; set; }
	public bool Reversible { get; set; }
	public int Levels { get; set; }
	public int Layers { get; set; }
	public string Progression { get; set; } = "";
	public int TileWidth { get; set; }
	public int TileHeight { get; set; }
	public bool HasPalette { get; set; }
	public bool Georeferenced { get; set; }
	public string PlacementBasis { get; set; } = "";
	public bool Rotated { get; set; }

	public double? ValueMin { get; set; }
	public double? ValueMax { get; set; }
	public string ValueRangeBasis { get; set; } = "";
	public List<double> NoDataRaw { get; } = new List<double>();
	public string NoDataBasis { get; set; } = "";
	public List<double> ExcludedRaw { get; } = new List<double>();
	public string ExcludedBasis { get; set; } = "";
	public double Scale { get; set; } = 1.0;
	public double Offset { get; set; }
	public string ScaleBasis { get; set; } = "";
	public string VerticalUnit { get; set; } = "";
	public double? VerticalUnitToMetre { get; set; }
	public string VerticalUnitBasis { get; set; } = "";
	public string VerticalDatum { get; set; } = "";
	public string VerticalConflict { get; set; } = "";

	public Jp2ValueKind Kind { get; set; } = Jp2ValueKind.Uncertain;
	public string KindWhy { get; set; } = "";
	public bool WholeUnitSteps { get; set; }
	public double StepMetres { get; set; }
	public long SampledCells { get; set; }
	public int SampledDistinct { get; set; }
	public double SampledNoDataShare { get; set; }

	public int Reduction { get; set; }
	public long CellBudget { get; set; }
	public int ViewCols { get; set; }
	public int ViewRows { get; set; }
	public bool AreaGiven { get; set; }
	public bool OutsideArea { get; set; }
	public bool HeightsAreScaledIntegers => Math.Abs(Scale - 1.0) > 1e-12;
	public List<SidecarUse> Sidecars { get; } = new List<SidecarUse>();
	public List<string> Notes { get; } = new List<string>();
	public string IndexSource { get; set; } = "";
	public bool Truncated { get; set; }

	private static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);
	private static string G(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);

	public string TypeText => string.Format(CultureInfo.InvariantCulture, "{0}-bit {1} integer", BitDepth, Signed ? "signed" : "unsigned");

	/// <summary>The one-line description the file list and the audit show: what the file is.</summary>
	public string Describe()
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("JPEG 2000 raster, ").Append(N(Width)).Append(" x ").Append(N(Height)).Append(" cells, ");
		sb.Append(Bands == 1 ? "1 band " : Bands + " bands ").Append(BitDepth).Append("-bit ").Append(Signed ? "signed" : "unsigned");
		if (Georeferenced) sb.Append(", cell ").Append(G(CellX)).Append(Math.Abs(CellX - CellY) > 1e-9 * Math.Abs(CellX) ? " x " + G(CellY) : "").Append(" ").Append(CellUnitText());
		else sb.Append(", no position stated");
		sb.Append(", CRS ").Append(Crs.Length > 0 ? Crs : (CrsAssumed ? "not stated" : "not stated"));
		if (ValueMin.HasValue && ValueMax.HasValue) sb.Append(", values ").Append(G(ValueMin.Value)).Append("..").Append(G(ValueMax.Value)).Append(UnitText());
		else sb.Append(", values not stated");
		sb.Append(", ").Append(NoDataText());
		if (Kind == Jp2ValueKind.Classes) sb.Append(". This raster looks like classes, not heights");
		return sb.ToString();
	}

	private string CellUnitText() => Crs.Length > 0 ? "(unit of the coordinate system)" : "";

	public string UnitText()
	{
		if (VerticalUnitToMetre.HasValue) return " (" + UnitPlural(VerticalUnit) + ": " + VerticalUnitBasis + ")";
		return " (units not stated)";
	}

	public static string UnitPlural(string unit)
	{
		switch (unit)
		{
			case "metre": return "metres";
			case "US survey foot": return "US survey feet";
			case "international foot": return "international feet";
			default: return unit.Length == 0 ? "units" : unit + "s";
		}
	}

	public string NoDataText()
	{
		if (NoDataRaw.Count > 0) return "nodata " + string.Join(", ", NoDataRaw.Select(G)) + " (" + NoDataBasis + ")";
		if (ExcludedRaw.Count > 0) return "no nodata value stated; the statistics exclude " + string.Join(", ", ExcludedRaw.Select(G));
		return "no nodata value stated";
	}

	/// <summary>The audit row of a raster that does not touch the area chosen: it is left out of the job.</summary>
	public Jp2Finding OutsideAreaFinding(string fileName)
	{
		return new Jp2Finding("J-02", "JPEG 2000 raster outside the area: " + fileName, "INFO", Describe() + "; it does not overlap the area you chose, so it is left out");
	}

	/// <summary>The audit rows for this raster, in plain words.</summary>
	public List<Jp2Finding> Findings(string fileName)
	{
		List<Jp2Finding> list = new List<Jp2Finding>();
		list.Add(new Jp2Finding("J-01", "JPEG 2000 raster: " + fileName, Kind == Jp2ValueKind.Classes ? "BLOCK" : "INFO", Describe() + (Reversible ? "; lossless 5/3 wavelet" : "; irreversible 9/7 wavelet") + ", " + Levels + " resolution levels, " + Layers + " quality layers, " + Progression + " order" + (TileWidth > 0 && (TileWidth < Width || TileHeight < Height) ? ", tiles of " + TileWidth + " x " + TileHeight : ", one tile")));
		if (Reduction > 0 || ViewCols != Width || ViewRows != Height)
		{
			string how = Reduction > 0 ? "read at 1/" + (1 << Reduction) + " of the detail (every " + OrdinalCell(1 << Reduction) + " cell)" : "read at full detail";
			string area = AreaGiven ? "the area you chose, with a margin: " : "the whole raster: ";
			list.Add(new Jp2Finding("J-02", "JPEG 2000 detail: " + fileName, Reduction > 0 && AreaGiven ? "WARN" : "INFO", area + N(ViewCols) + " x " + N(ViewRows) + " cells, " + how + (Reduction > 0 && !AreaGiven ? ". Choose an area to read the part you need at full detail" : (Reduction > 0 ? ": the area is larger than " + N(CellBudget) + " cells at full detail" : ""))));
		}
		if (NoDataRaw.Count > 0 || ExcludedRaw.Count > 0)
		{
			string t = NoDataRaw.Count > 0 ? "no-data value " + string.Join(", ", NoDataRaw.Select(G)) + " stated by " + NoDataBasis : "no no-data value is stated";
			if (ExcludedRaw.Count > 0) t += (NoDataRaw.Count > 0 ? "; also " : "; ") + "the producer's statistics exclude " + string.Join(", ", ExcludedRaw.Select(G)) + " (" + ExcludedBasis + "): read as no data too";
			list.Add(new Jp2Finding("J-03", "JPEG 2000 no-data: " + fileName, NoDataRaw.Count > 0 ? "INFO" : "WARN", t));
		}
		else
		{
			list.Add(new Jp2Finding("J-03", "JPEG 2000 no-data: " + fileName, "WARN", "no no-data value is stated in the file or beside it (no .aux.xml, no metadata); every value is read as a height. If the file marks empty places with a value (for example -9999 or 32767) they are NOT recognised"));
		}
		if (VerticalUnitToMetre.HasValue)
		{
			list.Add(new Jp2Finding("J-04", "JPEG 2000 height unit: " + fileName, string.IsNullOrEmpty(VerticalConflict) ? "INFO" : "WARN", "heights are in " + UnitPlural(VerticalUnit) + ", stated by " + VerticalUnitBasis + (VerticalDatum.Length > 0 ? "; height datum " + VerticalDatum : "") + (VerticalConflict.Length > 0 ? ". " + VerticalConflict : "")));
		}
		else
		{
			list.Add(new Jp2Finding("J-04", "JPEG 2000 height unit: " + fileName, "WARN", "the unit of the heights (metres or feet) is not stated in the file or beside it, and is NOT assumed to be metres: the build reads them in the unit of the coordinate system, or in the unit that you name for this file. If these heights are in feet, name the unit of the heights of this file (metres, US survey feet or feet) or give the height system of the source (for example EPSG:6360 for US survey feet)"));
		}
		if (HeightsAreScaledIntegers)
		{
			list.Add(new Jp2Finding("J-05", "JPEG 2000 height scale: " + fileName, "INFO", "heights are stored as integers and multiplied by " + G(Scale) + (Offset != 0 ? " and shifted by " + G(Offset) : "") + " (" + ScaleBasis + ")"));
		}
		if (WholeUnitSteps)
		{
			list.Add(new Jp2Finding("J-06", "Heights in whole units: " + fileName, "WARN", "Heights are stored as whole " + (VerticalUnit.Length > 0 ? UnitPlural(VerticalUnit) : "units") + ": the terrain will have " + G(StepMetres) + " m steps. For a smooth site model use the original LiDAR point cloud or a floating-point DEM (for example USGS 3DEP 1 m)."));
		}
		if (Kind == Jp2ValueKind.Classes)
		{
			list.Add(new Jp2Finding("J-07", "JPEG 2000 values are classes: " + fileName, "BLOCK", "This raster looks like classes, not heights (" + KindWhy + "). No terrain is built from it."));
		}
		else if (Kind == Jp2ValueKind.Uncertain)
		{
			list.Add(new Jp2Finding("J-07", "JPEG 2000 values: " + fileName, "WARN", "nothing in the file or beside it says that the values are heights" + (KindWhy.Length > 0 ? " (" + KindWhy + ")" : "") + "; they are read as heights. Check the values in the audit before you build"));
		}
		else if (KindWhy.Length > 0)
		{
			list.Add(new Jp2Finding("J-07", "JPEG 2000 values: " + fileName, "INFO", "the values are heights: " + KindWhy));
		}
		if (Sidecars.Count > 0)
		{
			list.Add(new Jp2Finding("J-08", "Files that go with " + fileName, "INFO", string.Join("; ", Sidecars.Select(s => System.IO.Path.GetFileName(s.Path) + " (" + s.Role + (s.Detail.Length > 0 ? ": " + s.Detail : "") + ")"))));
		}
		foreach (string n in Notes) list.Add(new Jp2Finding("J-09", "JPEG 2000 note: " + fileName, "INFO", n));
		if (Truncated) list.Add(new Jp2Finding("J-10", "JPEG 2000 file is incomplete: " + fileName, "WARN", "the file ends before all its data; the missing parts read as no data. Download the file again"));
		return list;
	}

	private static string OrdinalCell(int step) => step == 2 ? "second" : step == 4 ? "fourth" : step == 8 ? "eighth" : step + "th";
}

/// <summary>
/// A JPEG 2000 (JP2, J2K) raster as an elevation source. The windowed decoder reads only what a window needs, so a raster of billions of cells is used through the area chosen, or at a lower detail for an
/// overview; the sidecars decide the coordinate system, the heights' unit, scale and no-data values; nothing is assumed.
/// </summary>
public sealed class Jp2ElevationSource : IElevationSource, IDisposable
{
	private sealed class Shared
	{
		public Jp2Image Image;
		public int Refs = 1;
		public void Release()
		{
			if (--Refs == 0) Image?.Dispose();
		}
	}

	private Shared _shared;
	private readonly int _band;
	private readonly int _reduce;
	private readonly int _col0; // first column of the view on the reduced grid
	private readonly int _row0;
	private readonly double[] _noDataRaw;
	private readonly double _scale;
	private readonly double _offset;
	private readonly int _rawMin;
	private bool _disposed;

	public GridInfo Info { get; }
	public SourceProvenance Provenance { get; }
	public Jp2Facts Facts { get; }
	public int Reduction => _reduce;

	private Jp2ElevationSource(Shared sh, int band, int reduce, int col0, int row0, GridInfo info, SourceProvenance prov, Jp2Facts facts, double[] noData, double scale, double offset)
	{
		_shared = sh;
		_band = band;
		_reduce = reduce;
		_col0 = col0;
		_row0 = row0;
		Info = info;
		Provenance = prov;
		Facts = facts;
		_noDataRaw = noData;
		_scale = scale;
		_offset = offset;
	}

	public static bool Looks(ReadOnlySpan<byte> head) => Jp2Container.Looks(head);

	/// <summary>The facts only (no pass over the file): what the file list says.</summary>
	public static Jp2Facts Describe(string path, string jobCrs = "")
	{
		using (Jp2ElevationSource s = Open(path, new Jp2OpenOptions { Probe = true, JobCrs = jobCrs }))
		{
			return s.Facts;
		}
	}

	private static readonly Dictionary<string, string> HashCache = new Dictionary<string, string>(StringComparer.Ordinal);

	public static Jp2ElevationSource Open(string path, Jp2OpenOptions o)
	{
		o = o ?? new Jp2OpenOptions();
		Jp2Image img = null;
		try
		{
			// one line of progress for the whole first reading, in three parts that never go back: the pass over the tile-parts (0 to 4 %), the hash of the file (4 to 30 %) and the walk of the packet headers that
			// every window needs (30 to 100 %); the reports of a read made later fall in the last part
			double[] phase = { 0.0, 0.04 };
			Action<double> raw = o.Progress;
			Action<double> mapped = raw == null ? null : (Action<double>)(f => raw(phase[0] + phase[1] * Math.Max(0.0, Math.Min(1.0, f))));
			Jp2OpenOptions o2 = o.Copy();
			o2.Progress = mapped;
			img = o.Probe ? Jp2Image.OpenHeader(path) : Jp2Image.Open(path, new J2kOptions { Progress = mapped, Threads = o.Threads, IndexCacheFolder = o.IndexCacheFolder });
			phase[0] = 0.04;
			phase[1] = 0.26;
			Jp2ElevationSource built = Build(path, img, o2);
			phase[0] = 0.30;
			phase[1] = 0.70;
			return built;
		}
		catch
		{
			img?.Dispose();
			throw;
		}
	}

	private static Jp2ElevationSource Build(string path, Jp2Image img, Jp2OpenOptions o)
	{
		J2kCodestream cs = img.Codestream;
		Jp2Container ct = img.Container;
		Jp2Facts f = new Jp2Facts { Path = path, Width = cs.Width, Height = cs.Height, Bands = cs.Components, BitDepth = cs.BitDepth(0), Signed = cs.IsSigned(0) };
		f.Reversible = cs.Reversible;
		f.Levels = cs.DecompositionLevels;
		f.Layers = cs.QualityLayers;
		f.Progression = new[] { "LRCP", "RLCP", "RPCL", "PCRL", "CPRL" }[Math.Min(4, cs.ProgressionOrder)];
		f.TileWidth = cs.TileWidth;
		f.TileHeight = cs.TileHeight;
		f.HasPalette = ct.HasPalette;
		f.IndexSource = cs.IndexSource;
		f.Truncated = cs.Truncated;
		int band = Math.Max(0, Math.Min(cs.Components - 1, o.Band > 0 ? o.Band - 1 : 0));
		f.BitDepth = cs.BitDepth(band);
		f.Signed = cs.IsSigned(band);
		Jp2Sidecars sc = Jp2Sidecars.Load(path);
		f.Sidecars.AddRange(sc.Files);
		f.Notes.AddRange(sc.Notes);
		// ---- placement and coordinate system: the file itself first, then what lies beside it ----
		Affine? placement = null;
		string crs = "";
		string crsBasis = "";
		foreach (byte[] tiff in ct.GeoJp2Tiffs)
		{
			try
			{
				GeoTags tags = TiffReader.ReadGeoTagsOnly(new MemoryStream(tiff), path);
				if (tags == null) continue;
				(Affine? a, string c, List<string> notes) = GeoRefSources.FromTags(tags, cs.Width, cs.Height);
				if (a.HasValue && placement == null) { placement = a; f.PlacementBasis = "GeoJP2 box of the file"; }
				if (!string.IsNullOrEmpty(c) && crs.Length == 0) { crs = c; crsBasis = "GeoJP2 box of the file"; }
				if (tags.NoData.HasValue && f.NoDataRaw.Count == 0) { f.NoDataRaw.Add(tags.NoData.Value); f.NoDataBasis = "GeoJP2 box of the file (GDAL_NODATA)"; }
				f.Notes.AddRange(notes);
			}
			catch (Exception ex) when (ex is TerraException || ex is InvalidDataException || ex is IOException)
			{
				f.Notes.Add("the GeoJP2 box could not be read: " + ex.Message);
			}
		}
		foreach (string xml in ct.XmlBoxes)
		{
			if (placement != null && crs.Length > 0) break;
			GeoTags tags = Gmljp2.Parse(xml);
			if (tags == null) continue;
			(Affine? a, string c, List<string> notes) = GeoRefSources.FromTags(tags, cs.Width, cs.Height);
			if (a.HasValue && placement == null) { placement = a; f.PlacementBasis = "GMLJP2 box of the file"; }
			if (!string.IsNullOrEmpty(c) && crs.Length == 0) { crs = c; crsBasis = "GMLJP2 box of the file"; }
		}
		if (placement == null && sc.Placement.HasValue) { placement = sc.Placement; f.PlacementBasis = sc.PlacementBasis; }
		if (crs.Length == 0 && sc.Crs.Length > 0) { crs = sc.Crs; crsBasis = sc.CrsBasis; }
		bool assumed = false;
		if (crs.Length == 0 && !string.IsNullOrWhiteSpace(o.JobCrs)) { crs = o.JobCrs; crsBasis = "job coordinate system (the file states none)"; assumed = true; }
		f.Crs = crs;
		f.CrsBasis = crsBasis;
		f.CrsAssumed = assumed;
		if (placement.HasValue)
		{
			Affine a = placement.Value;
			f.Georeferenced = true;
			f.CellX = Math.Abs(a.A);
			f.CellY = Math.Abs(a.E);
			f.Rotated = !(Math.Abs(a.B) < 1e-12 * Math.Abs(a.A) && Math.Abs(a.D) < 1e-12 * Math.Abs(a.E));
		}
		// ---- values: no-data, unit, scale, range ----
		if (f.NoDataRaw.Count == 0 && sc.NoData.Count > 0) { f.NoDataRaw.AddRange(sc.NoData); f.NoDataBasis = sc.NoDataBasis; }
		foreach (double d in sc.ExcludedFromStatistics) if (!f.NoDataRaw.Contains(d)) f.ExcludedRaw.Add(d);
		f.ExcludedBasis = sc.ExcludedBasis;
		if (sc.Scale.HasValue) { f.Scale = sc.Scale.Value; f.Offset = sc.Offset ?? 0.0; f.ScaleBasis = sc.ScaleBasis; }
		if (sc.VerticalUnitToMetre.HasValue)
		{
			f.VerticalUnit = sc.VerticalUnitName;
			f.VerticalUnitToMetre = sc.VerticalUnitToMetre;
			f.VerticalUnitBasis = sc.VerticalUnitBasis;
		}
		f.VerticalDatum = sc.VerticalDatum;
		if (sc.StatMin.HasValue && sc.StatMax.HasValue)
		{
			f.ValueMin = sc.StatMin.Value * f.Scale + f.Offset;
			f.ValueMax = sc.StatMax.Value * f.Scale + f.Offset;
			f.ValueRangeBasis = "statistics beside the file";
		}
		else if (sc.Vat != null)
		{
			double lo = sc.Vat.ValueMin, hi = sc.Vat.ValueMax;
			foreach (double d in f.NoDataRaw.Concat(f.ExcludedRaw)) if (d == hi) hi = double.NaN;
			f.ValueMin = lo * f.Scale + f.Offset;
			f.ValueMax = (double.IsNaN(hi) ? sc.Vat.ValueMax : hi) * f.Scale + f.Offset;
			f.ValueRangeBasis = "value table beside the file";
		}
		f.StepMetres = Math.Abs(f.Scale) * (f.VerticalUnitToMetre ?? 1.0);
		// ---- what the values are ----
		Classify(f, sc, ct);
		// ---- the grid and the view ----
		if (o.Probe && (!f.Georeferenced || f.Rotated))
		{
			// describing a file in a list: what it is is known even when it has no usable position
			Shared shp = new Shared { Image = img };
			GridInfo none = new GridInfo(0, 0, 1, -1, cs.Width, cs.Height, -9999f, crs, o.JobVertical ?? "");
			return new Jp2ElevationSource(shp, band, 0, 0, 0, none, new SourceProvenance(new[] { path }, new[] { "" }, new Dictionary<string, string>()), f, new double[0], f.Scale, f.Offset);
		}
		if (!f.Georeferenced)
		{
			throw new TerraException(Messages.E201(path + ": a JPEG 2000 raster without a position (no GeoJP2 or GMLJP2 box, no world file, no .aux.xml GeoTransform)"));
		}
		if (f.Rotated)
		{
			throw new TerraException(Messages.E110("a rotated or sheared JPEG 2000 raster (it has to be re-gridded north-up first)", path));
		}
		if (cs.SubsamplingX(band) != 1 || cs.SubsamplingY(band) != 1) throw new TerraException(Messages.E110("a JPEG 2000 raster whose height band is sub-sampled", path));
		Affine pl = placement.Value;
		string sha = o.Sha256;
		if (sha == null && !o.Probe) sha = HashOf(path, o.Progress);
		Dictionary<string, string> notes2 = new Dictionary<string, string>(StringComparer.Ordinal);
		foreach (SidecarUse u in f.Sidecars) notes2["sidecar." + System.IO.Path.GetFileName(u.Path)] = u.Role + ": " + u.Detail;
		string vertical = VerticalCode(f, o.JobVertical, notes2);
		float nodata = -9999f;
		Shared sh = new Shared { Image = img };
		if (o.Area != null && !string.IsNullOrWhiteSpace(o.JobCrs) && crs.Length > 0 && !string.Equals(o.JobCrs.Trim(), crs.Trim(), StringComparison.OrdinalIgnoreCase) && !assumed)
		{
			f.Notes.Add("the area you chose is in " + o.JobCrs + " and this raster is in " + crs + ": the area is not used to cut the raster, which is read as a whole overview");
			o = new Jp2OpenOptions { JobCrs = o.JobCrs, JobVertical = o.JobVertical, Area = null, MarginCells = o.MarginCells, CellBudget = o.CellBudget, WholeRasterCellBudget = o.WholeRasterCellBudget, MinReduction = o.MinReduction, Band = o.Band, Progress = o.Progress, IndexCacheFolder = o.IndexCacheFolder, Sha256 = o.Sha256, Probe = o.Probe, Threads = o.Threads };
		}
		(int reduce, int c0, int r0, int cols, int rows, bool outside) = ChooseView(cs, pl, o, f);
		f.Reduction = reduce;
		f.CellBudget = (o.Area != null && !outside) ? o.CellBudget : o.WholeRasterCellBudget;
		f.ViewCols = cols;
		f.ViewRows = rows;
		f.AreaGiven = o.Area != null;
		f.OutsideArea = outside;
		double step = 1 << reduce;
		// reduced sample k (relative to the reduced origin) is the full-resolution cell k * 2^reduce - offset
		int refX = cs.OriginX, refY = cs.OriginY;
		long fullX = (long)(Terra.IO.Jp2.GeoMath.Ceil2(refX, reduce) + c0) * (1L << reduce) - refX;
		long fullY = (long)(Terra.IO.Jp2.GeoMath.Ceil2(refY, reduce) + r0) * (1L << reduce) - refY;
		double x0 = pl.A * fullX + pl.B * fullY + pl.C;
		double y0 = pl.D * fullX + pl.E * fullY + pl.F;
		GridInfo info = new GridInfo(x0, y0, pl.A * step, pl.E * step, cols, rows, nodata, crs, vertical);
		SourceProvenance prov = new SourceProvenance(new[] { path }, new[] { sha ?? "" }, notes2);
		List<double> nd = f.NoDataRaw.Concat(f.ExcludedRaw).ToList();
		return new Jp2ElevationSource(sh, band, reduce, c0, r0, info, prov, f, nd.ToArray(), f.Scale, f.Offset);
	}

	private static string HashOf(string path, Action<double> progress)
	{
		FileInfo fi = new FileInfo(path);
		string key = path + "|" + fi.Length.ToString(CultureInfo.InvariantCulture) + "|" + fi.LastWriteTimeUtc.Ticks.ToString(CultureInfo.InvariantCulture);
		lock (HashCache)
		{
			if (HashCache.TryGetValue(key, out string h)) return h;
		}
		string sha = Hashing.Sha256File(path, progress);
		lock (HashCache) HashCache[key] = sha;
		return sha;
	}

	private static string VerticalCode(Jp2Facts f, string jobVertical, Dictionary<string, string> notes)
	{
		if (!f.VerticalUnitToMetre.HasValue) return jobVertical ?? "";
		double u = f.VerticalUnitToMetre.Value;
		string datum = f.VerticalDatum;
		string up = System.Text.RegularExpressions.Regex.Replace(datum.ToUpperInvariant(), "[^A-Z0-9]", "", System.Text.RegularExpressions.RegexOptions.CultureInvariant);
		bool navd = up.Contains("NAVD88") || up.Contains("NORTHAMERICANVERTICALDATUMOF1988");
		bool metre = Math.Abs(u - 1.0) < 1e-12;
		bool usft = Math.Abs(u - 1200.0 / 3937.0) < 1e-12;
		bool ft = Math.Abs(u - 0.3048) < 1e-12;
		if (navd && metre) return "EPSG:5703";
		if (navd && usft) return "EPSG:6360";
		if (navd && ft) return "EPSG:8228";
		if (!string.IsNullOrEmpty(jobVertical))
		{
			// the user's height system says the datum; the unit of the file is stated by a file beside it: the two have to agree
			Terra.Geodesy.ICrs vc = Terra.Geodesy.ModelCrs.TryResolve(jobVertical);
			if (vc is Terra.Geodesy.VerticalCrs v && Math.Abs(v.UnitToMetre - u) > 1e-9)
			{
				f.VerticalConflict = "the height system you gave (" + jobVertical + ") counts in a different unit; the unit stated beside the file is used";
			}
			else return jobVertical;
		}
		string name = datum.Length > 0 ? datum : "height";
		string unitName = metre ? "metre" : (usft ? "US survey foot" : (ft ? "foot" : "unit"));
		return "VERT_CS[\"" + name.Replace("\"", "") + " (" + unitName + ")\",VERT_DATUM[\"" + name.Replace("\"", "") + "\",2005],UNIT[\"" + unitName + "\"," + u.ToString("R", CultureInfo.InvariantCulture) + "]]";
	}

	/// <summary>Chooses the reduction level and the view window: the area chosen (with a margin) or the whole raster, at the finest detail whose cell count is within the budget.</summary>
	private static (int reduce, int c0, int r0, int cols, int rows, bool outside) ChooseView(J2kCodestream cs, Affine pl, Jp2OpenOptions o, Jp2Facts f)
	{
		int maxRed = cs.MaxReduction;
		int reduce = Math.Max(0, Math.Min(o.MinReduction, maxRed));
		double fx0 = 0, fy0 = 0, fx1 = cs.Width, fy1 = cs.Height; // full-resolution cell index range wanted
		bool outside = false;
		if (o.Area != null && o.Area.Length == 4)
		{
			double[] xs = { o.Area[0], o.Area[2], o.Area[0], o.Area[2] };
			double[] ys = { o.Area[1], o.Area[1], o.Area[3], o.Area[3] };
			double cmin = double.MaxValue, cmax = double.MinValue, rmin = double.MaxValue, rmax = double.MinValue;
			for (int i = 0; i < 4; i++)
			{
				(double c, double r) = pl.ToPixel(xs[i], ys[i]);
				cmin = Math.Min(cmin, c); cmax = Math.Max(cmax, c); rmin = Math.Min(rmin, r); rmax = Math.Max(rmax, r);
			}
			fx0 = Math.Floor(cmin) - o.MarginCells; fx1 = Math.Ceiling(cmax) + 1 + o.MarginCells;
			fy0 = Math.Floor(rmin) - o.MarginCells; fy1 = Math.Ceiling(rmax) + 1 + o.MarginCells;
			if (fx1 <= 0 || fy1 <= 0 || fx0 >= cs.Width || fy0 >= cs.Height) outside = true;
			fx0 = Math.Max(0, fx0); fy0 = Math.Max(0, fy0); fx1 = Math.Min(cs.Width, fx1); fy1 = Math.Min(cs.Height, fy1);
			if (outside) { fx0 = 0; fy0 = 0; fx1 = cs.Width; fy1 = cs.Height; }
		}
		long budget = (o.Area != null && !outside) ? o.CellBudget : o.WholeRasterCellBudget;
		while (true)
		{
			(int c0, int r0, int cols, int rows) = Window(fx0, fy0, fx1, fy1, reduce);
			if ((long)cols * rows <= budget || reduce >= maxRed || reduce >= 24)
			{
				if (cols < 1 || rows < 1)
				{
					c0 = 0; r0 = 0; cols = Math.Max(1, cs.ComponentWidth(0, reduce)); rows = Math.Max(1, cs.ComponentHeight(0, reduce));
				}
				return (reduce, c0, r0, cols, rows, outside);
			}
			reduce++;
		}
	}

	private static (int c0, int r0, int cols, int rows) Window(double fx0, double fy0, double fx1, double fy1, int reduce)
	{
		double s = 1 << reduce;
		int c0 = (int)Math.Floor(fx0 / s), r0 = (int)Math.Floor(fy0 / s);
		int c1 = (int)Math.Ceiling(fx1 / s), r1 = (int)Math.Ceiling(fy1 / s);
		return (c0, r0, Math.Max(0, c1 - c0), Math.Max(0, r1 - r0));
	}

	private static void Classify(Jp2Facts f, Jp2Sidecars sc, Jp2Container ct)
	{
		List<string> why = new List<string>();
		bool heights = false;
		if (f.HasPalette)
		{
			f.Kind = Jp2ValueKind.Classes;
			f.KindWhy = "the file stores colours through a palette: its values are indexes, not heights";
			return;
		}
		if (sc.Vat != null && sc.Vat.OneRowPerWholeValue && sc.Vat.Rows > 64)
		{
			heights = true;
			why.Add("the value table beside it has one row for each whole value from " + G(sc.Vat.ValueMin) + " to " + G(sc.Vat.ValueMax) + " (" + N(sc.Vat.Rows) + " rows)" + (sc.Vat.ConversionField.Length > 0 ? ", with a " + sc.Vat.ConversionField + " column equal to the value times " + sc.Vat.ConversionRatio.Value.ToString("0.#####", CultureInfo.InvariantCulture) : ""));
		}
		if (sc.DescribedAsHeights)
		{
			heights = true;
			why.Add("the metadata describes the values as \"" + sc.ValueDescription + "\"");
		}
		if (sc.SourceType == "discrete" && !heights)
		{
			f.Kind = Jp2ValueKind.Classes;
			f.KindWhy = "the metadata says the values are discrete (classes)";
			return;
		}
		if (sc.Vat != null && !heights)
		{
			if (sc.Vat.Rows <= 64 || !sc.Vat.OneRowPerWholeValue)
			{
				f.Kind = sc.Vat.Rows <= 64 ? Jp2ValueKind.Classes : Jp2ValueKind.Uncertain;
				f.KindWhy = "a value attribute table with " + N(sc.Vat.Rows) + " rows sits beside it" + (sc.Vat.Rows <= 64 ? ": a table of a few classes" : ", and nothing says the values are heights");
				return;
			}
		}
		f.Kind = heights ? Jp2ValueKind.Heights : Jp2ValueKind.Uncertain;
		f.KindWhy = string.Join("; ", why);
	}

	private static string G(double v) => v.ToString("0.######", CultureInfo.InvariantCulture);
	private static string N(long v) => v.ToString("N0", CultureInfo.InvariantCulture);

	/// <summary>
	/// Samples the view (a few strips, at most about a million cells) to measure the share of no-data, the value range, and how many distinct values there are; decides "whole units", and, where the metadata
	/// is silent, "classes" for a raster of a few distinct values. Called once after opening (the audit does it).
	/// </summary>
	public void Sample()
	{
		Jp2Facts f = Facts;
		int cols = Info.Cols, rows = Info.Rows;
		long total = (long)cols * rows;
		int strips = (int)Math.Max(1, Math.Min(8, total / 4096));
		int stripRows = (int)Math.Max(1, Math.Min(rows, 1_000_000L / Math.Max(1, cols) / strips));
		HashSet<long> distinct = new HashSet<long>();
		long cells = 0, nodata = 0;
		double lo = double.MaxValue, hi = double.MinValue;
		bool integral = true;
		float[] buf = new float[(long)cols * stripRows];
		for (int s = 0; s < strips; s++)
		{
			int r0 = strips == 1 ? 0 : (int)((long)(rows - stripRows) * s / (strips - 1));
			if (r0 < 0) r0 = 0;
			int rr = Math.Min(stripRows, rows - r0);
			Span<float> span = buf.AsSpan(0, cols * rr);
			Read(new GridWindow(0, r0, cols, rr), span);
			foreach (float v in span)
			{
				cells++;
				if (v == Info.NoData) { nodata++; continue; }
				if (v < lo) lo = v;
				if (v > hi) hi = v;
				if (v != Math.Floor(v)) integral = false;
				if (distinct.Count < 100000) distinct.Add(BitConverter.DoubleToInt64Bits(v));
			}
		}
		f.SampledCells = cells;
		f.SampledNoDataShare = cells == 0 ? 0 : (double)nodata / cells;
		f.SampledDistinct = distinct.Count;
		if (!f.ValueMin.HasValue && cells > nodata)
		{
			f.ValueMin = lo;
			f.ValueMax = hi;
			f.ValueRangeBasis = "a sample of " + N(cells) + " cells of what is read";
		}
		bool whole = integral && Math.Abs(f.Scale) >= 1e-12;
		// whole-unit steps matter when one step of the values is a large part of a cell
		double cell = Math.Min(f.CellX, f.CellY) * (LengthUnitsToMetre());
		if (f.Kind != Jp2ValueKind.Classes && cell > 0 && f.StepMetres / cell >= 0.25 && (f.Scale == 1.0 ? whole : true))
		{
			f.WholeUnitSteps = true;
			f.StepMetres = Math.Abs(f.Scale) * (f.VerticalUnitToMetre ?? 1.0);
		}
		if (f.Kind == Jp2ValueKind.Uncertain && cells - nodata > 1000 && distinct.Count > 0 && distinct.Count <= 24 && hi - lo <= 255 && integral)
		{
			f.Kind = Jp2ValueKind.Classes;
			f.KindWhy = "a sample of " + N(cells - nodata) + " cells has only " + distinct.Count + " different values (" + string.Join(", ", distinct.Select(b => BitConverter.Int64BitsToDouble(b)).OrderBy(x => x).Take(12).Select(G)) + (distinct.Count > 12 ? ", ..." : "") + ") and nothing says they are heights";
		}
		else if (f.Kind == Jp2ValueKind.Uncertain && distinct.Count > 64)
		{
			f.KindWhy = "the sample has " + N(distinct.Count) + " different values over " + G(lo) + ".." + G(hi);
		}
	}

	private double LengthUnitsToMetre()
	{
		try
		{
			return Terra.Geodesy.LengthUnits.FactorsOf(Info.Horizontal).Horizontal;
		}
		catch (Exception)
		{
			return 1.0;
		}
	}

	/// <summary>A view of the same raster at another detail or window; shares the open file (the raster closes when the last view is disposed).</summary>
	public Jp2ElevationSource Crop(GridWindow w)
	{
		GridWindow win = w.Intersect(Info.Full);
		if (win.IsEmpty) throw new ArgumentOutOfRangeException(nameof(w), "the window is outside the view");
		_shared.Refs++;
		GridInfo i = Info;
		GridInfo ni = new GridInfo(i.X(win.Col0), i.Y(win.Row0), i.Dx, i.Dy, win.Cols, win.Rows, i.NoData, i.Horizontal, i.Vertical);
		return new Jp2ElevationSource(_shared, _band, _reduce, _col0 + win.Col0, _row0 + win.Row0, ni, Provenance, Facts, _noDataRaw, _scale, _offset);
	}

	public void Read(GridWindow w, Span<float> dest)
	{
		if (dest.Length < w.Count) throw new ArgumentException("destination too small");
		try
		{
			ReadCore(w, dest);
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe("JPEG 2000", Provenance.Paths.Count > 0 ? Provenance.Paths[0] : "", ex));
		}
	}

	private void ReadCore(GridWindow w, Span<float> dest)
	{
		Span<float> d = dest.Slice(0, (int)w.Count);
		d.Fill(Info.NoData);
		GridWindow win = w.Intersect(Info.Full);
		if (win.IsEmpty) return;
		long maxCells = 4L * 1000 * 1000;
		int stripRows = (int)Math.Max(1, Math.Min(win.Rows, maxCells / Math.Max(1, win.Cols)));
		for (int r = 0; r < win.Rows; r += stripRows)
		{
			Cancel.Poll();
			int n = Math.Min(stripRows, win.Rows - r);
			int[] raw = _shared.Image.ReadWindow(_band, _col0 + win.Col0, _row0 + win.Row0 + r, win.Cols, n, _reduce);
			for (int j = 0; j < n; j++)
			{
				long dst = (long)(win.Row0 + r + j - w.Row0) * w.Cols + (win.Col0 - w.Col0);
				long src = (long)j * win.Cols;
				for (int i = 0; i < win.Cols; i++)
				{
					int v = raw[src + i];
					d[(int)(dst + i)] = IsNoData(v) ? Info.NoData : (float)(v * _scale + _offset);
				}
			}
		}
	}

	private bool IsNoData(int v)
	{
		double[] nd = _noDataRaw;
		for (int i = 0; i < nd.Length; i++) if (nd[i] == v) return true;
		return false;
	}

	public void Dispose()
	{
		if (_disposed) return;
		_disposed = true;
		_shared.Release();
	}
}
