namespace Terra.Pipeline;

public sealed record QuickChoices(QuickGoals Goals, DetailLevel Detail = DetailLevel.Balanced)
{
	public bool Solid => (Goals & QuickGoals.SolidBlock) != 0;

	public bool Contours => (Goals & QuickGoals.ContourLines) != 0;

	public bool Photos => (Goals & QuickGoals.Photos) != 0;
}
