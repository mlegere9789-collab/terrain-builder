using System;
using Rhino;
using Rhino.Commands;
using Terra.Core;

namespace Terra.Plugin;

public abstract class TerraCommand : Command
{
	/// <summary>
	/// A library of Terrain Builder that Windows refuses to load (an App Control policy that allows only signed code is the likely reason) fails when a command is
	/// compiled or first uses it, which is before any of this code can catch it. This method therefore holds only the catch; the work is in <see cref="RunGuarded"/> (AUD-2 B-1).
	/// </summary>
	protected sealed override Result RunCommand(RhinoDoc doc, RunMode mode)
	{
		try
		{
			return RunGuarded(doc, mode);
		}
		catch (Exception ex) when (Terra.AppControl.LoadDiagnostic.IsLoadFailure(ex))
		{
			System.Reflection.Assembly me = typeof(TerraCommand).Assembly;
			RhinoApp.WriteLine(Terra.AppControl.LoadDiagnostic.Handle(Terra.AppControl.LoadDiagnostic.FolderOf(me), ex, Rhino.ApplicationSettings.AppearanceSettings.LanguageIdentifier == 1036, Terra.AppControl.LoadDiagnostic.VersionOf(me)));
			return Result.Failure;
		}
	}

	[System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
	private Result RunGuarded(RhinoDoc doc, RunMode mode)
	{
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_0016: Unknown result type (might be due to invalid IL or missing references)
		//IL_001c: Unknown result type (might be due to invalid IL or missing references)
		//IL_002d: Unknown result type (might be due to invalid IL or missing references)
		RhinoDoc doc2 = doc;
		return Run(mode, () => Execute(doc2, mode));
	}

	internal static Result Run(RunMode mode, Func<Result> body)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_001e: Unknown result type (might be due to invalid IL or missing references)
		Func<Result> body2 = body;
		return Guard(delegate
		{
			//IL_0001: Unknown result type (might be due to invalid IL or missing references)
			//IL_0007: Invalid comparison between Unknown and I4
			//IL_0014: Unknown result type (might be due to invalid IL or missing references)
			//IL_0019: Unknown result type (might be due to invalid IL or missing references)
			//IL_0023: Unknown result type (might be due to invalid IL or missing references)
			Ui.Scripted = (int)mode == 1;
			try
			{
				return body2();
			}
			finally
			{
				Ui.Scripted = false;
			}
		});
	}

	protected abstract Result Execute(RhinoDoc doc, RunMode mode);

	internal static Result Guard(Func<Result> body)
	{
		//IL_0001: Unknown result type (might be due to invalid IL or missing references)
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_0015: Unknown result type (might be due to invalid IL or missing references)
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0075: Unknown result type (might be due to invalid IL or missing references)
		//IL_0072: Unknown result type (might be due to invalid IL or missing references)
		try
		{
			return body();
		}
		catch (OperationCanceledException)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerraCommand.1"));
			return (Result)1;
		}
		catch (TerraException ex2)
		{
			RhinoApp.WriteLine(ex2.Msg.ToString());
			TerraPlugin.Log(ex2.Msg.ToString());
			return (Result)3;
		}
		catch (Exception ex3) when (Terra.AppControl.LoadDiagnostic.IsLoadFailure(ex3))
		{
			// a library of Terrain Builder that Windows or the installation refused at first use: say what happened and what to do, with a report
			System.Reflection.Assembly me = typeof(TerraCommand).Assembly;
			RhinoApp.WriteLine(Terra.AppControl.LoadDiagnostic.Handle(Terra.AppControl.LoadDiagnostic.FolderOf(me), ex3, Rhino.ApplicationSettings.AppearanceSettings.LanguageIdentifier == 1036, Terra.AppControl.LoadDiagnostic.VersionOf(me)));
			TerraPlugin.Log("library could not be loaded: " + ex3);
			return (Result)3;
		}
		catch (Exception ex3)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerraCommand.2", ex3.Message));
			TerraPlugin.Log("unexpected: " + ex3);
			return (Result)3;
		}
	}
}
