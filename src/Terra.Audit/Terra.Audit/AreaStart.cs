using Terra.Core;

namespace Terra.Audit;

public sealed record AreaStart(Aoi? Area, bool NeedsSite, int TileCount, long Nodes, double SquareKm)
{
	public string Message(bool french)
	{
		if (!NeedsSite)
		{
			return "";
		}
		return AreaStarts.ChooseSiteText(SquareKm, french);
	}
}
