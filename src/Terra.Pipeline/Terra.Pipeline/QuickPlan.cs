using Terra.Core;

namespace Terra.Pipeline;

public sealed record QuickPlan(QuickChoices Choices, DataFacts Facts, QuickRecommendation Recommendation, Job Job, BuildEstimate? Estimate, GuardAdvice Guard, GapAssessment? Gaps = null)
{
	public bool CanBuild
	{
		get
		{
			if (!Guard.BlocksBuild)
			{
				return !(Gaps?.Blocks ?? false);
			}
			return false;
		}
	}

	public string Scope(bool wholeData, bool french)
	{
		return QuickWording.Scope(Job.Aoi, wholeData, french);
	}

	public string Sentence(bool french)
	{
		if (!(Estimate == null))
		{
			return QuickPath.EstimateSentence(Estimate, french);
		}
		return "";
	}

	public string Accuracy(bool french)
	{
		if (!(Estimate == null))
		{
			return QuickWording.Accuracy(Recommendation.Detail, Recommendation.MaxError, Estimate.TotalFaces, Estimate.Seconds, Estimate.PeakMemoryBytes, french);
		}
		return QuickWording.AccuracyOnly(Recommendation.Detail, Recommendation.MaxError, french);
	}
}
