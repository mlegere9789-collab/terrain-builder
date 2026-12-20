using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Pipeline;

public sealed record QuickRecommendation(DetailLevel Detail, IReadOnlyList<string> Settings, IReadOnlyList<QuickNote> Notes, double MaxError, double ContourInterval, double BaseDepth)
{
	public Job ApplyTo(Job? job = null)
	{
		if (job == null)
		{
			job = new Job();
		}
		if (!JobOptions.TryApply(job, Settings, out string error))
		{
			throw new InvalidOperationException("Quick path preset refused: " + error);
		}
		JobValidator.Check(job);
		return job;
	}
}
