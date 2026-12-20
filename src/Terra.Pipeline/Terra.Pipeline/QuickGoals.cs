using System;

namespace Terra.Pipeline;

[Flags]
public enum QuickGoals
{
	None = 0,
	TerrainSurface = 1,
	SolidBlock = 2,
	ContourLines = 4,
	Photos = 8
}
