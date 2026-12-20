using System.Collections.Generic;

namespace Terra.Core;

public sealed class SeamOptions
{
	public Dictionary<string, string> PerSeam { get; set; } = new Dictionary<string, string>();


	public int BlendWidth { get; set; }
}
