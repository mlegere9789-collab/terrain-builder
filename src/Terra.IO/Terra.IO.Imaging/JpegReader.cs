using System;
using System.IO;

namespace Terra.IO.Imaging;

public sealed class JpegReader : IRasterSource, IDisposable
{
	private readonly Stream _fs;

	private readonly JpegDecoder _d;

	public int Width => _d.Width;

	public int Height => _d.Height;

	public string Format
	{
		get
		{
			if (!_d.IsProgressive)
			{
				return "JPEG";
			}
			return "JPEG (progressive)";
		}
	}

	public bool HasAlpha => false;

	public GeoTags? Tags => null;

	public int Orientation => _d.Orientation;

	public JpegReader(Stream fs, string path)
	{
		_fs = fs;
		_d = new JpegDecoder(fs, path);
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
		Raster.CheckWindow(this, x0, y0, w, h, dst);
		_d.DecodeWindow(x0, y0, w, h, dst);
	}

	public void Dispose()
	{
		_fs.Dispose();
	}
}
