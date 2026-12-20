using System;

namespace Terra.Core;

public sealed class JobSlot<T>
{
	private readonly object _gate = new object();

	private BackgroundJob<T>? _job;

	public BackgroundJob<T>? Current
	{
		get
		{
			lock (_gate)
			{
				return _job;
			}
		}
	}

	public bool IsBusy
	{
		get
		{
			lock (_gate)
			{
				return _job != null && !_job.Status.HasValue;
			}
		}
	}

	public BackgroundJob<T> Request(string key, Func<WorkContext, T> work, Action<T>? discard = null, Action<BackgroundJob<T>>? completed = null)
	{
		BackgroundJob<T> job;
		lock (_gate)
		{
			if (_job != null && _job.Key == key)
			{
				return _job;
			}
			job = _job;
			_job = null;
		}
		job?.Cancel();
		BackgroundJob<T> backgroundJob = BackgroundJob<T>.Start(key, work, discard, completed);
		lock (_gate)
		{
			_job = backgroundJob;
			return backgroundJob;
		}
	}

	public void Clear()
	{
		BackgroundJob<T> job;
		lock (_gate)
		{
			job = _job;
			_job = null;
		}
		job?.Cancel();
	}
}
