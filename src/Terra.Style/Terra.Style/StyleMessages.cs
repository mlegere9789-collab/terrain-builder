using Terra.Core;

namespace Terra.Style;

public static class StyleMessages
{
	public static Msg E701(string why)
	{
		return new Msg("E701", Severity.Block, "The colour ramp is not valid.", why, "Fix the stop list: at least two stops, finite elevations in order, colours as #RRGGBB.");
	}

	public static Msg E702(string why)
	{
		return new Msg("E702", Severity.Block, "The style preset file cannot be used.", why, "Export the preset again, or fix the value named.");
	}

	public static Msg E703(string why)
	{
		return new Msg("E703", Severity.Block, "The footprint file cannot be read.", why, "Use a GeoJSON or Shapefile with polygon footprints, with a crs member or a .prj file, or in the coordinate system of the model.");
	}

	public static Msg E704(string why)
	{
		return new Msg("E704", Severity.Block, "The section or profile path is not valid.", why, "Give at least two distinct points inside the terrain.");
	}

	public static Msg E705(string why)
	{
		return new Msg("E705", Severity.Block, "The material scheme is not valid.", why, "Use a preset (Standard, Print, Presentation) or fix the value named.");
	}

	public static Msg E706(string why)
	{
		return new Msg("E706", Severity.Block, "The layer scheme is not valid.", why, "Use the standard layer tree or fix the value named.");
	}

	public static Msg W701(string what)
	{
		return new Msg("W701", Severity.Warn, "The preset contains settings this version ignores.", what, "They were left out; the rest was applied.");
	}
}
