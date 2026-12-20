using System;
using System.Threading;

namespace Terra.Core;

public sealed class WorkContext
{
	private readonly CancellationToken _token;

	private readonly Action<string, int, int> _sink;

	public CancellationToken Token => _token;

	public bool IsCancelled => _token.IsCancellationRequested;

	internal WorkContext(CancellationToken token, Action<string, int, int> sink)
	{
		_token = token;
		_sink = sink;
	}

	public void Step(string what, int done, int total)
	{
		_token.ThrowIfCancellationRequested();
		_sink(what, done, total);
	}

	public void Check(string what)
	{
		Step(what, 0, 0);
	}
}
