namespace Terra.Surface;

public sealed record QuadCheck(long NodesChecked, long Missing, double MaxAbs, long NonFinite, long BadQuads, long ExpectedQuads, long Quads)
{
	public bool Exact
	{
		get
		{
			if (Missing == 0L && MaxAbs == 0.0 && NonFinite == 0L && BadQuads == 0L)
			{
				return ExpectedQuads == Quads;
			}
			return false;
		}
	}

	public override string ToString()
	{
		return System.FormattableString.Invariant($"{NodesChecked:N0} nodes checked, {Missing} missing, max |dz| {MaxAbs:G6}, non-finite {NonFinite}, bad quads {BadQuads}, quads {Quads} of {ExpectedQuads} expected");
	}
}
