using System;

namespace Terra.IO.Imaging;

public interface IRasterSource : IDisposable
{
	int Width { get; }

	int Height { get; }

	string Format { get; }

	bool HasAlpha { get; }

	GeoTags? Tags { get; }

	int Orientation { get; }

	void ReadRgba(int x0, int y0, int w, int h, byte[] dst);
}
