using System;
using System.Threading;

namespace Terra.Core;

public sealed class AsyncOperation<T>
{
	private readonly object _gate = new object();

	private CancellationTokenSource? _cts;

	private int _generation;

	private AsyncState _state;

	private string _key = "";

	private T? _result;

	private string _error = "";

	private string _progress = "";

	private double _fraction;

	public AsyncState State
	{
		get
		{
			lock (_gate)
			{
				return _state;
			}
		}
	}

	public bool IsRunning => State == AsyncState.Running;

	public string Key
	{
		get
		{
			lock (_gate)
			{
				return _key;
			}
		}
	}

	public string Error
	{
		get
		{
			lock (_gate)
			{
				return _error;
			}
		}
	}

	public string ProgressText
	{
		get
		{
			lock (_gate)
			{
				return _progress;
			}
		}
	}

	public double Fraction
	{
		get
		{
			lock (_gate)
			{
				return _fraction;
			}
		}
	}

	public int Generation
	{
		get
		{
			lock (_gate)
			{
				return _generation;
			}
		}
	}

	public bool TryGetResult(out T? result)
	{
		lock (_gate)
		{
			result = _result;
			return _state == AsyncState.Done;
		}
	}

	public bool IsFresh(string key)
	{
		lock (_gate)
		{
			return _state == AsyncState.Done && string.Equals(_key, key, StringComparison.Ordinal);
		}
	}

	public AsyncTicket Begin(string key)
	{
		AsyncTicket result;
		CancellationTokenSource cts;
		lock (_gate)
		{
			cts = _cts;
			_cts = new CancellationTokenSource();
			_generation++;
			_state = AsyncState.Running;
			_key = key;
			_result = default(T);
			_error = "";
			_progress = "";
			_fraction = 0.0;
			result = new AsyncTicket(_generation, key, _cts.Token);
		}
		if (cts != null)
		{
			try
			{
				cts.Cancel();
			}
			catch (ObjectDisposedException)
			{
				cts = null;
			}
		}
		return result;
	}

	private bool Current(AsyncTicket t)
	{
		if (t.Generation == _generation)
		{
			return _state == AsyncState.Running;
		}
		return false;
	}

	public bool Complete(AsyncTicket t, T result)
	{
		lock (_gate)
		{
			if (!Current(t))
			{
				return false;
			}
			_result = result;
			_state = AsyncState.Done;
			_progress = "";
			_fraction = 1.0;
			return true;
		}
	}

	public bool Fail(AsyncTicket t, string message)
	{
		lock (_gate)
		{
			if (!Current(t))
			{
				return false;
			}
			_error = message;
			_state = AsyncState.Failed;
			_progress = "";
			return true;
		}
	}

	public bool Report(AsyncTicket t, string text, double fraction)
	{
		lock (_gate)
		{
			if (!Current(t))
			{
				return false;
			}
			_progress = text;
			_fraction = Math.Max(0.0, Math.Min(1.0, fraction));
			return true;
		}
	}

	public void Cancel()
	{
		CancellationTokenSource cts;
		lock (_gate)
		{
			if (_state != AsyncState.Running)
			{
				return;
			}
			_state = AsyncState.Cancelled;
			_progress = "";
			cts = _cts;
		}
		if (cts != null)
		{
			try
			{
				cts.Cancel();
			}
			catch (ObjectDisposedException)
			{
				cts = null;
			}
		}
	}

	public bool Invalidate(string newKey)
	{
		lock (_gate)
		{
			if (_state == AsyncState.Idle || string.Equals(_key, newKey, StringComparison.Ordinal))
			{
				return false;
			}
		}
		if (IsRunning)
		{
			Cancel();
		}
		lock (_gate)
		{
			_state = AsyncState.Idle;
			_result = default(T);
			_key = "";
		}
		return true;
	}
}
