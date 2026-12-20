namespace Terra.Surface;

public sealed record ZoneResult(string Name, double Limit, long Nodes, double MaxError)
{
	public bool Passed => MaxError <= Limit;
}
