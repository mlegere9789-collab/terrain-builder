using System;
using Grasshopper.Kernel;
using Rhino;
using Terra.Core;

namespace Terra.Gh;

public abstract class TerraBackgroundComponent<TResult> : TerraComponent where TResult : class
{
	private readonly JobSlot<TResult> _slot = new JobSlot<TResult>();

	private EventHandler? _escape;

	protected TerraBackgroundComponent(string name, string nick, string desc)
		: base(name, nick, desc)
	{
	}

	protected void StopWork()
	{
		_slot.Clear();
		((GH_Component)this).Message = "";
	}

	protected bool TryGetResult(string key, Func<WorkContext, TResult> work, Action<TResult>? discard, out TResult? result)
	{
		result = null;
		BackgroundJob<TResult> backgroundJob = _slot.Request(key, work, discard, delegate(BackgroundJob<TResult> j)
		{
			BackgroundJob<TResult> i = j;
			RhinoApp.InvokeOnUiThread((Delegate)(Action)delegate
			{
				Reexpire(i);
			}, Array.Empty<object>());
		});
		switch (backgroundJob.Status)
		{
		case null:
		{
			WorkProgress lastProgress = backgroundJob.LastProgress;
			((GH_Component)this).Message = "working";
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)255, System.FormattableString.Invariant($"Working in the background ({backgroundJob.Elapsed.TotalSeconds:F0} s{((lastProgress != null && lastProgress.Step.Length > 0) ? (", " + lastProgress.Step) : "")}). Grasshopper stays usable; Esc or Run = false stops it. The outputs appear when it is done."));
			return false;
		}
		case WorkStatus.Completed:
			((GH_Component)this).Message = "";
			return backgroundJob.TryGetResult(out result);
		case WorkStatus.Cancelled:
			((GH_Component)this).Message = "stopped";
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)255, backgroundJob.Message(((GH_InstanceDescription)this).Name).ToString() + " Switch Run off and on to start it again.");
			return false;
		default:
			((GH_Component)this).Message = "failed";
			((GH_ActiveObject)this).AddRuntimeMessage((GH_RuntimeMessageLevel)20, backgroundJob.Message(((GH_InstanceDescription)this).Name).ToString());
			return false;
		}
	}

	private void Reexpire(BackgroundJob<TResult> j)
	{
		if (!j.IsCancelled && _slot.Current == j && ((GH_DocumentObject)this).OnPingDocument() != null)
		{
			((GH_DocumentObject)this).ExpireSolution(true);
		}
	}

	public override void AddedToDocument(GH_Document document)
	{
		((GH_Component)this).AddedToDocument(document);
		_escape = delegate
		{
			BackgroundJob<TResult> current = _slot.Current;
			if (current != null && !current.Status.HasValue)
			{
				current.Cancel();
				((GH_DocumentObject)this).ExpireSolution(true);
			}
		};
		RhinoApp.EscapeKeyPressed += _escape;
	}

	public override void RemovedFromDocument(GH_Document document)
	{
		if (_escape != null)
		{
			RhinoApp.EscapeKeyPressed -= _escape;
			_escape = null;
		}
		_slot.Clear();
		((GH_Component)this).RemovedFromDocument(document);
	}
}
