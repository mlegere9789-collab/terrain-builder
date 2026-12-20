using Terra.Core;

namespace Terra.Surface;

public static class AdaptiveTin
{
	public static SurfaceResult Build(IElevationSource src, Aoi aoi, SurfaceOptions opt, Progress? progress = null, long? targetFaces = null)
	{
		return TinBuilder.Build(src, aoi, opt, null, progress, targetFaces);
	}

	public static SurfaceResult Build(IElevationSource src, Aoi aoi, SurfaceOptions opt, TinJobOptions tin, Progress? progress = null)
	{
		return TinBuilder.Build(src, aoi, opt, tin, progress);
	}
}
