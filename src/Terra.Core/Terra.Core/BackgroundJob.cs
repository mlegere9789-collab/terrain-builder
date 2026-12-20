using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace Terra.Core;

public sealed class BackgroundJob<T>
{
	private readonly object _gate = new object();

	private readonly CancellationTokenSource _cts = new CancellationTokenSource();

	private readonly Stopwatch _clock = Stopwatch.StartNew();

	private readonly Action<T>? _discard;

	private readonly Action<BackgroundJob<T>>? _completed;

	private List<Action>? _endActions = new List<Action>();

	private WorkProgress? _progress;

	private bool _ended;

	private bool _cancelled;

	private T _value;

	private Exception? _error;

	private TimeSpan _elapsed;

	public string Key { get; }

	public bool IsCancelled
	{
		get
		{
			lock (_gate)
			{
				return _cancelled;
			}
		}
	}

	public bool IsRunning
	{
		get
		{
			lock (_gate)
			{
				return !_ended;
			}
		}
	}

	public WorkStatus? Status
	{
		get
		{
			lock (_gate)
			{
				if (_cancelled)
				{
					return WorkStatus.Cancelled;
				}
				if (!_ended)
				{
					return null;
				}
				return (_error != null) ? ((_error is OperationCanceledException) ? WorkStatus.Cancelled : WorkStatus.Failed) : WorkStatus.Completed;
			}
		}
	}

	public Exception? Error
	{
		get
		{
			lock (_gate)
			{
				return _error;
			}
		}
	}

	public WorkProgress? LastProgress
	{
		get
		{
			lock (_gate)
			{
				return (_progress == null) ? null : new WorkProgress(_progress.Step, _progress.Done, _progress.Total, _clock.Elapsed.TotalSeconds);
			}
		}
	}

	public TimeSpan Elapsed
	{
		get
		{
			lock (_gate)
			{
				return _ended ? _elapsed : _clock.Elapsed;
			}
		}
	}

	private BackgroundJob(string key, Action<T>? discard, Action<BackgroundJob<T>>? completed)
	{
		Key = key;
		_discard = discard;
		_completed = completed;
	}

	public static BackgroundJob<T> Start(string key, Func<WorkContext, T> work, Action<T>? discard = null, Action<BackgroundJob<T>>? completed = null, int stackSizeBytes = 67108864)
	{
		Func<WorkContext, T> work2 = work;
		if (work2 == null)
		{
			throw new ArgumentNullException("work");
		}
		BackgroundJob<T> job = new BackgroundJob<T>(key, discard, completed);
		WorkContext ctx = new WorkContext(job._cts.Token, delegate(string s, int d, int t)
		{
			lock (job._gate)
			{
				job._progress = new WorkProgress(s, d, t, job._clock.Elapsed.TotalSeconds);
			}
		});
		Thread thread = new Thread((ThreadStart)delegate
		{
			job.Execute(work2, ctx);
		}, Math.Max(262144, stackSizeBytes));
		thread.IsBackground = true;
		thread.Name = "Terra worker";
		thread.Start();
		return job;
	}

	private void Execute(Func<WorkContext, T> work, WorkContext ctx)
	{
		T val = default(T);
		Exception ex = null;
		try
		{
			val = work(ctx);
		}
		catch (Exception ex2)
		{
			ex = ex2;
		}
		List<Action> endActions;
		bool flag;
		lock (_gate)
		{
			_elapsed = _clock.Elapsed;
			_ended = true;
			endActions = _endActions;
			_endActions = null;
			flag = _cancelled && ex == null;
			if (!_cancelled)
			{
				_value = val;
				_error = ex;
			}
		}
		if (flag)
		{
			try
			{
				_discard?.Invoke(val);
			}
			catch (Exception)
			{
			}
		}
		if (endActions != null)
		{
			foreach (Action item in endActions)
			{
				try
				{
					item();
				}
				catch (Exception)
				{
				}
			}
		}
		try
		{
			_completed?.Invoke(this);
		}
		catch (Exception)
		{
		}
	}

	public void Cancel()
	{
		lock (_gate)
		{
			if (_cancelled)
			{
				return;
			}
			_cancelled = true;
		}
		_cts.Cancel();
	}

	public bool TryGetResult(out T value)
	{
		lock (_gate)
		{
			if (_ended && !_cancelled && _error == null)
			{
				value = _value;
				return true;
			}
			value = default(T);
			return false;
		}
	}

	public Msg? Message(string stage)
	{
		WorkStatus? status = Status;
		if (!status.HasValue || status == WorkStatus.Completed)
		{
			return null;
		}
		Exception error;
		lock (_gate)
		{
			error = _error;
		}
		return WorkMessages.For((status == WorkStatus.Cancelled || error == null) ? new OperationCanceledException() : error, stage);
	}

	public void WhenWorkerEnded(Action action)
	{
		bool ended;
		lock (_gate)
		{
			ended = _ended;
			if (!ended)
			{
				_endActions.Add(action);
			}
		}
		if (ended)
		{
			action();
		}
	}
}
