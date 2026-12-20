using System.Collections.Generic;

namespace Terra.Core;

public sealed class LodOptions
{
	public bool Enabled { get; set; }

	public List<LodLevel> Levels { get; set; } = DefaultLevels();


	public static List<LodLevel> DefaultLevels()
	{
		return new List<LodLevel>
		{
			new LodLevel
			{
				Name = "Coarse",
				ErrorFactor = 25.0
			},
			new LodLevel
			{
				Name = "Medium",
				ErrorFactor = 5.0
			},
			new LodLevel
			{
				Name = "Fine",
				ErrorFactor = 1.0
			}
		};
	}
}
