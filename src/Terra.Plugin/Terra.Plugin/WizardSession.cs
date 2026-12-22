using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.Display;
using Rhino.Geometry;
using Terra.Audit;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

internal sealed class WizardSession : IDisposable
{
	private readonly RhinoDoc _doc;

	private readonly AuditOptions _audit;

	private string _key = "";

	private (IElevationSource source, AuditReport audit, List<IDisposable> handles)? _prepared;

	private Task? _prepareTask;

	private string _prepareKey = "";

	private string _problem = "";

	/// <summary>The percent of the first reading of a JPEG 2000 raster (the index of its packets), -1 when nothing of the kind is under way; read by the UI thread, written by the reading thread.</summary>
	private int _indexPercent = -1;

	private CancellationTokenSource? _prepareCts;

	private CancellationTokenSource? _previewCts;

	private Task? _previewTask;

	private int _previewGeneration;

	private PreviewConduit? _conduit;

	private readonly object _lock = new object();

	/// <summary>One reader at a time for the prepared source: the preview (a worker) and the estimates (the UI thread) both read it (AUD-2 m-5).</summary>
	private readonly SourceGate _gate = new SourceGate();

	private Job? _lastPreviewJob;

	private bool _disposed;

	public Action? Ready { get; set; }

	public WizardSession(RhinoDoc doc)
	{
		_doc = doc;
		_audit = BuildRunner.AuditOptionsFor(doc);
	}

	private static string KeyOf(Job j)
	{
		return string.Join("|", j.Sources.Select((JobSource s) => s.Path)) + "#" + j.OverlapRule + "#" + j.DataOps.Resample.Policy.ToString() + "#" + j.DataOps.Resample.TargetStep;
	}

	public IElevationSource? Source(Job job, out string problem)
	{
		problem = "";
		if (job.Sources.Count == 0)
		{
			problem = Loc.T("wizard.session.p.nosources");
			return null;
		}
		string key = KeyOf(job);
		(IElevationSource source, AuditReport audit, List<IDisposable> handles)? old;
		lock (_lock)
		{
			if (_disposed)
			{
				problem = Loc.T("wizard.session.p.closed");
				return null;
			}
			if (_prepared.HasValue && key == _key)
			{
				return _prepared.Value.source;
			}
			if (_prepareTask != null && !_prepareTask.IsCompleted && _prepareKey == key)
			{
				int indexPercent = Volatile.Read(ref _indexPercent);
				problem = (indexPercent >= 0) ? Loc.F("wizard.session.p.jp2index", indexPercent.ToString(System.Globalization.CultureInfo.InvariantCulture)) : Loc.T("wizard.session.p.reading");
				return null;
			}
			if (_prepareTask != null && _prepareTask.IsCompleted && _prepareKey == key && _problem.Length > 0)
			{
				problem = _problem;
				return null;
			}
			CancelPreview(keepConduit: true);
			old = _prepared;
			_prepared = null;
			if (old.HasValue)
			{
				// the handles close when no reader is inside (a preview that was cancelled may still be reading)
				_gate.Retire(Free);
			}
			Job snapshot = Job.FromJson(job.ToJson());
			_prepareKey = key;
			_problem = "";
			_prepareCts?.Cancel();
			CancellationTokenSource prepareCts = (_prepareCts = new CancellationTokenSource());
			Volatile.Write(ref _indexPercent, -1);
			_prepareTask = Task.Run(delegate
			{
				try
				{
					(IElevationSource, AuditReport, List<IDisposable>) value = PipelineRunner.Prepare(snapshot, _audit, prepareCts.Token, null, delegate(double f)
					{
						Volatile.Write(ref _indexPercent, (int)(f * 100.0));
					});
					lock (_lock)
					{
						if (_disposed || _prepareKey != key)
						{
							foreach (IDisposable item in value.Item3)
							{
								item.Dispose();
							}
							return;
						}
						if (value.Item1 == null)
						{
							foreach (IDisposable item2 in value.Item3)
							{
								item2.Dispose();
							}
							_problem = Loc.T("wizard.session.p.auditblocks");
						}
						else
						{
							_prepared = value;
							_key = key;
						}
					}
				}
				catch (TerraException ex)
				{
					lock (_lock)
					{
						if (_prepareKey == key)
						{
							_problem = ex.Msg.ToString();
						}
					}
				}
				catch (Exception ex2) when (!(ex2 is OperationCanceledException))
				{
					lock (_lock)
					{
						if (_prepareKey == key)
						{
							_problem = ex2.Message;
						}
					}
				}
				Action ready = Ready;
				if (ready != null)
				{
					RhinoApp.InvokeOnUiThread((Delegate)ready, Array.Empty<object>());
				}
			});
			problem = Loc.T("wizard.session.p.reading");
			return null;
		}
		void Free()
		{
			foreach (IDisposable item3 in old.Value.handles)
			{
				item3.Dispose();
			}
		}
	}

