using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.Verify;

namespace Terra.Gh;

public sealed class VerifyOutputs
{
	public bool All;

	public double Worst;

	public List<string> Lines { get; } = new List<string>();


	public List<string> Reports { get; } = new List<string>();


	public static VerifyOutputs Compute(Job job, IReadOnlyList<(double[] v, int[] t)> meshes, ModelTransform xf, double effErr, WorkContext ctx)
	{
		VerifyOutputs verifyOutputs = new VerifyOutputs
		{
			All = true
		};
		List<IDisposable> list = new List<IDisposable>();
		try
		{
			ctx.Check("opening the source");
			IElevationSource elevationSource;
			AuditReport auditReport;
			(elevationSource, auditReport, list) = PipelineRunner.Prepare(job, new AuditOptions());
			if (elevationSource == null)
			{
				throw new TerraException(new Msg("E100", Severity.Block, "The source tiles cannot be used (see the audit).", "", "Run the Terrain Audit component and resolve the BLOCK items."));
			}
			List<Aoi> list2 = PipelineRunner.SplitAois(job.Aoi, elevationSource.Info, job.Solid.SplitCols, job.Solid.SplitRows);
			int i;
			for (i = 0; i < meshes.Count; i++)
			{
				ctx.Step(Terra.Core.Localization.F("stage.remeasure", i + 1), i + 1, meshes.Count);
				(double[] v, int[] t) tuple2 = meshes[i];
				double[] item = tuple2.v;
				int[] item2 = tuple2.t;
				Aoi aoi = list2[Compat.Clamp((list2.Count > 1) ? i : 0, 0, list2.Count - 1)];
				VerifyContext ctx2 = new VerifyContext
				{
					Mode = ((job.Surface.Mode == SurfaceMode.AdaptiveTin) ? "TIN" : "EXACT"),
					Tolerance = job.Verify.Tolerance,
					MaxError = ((effErr >= 0.0) ? effErr : job.Surface.MaxError),
					ExaggerationStamped = (xf.Exaggeration == 1.0),
					PlacementDeviation = auditReport?.PlacementDeviation,
					SeamsExact = auditReport?.SeamsExact,
					SeamRatioOk = (auditReport?.SeamRatioOk ?? true),
					ExpectGenusZero = (job.Solid.Enabled && job.Solid.Base != BaseType.Shell && aoi.Shape != AoiShape.Polygon)
				};
				VerificationReport verificationReport = Verifier.Verify(elevationSource, aoi, item, item2, xf, ctx2, job.Solid.Enabled);
				verifyOutputs.All &= verificationReport.Verified;
				verifyOutputs.Worst = Math.Max(verifyOutputs.Worst, verificationReport.Nodes.MaxAbs);
				verifyOutputs.Lines.AddRange(verificationReport.Guarantees.Select((Guarantee g) => $"part {i + 1} {g.Id} {g.Status}: {g.Detail}"));
				verifyOutputs.Reports.Add(ReportWriter.ToHtml(verificationReport, job.Verify.EffectiveAttribution()));
			}
			return verifyOutputs;
		}
		finally
		{
			foreach (IDisposable item3 in list)
			{
				item3.Dispose();
			}
		}
	}
}
