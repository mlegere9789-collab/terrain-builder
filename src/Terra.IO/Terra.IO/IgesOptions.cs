using Terra.Core;

namespace Terra.IO;

public sealed class IgesOptions
{
	public ExportUnits Units { get; set; } = ExportUnits.Meters;


	public string Name { get; set; } = "Terrain";


	public string Author { get; set; } = "Terrain Builder";


	public string Description { get; set; } = "";


	public string Timestamp { get; set; } = "20000101.000000";


	public int MaxFaces { get; set; } = 400000;

}
