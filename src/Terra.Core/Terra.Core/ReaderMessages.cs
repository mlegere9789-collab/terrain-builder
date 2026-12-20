namespace Terra.Core;

public static class ReaderMessages
{
	public static Msg W338(string file, long faces, long vertices)
	{
		return new Msg("W338", Severity.Warn, System.FormattableString.Invariant($"{file} is a mesh ({faces:N0} faces): only its {vertices:N0} vertices are read, as points."), file, "A mesh has no ground classification and its vertices are not a survey; use a point cloud of the terrain, or acknowledge this warning if the vertices are what you want.");
	}
}
