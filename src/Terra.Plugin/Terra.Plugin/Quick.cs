using System;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.Plugin;

internal static class Quick
{
	public static PipelineResult RunCancellable(Job j, AuditOptions ao)
	{
		Job i = j;
		AuditOptions ao2 = ao;
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			RhinoApp.EscapeKeyPressed += OnEsc;
			try
			{
				Task<PipelineResult> task = Task.Run(() => PipelineRunner.Run(i, new Progress
				{
					Token = cts.Token
				}, ao2));
				while (!task.IsCompleted)
				{
					RhinoApp.Wait();
					Thread.Sleep(25);
				}
				if (task.IsCanceled)
				{
					throw new OperationCanceledException();
				}
				if (task.IsFaulted)
				{
					Exception baseException = task.Exception.GetBaseException();
					if ((baseException is TerraException || baseException is OperationCanceledException) ? true : false)
					{
						throw baseException;
					}
					throw new InvalidOperationException(baseException.Message, baseException);
				}
				return task.Result;
			}
			finally
			{
				RhinoApp.EscapeKeyPressed -= OnEsc;
			}
		}
		finally
		{
			if (cts != null)
			{
				((IDisposable)cts).Dispose();
			}
		}
		void OnEsc(object? s, EventArgs e)
		{
			cts.Cancel();
		}
	}

	public static PipelineResult Surface(RhinoDoc doc, Job job, SurfaceMode mode = SurfaceMode.ExactGrid, double maxError = 0.0)
	{
		Job job2 = Job.FromJson(job.ToJson());
		job2.Solid.Enabled = false;
		job2.Verify.AfterBuild = false;
		job2.Style.ContourInterval = 0.0;
		job2.AcknowledgeAllWarnings = true;
		job2.Surface.Mode = mode;
		job2.Surface.MaxError = maxError;
		job2.Origin = BuildRunner.TransformFor(doc, job2);
		return RunCancellable(job2, BuildRunner.AuditOptionsFor(doc));
	}

	public static ModelTransform StoredTransform(RhinoDoc doc, string? jobId = null)
	{
		if (jobId == null)
		{
			Ui.CurrentJob(doc, out jobId);
		}
		return Ui.TransformOf(doc, jobId);
	}
}
