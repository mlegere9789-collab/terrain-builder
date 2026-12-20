using System.Collections.Generic;

namespace Terra.Core;

public sealed class AoiRequest
{
	public bool WholeMosaic { get; set; }

	public List<string> Tiles { get; set; } = new List<string>();


	[JobPath]
	public string FilePath { get; set; } = "";


	public string FileCrs { get; set; } = "";


	public int FileFeature { get; set; } = -1;


	public bool IsSet
	{
		get
		{
			if (!WholeMosaic && Tiles.Count <= 0)
			{
				return FilePath.Length > 0;
			}
			return true;
		}
	}
}
