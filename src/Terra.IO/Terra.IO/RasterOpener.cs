using System;
using System.IO;
using Terra.Core;

namespace Terra.IO;

public static class RasterOpener
{
	public static bool IsExtraRaster(FileKind k)
	{
		if ((uint)(k - 6) <= 1u || (uint)(k - 12) <= 4u || k == FileKind.Jp2)
		{
			return true;
		}
		return false;
	}

	/// <summary>
	/// Opens an elevation raster. <paramref name="commonTarget"/> is the one map system a job chose for all its geographic grids (see <see cref="WarpedSource.ChooseCommonTarget"/>);
	/// <paramref name="probeOnly"/> returns the grid as the file has it, without re-gridding (the caller disposes it).
	/// </summary>
	public static RasterOpened Open(string path, FileKind kind, string jobCrs, string jobVertical, InputFormatOptions? options = null, string commonTarget = "", bool probeOnly = false, double[]? area = null, Action<double>? progress = null)
	{
		try
		{
			return OpenCore(path, kind, jobCrs, jobVertical, options, commonTarget, probeOnly, area, progress);
		}
		catch (Exception ex) when (!ReaderGuard.IsPassThrough(ex))
		{
			throw new TerraException(ReaderGuard.Describe(Name(kind), path, ex));
		}
	}

	private static RasterOpened OpenCore(string path, FileKind kind, string jobCrs, string jobVertical, InputFormatOptions? options, string commonTarget, bool probeOnly, double[]? area = null, Action<double>? progress = null)
	{
		if (kind == FileKind.Jp2)
		{
			return OpenJp2(path, jobCrs, jobVertical, options ?? new InputFormatOptions(), commonTarget, probeOnly, area, progress);
		}
		if (options == null)
		{
			options = new InputFormatOptions();
		}
		if (kind == FileKind.HdrHeader)
		{
			path = HdrRasterSource.FindDataFile(path) ?? throw new TerraException(Messages.E101(path + ": this is a raster header; its data file was not found beside it"));
		}
		IElevationSource elevationSource;
		string format;
		string crsBasis;
		bool crsAssumed;
		switch (kind)
		{
		case FileKind.EsriAscii:
		{
			(string crs, string basis, bool assumed) tuple2 = SidecarCrs(path, jobCrs);
			string item4 = tuple2.crs;
			string item5 = tuple2.basis;
			bool item6 = tuple2.assumed;
			elevationSource = new AsciiGridSource(path, item4, jobVertical);
			format = "Esri ASCII grid";
			crsBasis = item5;
			crsAssumed = item6;
			break;
		}
		case FileKind.Xyz:
		{
			(string crs, string basis, bool assumed) tuple = SidecarCrs(path, jobCrs);
			string item = tuple.crs;
			string item2 = tuple.basis;
			bool item3 = tuple.assumed;
			elevationSource = new XyzGridSource(path, new XyzOptions
			{
				Horizontal = item,
				Vertical = jobVertical,
				Delimiter = ParseDelimiter(options.TextDelimiter)
			});
			format = "XYZ text lattice";
			crsBasis = item2;
			crsAssumed = item3;
			break;
		}
		case FileKind.HdrRaster:
		case FileKind.HdrHeader:
		{
			IElevationSource elevationSource5 = (elevationSource = new HdrRasterSource(path, options, jobCrs, jobVertical));
			format = ((HdrRasterSource)elevationSource5).FormatName;
			crsBasis = ((HdrRasterSource)elevationSource5).CrsBasis;
			crsAssumed = ((HdrRasterSource)elevationSource5).CrsAssumed;
			break;
		}
		case FileKind.Surfer:
		{
			IElevationSource elevationSource4 = (elevationSource = new SurferGridSource(path, jobCrs, jobVertical));
			format = ((SurferGridSource)elevationSource4).FormatName;
			crsBasis = ((SurferGridSource)elevationSource4).CrsBasis;
			crsAssumed = ((SurferGridSource)elevationSource4).CrsAssumed;
			break;
		}
		case FileKind.Hfa:
		{
			IElevationSource elevationSource3 = (elevationSource = new HfaSource(path, options, jobCrs, jobVertical));
			format = ((HfaSource)elevationSource3).FormatName;
			crsBasis = ((HfaSource)elevationSource3).CrsBasis;
			crsAssumed = ((HfaSource)elevationSource3).CrsAssumed;
			break;
		}
		case FileKind.Hgt:
		{
			IElevationSource elevationSource2 = (elevationSource = new HgtSource(path, options));
			format = ((HgtSource)elevationSource2).FormatName;
			crsBasis = ((HgtSource)elevationSource2).CrsBasis;
			crsAssumed = false;
			break;
		}
		default:
			throw new TerraException(Messages.E101(path + ": not an elevation raster this reader handles"));
		}
		string horizontal = elevationSource.Info.Horizontal;
		string regrid = null;
		if (probeOnly)
		{
			return new RasterOpened(elevationSource, format, crsAssumed, crsBasis, null, horizontal);
		}
		try
		{
			GridInfo info = elevationSource.Info;
			bool num = WarpedSource.IsGeographic(info.Horizontal);
			bool flag = Math.Abs(Math.Abs(info.Dx) - Math.Abs(info.Dy)) > 1E-09 * Math.Abs(info.Dx);
			if (num || flag)
			{
				string text = (num && !string.IsNullOrWhiteSpace(commonTarget) && string.IsNullOrWhiteSpace(options.RegridCrs)) ? commonTarget : WarpedSource.ChooseTarget(info, options.RegridCrs);
				double step = ((options.RegridStep > 0.0) ? options.RegridStep : WarpedSource.ChooseStep(info, text));
				regrid = ((WarpedSource)(elevationSource = new WarpedSource(elevationSource, text, step))).Description;
			}
		}
		catch
		{
			if (elevationSource is IDisposable disposable)
			{
				disposable.Dispose();
			}
			throw;
		}
		return new RasterOpened(elevationSource, format, crsAssumed, crsBasis, regrid, horizontal);
	}

