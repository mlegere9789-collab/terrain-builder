namespace Terra.Core;

public static class SectionMessages
{
	public static Msg W392(string name)
	{
		return new Msg("W392", Severity.Warn, "A section lies outside the terrain: its profile is empty.", name, "Move the section line onto the terrain.");
	}

	public static Msg W393(string name, int gaps)
	{
		return new Msg("W393", Severity.Warn, "A section has gaps where it leaves the terrain or crosses nodata.", $"{name}: {gaps} gap(s)", "The profile is drawn in separate runs; shorten the section or fill the voids.");
	}
}
