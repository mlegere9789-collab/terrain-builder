using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Style;

public static class RampLibrary
{
	public static readonly string[] Names = new string[6] { "soft", "terrain", "classic-atlas", "gray", "high-contrast", "colorblind-safe" };

	public static RampDefinition Get(string name, RampInterpolation interp = RampInterpolation.Rgb)
	{
		ColorRamp colorRamp = ColorRamp.Preset(name, 0.0, 1.0);
		return new RampDefinition(colorRamp.Name, RampPositionMode.Relative, interp, colorRamp.Stops.Select((RampStop s) => new RampStopDef(Math.Round(s.Elevation, 12), s.Color.Hex)));
	}

	public static IEnumerable<RampDefinition> All()
	{
		return Names.Select((string n) => Get(n));
	}
}
