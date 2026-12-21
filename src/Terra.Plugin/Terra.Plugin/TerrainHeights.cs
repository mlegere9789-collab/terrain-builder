using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.Plugin;

public sealed class TerrainHeights : TerraCommand
{
	public override string EnglishName => "TerrainHeights";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0011: Expected O, but got Unknown
		//IL_006c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0071: Unknown result type (might be due to invalid IL or missing references)
		//IL_0073: Unknown result type (might be due to invalid IL or missing references)
		//IL_0076: Invalid comparison between Unknown and I4
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_007e: Invalid comparison between Unknown and I4
		//IL_0090: Unknown result type (might be due to invalid IL or missing references)
		//IL_0097: Expected O, but got Unknown
		//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00bd: Invalid comparison between Unknown and I4
		Job job = TerraPlugin.Instance.LoadDefaults();
		GetOption val = new GetOption();
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainHeights.1"));
		((GetBaseClass)val).AcceptNothing(true);
		string[] array = Compat.EnumGetNames<HeightMode>();
		System.Collections.Generic.List<LocalizeStringPair> modeList = array.Select(n => OptionPair.Of(n, ChoiceLabels.Text("Height.Mode", n))).ToList();
		// only the methods that cover the place of the model, with the accuracy their source states: the world geoid, the national grid of the country, others by download
		IReadOnlyList<HeightMethod> methods = MethodsOfPlace(job);
		List<LocalizeStringPair> methodList = new List<LocalizeStringPair> { OptionPair.Of("M0", Terra.Core.Localization.T("heights.method.auto")) };
		for (int i = 0; i < methods.Count; i++)
		{
			methodList.Add(OptionPair.Of("M" + (i + 1).ToString(CultureInfo.InvariantCulture), methods[i].Id + " - " + methods[i].AccuracyIn(Help.French) + " - " + HeightMethods.StatusText(methods[i], Help.French)));
		}
		int methodIndex = 0;
		for (int i = 0; i < methods.Count; i++)
		{
			if (string.Equals(methods[i].Id, job.Height.Grid, System.StringComparison.OrdinalIgnoreCase))
			{
				methodIndex = i + 1;
			}
		}
		if (methods.Count > 0)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("heights.method.header"));
		}
		((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Mode"), modeList, (int)job.Height.Mode);
		int methodOption = methods.Count > 0 ? ((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Method"), methodList, methodIndex) : -1;
		int num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Offset"), CmdOpt.Value(job.Height.Offset.ToString("0.###", CultureInfo.InvariantCulture)));
		((GetBaseClass)val).AcceptNothing(true);
		while (true)
		{
			GetResult val2 = val.Get();
			if ((int)val2 == 2)
			{
				break;
			}
			if ((int)val2 != 3)
			{
				return (Result)1;
			}
			if (methodOption >= 0 && ((GetBaseClass)val).Option().Index == methodOption)
			{
				int pick = ((GetBaseClass)val).Option().CurrentListOptionIndex;
				if (pick == 0)
				{
					job.Height.Grid = "";
				}
				else if (EnsureReady(methods[pick - 1]))
				{
					job.Height.Grid = methods[pick - 1].Id;
				}
				methodIndex = string.IsNullOrEmpty(job.Height.Grid) ? 0 : pick;
			}
			else if (((GetBaseClass)val).Option().Index == num)
			{
				GetNumber val3 = new GetNumber();
				val3.AcceptNothing(true);
				((GetBaseClass)val3).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainHeights.2"));
				((GetBaseClass)val3).SetDefaultNumber(job.Height.Offset);
				if ((int)val3.Get() == 4)
				{
					job.Height.Offset = ((GetBaseClass)val3).Number();
				}
			}
			else
			{
				job.Height.Mode = (HeightMode)((GetBaseClass)val).Option().CurrentListOptionIndex;
			}
			((GetBaseClass)val).ClearCommandOptions();
			((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Mode"), modeList, (int)job.Height.Mode);
			methodOption = methods.Count > 0 ? ((GetBaseClass)val).AddOptionList(CmdOpt.Pair("Method"), methodList, methodIndex) : -1;
			num = ((GetBaseClass)val).AddOption(CmdOpt.Pair("Offset"), CmdOpt.Value(job.Height.Offset.ToString("0.###", CultureInfo.InvariantCulture)));
		}
		TerraPlugin.Instance.SaveDefaults(job);
		RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainHeights.3", job.Height.Mode, job.Height.Offset, DatumNotes.Text(Help.French ? "fr" : "en", null, "short")));
		return (Result)0;
	}

	/// <summary>The height methods that cover the middle of the area of the job (empty when the job has no area or no named coordinate system).</summary>
	private static IReadOnlyList<HeightMethod> MethodsOfPlace(Job job)
	{
		Terra.AnyPlace.GeoBox? box = DownloadRouting.AreaOf(job, out Msg problem);
		if (!box.HasValue)
		{
			return new HeightMethod[0];
		}
		return HeightMethods.ForPlace(box.Value.CenterLon, box.Value.CenterLat);
	}

	/// <summary>A grid that is not on this computer is downloaded only when the person agrees (the size and the host are shown) and Online data is on; the file is checked against the published SHA-256 before it is kept.</summary>
	private static bool EnsureReady(HeightMethod m)
	{
		if (m.Status != HeightMethodStatus.DownloadNeeded)
		{
			return true;
		}
		if (!NetworkGate.IsOpen(NetPurpose.Download))
		{
			RhinoApp.WriteLine(NetworkGate.Refused(GeoidStore.Host).ToString());
			return false;
		}
		string question = Terra.Core.Localization.F("heights.method.confirm", m.Id, (m.Bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture), GeoidStore.Host);
		if (Rhino.UI.Dialogs.ShowMessage(question, Terra.Core.Localization.T("heights.method.confirm.title"), Rhino.UI.ShowMessageButton.YesNo, Rhino.UI.ShowMessageIcon.Question) != Rhino.UI.ShowMessageResult.Yes)
		{
			return false;
		}
		// Esc stops the download (as it does in TerrainDownload), and the line under the command prompt shows how much has arrived (QC10-10)
		System.Threading.CancellationTokenSource cts = new System.Threading.CancellationTokenSource();
		System.EventHandler onEsc = (object s, System.EventArgs e) => cts.Cancel();
		try
		{
			RhinoApp.EscapeKeyPressed += onEsc;
			using (HttpGridFetch fetch = new HttpGridFetch())
			{
				System.Threading.Tasks.Task<HeightGrid> task = System.Threading.Tasks.Task.Run(() => GeoidStore.DownloadAsync(m.Grid, true, fetch, cts.Token));
				string shown = "";
				while (!task.IsCompleted)
				{
					RhinoApp.Wait();
					System.Threading.Thread.Sleep(50);
					string line = Terra.Core.Localization.F("heights.method.progress", m.Id, (fetch.BytesReceived / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture), (m.Bytes / 1048576.0).ToString("0.0", CultureInfo.InvariantCulture));
					if (line != shown)
					{
						shown = line;
						RhinoApp.SetCommandPrompt(shown);
					}
				}
				RhinoApp.SetCommandPrompt("");
				task.GetAwaiter().GetResult();
			}
			RhinoApp.WriteLine(Terra.Core.Localization.F("heights.method.done", m.Id));
			return true;
		}
		catch (System.OperationCanceledException)
		{
			// a cancel is the person's Esc; a timeout of the HTTP client is also an OperationCanceledException, and says so
			RhinoApp.SetCommandPrompt("");
			RhinoApp.WriteLine(cts.IsCancellationRequested ? Terra.Core.Localization.F("heights.method.cancelled", m.Id) : DownloadFailureMessages.E1261(m.Id).ToString());
			return false;
		}
		catch (System.Exception ex) when (ex is CrsException || ex is System.Net.Http.HttpRequestException || ex is System.IO.IOException || ex is TerraException)
		{
			RhinoApp.SetCommandPrompt("");
			RhinoApp.WriteLine(Terra.Core.Localization.F("heights.method.failed", m.Id, ex.Message));
			return false;
		}
		finally
		{
			RhinoApp.EscapeKeyPressed -= onEsc;
			cts.Dispose();
		}
	}
}
