namespace Terra.Pipeline;

public sealed record AreaSeamReport(string Inner, string Outer, bool Contained, long Samples, double MaxAbsDz, double MeanAbsDz, string Policy)
{
	public string Describe()
	{
		if (Contained)
		{
			return System.FormattableString.Invariant($"{Inner} lies inside {Outer}: {Samples:N0} boundary nodes of {Inner} compared with the {Outer} surface, maximum |dz| {MaxAbsDz:G6} m (mean {MeanAbsDz:G6} m). {Policy}");
		}
		return $"{Inner} and {Outer} overlap only partly or not at all. {Policy}";
	}
}
