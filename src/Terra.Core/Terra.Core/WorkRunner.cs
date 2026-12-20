using System;
using System.Diagnostics;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;

namespace Terra.Core;

public sealed class WorkRunner
{
	public Func<bool> CancelRequested { get; set; } = () => false;


	public Action Pump { get; set; } = delegate
	{
	};


	public Action<WorkProgress>? OnProgress { get; set; }

	public Action<double>? OnWarn { get; set; }

	public double WarnAfterSeconds { get; set; } = 10.0;


	public int PollMilliseconds { get; set; } = 25;


	public int ProgressMilliseconds { get; set; } = 250;


	public int GraceMilliseconds { get; set; } = 500;


	public int StackSizeBytes { get; set; } = 67108864;


	public WorkOutcome<T> Run<T>(Func<WorkContext, T> work, Action<T>? discard = null)
	{
		Func<WorkContext, T> work2 = work;
		Action<T> discard2 = discard;
		if (work2 == null)
		{
			throw new ArgumentNullException("work");
		}
		Stopwatch clock = Stopwatch.StartNew();
		if (CancelRequested())
		{
			return new WorkOutcome<T>(WorkStatus.Cancelled, default(T), null, abandoned: false, started: false, clock.Elapsed, TimeSpan.Zero, warned: false, null, null);
		}
		CancellationTokenSource cancellationTokenSource = new CancellationTokenSource();
		WorkProgress snap = null;
		WorkContext ctx = new WorkContext(cancellationTokenSource.Token, delegate(string s, int d, int t)
		{
			Volatile.Write(ref snap, new WorkProgress(s, d, t, 0.0));
		});
		TaskCompletionSource<T> tcs = new TaskCompletionSource<T>();
		Thread thread = new Thread((ThreadStart)delegate
		{
			try
			{
				tcs.SetResult(work2(ctx));
			}
			catch (OperationCanceledException)
			{
				tcs.SetCanceled();
			}
			catch (Exception exception)
			{
				tcs.SetException(exception);
			}
		}, Math.Max(262144, StackSizeBytes));
		thread.IsBackground = true;
		thread.Name = "Terra worker";
		Task<T> task = tcs.Task;
		thread.Start();
		bool flag = false;
		long num = -ProgressMilliseconds;
		long num2 = -1L;
		while (!task.IsCompleted)
		{
			Pump();
			if (CancelRequested())
			{
				num2 = clock.ElapsedMilliseconds;
				cancellationTokenSource.Cancel();
				break;
			}
			long elapsedMilliseconds = clock.ElapsedMilliseconds;
			if (OnProgress != null && elapsedMilliseconds - num >= ProgressMilliseconds)
			{
				num = elapsedMilliseconds;
				OnProgress(Now());
			}
			if (!flag && OnWarn != null && (double)elapsedMilliseconds >= WarnAfterSeconds * 1000.0)
			{
				flag = true;
				OnWarn((double)elapsedMilliseconds / 1000.0);
			}
			Task.WaitAny(new Task[1] { task }, PollMilliseconds);
		}
		if (num2 >= 0)
		{
			while (!task.IsCompleted && clock.ElapsedMilliseconds - num2 < GraceMilliseconds)
			{
				Pump();
				Task.WaitAny(new Task[1] { task }, PollMilliseconds);
			}
			bool flag2 = !task.IsCompleted;
			if (flag2)
			{
				task.ContinueWith(delegate(Task<T> t)
				{
					if (t.Status == TaskStatus.RanToCompletion)
					{
						try
						{
							discard2?.Invoke(t.Result);
							return;
						}
						catch (Exception)
						{
							return;
						}
					}
					_ = t.Exception;
				}, TaskContinuationOptions.ExecuteSynchronously);
			}
			else if (task.Status == TaskStatus.RanToCompletion)
			{
				try
				{
					discard2?.Invoke(task.Result);
				}
				catch (Exception)
				{
				}
			}
			else
			{
				_ = task.Exception;
			}
			WorkProgress last = Now();
			return new WorkOutcome<T>(WorkStatus.Cancelled, default(T), null, flag2, started: true, clock.Elapsed, TimeSpan.FromMilliseconds(clock.ElapsedMilliseconds - num2), flag, last, flag2 ? task : null);
		}
		WorkProgress last2 = Now();
		if (task.Status == TaskStatus.RanToCompletion)
		{
			return new WorkOutcome<T>(WorkStatus.Completed, task.Result, null, abandoned: false, started: true, clock.Elapsed, TimeSpan.Zero, flag, last2, null);
		}
		if (task.IsCanceled)
		{
			return new WorkOutcome<T>(WorkStatus.Cancelled, default(T), null, abandoned: false, started: true, clock.Elapsed, TimeSpan.Zero, flag, last2, null);
		}
		Exception baseException = task.Exception.GetBaseException();
		if (baseException is OperationCanceledException)
		{
			return new WorkOutcome<T>(WorkStatus.Cancelled, default(T), null, abandoned: false, started: true, clock.Elapsed, TimeSpan.Zero, flag, last2, null);
		}
		return new WorkOutcome<T>(WorkStatus.Failed, default(T), ExceptionDispatchInfo.Capture(baseException), abandoned: false, started: true, clock.Elapsed, TimeSpan.Zero, flag, last2, null);
		WorkProgress Now()
		{
			WorkProgress workProgress = Volatile.Read(ref snap);
			return new WorkProgress(workProgress?.Step ?? "", workProgress?.Done ?? 0, workProgress?.Total ?? 0, clock.Elapsed.TotalSeconds);
		}
	}
}
