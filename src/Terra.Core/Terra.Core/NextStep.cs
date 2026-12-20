namespace Terra.Core;

public sealed record NextStep(string Id, string Command, string En, string Fr)
{
	public string Script => "_" + Command;

	public string Label(bool french)
	{
		if (!french)
		{
			return En;
		}
		return Fr;
	}
}
