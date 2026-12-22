using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

/// <summary>How a JPEG 2000 file, or a file that travels with one, is listed when a folder is read (FixAA).</summary>
internal static class Jp2Ingest
{
	private static readonly Regex ElevationName = new Regex("elev|height|\\bdem\\b|dtm|dsm|\\bmnt\\b|\\bmns\\b|\\bmnh\\b|lidar|terrain|altitude|hauteur|relief|bathy", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	private static readonly string[] SidecarEndings = { ".aux", ".aux.xml", ".xml", ".prj", ".vat.dbf", ".vat.cpg", ".vat.dbf.xml", ".lyr", ".lyrx", ".j2w", ".jp2w", ".jgw", ".wld", ".tfw", ".jpw", ".ovr", ".msk" };

	/// <summary>The item for the file when it is a JPEG 2000 elevation raster or a sidecar of one; null when the ordinary rules apply (a JPEG 2000 photograph, any other file).</summary>
	public static IngestItem? TryClassify(string path, string origin, long length, ReadOnlySpan<byte> head, FileKind kind)
	{
		if (kind == FileKind.Jp2)
		{
			return ClassifyRaster(path, origin, length);
		}
		string lower = Path.GetFileName(path).ToLowerInvariant();
		bool candidate = false;
		foreach (string e in SidecarEndings)
		{
			if (lower.EndsWith(e, StringComparison.Ordinal))
			{
				candidate = true;
				break;
			}
		}
		if (!candidate)
		{
			return null;
		}
		if (Jp2Sidecars.TryGetOwner(path, out string raster, out string role))
		{
			string used = UsedFor(lower);
			return new IngestItem(path, InputKind.WorldFile, "sidecar of " + Path.GetFileName(raster) + " (" + role + (used.Length > 0 ? ": " + used : "") + ")", origin, length);
		}
		return null;
	}

	private static string UsedFor(string lower)
	{
		if (lower.EndsWith(".lyr", StringComparison.Ordinal) || lower.EndsWith(".lyrx", StringComparison.Ordinal)) return "a display style, not read";
		if (lower.EndsWith(".vat.cpg", StringComparison.Ordinal) || lower.EndsWith(".vat.dbf.xml", StringComparison.Ordinal)) return "not needed";
		if (lower.EndsWith(".vat.dbf", StringComparison.Ordinal)) return "read to tell heights from classes";
		if (lower.EndsWith(".aux.xml", StringComparison.Ordinal) || lower.EndsWith(".aux", StringComparison.Ordinal)) return "used for the coordinate system, statistics and no-data value";
		if (lower.EndsWith(".xml", StringComparison.Ordinal)) return "used for the coordinate system, units and no-data value";
		if (lower.EndsWith(".prj", StringComparison.Ordinal)) return "used for the coordinate system";
		return "used for the position of the grid";
	}

	private static IngestItem ClassifyRaster(string path, string origin, long length)
	{
		Jp2Facts f;
		try
		{
			f = Jp2ElevationSource.Describe(path);
		}
		catch (TerraException ex)
		{
			// a raster without a position is still an elevation raster (the area step says where it is); other failures are listed with their reason
			if (ex.Msg.Code == "E201")
			{
				return new IngestItem(path, InputKind.Elevation, "JPEG 2000 raster WITHOUT georeference", origin, length);
			}
			return new IngestItem(path, InputKind.Other, "JPEG 2000 file that cannot be used: " + ex.Msg.Text + " (" + ex.Msg.Evidence + ")", origin, length);
		}
		catch (Exception ex) when (ex is InvalidDataException || ex is NotSupportedException || ex is IOException || ex is InflateLimitException)
		{
			return new IngestItem(path, InputKind.Other, "JPEG 2000 file that cannot be used: " + ex.Message, origin, length);
		}
		bool evidence = f.Kind == Jp2ValueKind.Heights || f.VerticalUnitToMetre.HasValue || f.ValueMin.HasValue || ElevationName.IsMatch(Path.GetFileNameWithoutExtension(path));
		bool elevation = f.Bands == 1 && !f.HasPalette && (f.BitDepth > 8 || f.Signed || evidence);
		if (!elevation)
		{
			return null;
		}
		return new IngestItem(path, InputKind.Elevation, f.Describe(), origin, length);
	}
}
