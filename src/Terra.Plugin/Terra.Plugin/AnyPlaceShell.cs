using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.PlugIns;

namespace Terra.Plugin;

/// <summary>The plug-in settings of the data finder (stored with the plug-in, not in the job: a shared job file never switches the internet on).</summary>
internal static class AnyPlaceSettings
{
	public static bool OnlineData
	{
		get
		{
			return ((PlugIn)TerraPlugin.Instance).Settings.GetBool("onlineData", false);
		}
		set
		{
			((PlugIn)TerraPlugin.Instance).Settings.SetBool("onlineData", value);
		}
	}

	public static bool OnlineSearch
	{
		get
		{
			return ((PlugIn)TerraPlugin.Instance).Settings.GetBool("onlinePlaceSearch", false);
		}
		set
		{
			((PlugIn)TerraPlugin.Instance).Settings.SetBool("onlinePlaceSearch", value);
		}
	}
}

/// <summary>Runs asynchronous work on a worker thread while the command keeps Rhino responsive; Esc cancels. Messages from the worker are printed here, on the command's own thread.</summary>
internal static class RhinoWait
{
	public static T Run<T>(Func<CancellationToken, ConcurrentQueue<string>, Task<T>> work)
	{
		ConcurrentQueue<string> messages = new ConcurrentQueue<string>();
		using (CancellationTokenSource cts = new CancellationTokenSource())
		{
			EventHandler onEsc = delegate
			{
				cts.Cancel();
			};
			RhinoApp.EscapeKeyPressed += onEsc;
			try
			{
				Task<T> task = Task.Run(() => work(cts.Token, messages));
				while (!task.IsCompleted)
				{
					string m;
					while (messages.TryDequeue(out m))
					{
						RhinoApp.WriteLine(m);
					}
					RhinoApp.Wait();
					Thread.Sleep(30);
				}
				string last;
				while (messages.TryDequeue(out last))
				{
					RhinoApp.WriteLine(last);
				}
				return task.GetAwaiter().GetResult();
			}
			finally
			{
				RhinoApp.EscapeKeyPressed -= onEsc;
			}
		}
	}
}
