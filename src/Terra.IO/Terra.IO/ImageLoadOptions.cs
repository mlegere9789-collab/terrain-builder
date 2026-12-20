using System.Collections.Generic;
using Terra.IO.Photos;

namespace Terra.IO;

public sealed class ImageLoadOptions
{
	public (double xmin, double ymin, double xmax, double ymax)? Bounds { get; init; }

	public (double xmin, double ymin, double xmax, double ymax)? FitTo { get; init; }

	public IReadOnlyList<Gcp>? Gcps { get; init; }

	public GcpModel GcpModel { get; init; }

	public string? Crs { get; init; }

	public (double xmin, double ymin, double xmax, double ymax)? Area { get; init; }

	public int MarginPixels { get; init; } = 4;


	public long MaxPixels { get; init; } = 100000000L;


	public (byte r, byte g, byte b)? NoDataColor { get; init; }

	public int NoDataTolerance { get; init; }

	public byte AlphaThreshold { get; init; } = 128;


	public string? WorldFile { get; init; }

	public string ModelCrs { get; init; } = "EPSG:2154";

}
