using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public sealed record CutFillResult(double Cut, double Fill, double Net, double CutArea, double FillArea, double CoveredArea, double UncoveredArea, GridWindow Window, double[] CutMap, double[] FillMap, string Design)
{
	public override string ToString()
	{
		return System.FormattableString.Invariant($"{Design}: cut {Cut:F3} m3 over {CutArea:F2} m2, fill {Fill:F3} m3 over {FillArea:F2} m2, net {Net:F3} m3 ({((Net >= 0.0) ? "import" : "export")}); area without a design {UncoveredArea:F2} m2");
	}

	public static CutFillResult Sum(IReadOnlyList<CutFillResult> parts, string design)
	{
		if (parts.Count == 0)
		{
			throw new ArgumentException("no parts");
		}
		return new CutFillResult(parts.Sum((CutFillResult p) => p.Cut), parts.Sum((CutFillResult p) => p.Fill), parts.Sum((CutFillResult p) => p.Fill) - parts.Sum((CutFillResult p) => p.Cut), parts.Sum((CutFillResult p) => p.CutArea), parts.Sum((CutFillResult p) => p.FillArea), parts.Sum((CutFillResult p) => p.CoveredArea), parts.Sum((CutFillResult p) => p.UncoveredArea), parts[0].Window, Array.Empty<double>(), Array.Empty<double>(), design);
	}
}
