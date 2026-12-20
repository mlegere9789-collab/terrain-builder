using System;
using System.IO;
using Rhino;
using Rhino.Geometry;
using Rhino.Runtime;
using Terra.Core;

namespace Terra.RhinoBuild;

public static class NativeStage
{
	public static double WarnAfterSeconds => new WorkRunner().WarnAfterSeconds;

	public static WorkOutcome<T> RunOutcome<T>(string what, Func<WorkContext, T> work, Action<T>? discard = null)
	{
		string what2 = what;
		CancelFlag flag = new CancelFlag();
		WorkRunner workRunner = new WorkRunner
		{
			CancelRequested = () => flag.IsRequested,
			Pump = RhinoApp.Wait,
			OnProgress = delegate(WorkProgress p)
			{
				// the live line of the command prompt, not a carriage return in the history (QC-4 m-7)
				RhinoApp.SetCommandPrompt(WorkText.ProgressLine(what2, p));
			},
			OnWarn = delegate(double s)
			{
				RhinoApp.WriteLine();
				RhinoApp.WriteLine(WorkMessages.W397(what2, s).ToString());
			}
		};
		RhinoApp.EscapeKeyPressed += OnEsc;
		WorkOutcome<T> workOutcome;
		try
		{
			workOutcome = workRunner.Run(work, discard);
		}
		finally
		{
			RhinoApp.EscapeKeyPressed -= OnEsc;
			RhinoApp.SetCommandPrompt("");
		}
		RhinoApp.WriteLine();
		if (workOutcome.Status == WorkStatus.Cancelled)
		{
			RhinoApp.WriteLine(WorkMessages.I397(what2).ToString());
			if (workOutcome.Abandoned)
			{
				RhinoApp.WriteLine(WorkMessages.W398(workOutcome.LastProgress?.Step ?? what2).ToString());
			}
		}
		return workOutcome;
		void OnEsc(object? sender, EventArgs e)
		{
			flag.Request();
		}
	}

	public static T Run<T>(string what, Func<WorkContext, T> work, Action<T>? discard = null)
	{
		return RunOutcome(what, work, discard).Unwrap();
	}

	public static Mesh? BrepToMesh(Brep brep, string? what = null)
	{
		what = what ?? Terra.Core.Localization.T("stage.meshbrep");
		Brep copy = brep.DuplicateBrep();
		Mesh val;
		try
		{
		val = Run(what, delegate(WorkContext ctx)
		{
			//IL_000b: Unknown result type (might be due to invalid IL or missing references)
			//IL_0011: Expected O, but got Unknown
			ctx.Check(Terra.Core.Localization.T("check.rendermesh"));
			Mesh val2 = new Mesh();
			Mesh[] array = Mesh.CreateFromBrep(copy, MeshingParameters.QualityRenderMesh) ?? Array.Empty<Mesh>();
			foreach (Mesh val3 in array)
			{
				ctx.Check("joining");
				val2.Append(val3);
			}
			ctx.Check("welding");
			val2.Vertices.CombineIdentical(true, true);
			val2.Compact();
			return val2;
		}, delegate(Mesh m)
		{
			((CommonObject)m).Dispose();
		});
		}
		finally
		{
			((CommonObject)copy).Dispose(); // the standalone copy the worker meshed (AUD-2 m-9)
		}
		if (val.Faces.Count != 0)
		{
			return val;
		}
		return null;
	}
}
