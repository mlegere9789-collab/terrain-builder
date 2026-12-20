namespace Terra.Style;

public sealed class TextureSource
{
	public string Path { get; set; } = "";


	public string Sha256 { get; set; } = "";


	public string Role { get; set; } = "Ortho";


	public string Georeference { get; set; } = "";


	public string Crs { get; set; } = "";


	public double? RmsMetres { get; set; }

	public double CoveragePercent { get; set; }

	public int Width { get; set; }

	public int Height { get; set; }

	public string Format { get; set; } = "";

}
