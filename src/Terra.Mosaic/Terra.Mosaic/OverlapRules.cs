using Terra.Core;

namespace Terra.Mosaic;

public static class OverlapRules
{
	public static OverlapRule Require(string? s)
	{
		return Parse(s) ?? throw new TerraException(new Msg("E124", Severity.Block, "Unknown overlap rule '" + s + "'.", s ?? "", "Use Ask, First, Last, Average, NewestEdition or HighestDensity."));
	}

	public static OverlapRule? Parse(string? s)
	{
		if (string.IsNullOrWhiteSpace(s))
		{
			return OverlapRule.Ask;
		}
		switch (s.Replace(" ", "").Replace("-", "").Replace("_", "")
			.ToLowerInvariant())
		{
		case "ask":
			return OverlapRule.Ask;
		case "first":
			return OverlapRule.First;
		case "last":
			return OverlapRule.Last;
		case "mean":
		case "average":
			return OverlapRule.Average;
		case "latest":
		case "newest":
		case "newestedition":
			return OverlapRule.NewestEdition;
		case "densest":
		case "density":
		case "highestdensity":
			return OverlapRule.HighestDensity;
		default:
			return null;
		}
	}
}
