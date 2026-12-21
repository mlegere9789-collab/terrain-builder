using System;
using Rhino;
using Rhino.Commands;
using Rhino.UI;
using Terra.Core;
using Terra.Env;
using Terra.RhinoSite;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>
/// Site data after a build (M3.a, ADD8): when the setting "Fetch site data automatically" is on the site report is written right after the build, without TerrainReport. Nothing is fetched until the person has agreed once (the question below);
/// the answer is stored in the settings Env.AutoFetch and Env.OnlineConsent, which stay visible and revocable in Settings. Every decision is taken by <see cref="EnvAutoFetch"/> (headless, tested); this shell asks, runs and prints
/// (compile-only: the Rhino layer is never run in the build environment; see docs/RHINO_VERIFICATION.md CO-67).
/// </summary>
internal static class EnvAutoRun
{
	private static readonly AutoFetchSession Session = new AutoFetchSession();

	/// <summary>Called by the build after a successful run. Never throws and never changes the model.</summary>
	public static void AfterBuild(RhinoDoc doc, Job job, bool buildSucceeded)
	{
		try
		{
			Loc.French = Help.French;
			EnvOptions o = job.Env;
			AutoFetchDecision d = EnvAutoFetch.Decide(o, RhinoEnvSite.Read(doc, o), Session, buildSucceeded);
			if (d.Step == AutoFetchStep.SkipNoPlace && d.Message != null)
			{
				RhinoApp.WriteLine(d.Message.ToString());
				return;
			}
			if (d.Step == AutoFetchStep.NeedsConsent)
			{
				ShowMessageResult answer = Dialogs.ShowMessage(EnvAutoFetch.ConsentText(Loc.French) + "\n\n" + Loc.T("env.auto.answers"), Loc.T("env.auto.prompt"), ShowMessageButton.YesNoCancel, ShowMessageIcon.Question);
				if (answer == ShowMessageResult.Yes)
				{
					EnvAutoFetch.Accept(o);
					TerraPlugin.Instance.SaveDefaults(job);
					d.Step = AutoFetchStep.Run;
				}
				else if (answer == ShowMessageResult.No)
				{
					EnvAutoFetch.Decline(o);
					TerraPlugin.Instance.SaveDefaults(job);
					return;
				}
				else
				{
					Session.NotNow = true;
					return;
				}
			}
			if (d.Step != AutoFetchStep.Run)
			{
				return;
			}
			RhinoApp.WriteLine(EnvAutoMessages.AutoFetchStarted(d.Place.Name.Length > 0 ? d.Place.Name : d.Place.Describe()).ToString());
			Result r = EnvActions.RunReport(doc, EnvAutoFetch.OptionsForRun(o));
			if (r == Result.Success)
			{
				EnvAutoFetch.MarkDone(Session, d.Key);
			}
		}
		catch (Exception ex) when (ex is TerraException || ex is System.IO.IOException || ex is InvalidOperationException || ex is UnauthorizedAccessException)
		{
			RhinoApp.WriteLine(EnvAutoMessages.AutoFetchFailed(ex.Message).ToString());
		}
	}
}
