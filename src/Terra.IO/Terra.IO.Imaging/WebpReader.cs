using System;
using System.IO;
using Terra.Core;

namespace Terra.IO.Imaging;

public sealed class WebpReader : IRasterSource, IDisposable
{
	public int Orientation => 1;

	public int Width => 0;

	public int Height => 0;

	public string Format => "WebP";

	public bool HasAlpha => false;

	public GeoTags? Tags => null;

	public WebpReader(Stream s, string p)
	{
		throw new TerraException(Messages.E110("WebP image", p + ". Convert it to PNG, JPEG, TIFF or JPEG 2000 and keep the world file."));
	}

	public void ReadRgba(int x0, int y0, int w, int h, byte[] dst)
	{
	}

	public void Dispose()
	{
	}
}
