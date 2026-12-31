using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;

namespace Terra.Audit;

/// <summary>
/// What a first look at a point cloud or a raster gives the data list of the wizard (FixZ): what the file is, how many points, WHERE its numbers lie (to suggest a coordinate system), the coordinate system it states
/// and whether the library knows it, whether any point is classified. It reads the header and a few thousand points, never the whole file (except for a header that states no extent: then once, see
/// <see cref="PointCloudFile.MeasureBoundsIfSuspect"/>).
/// </summary>
public sealed record DataProbeResult(string Format, long Points, double[]? Extent, string Crs, string CrsName, bool CrsMissing, bool CrsUnknown, string UnitId, bool AllUnclassified, string ReadError)
{
	/// <summary>True for a text point cloud that states no system in itself: only a file beside it can (fix round AH).</summary>
	public bool CrsFromSideOnly { get; init; }
}

public static class DataProbe
{
	/// <summary>How many points are looked at to tell whether anything is classified.</summary>
	public const int ClassSample = 5000;

	/// <summary>A point-cloud file (LAS, LAZ, COPC, PLY, PCD, E57 or a text table of points).</summary>
	public static DataProbeResult Cloud(string path, InputFormatOptions? options = null, CancellationToken ct = default(CancellationToken))
	{
		try
		{
			using IPointCloudSource src = PointCloudReaders.Open(path, options ?? new InputFormatOptions());
			string format = src.FormatName;
			if (src is PointCloudFile las)
			{
				las.MeasureBoundsIfSuspect(ct);
				format = (las.IsCopc ? "COPC" : (las.IsCompressed ? "LAZ" : "LAS")) + " " + las.Header.VersionMajor.ToString(CultureInfo.InvariantCulture) + "." + las.Header.VersionMinor.ToString(CultureInfo.InvariantCulture) + " point cloud";
			}
			else
			{
				format += " point cloud";
			}
			PointBounds b = src.Bounds;
			double[]? extent = (b.MaxX >= b.MinX && !(b.MinX == 0.0 && b.MaxX == 0.0 && b.MinY == 0.0 && b.MaxY == 0.0)) ? new[] { b.MinX, b.MaxX, b.MinY, b.MaxY, b.MinZ, b.MaxZ } : null;
			bool allZero = false;
			if (src.HasClassification && src.PointCount > 0)
			{
				PointSet sample = src.Read(new PointQuery { MaxPoints = ClassSample, ExcludeWithheld = false }, ct);
				allZero = sample.Count > 0 && Enumerable.Range(0, sample.Count).All(i => sample.Class[i] == 0);
			}
			string crs = src.Crs ?? "";
			string vertical = src.Vertical ?? "";
			return Resolve(format, src.PointCount, extent, crs, vertical, allZero) with { CrsFromSideOnly = src is TextPointCloud && src.CrsBasis != "comment line in the file" };
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			return new DataProbeResult("", 0L, null, "", "", CrsMissing: false, CrsUnknown: false, "", AllUnclassified: false, OneSentence(ex));
		}
	}

	/// <summary>An elevation raster: the extent from the header of a GeoTIFF, from the grid of the other formats.</summary>
	public static DataProbeResult Raster(string path, FileKind kind, string statusCrs, InputFormatOptions? options = null)
	{
		try
		{
			double[]? extent = null;
			string crs = statusCrs ?? "";
			string format = "elevation grid";
			if ((uint)(kind - 1) <= 3u)
			{
				using FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
				RasterHeader h = GeoTiffSource.ParseHeader(fs, allowRgb: true).Item1;
				format = "GeoTIFF elevation grid, " + h.Width.ToString(CultureInfo.InvariantCulture) + " x " + h.Height.ToString(CultureInfo.InvariantCulture) + " nodes";
				if (h.HasGeoref && h.Affine == null && h.ScaleX != 0.0 && h.ScaleY != 0.0)
				{
					double x0 = h.TieX - h.TieI * h.ScaleX;
					double y1 = h.TieY + h.TieJ * h.ScaleY;
					double x1 = x0 + h.Width * h.ScaleX;
					double y0 = y1 - h.Height * h.ScaleY;
					extent = new[] { Math.Min(x0, x1), Math.Max(x0, x1), Math.Min(y0, y1), Math.Max(y0, y1), 0.0, 0.0 };
				}
				if (crs.Length == 0)
				{
					crs = (h.CrsCode ?? "").Trim();
				}
			}
			else if (RasterOpener.IsExtraRaster(kind))
			{
				RasterOpened opened = RasterOpener.Open(path, kind, "", "", options ?? new InputFormatOptions(), "", probeOnly: true);
				try
				{
					GridInfo g = opened.Source.Info;
					format = opened.Format + ", " + g.Cols.ToString(CultureInfo.InvariantCulture) + " x " + g.Rows.ToString(CultureInfo.InvariantCulture) + " nodes";
					double x1 = g.X0 + g.Cols * g.Dx;
					double y1 = g.Y0 + g.Rows * g.Dy;
					extent = new[] { Math.Min(g.X0, x1), Math.Max(g.X0, x1), Math.Min(g.Y0, y1), Math.Max(g.Y0, y1), 0.0, 0.0 };
					if (crs.Length == 0)
					{
						crs = g.Horizontal ?? "";
					}
				}
				finally
				{
					(opened.Source as IDisposable)?.Dispose();
				}
			}
			return Resolve(format, 0L, extent, crs, "", allUnclassified: false);
		}
		catch (OperationCanceledException)
		{
			throw;
		}
		catch (Exception ex)
		{
			return new DataProbeResult("", 0L, null, "", "", CrsMissing: false, CrsUnknown: false, "", AllUnclassified: false, OneSentence(ex));
		}
	}

	private static DataProbeResult Resolve(string format, long points, double[]? extent, string crs, string vertical, bool allUnclassified)
	{
		string text = (crs ?? "").Trim();
		bool missing = text.Length == 0;
		bool unknown = false;
		string name = "";
		string unit = "";
		if (!missing)
		{
			ICrs? known = ModelCrs.TryResolve(text);
			if (known == null)
			{
				unknown = true;
			}
			else
			{
				ICrs h = known is CompoundCrs c ? c.Horizontal : known;
				name = known.Name;
				if (h is Terra.Geodesy.GeographicCrs)
				{
					// angles: the plan coordinates are degrees; a point cloud in them is rare and the unit field means nothing
					unit = "";
				}
				else
				{
					unit = VerticalUnitChoice.DefaultFor(text);
				}
			}
		}
		return new DataProbeResult(format, points, extent, text, name, missing, unknown, unit, allUnclassified, "");
	}

	/// <summary>One sentence for the person from an exception of a reader: its own text up to the first full stop, never a stack trace or a type name.</summary>
	public static string OneSentence(Exception ex)
	{
		string text = ex is TerraException te ? te.Msg.Text : PlainReason.Of(ex);
		text = (text ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim();
		if (text.Length == 0)
		{
			text = "the reader stopped without saying why";
		}
		int dot = text.IndexOf(". ", StringComparison.Ordinal);
		if (dot > 0)
		{
			text = text.Substring(0, dot);
		}
		text = text.TrimEnd('.');
		return char.ToUpperInvariant(text[0]) + text.Substring(1) + ".";
	}
}
