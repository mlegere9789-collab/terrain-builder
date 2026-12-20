namespace Terra.Pipeline;

public sealed record QuickNote(string En, string Fr)
{
	public string Text(bool french)
	{
		if (!french)
		{
			return En;
		}
		return Fr;
	}
}
