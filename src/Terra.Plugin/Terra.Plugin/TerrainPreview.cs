using System;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

internal static class TerrainPreview
{
	public static Result Run(RhinoDoc doc, Job job)
	{
		//IL_017d: Unknown result type (might be due to invalid IL or missing references)
		//IL_027b: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0236: Unknown result type (might be due to invalid IL or missing references)
		//IL_023d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0259: Unknown result type (might be due to invalid IL or missing references)
		if (job.Aoi == null || job.Sources.Count == 0)
		{
			return (Result)3;
		}
		Job i = Job.FromJson(job.ToJson());
		i.AcknowledgeAllWarnings = true;
		i.Solid.Enabled = false;
		i.Verify.AfterBuild = false;
		i.Style.ContourInterval = 0.0;
		i.Surface.Mode = SurfaceMode.AdaptiveTin;
		i.Surface.MaxError = Math.Max(0.5, job.Surface.MaxError * 10.0);
		i.Origin = BuildRunner.TransformFor(doc, i);
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			AuditOptions ao = BuildRunner.AuditOptionsFor(doc);
			Task<PipelineResult> task = Task.Run(() => PipelineRunner.Run(i, new Progress
			{
				Token = cts.Token
			}, ao));
			RhinoApp.EscapeKeyPressed += OnEsc;
			try
			{
				while (!task.IsCompleted)
				{
					RhinoApp.Wait();
					Thread.Sleep(25);
				}
			}
			finally
			{
				RhinoApp.EscapeKeyPressed -= OnEsc;
			}
			if (task.IsFaulted || task.IsCanceled)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainPreview.2", (task.Exception?.GetBaseException().Message ?? Terra.Core.Localization.T("cmd.cancelledword"))));
				return (Result)3;
			}
			using PipelineResult pipelineResult = task.Result;
			bool doublePrecision;
			Mesh val = RhinoBuilders.ToMesh(pipelineResult.Parts[0], out doublePrecision);
			PreviewConduit obj = new PreviewConduit
			{
				Preview = val
			};
			((DisplayConduit)obj).Enabled = true;
			PreviewConduit previewConduit = obj;
			try
			{
				doc.Views.Redraw();
				if (!Ui.Scripted)
				{
					GetOption val2 = new GetOption();
					((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.F("cmd.TerrainPreview.1", val.Faces.Count, i.Surface.MaxError));
					((GetBaseClass)val2).AcceptNothing(true);
					val2.Get();
				}
			}
			finally
			{
				previewConduit.Close();
				doc.Views.Redraw();
			}
			return (Result)0;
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
}
