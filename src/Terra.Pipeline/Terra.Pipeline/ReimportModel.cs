using Terra.Core;
using Terra.Surface;

namespace Terra.Pipeline;

public sealed record ReimportModel(IElevationSource Source, Aoi Aoi, ModelTransform Transform, double[] Vertices, int[] Triangles, bool IsSolid, int TopTriangleCount, ToleranceMap? Tolerances = null, PointTinModel? Points = null)
{
	public static ReimportModel Of(PipelineResult res, ModelPart part)
	{
		return new ReimportModel(res.Source, part.Aoi, res.Transform, part.Vertices, part.Triangles, part.IsSolid, part.TopTriangleCount, part.Surface.Tin?.Tolerance, res.PointModel);
	}
}
