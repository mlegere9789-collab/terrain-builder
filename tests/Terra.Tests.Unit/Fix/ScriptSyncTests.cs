using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 M-3: RhinoApp.RunScript runs to completion only inside a script runner command. No normal command may call it and go on as if it had finished.</summary>
public class ScriptSyncTests
{
	[Fact]
	public void DeferredScripts_handsOutOneScriptAtATime_inOrder_andNeverInsideACommand()
	{
		var q = new DeferredScripts();
		Assert.True(q.Add("_TerrainCityUpdate"));
		Assert.True(q.Add("_TerrainReport"));
		Assert.False(q.Add(""));
		Assert.False(q.Add("   "));
		Assert.Equal(2, q.Count);
		Assert.Null(q.TakeNext(commandRunning: true)); // a command is running: nothing starts
		Assert.Equal(2, q.Count);
		Assert.Equal("_TerrainCityUpdate", q.TakeNext(false));
		Assert.Equal("_TerrainReport", q.TakeNext(false));
		Assert.Null(q.TakeNext(false));
		Assert.Equal(0, q.Count);
	}

	[Fact]
	public void DeferredScripts_doesNotQueueTheSameScriptTwiceInARow_andCanBeCancelled()
	{
		var q = new DeferredScripts();
		q.Add("_Terrain"); q.Add("_Terrain");
		Assert.Equal(1, q.Count);
		q.Add("_TerrainReport"); q.Add("_Terrain");
		Assert.Equal(3, q.Count);
		Assert.Equal(3, q.Clear());
		Assert.Null(q.TakeNext(false));
	}

	[Fact]
	public void DeferredScripts_isSafeWhenSeveralThreadsQueue()
	{
		var q = new DeferredScripts();
		System.Threading.Tasks.Parallel.For(0, 200, i => q.Add("s" + i));
		int n = 0;
		while (q.TakeNext(false) != null) n++;
		Assert.Equal(200, n);
	}

	[Theory]
	[InlineData(true, true, true)]
	[InlineData(true, false, false)]
	[InlineData(false, true, false)]
	[InlineData(false, false, false)]
	public void ARealRenderIsOnlyAskedForInsideAScriptRunnerCommand(bool wantRender, bool scriptRunner, bool expected)
	{
		Assert.Equal(expected, DeferredScripts.RenderIsSafe(wantRender, scriptRunner));
	}

	private static readonly string[] AllowedRunScript =
	{
		"ScriptLauncher.cs",      // from the Idle event, outside any command: documented to return and run the script
		"RhinoSunSeries.cs",      // only inside a script runner command (guarded by RenderIsSafe)
		"TerrainPanelView.cs",    // a panel button: outside any command
		"PanelPlaceHost.cs",      // a panel button: outside any command
	};

	[Fact]
	public void RunScriptIsCalledOnlyWhereItsBehaviourIsDocumented()
	{
		int sites = 0;
		var bad = new List<string>();
		foreach (string f in SourceTree.RhinoLayer())
		{
			int n = Regex.Matches(SourceTree.Code(f), @"RhinoApp\.RunScript\(").Count;
			if (n == 0) continue;
			sites += n;
			if (!AllowedRunScript.Contains(SourceTree.Name(f))) bad.Add(SourceTree.Name(f) + " x" + n);
		}
		Assert.True(sites >= 4, "RunScript sites: " + sites);
		Assert.True(bad.Count == 0, "RunScript in a normal command (queue it with ScriptLauncher.Defer): " + string.Join(", ", bad));
	}

	[Fact]
	public void TheSunSeriesRendersOnlyInAScriptRunnerCommand_andRestoresTheRenderSettings()
	{
		string series = SourceTree.Code(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoSun/RhinoSunSeries.cs"));
		int guard = series.IndexOf("DeferredScripts.RenderIsSafe(", StringComparison.Ordinal);
		int run = series.IndexOf("RhinoApp.RunScript(", StringComparison.Ordinal);
		Assert.True(guard > 0 && run > guard, "RunScript must come after the script-runner check");
		Assert.Contains("InScriptRunnerCommand()", series);
		// m-6: the settings changed for the render come back in a finally block
		int fin = series.IndexOf("finally", StringComparison.Ordinal);
		Assert.True(fin > run);
		Assert.Contains("back.ImageSize = oldSize", series.Substring(fin));
		Assert.Contains("back.UseViewportSize = oldUseViewport", series.Substring(fin));
		string cmd = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/SunCommandBase.cs");
		Assert.Matches(@"\[CommandStyle\(Rhino\.Commands\.Style\.ScriptRunner\)\]\s*public sealed class TerrainSunSeries", cmd);
		string actions = SourceTree.Read("src/Terra.Plugin/Terra.Plugin/SunActions.cs");
		Assert.Contains("sun.cmd.viewportNotRender", actions);
		foreach (string lang in new[] { "en", "fr" })
		{
			Assert.False(string.IsNullOrWhiteSpace(Localization.Table(lang)["sun.cmd.viewportNotRender"]));
		}
	}

	[Fact]
	public void PlanStepsThatStartACommandAreHonestAboutItStartingLater()
	{
		string hosts = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/IntentHosts.cs"));
		Assert.Equal(5, Regex.Matches(hosts, @"ScriptLauncher\.Defer\(").Count);
		foreach (string lang in new[] { "en", "fr" })
		{
			var t = Localization.Table(lang);
			Assert.Matches("(?i)(ends|termin)", t["intent.module.opened"]);
			Assert.Matches("(?i)(ends|termin)", t["intent.module.reportOpened"]);
		}
		string ops = File.ReadAllText(SourceTree.Path_("src/Terra.Intent/OpsCity.cs"));
		Assert.DoesNotContain("\"City updated.\"", ops);
		Assert.DoesNotContain("\"Report shown.\"", ops);
		Assert.DoesNotContain("\"City built.\"", ops);
	}
}
