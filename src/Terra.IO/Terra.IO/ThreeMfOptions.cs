using System.Collections.Generic;
using Terra.Core;

namespace Terra.IO;

public sealed class ThreeMfOptions
{
	public ExportUnits Units { get; set; } = ExportUnits.Meters;


	public string Title { get; set; } = "Terrain";


	public string Description { get; set; } = "";


	public string Copyright { get; set; } = "";


	public Dictionary<string, string> Metadata { get; } = new Dictionary<string, string>();


	public int[]? VertexColorsArgb { get; set; }
}
