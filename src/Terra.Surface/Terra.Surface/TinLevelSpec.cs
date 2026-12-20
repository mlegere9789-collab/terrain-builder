using Terra.Core;

namespace Terra.Surface;

public readonly record struct TinLevelSpec(TinErrorMode Mode, double Value, long TargetFaces = 0L, double FaceTolerance = 0.02)
{
	public static TinLevelSpec Absolute(double e)
	{
		return new TinLevelSpec(TinErrorMode.Absolute, e, 0L);
	}

	public static TinLevelSpec Percent(double pct)
	{
		return new TinLevelSpec(TinErrorMode.PercentOfRelief, pct, 0L);
	}

	public static TinLevelSpec Faces(long faces, double tol = 0.02)
	{
		return new TinLevelSpec(TinErrorMode.TargetFaces, 0.0, faces, tol);
	}
}
