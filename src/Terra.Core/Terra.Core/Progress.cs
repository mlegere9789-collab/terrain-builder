using System;
using System.Threading;

namespace Terra.Core;

public sealed class Progress
{
	public Action<string, double>? Report { get; init; }

	public CancellationToken Token { get; init; }

	public void Step(string stage, double fraction)
	{
		Token.ThrowIfCancellationRequested();
		Report?.Invoke(stage, fraction);
	}
}
