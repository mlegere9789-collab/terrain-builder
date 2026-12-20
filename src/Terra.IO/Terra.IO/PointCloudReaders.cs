using System;
using System.IO;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class PointCloudReaders
{
	public static PointFileFormat Detect(ReadOnlySpan<byte> h)
	{
		if (h.Length >= 4 && h[0] == 76 && h[1] == 65 && h[2] == 83 && h[3] == 70)
		{
			return PointFileFormat.Las;
		}
		if (h.Length >= 4 && h[0] == 112 && h[1] == 108 && h[2] == 121 && (h[3] == 10 || (h[3] == 13 && h.Length > 4 && h[4] == 10)))
		{
			return PointFileFormat.Ply;
		}
		if (h.Length >= 8 && Encoding.ASCII.GetString(h.Slice(0, 8)) == "ASTM-E57")
		{
			return PointFileFormat.E57;
		}
		if (IsPcdHead(h))
		{
			return PointFileFormat.Pcd;
		}
		return PointFileFormat.None;
	}

	private static bool IsPcdHead(ReadOnlySpan<byte> h)
	{
		if (h.Length < 8)
		{
			return false;
		}
		string @string = Encoding.ASCII.GetString(h.Slice(0, Math.Min(h.Length, 512)));
		if (@string.StartsWith("# .PCD", StringComparison.Ordinal))
		{
			return true;
		}
		if (@string.StartsWith("VERSION", StringComparison.Ordinal) && @string.Contains("\nFIELDS "))
		{
			return true;
		}
		return false;
	}

	public static PointFileFormat DetectFile(string path)
	{
		byte[] array = new byte[512];
		int length;
		using (FileStream fileStream = File.OpenRead(path))
		{
			length = fileStream.Read(array, 0, array.Length);
		}
		PointFileFormat pointFileFormat = Detect(array.AsSpan(0, length));
		if (pointFileFormat != 0)
		{
			return pointFileFormat;
		}
		if (FileDetect.Detect(array.AsSpan(0, length), path) != FileKind.XyzPoints)
		{
			return PointFileFormat.None;
		}
		return PointFileFormat.Text;
	}

	public static IPointCloudSource Open(string path, InputFormatOptions? options = null)
	{
		return DetectFile(path) switch
		{
			PointFileFormat.Las => PointCloudFile.Open(path), 
			PointFileFormat.Ply => new PlyPointCloud(path, options), 
			PointFileFormat.Pcd => new PcdPointCloud(path, options), 
			PointFileFormat.E57 => new E57PointCloud(path, options), 
			PointFileFormat.Text => new TextPointCloud(path, options), 
			_ => throw new TerraException(Messages.E101(path + ": not a point-cloud file")), 
		};
	}
}
