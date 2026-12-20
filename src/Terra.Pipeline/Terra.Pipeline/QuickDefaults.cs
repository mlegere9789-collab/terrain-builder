namespace Terra.Pipeline;

public static class QuickDefaults
{
	public const double ContourReliefMin = 2.5;

	public static QuickChoices For(DataFacts f)
	{
		return new QuickChoices(QuickGoals.TerrainSurface | ((f.Relief >= 2.5) ? QuickGoals.ContourLines : QuickGoals.None) | ((f.PhotoCount > 0) ? QuickGoals.Photos : QuickGoals.None));
	}

	public static QuickGoals Goals(bool solid, bool contours, bool photos)
	{
		return ((!solid) ? QuickGoals.TerrainSurface : QuickGoals.SolidBlock) | (contours ? QuickGoals.ContourLines : QuickGoals.None) | (photos ? QuickGoals.Photos : QuickGoals.None);
	}
}
