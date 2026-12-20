using Terra.Core;

namespace Terra.Pipeline.Guards;

public sealed record SimpleBudget(long MaxFaces, long MaxMemoryBytes, double MaxSeconds = 0.0) : IBudget
{
	public static SimpleBudget FromJob(Job job)
	{
		return new SimpleBudget(job.Surface.FaceBudget, (long)(((job.DataOps.MemoryBudgetMB > 0.0) ? job.DataOps.MemoryBudgetMB : 8192.0) * 1048576.0));
	}
}
