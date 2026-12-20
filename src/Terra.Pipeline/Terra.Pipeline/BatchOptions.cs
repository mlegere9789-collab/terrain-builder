using System;
using System.Threading;

namespace Terra.Pipeline;

public sealed class BatchOptions
{
	public string OutDir { get; init; } = "batch-out";


	public string[] Exports { get; init; } = Array.Empty<string>();


	public bool StopOnError { get; init; }

	public bool Recursive { get; init; }

	public int Jobs { get; init; } = 1;


	public string? SummaryPath { get; init; }

	public CancellationToken Token { get; init; }
}
