using System;

namespace Terra.Geodesy;

public sealed class GridRaster
{
	public int Cols { get; init; }

	public int Rows { get; init; }

	public int Bands { get; init; }

	public double X0 { get; init; }

	public double Y0 { get; init; }

	public double Dx { get; init; }

	public double Dy { get; init; }

	public float[] Data { get; init; } = Array.Empty<float>();


	public bool PixelIsPoint { get; init; }

	public float? NoData { get; init; }

	public string Description { get; init; } = "";


	public string Copyright { get; init; } = "";


	public string Metadata { get; init; } = "";


	public int GeographicCrsEpsg { get; init; }
}
