using System;
using System.IO;
using System.Text;

namespace Terra.IO;

public static class FileDetect
{
	public static FileKind Detect(ReadOnlySpan<byte> h)
	{
		return Detect(h, null);
	}

	public static FileKind Detect(ReadOnlySpan<byte> h, string? path)
	{
		if (Terra.IO.Jp2.Jp2Container.Looks(h))
		{
			return FileKind.Jp2;
		}
		if (h.Length >= 4)
		{
			if (h[0] == 73 && h[1] == 73 && h[2] == 42 && h[3] == 0)
			{
				return FileKind.TiffLittle;
			}
			if (h[0] == 77 && h[1] == 77 && h[2] == 0 && h[3] == 42)
			{
				return FileKind.TiffBig;
			}
			if (h[0] == 73 && h[1] == 73 && h[2] == 43 && h[3] == 0)
			{
				return FileKind.BigTiffLittle;
			}
			if (h[0] == 77 && h[1] == 77 && h[2] == 0 && h[3] == 43)
			{
				return FileKind.BigTiffBig;
			}
			if (h[0] == 76 && h[1] == 65 && h[2] == 83 && h[3] == 70)
			{
				return FileKind.Las;
			}
		}
		if (SurferGridSource.IsSurfer(h))
		{
			return FileKind.Surfer;
		}
		if (HfaSource.IsHfa(h))
		{
			return FileKind.Hfa;
		}
		if (HdrRasterSource.IsHeaderText(h))
		{
			return FileKind.HdrHeader;
		}
		switch (PointCloudReaders.Detect(h))
		{
		case PointFileFormat.Ply:
			return FileKind.Ply;
		case PointFileFormat.Pcd:
			return FileKind.Pcd;
		case PointFileFormat.E57:
			return FileKind.E57;
		default:
		{
			string text = Encoding.ASCII.GetString(h).TrimStart().ToLowerInvariant();
			if (text.StartsWith("ncols") || text.StartsWith("nrows") || text.StartsWith("xllcorner") || text.StartsWith("xllcenter"))
			{
				return FileKind.EsriAscii;
			}
			if (XyzGridSource.LooksLikeXyz(h))
			{
				if (path == null || TextTableSniff.IsLattice(path))
				{
					return FileKind.Xyz;
				}
				return FileKind.XyzPoints;
			}
			if (TextPointCloud.LooksLikePoints(h))
			{
				return FileKind.XyzPoints;
			}
			if (path != null && HdrRasterSource.MatchesHeader(path))
			{
				return FileKind.HdrRaster;
			}
			if (path != null && HgtSource.Looks(path))
			{
				return FileKind.Hgt;
			}
			return FileKind.Unknown;
		}
		}
	}

	public static FileKind DetectFile(string path)
	{
		using FileStream fileStream = File.OpenRead(path);
		byte[] array = new byte[512];
		int length = fileStream.Read(array, 0, array.Length);
		return Detect(array.AsSpan(0, length), path);
	}
}
