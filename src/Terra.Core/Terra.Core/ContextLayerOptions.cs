using System.Collections.Generic;

namespace Terra.Core;

public sealed class ContextLayerOptions
{
	public bool Enabled { get; set; }

	[JobPath]
	public List<string> Sources { get; set; } = new List<string>();


	public string Product { get; set; } = "MNS";


	public double MinHeight { get; set; } = 1.0;

}
