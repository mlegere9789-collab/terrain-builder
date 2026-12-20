using Terra.Core;

namespace Terra.Surface;

public sealed record FillReport(NodataPolicy Method, long HoleNodes, int Components, int ComponentsFilled, int ComponentsSkipped, long Filled, long Remaining, double MaxDepthNodes, long Extrapolated, int Iterations, double Residual, bool Converged, string Detail)
{
	public string Describe()
	{
		return System.FormattableString.Invariant($"fill method {Method}: {HoleNodes:N0} nodata nodes in {Components} hole(s); {Filled:N0} filled in {ComponentsFilled} hole(s), {Remaining:N0} left void ({ComponentsSkipped} hole(s) larger than the maximum gap); deepest hole {MaxDepthNodes:G6} nodes from valid data") + ((Extrapolated > 0) ? System.FormattableString.Invariant($"; {Extrapolated:N0} nodes outside the triangulation filled by inverse distance") : "") + ((Iterations > 0) ? System.FormattableString.Invariant($"; {Iterations} solver iterations, relative residual {Residual:E2}{(Converged ? "" : " (NOT converged)")}") : "") + ((Detail.Length > 0) ? ("; " + Detail) : "");
	}
}