	public string Estimate(Job job)
	{
		if (job.Aoi == null)
		{
			return Loc.T("wizard.session.noarea");
		}
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return Loc.F("wizard.session.estimate", problem);
		}
		try
		{
			BuildEstimate buildEstimate = null;
			if (!Read(() => { buildEstimate = Estimates.Quick(elevationSource, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid); }))
			{
				return Loc.T("wizard.session.busy");
			}
			IEnumerable<string> enumerable = from m in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin)
				select m.ToString();
			return Loc.F("wizard.session.estimate", buildEstimate.Describe(Loc.French)) + (enumerable.Any() ? ("\n" + string.Join("\n", enumerable)) : "");
		}
		catch (TerraException ex)
		{
			return ex.Msg.ToString();
		}
	}

	public string EstimateRefined(Job job)
	{
		if (job.Aoi == null)
		{
			return Loc.T("wizard.session.noarea");
		}
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return Loc.F("wizard.session.estimate", problem);
		}
		try
		{
			BuildEstimate buildEstimate = null;
			if (!Read(() => { buildEstimate = Estimates.Calibrated(elevationSource, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, 120000, null, job.Solid); }))
			{
				return Loc.T("wizard.session.busy");
			}
			IEnumerable<string> enumerable = from m in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin)
				select m.ToString();
			return Loc.F("wizard.session.refined", buildEstimate.Describe(Loc.French)) + (enumerable.Any() ? ("\n" + string.Join("\n", enumerable)) : "");
		}
		catch (TerraException ex)
		{
			return ex.Msg.ToString();
		}
	}

	public (QuickPlan? plan, string problem) QuickPlan(Job job, QuickChoices choices)
	{
		if (job.Aoi == null)
		{
			return (plan: null, problem: Loc.T("wizard.session.areafirst"));
		}
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return (plan: null, problem: problem);
		}
		try
		{
			QuickPlan? planned = null;
			if (!Read(() => { planned = QuickPlanner.Plan(elevationSource, job, choices); }))
			{
				return (plan: null, problem: Loc.T("wizard.session.busy"));
			}
			return (plan: planned, problem: "");
		}
		catch (TerraException ex)
		{
			return (plan: null, problem: ex.Msg.ToString());
		}
	}

	public string AreaStats(Job job, Aoi aoi)
	{
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return problem;
		}
		try
		{
			string described = "";
			if (!Read(() => { described = AoiStatistics.Compute(elevationSource, aoi, job.Surface).Describe(); }))
			{
				return Loc.T("wizard.session.busy");
			}
			return described;
		}
		catch (TerraException ex)
		{
			return ex.Msg.ToString();
		}
	}

	/// <summary>
	/// Reads the prepared source on the calling thread, alone. A running preview is told to stop first (it checks its token often) so the wait is short, and it is started again afterwards.
	/// Returns false when the source stayed busy for 5 seconds; nothing was read then.
	/// </summary>
	private bool Read(Action work)
	{
		bool hadPreview = _previewTask != null && !_previewTask.IsCompleted;
		if (hadPreview)
		{
			CancelPreview(keepConduit: true);
		}
		bool ran = _gate.Run(work, 5000);
		if (hadPreview && _lastPreviewJob != null && !_disposed)
		{
			StartPreview(_lastPreviewJob);
		}
		return ran;
	}

	public void StartPreview(Job job)
	{
		_lastPreviewJob = Job.FromJson(job.ToJson());
		CancelPreview(keepConduit: true);
		if (job.Aoi == null || job.Sources.Count == 0)
		{
			return;
		}
		Job i = Job.FromJson(job.ToJson());
		i.AcknowledgeAllWarnings = true;
		i.Solid.Enabled = false;
		i.Verify.AfterBuild = false;
		i.Style.ContourInterval = 0.0;
		i.Document = new DocumentOptions();
		i.Surface.Mode = SurfaceMode.AdaptiveTin;
		i.Surface.MaxError = Math.Max(0.5, job.Surface.MaxError * 10.0);
		i.Tin.ErrorMode = TinErrorMode.Absolute;
		i.Tin.Lod = new LodOptions
		{
			Enabled = false
		};
		i.Origin = BuildRunner.TransformFor(_doc, i);
		if (Source(job, out string _) == null)
		{
			return;
		}
		CancellationTokenSource cts = new CancellationTokenSource();
		_previewCts = cts;
		int gen = ++_previewGeneration;
		(IElevationSource, AuditReport, List<IDisposable>) prep;
		lock (_lock)
		{
			if (!_prepared.HasValue)
			{
				return;
			}
			prep = _prepared.Value;
		}
		_previewTask = Task.Run(delegate
		{
			try
			{
				Mesh mesh = null;
				bool ranPreview = _gate.Run(delegate
				{
					if (cts.IsCancellationRequested)
					{
						return;
					}
					using PipelineResult pipelineResult = PipelineRunner.RunPrepared(i, prep, new Progress
					{
						Token = cts.Token
					});
					mesh = RhinoBuilders.ToMesh(pipelineResult.Parts[0], out bool _);
				}, Timeout.Infinite);
				if (!ranPreview || mesh == null)
				{
					return;
				}
				RhinoApp.InvokeOnUiThread((Delegate)(Action)delegate
				{
					if (gen == _previewGeneration && !cts.IsCancellationRequested && !_disposed)
					{
						if (_conduit == null)
						{
							WizardSession wizardSession = this;
							PreviewConduit previewConduit = new PreviewConduit();
							((DisplayConduit)previewConduit).Enabled = true;
							wizardSession._conduit = previewConduit;
						}
						Mesh replaced = _conduit.Preview;
						_conduit.Preview = mesh;
						((DisplayConduit)_conduit).Enabled = true;
						_doc.Views.Redraw();
						replaced?.Dispose(); // the previous preview mesh is no longer drawn (AUD-2 m-9)
					}
					else
					{
						mesh.Dispose(); // the result arrived after the generation changed or the session closed: nobody will draw it
					}
				}, Array.Empty<object>());
			}
			catch (OperationCanceledException)
			{
			}
			catch (Exception ex3)
			{
				Exception ex4 = ex3;
				Exception ex = ex4;
				RhinoApp.InvokeOnUiThread((Delegate)(Action)delegate
				{
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.WizardSession.1", ex.Message));
				}, Array.Empty<object>());
			}
		});
	}

	public void CancelPreview(bool keepConduit = false)
	{
		try
		{
			_previewCts?.Cancel();
		}
		catch (ObjectDisposedException)
		{
		}
		_previewGeneration++;
		if (!keepConduit && _conduit != null)
		{
			_conduit.Close();
			_conduit.Preview?.Dispose(); // this session made it
			_conduit.Preview = null;
			_conduit = null;
			_doc.Views.Redraw();
		}
	}

	private void DisposePrepared()
	{
		if (!_prepared.HasValue)
		{
			return;
		}
		foreach (IDisposable item in _prepared.Value.handles)
		{
			item.Dispose();
		}
		_prepared = null;
	}

	/// <summary>Stops the first reading of a raster that is under way (the reading polls the token about every 10 ms).</summary>
	public void CancelReading()
	{
		_prepareCts?.Cancel();
	}

	public void Dispose()
	{
		_prepareCts?.Cancel();
		CancelPreview();
		try
		{
			_previewTask?.Wait(3000);
		}
		catch (AggregateException)
		{
		}
		try
		{
			_prepareTask?.Wait(3000);
		}
		catch (AggregateException)
		{
		}
		lock (_lock)
		{
			_disposed = true;
		}
		// the handles close when no reader is left: at once, or after a preview that did not stop within the wait above
		_gate.Retire(delegate
		{
			lock (_lock)
			{
				DisposePrepared();
			}
		});
	}
}
