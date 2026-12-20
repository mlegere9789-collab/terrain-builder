using System;
using System.Threading;
using System.Threading.Tasks;
using Rhino;

namespace Terra.Plugin;

/// <summary>Runs the loading of site data on a worker thread while the Rhino command line stays alive: progress on the command line, Esc cancels. The work receives plain copies; nothing of Rhino is touched on the worker. The progress sink is created here, on the command thread.</summary>
internal static class EnvWork
{
	private sealed class Sink : IProgress<double>
	{
		private long _bits;

		public double Value => BitConverter.Int64BitsToDouble(Interlocked.Read(ref _bits));

		public void Report(double v)
		{
			Interlocked.Exchange(ref _bits, BitConverter.DoubleToInt64Bits(v));
		}
	}

	/// <summary>Runs the work; returns its result, or default(T) with cancelled = true when Esc was pressed. Exceptions of the work propagate.</summary>
	public static T Run<T>(string label, Func<IProgress<double>, CancellationToken, T> work, out bool cancelled)
	{
		var cts = new CancellationTokenSource();
		var sink = new Sink();
		EventHandler onEsc = (s, e) => cts.Cancel();
		RhinoApp.EscapeKeyPressed += onEsc;
		try
		{
			Task<T> task = Task.Run(() => work(sink, cts.Token));
			string last = "";
			var clock = System.Diagnostics.Stopwatch.StartNew();
			long lastWrite = 0;
			while (!task.IsCompleted)
			{
				RhinoApp.Wait();
				Thread.Sleep(25);
				if (clock.ElapsedMilliseconds - lastWrite > 300)
				{
					lastWrite = clock.ElapsedMilliseconds;
					string text = label + " " + ((int)(sink.Value * 100.0)).ToString(System.Globalization.CultureInfo.InvariantCulture) + " %";
					if (text != last)
					{
						last = text;
						RhinoApp.SetCommandPrompt(text);
					}
				}
			}
			RhinoApp.SetCommandPrompt("");
			if (task.IsCanceled || (task.IsFaulted && task.Exception.GetBaseException() is OperationCanceledException))
			{
				cancelled = true;
				return default(T);
			}
			cancelled = false;
			return task.GetAwaiter().GetResult();
		}
		finally
		{
			RhinoApp.EscapeKeyPressed -= onEsc;
			cts.Dispose();
		}
	}
}
