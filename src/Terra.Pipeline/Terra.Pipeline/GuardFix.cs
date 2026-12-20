namespace Terra.Pipeline;

public sealed record GuardFix(GuardFixKind Kind, DetailLevel NewDetail, double AreaFraction)
{
	public string Label(bool french)
	{
		if (Kind != 0)
		{
			if (!french)
			{
				return "Lower the detail";
			}
			return "Baisser le niveau de détail";
		}
		if (!french)
		{
			return "Choose a smaller area";
		}
		return "Choisir une zone plus petite";
	}
}
