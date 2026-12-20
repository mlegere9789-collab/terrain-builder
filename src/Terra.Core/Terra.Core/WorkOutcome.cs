using System;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;

namespace Terra.Core;

public sealed class WorkOutcome<T>
{
	private readonly T _value;

	private readonly Task? _worker;

	private readonly ExceptionDispatchInfo? _error;

	public WorkStatus Status { get; }

	public bool Abandoned { get; }

	public bool Started { get; }

	public TimeSpan Elapsed { get; }

	public TimeSpan CancelLatency { get; }

	public bool Warned { get; }

	public WorkProgress? LastProgress { get; }

	public Exception? Error => _error?.SourceException;

	internal WorkOutcome(WorkStatus status, T value, ExceptionDispatchInfo? error, bool abandoned, bool started, TimeSpan elapsed, TimeSpan cancelLatency, bool warned, WorkProgress? last, Task? worker)
	{
		Status = status;
		_value = value;
		_error = error;
		Abandoned = abandoned;
		Started = started;
		Elapsed = elapsed;
		CancelLatency = cancelLatency;
		Warned = warned;
		LastProgress = last;
		_worker = worker;
	}

	public T Unwrap()
	{
		if (Status == WorkStatus.Cancelled)
		{
			throw new OperationCanceledException();
		}
		if (Status == WorkStatus.Failed)
		{
			_error.Throw();
		}
		return _value;
	}

	public void WhenWorkerFinished(Action action)
	{
		Action action2 = action;
		if (_worker == null)
		{
			action2();
			return;
		}
		_worker.ContinueWith(delegate
		{
			try
			{
				action2();
			}
			catch (Exception)
			{
			}
		}, TaskContinuationOptions.ExecuteSynchronously);
	}

	public Msg? Message(string stage)
	{
		if (Status != 0)
		{
			return WorkMessages.For((Status == WorkStatus.Cancelled) ? new OperationCanceledException() : Error, stage);
		}
		return null;
	}
}
