namespace Terra.IO;

public sealed class XyzOptions
{
	public char? Delimiter { get; set; }

	public string ColumnOrder { get; set; } = "auto";


	public double? Step { get; set; }

	public double Tolerance { get; set; } = 0.001;


	public double MinFill { get; set; } = 0.25;


	public string Horizontal { get; set; } = "EPSG:2154";


	public string Vertical { get; set; } = "EPSG:5720";


	public float NoData { get; set; } = -9999f;

}
