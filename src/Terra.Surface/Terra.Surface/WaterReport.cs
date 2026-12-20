namespace Terra.Surface;

public sealed record WaterReport(int Components, long WaterNodes, double AreaM2, double ThresholdM, double MinAreaM2, long Flattened, double MaxChange, int LargestComponentNodes)
{
	public string Describe()
	{
		if (Components != 0)
		{
			return System.FormattableString.Invariant($"water detection: {Components} area(s), {WaterNodes:N0} nodes, {AreaM2:F0} m2 with |z| <= {ThresholdM:G6} m (each at least {MinAreaM2:G6} m2)") + ((Flattened > 0) ? System.FormattableString.Invariant($"; FLATTENED to exactly 0 m: {Flattened:N0} nodes changed, maximum change {MaxChange:G6} m") : "; heights not changed");
		}
		return System.FormattableString.Invariant($"water detection: no connected area of at least {MinAreaM2:G6} m2 with |z| <= {ThresholdM:G6} m");
	}
}
