using Terra.Core;

namespace Terra.IO;

public sealed class StepOptions
{
	public StepSchema Schema { get; set; } = StepSchema.Ap214;


	public StepBrepStyle Style { get; set; }

	public ExportUnits Units { get; set; } = ExportUnits.Meters;


	public string ProductName { get; set; } = "Terrain";


	public string Description { get; set; } = "";


	public string Author { get; set; } = "Terrain Builder";


	public string Timestamp { get; set; } = "2000-01-01T00:00:00";


	public int MaxFaces { get; set; } = 400000;

}
