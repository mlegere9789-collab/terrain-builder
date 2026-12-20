using System.Globalization;

namespace Terra.Core;

public static class TinMessages
{
	private static string N(long v)
	{
		return v.ToString("N0", CultureInfo.InvariantCulture);
	}

	private static string F(double v, int d = 1)
	{
		return v.ToString("F" + d, CultureInfo.InvariantCulture);
	}

	public static Msg E180(string zone, string why)
	{
		return new Msg("E180", Severity.Block, $"Detail zone '{zone}' cannot be used: {why}.", zone, "Correct the zone shape or its error bound e.");
	}

	public static Msg E181(string line, string why)
	{
		return new Msg("E181", Severity.Block, $"Break line '{line}' cannot be used: {why}.", line, "Correct the break line.");
	}

	public static Msg E182(long target, long minimum)
	{
		return new Msg("E182", Severity.Block, $"The target of {N(target)} faces is below the {N(minimum)} faces that the area edge, the break lines and the detail zones already need.", "", "Choose a larger face target, fewer break lines or zones, or a smaller area.");
	}

	public static Msg E185(double mb, double budgetMb)
	{
		return new Msg("E185", Severity.Block, $"The build is estimated to need {F(mb, 0)} MB, which exceeds the memory budget of {F(budgetMb, 0)} MB.", "", "Use chunked build, reduce the area, raise the error bound e or raise the memory budget.");
	}

	public static Msg E186(string why)
	{
		return new Msg("E186", Severity.Block, "The region for local re-detail cannot be used: " + why + ".", "", "Choose a region inside the existing model.");
	}

	public static Msg E187(string why)
	{
		return new Msg("E187", Severity.Block, "The level-of-detail set cannot be built: " + why + ".", "", "Give every level a different error bound or face count.");
	}

	public static Msg E188(string why)
	{
		return new Msg("E188", Severity.Block, "The chunked build cannot be used: " + why + ".", "", "Use a block size of at least 8 nodes and an adaptive or exact-grid surface mode.");
	}

	public static Msg W320(string line, int n)
	{
		return new Msg("W320", Severity.Warn, $"Break line '{line}' crosses another break line between nodes; {n} crossing segment(s) were left out.", line, "Make break lines meet at nodes instead of crossing.");
	}

	public static Msg W321(double mb, double budgetMb)
	{
		return new Msg("W321", Severity.Warn, $"The build is estimated to need {F(mb, 0)} MB, close to the memory budget of {F(budgetMb, 0)} MB.", "", "Consider chunked build or a larger error bound e.");
	}

	public static Msg W322(double seconds, double budgetSeconds)
	{
		return new Msg("W322", Severity.Warn, $"The build is estimated to take {F(seconds, 0)} s, longer than the time budget of {F(budgetSeconds, 0)} s.", "", "Raise the time budget, reduce the area or increase the error bound e.");
	}

	public static Msg W323(double oldE, double newE, long faces)
	{
		return new Msg("W323", Severity.Warn, $"The face budget would be exceeded at e = {F(oldE, 4)} m; e was raised to {F(newE, 4)} m to stay within {N(faces)} faces.", "", "Raise the budget or accept the larger error bound.");
	}

	public static Msg W324(long target, long achieved)
	{
		return new Msg("W324", Severity.Warn, $"The target of {N(target)} faces was met with {N(achieved)} faces (the nearest the mesh can reach).", "", "");
	}

	public static Msg W325(double seconds, double limit)
	{
		return new Msg("W325", Severity.Warn, "The build is estimated to take about " + F(seconds, 0) + " s.", limit.ToString("R", CultureInfo.InvariantCulture), "Increase e or reduce the area to go faster.");
	}

	public static Msg I520(string text)
	{
		return new Msg("I520", Severity.Info, text, "", "");
	}
}
