using System;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.IO.Download;

public sealed class RequestThrottle
{
	private readonly double _max;

	private readonly Func<TimeSpan, CancellationToken, Task> _delay;

	private readonly Func<DateTime> _now;

	private DateTime _last = DateTime.MinValue;

	private readonly SemaphoreSlim _gate = new SemaphoreSlim(1, 1);

	public double MaxPerSecond => _max;

	public RequestThrottle(double maxPerSecond, Func<TimeSpan, CancellationToken, Task>? delay = null, Func<DateTime>? now = null)
	{
		_max = maxPerSecond;
		_delay = delay ?? ((Func<TimeSpan, CancellationToken, Task>)((TimeSpan t, CancellationToken ct) => Task.Delay(t, ct)));
		_now = now ?? ((Func<DateTime>)(() => DateTime.UtcNow));
	}

	public async Task WaitAsync(CancellationToken ct)
	{
		if (!(_max > 0.0))
		{
			return;
		}
		await _gate.WaitAsync(ct).ConfigureAwait(continueOnCapturedContext: false);
		try
		{
			TimeSpan timeSpan = TimeSpan.FromSeconds(1.0 / _max);
			TimeSpan timeSpan2 = _now() - _last;
			if (timeSpan2 < timeSpan)
			{
				await _delay(timeSpan - timeSpan2, ct).ConfigureAwait(continueOnCapturedContext: false);
			}
			_last = _now();
		}
		finally
		{
			_gate.Release();
		}
	}
}
