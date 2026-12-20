using System;
using System.Diagnostics;

namespace Terra.Core;

public sealed class BuildGuard
{
	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private long _lastCheck;

	public long MaxManagedBytes { get; init; }

	public double MaxSeconds { get; init; }

	public string Stage { get; set; } = "";


	public long PeakManagedBytes { get; private set; }

	public double Elapsed => _clock.Elapsed.TotalSeconds;

	internal void Check()
	{
		long timestamp = Stopwatch.GetTimestamp();
		if (timestamp - _lastCheck < Stopwatch.Frequency / 50)
		{
			return;
		}
		_lastCheck = timestamp;
		if (MaxSeconds > 0.0 && Elapsed > MaxSeconds)
		{
			throw new TerraException(GuardMessages.E183Time(MaxSeconds, Elapsed, Stage));
		}
		long totalMemory = GC.GetTotalMemory(forceFullCollection: false);
		if (totalMemory > PeakManagedBytes)
		{
			PeakManagedBytes = totalMemory;
		}
		if (MaxManagedBytes > 0 && totalMemory > MaxManagedBytes)
		{
			totalMemory = GC.GetTotalMemory(forceFullCollection: true);
			if (totalMemory > MaxManagedBytes)
			{
				throw new TerraException(GuardMessages.E184Memory(MaxManagedBytes, totalMemory, Stage));
			}
		}
	}
}
