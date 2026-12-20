using Terra.Core;

namespace Terra.IO;

public sealed class FbxOptions
{
	public ExportUnits Units { get; set; } = ExportUnits.Meters;


	public string Name { get; set; } = "Terrain";


	public string Creator { get; set; } = "Terrain Builder";


	public string Comment { get; set; } = "";


	public int[]? VertexColorsArgb { get; set; }

	public int Version { get; set; } = 7400;

}
