using System;
using System.Linq;
using System.Threading;
using Terra.Audit;
using Terra.Core;

namespace Terra.Pipeline;

public static class QuickPlanner
{
	public static QuickPlan Plan(IElevationSource src, Job baseJob, QuickChoices choices, CancellationToken cancel = default(CancellationToken))
	{
		if (baseJob.Aoi == null)
		{
			throw new InvalidOperationException("the plan needs an area");
		}
		DataFacts facts;
		QuickRecommendation quickRecommendation = QuickPath.Recommend(src, baseJob.Aoi, choices, QuickPath.PhotoCount(baseJob), out facts);
		Job job = quickRecommendation.ApplyTo(Job.FromJson(baseJob.ToJson()));
		BuildEstimate buildEstimate = QuickPath.Estimate(src, baseJob.Aoi, job);
		GuardAdvice guardAdvice = TooBigGuard.Advise(buildEstimate, quickRecommendation.Detail, (job.Limits.MemoryBudgetMB > 0) ? (job.Limits.MemoryBudgetMB * 1048576) : 0);
		GapAssessment gapAssessment = null;
		if (!guardAdvice.BlocksBuild)
		{
			VoidReport voidReport = VoidScan.Scan(src, baseJob.Aoi, cancel);
			if ((object)voidReport != null)
			{
				gapAssessment = QuickGaps.Assess(voidReport, quickRecommendation.Detail, choices.Solid, src.Info, baseJob.Aoi);
				if (gapAssessment.Settings.Count > 0)
				{
					quickRecommendation = quickRecommendation with
					{
						Settings = quickRecommendation.Settings.Concat(gapAssessment.Settings).ToList(),
						Notes = quickRecommendation.Notes.Concat(new QuickNote[1] { gapAssessment.Note }).ToList()
					};
					job = quickRecommendation.ApplyTo(Job.FromJson(baseJob.ToJson()));
				}
				else if (gapAssessment.Action != 0)
				{
					quickRecommendation = quickRecommendation with
					{
						Notes = quickRecommendation.Notes.Concat(new QuickNote[1] { gapAssessment.Note }).ToList()
					};
				}
			}
		}
		return new QuickPlan(choices, facts, quickRecommendation, job, buildEstimate, guardAdvice, gapAssessment);
	}

	public static QuickPlan PlanFromAudit(AuditReport audit, Job baseJob, QuickChoices choices)
	{
		if (baseJob.Aoi == null)
		{
			throw new InvalidOperationException("the plan needs an area");
		}
		DataFacts dataFacts = DataFacts.FromAudit(audit, baseJob.Aoi, QuickPath.PhotoCount(baseJob));
		QuickRecommendation quickRecommendation = QuickPath.Recommend(dataFacts, choices);
		return new QuickPlan(choices, dataFacts, quickRecommendation, quickRecommendation.ApplyTo(Job.FromJson(baseJob.ToJson())), null, GuardAdvice.Ok);
	}
}
