using Terra.UI;
using System;
using System.Diagnostics;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.Commands;
using Rhino.PlugIns;
using Terra.Pipeline;

namespace Terra.Plugin;

public sealed class TerrainBenchmark : TerraCommand
{
	public override string EnglishName => "TerrainBenchmark";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_007e: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0205: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ed: Unknown result type (might be due to invalid IL or missing references)
		RhinoApp.WriteLine(Loc.T("cmd.terrainbenchmark.01"));
		CancellationTokenSource cts = new CancellationTokenSource();
		try
		{
			RhinoApp.EscapeKeyPressed += OnEsc;
			Stopwatch stopwatch = Stopwatch.StartNew();
			MachineSpeed result;
			try
			{
				Task<MachineSpeed> task = Task.Run(() => MachineSpeed.Calibrate());
				while (!task.IsCompleted)
				{
					RhinoApp.Wait();
					Thread.Sleep(25);
					if (cts.IsCancellationRequested)
					{
						RhinoApp.WriteLine(Loc.T("cmd.terrainbenchmark.02"));
						return (Result)1;
					}
				}
				if (task.IsFaulted)
				{
					RhinoApp.WriteLine(Loc.T("cmd.terrainbenchmark.03") + task.Exception.GetBaseException().Message);
					return (Result)3;
				}
				result = task.Result;
			}
			finally
			{
				RhinoApp.EscapeKeyPressed -= OnEsc;
			}
			MachineSpeed.Use(result);
			((PlugIn)TerraPlugin.Instance).Settings.SetString("machineSpeed", JsonSerializer.Serialize(result));
			double value = 1.0 / Math.Max(1E-12, result.ExactPerNode);
			RhinoApp.WriteLine(Loc.F("cmd.terrainbenchmark.04", stopwatch.Elapsed.TotalSeconds, value, 1.0 / Math.Max(1E-12, result.VerifyPerNode), 1.0 / Math.Max(1E-12, result.InsertPerVertex)));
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
