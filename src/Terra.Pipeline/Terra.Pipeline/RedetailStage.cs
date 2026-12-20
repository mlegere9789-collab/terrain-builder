using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.Surface;

namespace Terra.Pipeline;

public static class RedetailStage
{
	public static string ZoneName(RedetailRegion r)
	{
		return "redetail:" + r.Name.Trim();
	}

	public static SurfaceResult Apply(Job job, IElevationSource src, SurfaceResult top, string partName, BuildLog log, List<Msg> messages, Progress? progress, RedetailCoverage coverage)
	{
		SurfaceOptions opt = new SurfaceOptions
		{
			FaceBudget = job.Surface.FaceBudget
		};
		foreach (RedetailRegion item in RedetailRules.Ordered(job.Tin.Redetails))
		{
			Aoi region = item.ToAoi();
			if (LocalRedetail.SelectTriangles(top, region).Count != 0)
			{
				coverage.Touch(item.Name);
				RedetailResult redetailResult = LocalRedetail.Apply(src, top, region, item.FineError, opt, progress, ZoneName(item));
				if (!redetailResult.Changed)
				{
					log.Add("redetail", $"{partName} / {item.Name}: {redetailResult.Note}");
					messages.Add(TinMessages.I520($"Local re-detail '{item.Name}' left part {partName} as it was: {redetailResult.Note}."));
				}
				else
				{
					top = redetailResult.Surface;
					log.Add("redetail", FormattableString.Invariant($"{partName} / {item.Name}: {redetailResult.ReplacedTriangles} -> {redetailResult.NewTriangles} triangles, +{redetailResult.AddedVertices} vertices, {redetailResult.SeamEdges} seam edges kept, e {item.FineError:G6} m, patch residual {redetailResult.PatchResidual:G6} m"));
				}
			}
		}
		return top;
	}
}
