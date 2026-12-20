using System.Collections.Generic;

namespace Terra.IO.Photos;

public sealed class ImageGeoref
{
	public IPixelMap Map { get; init; }

	public string Crs { get; init; } = "";


	public string Source { get; init; } = "";


	public double? RmsMetres { get; init; }

	public List<string> Notes { get; } = new List<string>();

}