	/// <summary>
	/// A JPEG 2000 elevation raster: opened for the area asked for (or as an overview of the whole raster), sampled, and judged: a raster of classes is refused, a raster of heights goes on through the same
	/// re-gridding rules as every other raster.
	/// </summary>
	private static RasterOpened OpenJp2(string path, string jobCrs, string jobVertical, InputFormatOptions options, string commonTarget, bool probeOnly, double[]? area, Action<double>? progress)
	{
		Jp2ElevationSource src = Jp2ElevationSource.Open(path, new Jp2OpenOptions { JobCrs = jobCrs, JobVertical = jobVertical, Area = area, Band = options.Band, Probe = probeOnly, Progress = progress, CellBudget = 25L * 1000 * 1000, WholeRasterCellBudget = 4L * 1000 * 1000 });
		try
		{
			Jp2Facts facts = src.Facts;
			if (!probeOnly)
			{
				if (!facts.OutsideArea)
				{
					src.Sample();
				}
				if (facts.Kind == Jp2ValueKind.Classes)
				{
					throw new TerraException(new Msg("E110", Severity.Block, "This raster looks like classes, not heights.", Path.GetFileName(path) + ": " + facts.KindWhy, "Choose an elevation raster (a DEM or DTM), or the point cloud it was made from."));
				}
			}
			if (probeOnly || facts.OutsideArea)
			{
				return new RasterOpened(src, "JPEG 2000 raster", facts.CrsAssumed, facts.CrsBasis, null, src.Info.Horizontal) { Jp2 = facts, OutsideArea = facts.OutsideArea };
			}
			IElevationSource source = src;
			string regrid = null;
			GridInfo info = src.Info;
			bool geographic = WarpedSource.IsGeographic(info.Horizontal);
			bool uneven = Math.Abs(Math.Abs(info.Dx) - Math.Abs(info.Dy)) > 1E-09 * Math.Abs(info.Dx);
			if (geographic || uneven)
			{
				string target = (geographic && !string.IsNullOrWhiteSpace(commonTarget) && string.IsNullOrWhiteSpace(options.RegridCrs)) ? commonTarget : WarpedSource.ChooseTarget(info, options.RegridCrs);
				double step = (options.RegridStep > 0.0) ? options.RegridStep : WarpedSource.ChooseStep(info, target);
				source = new WarpedSource(src, target, step);
				regrid = ((WarpedSource)source).Description;
			}
			return new RasterOpened(source, "JPEG 2000 raster", facts.CrsAssumed, facts.CrsBasis, regrid, info.Horizontal) { Jp2 = facts };
		}
		catch
		{
			src.Dispose();
			throw;
		}
	}

	private static char? ParseDelimiter(string spec)
	{
		string text = (spec ?? "auto").Trim().ToLowerInvariant();
		switch (text)
		{
		case "auto":
		case "":
			return null;
		case "comma":
		case ",":
			return ',';
		case ";":
		case "semicolon":
			return ';';
		case "tab":
			return '\t';
		case "space":
			return ' ';
		default:
			if (text.Length == 1)
			{
				return text[0];
			}
			return null;
		}
	}

	private static (string crs, string basis, bool assumed) SidecarCrs(string path, string jobCrs)
	{
		string[] array = new string[2]
		{
			path + ".prj",
			Path.ChangeExtension(path, ".prj")
		};
		foreach (string path2 in array)
		{
			if (File.Exists(path2))
			{
				string text = CrsText.ToEpsg(File.ReadAllText(path2));
				if (text.Length > 0)
				{
					return (crs: text, basis: ".prj sidecar", assumed: false);
				}
			}
		}
		return (crs: jobCrs, basis: "job CRS (the file states none)", assumed: true);
	}

	public static string Describe(string path, FileKind kind)
	{
		try
		{
			RasterOpened rasterOpened = Open(path, kind, "", "", new InputFormatOptions(), "", probeOnly: true);
			try
			{
				GridInfo info = rasterOpened.Source.Info;
				return rasterOpened.Format + ((rasterOpened.Regrid != null) ? (", re-gridded to " + info.Cols + " x " + info.Rows + " nodes") : "");
			}
			finally
			{
				(rasterOpened.Source as IDisposable)?.Dispose();
			}
		}
		catch (TerraException ex)
		{
			return $"{Name(kind)} that cannot be used: {ex.Msg.Text} ({ex.Msg.Evidence})";
		}
	}

	public static string Name(FileKind k)
	{
		switch (k)
		{
		case FileKind.Surfer:
			return "Surfer grid";
		case FileKind.Hfa:
			return "Erdas Imagine raster";
		case FileKind.Hgt:
			return "SRTM HGT tile";
		case FileKind.HdrRaster:
		case FileKind.HdrHeader:
			return "raster with header";
		case FileKind.Jp2:
			return "JPEG 2000 raster";
		case FileKind.EsriAscii:
			return "Esri ASCII grid";
		case FileKind.Xyz:
			return "XYZ lattice";
		default:
			return k.ToString();
		}
	}
}
