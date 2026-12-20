namespace Terra.Style;

public sealed record GridLine(bool IsEasting, double Coordinate, double From, double To)
{
	public ((double x, double y) a, (double x, double y) b) Ends
	{
		get
		{
			if (!IsEasting)
			{
				return (a: (From, Coordinate), b: (To, Coordinate));
			}
			return (a: (Coordinate, From), b: (Coordinate, To));
		}
	}
}
