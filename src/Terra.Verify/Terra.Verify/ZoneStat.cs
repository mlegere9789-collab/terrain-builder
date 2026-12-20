namespace Terra.Verify;

public sealed record ZoneStat(string Name, double Limit, long Nodes, double MaxAbs, double MaxExcess)
{
	public bool Passed
	{
		get
		{
			if (!(MaxExcess <= 0.0))
			{
				return Nodes == 0;
			}
			return true;
		}
	}
}
