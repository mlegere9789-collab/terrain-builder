using System;
using System.IO;
using Terra.Core;

namespace Terra.IO.Imaging;

public static class Raster
{
	public static string Detect(ReadOnlySpan<byte> h)
	{
		if (h.Length >= 3 && h[0] == byte.MaxValue && h[1] == 216 && h[2] == byte.MaxValue)
		{
			return "jpeg";
		}
		if (h.Length >= 8 && h[0] == 137 && h[1] == 80 && h[2] == 78 && h[3] == 71)
		{
			return "png";
		}
		if (h.Length >= 2 && h[0] == 66 && h[1] == 77)
		{
			return "bmp";
		}
		if (h.Length >= 6 && h[0] == 71 && h[1] == 73 && h[2] == 70)
		{
			return "gif";
		}
		if (h.Length >= 4 && ((h[0] == 73 && h[1] == 73 && (h[2] == 42 || h[2] == 43) && h[3] == 0) || (h[0] == 77 && h[1] == 77 && h[2] == 0 && (h[3] == 42 || h[3] == 43))))
		{
			return "tiff";
		}
		if (h.Length >= 8 && h[0] == 0 && h[1] == 0 && h[2] == 0 && h[3] == 12 && h[4] == 106 && h[5] == 80 && h[6] == 32 && h[7] == 32)
		{
			return "jp2";
		}
		if (h.Length >= 4 && h[0] == byte.MaxValue && h[1] == 79 && h[2] == byte.MaxValue && h[3] == 81)
		{
			return "j2k";
		}
		if (h.Length >= 12 && h[0] == 82 && h[1] == 73 && h[2] == 70 && h[3] == 70 && h[8] == 87 && h[9] == 69 && h[10] == 66 && h[11] == 80)
		{
			return "webp";
		}
		return "";
	}

	public static bool IsImage(ReadOnlySpan<byte> h)
	{
		return Detect(h).Length > 0;
	}

	public static IRasterSource Open(string path)
	{
		if (!File.Exists(path))
		{
			throw new TerraException(Messages.E101("missing photo " + path));
		}
		FileStream fileStream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 65536, FileOptions.RandomAccess);
		try
		{
			return Open(fileStream, path);
		}
		catch
		{
			fileStream.Dispose();
			throw;
		}
	}

	public static IRasterSource Open(Stream fs, string name)
	{
		Stream fs2 = fs;
		string name2 = name;
		return ReaderGuard.Run("image", name2, () => OpenCore(fs2, name2));
	}

	private static IRasterSource OpenCore(Stream fs, string name)
	{
		byte[] array = new byte[16];
		fs.Position = 0L;
		int length = fs.Read(array, 0, 16);
		fs.Position = 0L;
		switch (Detect(array.AsSpan(0, length)))
		{
		case "png":
			return new PngReader(fs, name);
		case "bmp":
			return new BmpReader(fs, name);
		case "gif":
			return new GifReader(fs, name);
		case "jpeg":
			return new JpegReader(fs, name);
		case "tiff":
			return new TiffReader(fs, name);
		case "jp2":
		case "j2k":
			return new Jp2Reader(fs, name);
		case "webp":
			return new WebpReader(fs, name);
		default:
			throw new TerraException(Messages.E101(name));
		}
	}

	public static byte[] ReadAll(IRasterSource s)
	{
		long bytes = (long)s.Width * (long)s.Height * 4;
		if (bytes > Terra.Core.InflateBudget.AbsoluteMaxBytes)
		{
			// QC10-05: the size is a field of the file; a whole image is never held beyond what one file may use
			throw new TerraException(Messages.E110(System.FormattableString.Invariant($"loading a whole image of {s.Width:N0} x {s.Height:N0} pixels ({bytes / 1048576.0:F0} MB; the limit is {Terra.Core.InflateBudget.AbsoluteMaxBytes / 1048576} MB)"), s.Format));
		}
		byte[] array = new byte[bytes];
		s.ReadRgba(0, 0, s.Width, s.Height, array);
		return array;
	}

	internal static TerraException Bad(string path, string what)
	{
		return new TerraException(Messages.E102(0L, 0L, path + ": " + what));
	}

	internal static void CheckWindow(IRasterSource s, int x0, int y0, int w, int h, byte[] dst)
	{
		if (x0 < 0 || y0 < 0 || w < 0 || h < 0 || (long)x0 + (long)w > s.Width || (long)y0 + (long)h > s.Height)
		{
			throw new ArgumentOutOfRangeException("x0", "window outside the image");
		}
		if (dst.LongLength < (long)w * (long)h * 4)
		{
			throw new ArgumentException("destination too small");
		}
	}
}
