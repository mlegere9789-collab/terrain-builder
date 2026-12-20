namespace Terra.Core;

public sealed class InputFormatOptions
{
	public string TextDelimiter { get; set; } = "auto";


	public string TextColumns { get; set; } = "auto";


	public TextHeaderMode TextHeader { get; set; }

	public int TextSkipLines { get; set; }

	public int ClasslessAs { get; set; } = 2;


	public double RegridStep { get; set; }

	public string RegridCrs { get; set; } = "";


	public double? HgtWestLon { get; set; }

	public double? HgtSouthLat { get; set; }

	public int Band { get; set; }
}
