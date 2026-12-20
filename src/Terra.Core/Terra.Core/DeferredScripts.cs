using System;
using System.Collections.Generic;

namespace Terra.Core;

/// <summary>
/// Command-line scripts that must start only after the running command has ended. RhinoCommon documents the run-to-completion behaviour of
/// RhinoApp.RunScript only for a "script runner" command, and says that outside of any command it returns and the script is run. A normal
/// command that calls RunScript and then goes on as if the script had finished is therefore wrong. This queue holds what a command wants to start next;
/// the Rhino shell hands one script at a time to RunScript from the Idle event, and only when no command is running. The queue is thread-safe and holds no Rhino types.
/// </summary>
public sealed class DeferredScripts
{
	private readonly object _lock = new object();

	private readonly Queue<string> _queue = new Queue<string>();

	/// <summary>Adds a script. Returns false for empty text. The same script is not queued twice in a row.</summary>
	public bool Add(string script)
	{
		if (string.IsNullOrWhiteSpace(script))
		{
			return false;
		}
		lock (_lock)
		{
			if (_queue.Count > 0 && string.Equals(LastOf(), script, StringComparison.Ordinal))
			{
				return true;
			}
			_queue.Enqueue(script);
			return true;
		}
	}

	private string LastOf()
	{
		string last = null;
		foreach (string s in _queue)
		{
			last = s;
		}
		return last;
	}

	public int Count
	{
		get
		{
			lock (_lock)
			{
				return _queue.Count;
			}
		}
	}

	/// <summary>The next script to start, or null when none is due: nothing is handed out while a command is running, so a script never starts inside another command.</summary>
	public string TakeNext(bool commandRunning)
	{
		if (commandRunning)
		{
			return null;
		}
		lock (_lock)
		{
			return _queue.Count > 0 ? _queue.Dequeue() : null;
		}
	}

	/// <summary>Throws away what has not started (a plan that failed after queuing a step must not start it).</summary>
	public int Clear()
	{
		lock (_lock)
		{
			int n = _queue.Count;
			_queue.Clear();
			return n;
		}
	}

	/// <summary>Which way a picture of a light series is made. A real render needs RunScript to finish before the next line, which RhinoCommon guarantees only inside a script runner command; elsewhere the viewport is captured.</summary>
	public static bool RenderIsSafe(bool wantRender, bool inScriptRunnerCommand)
	{
		return wantRender && inScriptRunnerCommand;
	}
}
