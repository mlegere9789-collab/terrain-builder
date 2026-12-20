using System;
using Rhino;
using Rhino.Commands;
using Terra.Core;

namespace Terra.Plugin;

/// <summary>
/// Starts a Rhino command after the running command has ended. RhinoApp.RunScript is documented to run a script to completion only from a script
/// runner command (and, outside any command, to return and run the script later), so a normal command never calls it and carries on. It hands the
/// script to this launcher, which gives it to RunScript from the Idle event once no command is running (AUD-2 M-3).
/// </summary>
internal static class ScriptLauncher
{
	private static readonly DeferredScripts Queue = new DeferredScripts();

	private static bool _hooked;

	/// <summary>Queues a script to start when the current command is over.</summary>
	public static bool Defer(string script)
	{
		if (!Queue.Add(script))
		{
			return false;
		}
		if (!_hooked)
		{
			_hooked = true;
			RhinoApp.Idle += OnIdle;
		}
		return true;
	}

	/// <summary>Forgets scripts that were queued and have not started.</summary>
	public static int Cancel()
	{
		return Queue.Clear();
	}

	private static void OnIdle(object sender, EventArgs e)
	{
		string next = Queue.TakeNext(Command.InCommand());
		if (next != null)
		{
			try
			{
				RhinoApp.RunScript(next, false);
			}
			catch (Exception ex)
			{
				TerraPlugin.Log("could not start " + next + ": " + ex.Message);
			}
		}
		if (Queue.Count == 0 && _hooked)
		{
			_hooked = false;
			RhinoApp.Idle -= OnIdle;
		}
	}
}
