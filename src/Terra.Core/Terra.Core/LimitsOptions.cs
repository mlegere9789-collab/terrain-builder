namespace Terra.Core;

public sealed class LimitsOptions
{
	public int MaxDegreeOfParallelism { get; set; }

	public long MemoryBudgetMB { get; set; }

	public double TimeBudgetSeconds { get; set; }

	public bool AdaptEOnFaceBudget { get; set; }

	public ChunkOptions Chunk { get; set; } = new ChunkOptions();

}
