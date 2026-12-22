using System;
using System.Collections.Generic;

namespace Terra.Core;

/// <summary>
/// The queue behind "Add files" and "Add folder" (FixZ). The wizard read one input at a time on a worker and, when the part that shows the result threw, never read the next: its "busy" flag stayed set, every later
/// "Add" only said "N more input(s) waiting", and nothing happened. The state lives here, headless: <see cref="Complete"/> always lets go of the flag, whatever the result did.
/// </summary>
public sealed class IntakeQueue<T>
{
	private readonly Queue<T> _items = new Queue<T>();

	/// <summary>True while one input is being read.</summary>
	public bool Busy { get; private set; }

	/// <summary>How many inputs wait behind the one being read.</summary>
	public int Pending => _items.Count;

	/// <summary>Puts an input at the end.</summary>
	public void Enqueue(T item)
	{
		_items.Enqueue(item);
	}

	/// <summary>Takes the next input when nothing is being read; false when busy or when none waits.</summary>
	public bool TryBegin(out T item)
	{
		if (Busy || _items.Count == 0)
		{
			item = default(T)!;
			return false;
		}
		item = _items.Dequeue();
		Busy = true;
		return true;
	}

	/// <summary>
	/// Shows the result of the input that was read and lets go of it: the flag is cleared even when <paramref name="apply"/> throws; the exception goes to <paramref name="failed"/> (when none is given it is thrown
	/// again after the flag is cleared). Returns true when <paramref name="apply"/> finished.
	/// </summary>
	public bool Complete(Action apply, Action<Exception>? failed = null)
	{
		try
		{
			apply();
			return true;
		}
		catch (Exception ex) when (failed != null && !(ex is OperationCanceledException))
		{
			failed(ex);
			return false;
		}
		finally
		{
			Busy = false;
		}
	}

	/// <summary>Lets go of the input being read without showing anything (it failed or was cancelled).</summary>
	public void Release()
	{
		Busy = false;
	}

	/// <summary>Forgets every waiting input and lets go of the one being read (Cancel).</summary>
	public void Clear()
	{
		_items.Clear();
		Busy = false;
	}
}
