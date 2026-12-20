using System.Collections.Generic;
using System.Linq;

namespace Terra.Style;

public sealed class SpotHeightResult
{
	public List<SpotHeight> Spots { get; init; } = new List<SpotHeight>();


	public int UserPointsOutside { get; init; }

	public IEnumerable<SpotHeight> Peaks => Spots.Where((SpotHeight s) => s.Kind == SpotKind.Peak);

	public IEnumerable<SpotHeight> Pits => Spots.Where((SpotHeight s) => s.Kind == SpotKind.Pit);
}
