using System.Collections.Generic;
using Terra.Core;

namespace Terra.Surface;

public sealed record TinBuildInfo(TinErrorMode Mode, double RequestedValue, double EffectiveE, double Relief, long TargetFaces, long AchievedFaces, int SolveRuns, ToleranceMap? Tolerance, IReadOnlyList<ZoneResult> Zones, IReadOnlyList<BreakLineResult> BreakLines, IReadOnlyList<Msg> Messages, IReadOnlyList<BreakPath> Paths)
{
	public bool HasZones
	{
		get
		{
			if (Tolerance != null)
			{
				return Tolerance.ZoneNames.Length > 1;
			}
			return false;
		}
	}
}
