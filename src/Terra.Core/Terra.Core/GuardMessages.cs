namespace Terra.Core;

public static class GuardMessages
{
	public static Msg E183Time(double budgetSeconds, double elapsed, string stage)
	{
		return new Msg("E183", Severity.Block, System.FormattableString.Invariant($"The build has used {elapsed:F0} s and exceeds the time budget of {budgetSeconds:F0} s (stopped in: {stage})."), stage, "Raise the time budget, reduce the area, or increase the error bound e.");
	}

	public static Msg E184Memory(long budgetBytes, long used, string stage)
	{
		return new Msg("E184", Severity.Block, System.FormattableString.Invariant($"The build is using {(double)used / 1048576.0:F0} MB and exceeds the memory budget of {(double)budgetBytes / 1048576.0:F0} MB (stopped in: {stage})."), stage, "Raise the memory budget, reduce the area, use chunked build, or increase the error bound e.");
	}
}
