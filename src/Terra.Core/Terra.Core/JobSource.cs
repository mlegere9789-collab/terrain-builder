namespace Terra.Core;

public sealed class JobSource
{
	public string Origin { get; set; } = "";


	public string Path { get; set; } = "";


	public string Sha256 { get; set; } = "";


	public string Product { get; set; } = "MNT";


	public string Crs { get; set; } = "EPSG:2154";


	public string Vertical { get; set; } = "EPSG:5720";

}
