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

	private CancellationTokenSource? _previewCts;

	private Task? _previewTask;

	private int _previewGeneration;

	private PreviewConduit? _conduit;

	private readonly object _lock = new object();

	private readonly object _readLock = new object();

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
			problem = "no sources chosen";
			return null;
		}
		string key = KeyOf(job);
		(IElevationSource source, AuditReport audit, List<IDisposable> handles)? old;
		lock (_lock)
		{
			if (_disposed)
			{
				problem = "closed";
				return null;
			}
			if (_prepared.HasValue && key == _key)
			{
				return _prepared.Value.source;
			}
			if (_prepareTask != null && !_prepareTask.IsCompleted && _prepareKey == key)
			{
				problem = "reading the tiles...";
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
				Task previewTask = _previewTask;
				if (previewTask == null || previewTask.IsCompleted)
				{
					Free();
				}
				else
				{
					previewTask.ContinueWith(delegate
					{
						Free();
					});
				}
			}
			Job snapshot = Job.FromJson(job.ToJson());
			_prepareKey = key;
			_problem = "";
			_prepareTask = Task.Run(delegate
			{
				try
				{
					(IElevationSource, AuditReport, List<IDisposable>) value = PipelineRunner.Prepare(snapshot, _audit);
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
							_problem = "the audit blocks these files";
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
			problem = "reading the tiles...";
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
			return "Choose an area to see the estimate.";
		}
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return "Estimate: " + problem;
		}
		try
		{
			BuildEstimate buildEstimate;
			lock (_readLock)
			{
				buildEstimate = Estimates.Quick(elevationSource, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, null, job.Solid);
			}
			IEnumerable<string> enumerable = from m in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin)
				select m.ToString();
			return $"Estimate: {buildEstimate}" + (enumerable.Any() ? ("\n" + string.Join("\n", enumerable)) : "");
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
			return "Choose an area to see the estimate.";
		}
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return "Estimate: " + problem;
		}
		try
		{
			BuildEstimate buildEstimate;
			lock (_readLock)
			{
				buildEstimate = Estimates.Calibrated(elevationSource, job.Aoi, job.Surface, job.Tin, job.Solid.Enabled, 120000, null, job.Solid);
			}
			IEnumerable<string> enumerable = from m in Budgets.Check(buildEstimate, job.Surface, job.Limits, job.Surface.Mode == SurfaceMode.AdaptiveTin)
				select m.ToString();
			return $"Refined estimate (measured on a pilot): {buildEstimate}" + (enumerable.Any() ? ("\n" + string.Join("\n", enumerable)) : "");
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
			return (plan: null, problem: "Choose an area first.");
		}
		string problem;
		IElevationSource elevationSource = Source(job, out problem);
		if (elevationSource == null)
		{
			return (plan: null, problem: problem);
		}
		try
		{
			lock (_readLock)
			{
				return (plan: QuickPlanner.Plan(elevationSource, job, choices), problem: "");
			}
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
			lock (_readLock)
			{
				return AoiStatistics.Compute(elevationSource, aoi, job.Surface).Describe();
			}
		}
		catch (TerraException ex)
		{
			return ex.Msg.ToString();
		}
	}

	public void StartPreview(Job job)
	{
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
				using PipelineResult pipelineResult = PipelineRunner.RunPrepared(i, prep, new Progress
				{
					Token = cts.Token
				});
				bool doublePrecision;
				Mesh mesh = RhinoBuilders.ToMesh(pipelineResult.Parts[0], out doublePrecision);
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
						_conduit.Preview = mesh;
						((DisplayConduit)_conduit).Enabled = true;
						_doc.Views.Redraw();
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

	public void Dispose()
	{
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
			DisposePrepared();
		}
	}
}
