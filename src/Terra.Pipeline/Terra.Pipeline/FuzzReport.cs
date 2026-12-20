using System.Collections.Generic;

namespace Terra.Pipeline;

public sealed record FuzzReport(string Reader, int Iterations, int Accepted, int CleanErrors, IReadOnlyList<FuzzFailure> Failures, long MaxAllocatedBytes, double MaxSeconds, double TotalSeconds)
{
	public bool Ok => Failures.Count == 0;

	public override string ToString()
	{
		return System.FormattableString.Invariant($"{Reader,-12} {Iterations,6} mutated files: {Accepted,5} read, {CleanErrors,5} clean errors, {Failures.Count} failures; slowest {MaxSeconds * 1000.0:F0} ms, largest allocation {(double)MaxAllocatedBytes / 1048576.0:F1} MB, {TotalSeconds:F1} s");
	}
}
