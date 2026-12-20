using System;
using System.Collections.Generic;
using System.Threading;

namespace Terra.Core;

/// <summary>
/// One reader at a time for a data source that is not safe to read from two threads (the wizard's prepared elevation source is read by the preview on a worker thread and by the
/// estimates on the UI thread). <see cref="Run"/> holds the gate while the work runs; a caller that cannot get it within the time is told so instead of reading in parallel.
/// <see cref="Retire"/> runs a clean-up (closing the source's file handles) only when nobody is inside, now if the gate is idle, otherwise right after the last reader leaves.
/// </summary>
public sealed class SourceGate
{
	private readonly object _read = new object();

	private readonly object _state = new object();

	private readonly List<Action> _retired = new List<Action>();

	private int _inside;

	/// <summary>The highest number of readers that were inside at the same time (1 when the gate does its job).</summary>
	public int MostInside { get; private set; }

	/// <summary>Runs <paramref name="work"/> alone. Returns false (and does not run it) when the gate could not be had within <paramref name="timeoutMs"/> (-1 waits for ever).</summary>
	public bool Run(Action work, int timeoutMs)
	{
		if (!Monitor.TryEnter(_read, timeoutMs))
		{
			return false;
		}
		try
		{
			lock (_state)
			{
				_inside++;
				if (_inside > MostInside)
				{
					MostInside = _inside;
				}
			}
			work();
		}
		finally
		{
			bool last;
			lock (_state)
			{
				_inside--;
				last = _inside == 0;
			}
			Monitor.Exit(_read);
			if (last)
			{
				RunRetired();
			}
		}
		return true;
	}

	/// <summary>True while somebody is inside.</summary>
	public bool Busy
	{
		get
		{
			lock (_state)
			{
				return _inside > 0;
			}
		}
	}

	/// <summary>Runs <paramref name="cleanup"/> when the gate is idle: at once, or after the reader that is inside has left.</summary>
	public void Retire(Action cleanup)
	{
		lock (_state)
		{
			if (_inside > 0)
			{
				_retired.Add(cleanup);
				return;
			}
		}
		cleanup();
	}

	private void RunRetired()
	{
		List<Action> now;
		lock (_state)
		{
			if (_inside > 0 || _retired.Count == 0)
			{
				return;
			}
			now = new List<Action>(_retired);
			_retired.Clear();
		}
		foreach (Action a in now)
		{
			a();
		}
	}
}
