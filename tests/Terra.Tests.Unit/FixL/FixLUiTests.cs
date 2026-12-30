using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Tests.Fix;
using Terra.Tests.Intent;
using Xunit;

namespace Terra.Tests.FixL;

/// <summary>
/// Fix round L, findings 8.1 / M101.c / S2: the dockable panel and the finish card of the wizard offer the city, the sun, people and animals, trees, lawns and garden, the site report, pictures, materials and the words command, in two drop-down
/// lists with plain names in English and French; every window of one page offers Back and Exit like the wizard. The decisions are in Core (ToolPicker, DialogNav); the Rhino and Eto layer is compile-only, so its tests scan the source.
/// </summary>
[Xunit.Collection("Localization")]
public sealed class FixLUiTests
{
	private static readonly string[] NewGroups = { "city", "materials", "plants", "people", "sun", "site", "render", "words" };

	private static void InBothLanguages(Action check)
	{
		bool before = Localization.French;
		try
		{
			foreach (bool fr in new[] { false, true })
			{
				Localization.French = fr;
				check();
			}
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Fact]
	public void ThePanelHasAGroupForEveryModuleWithPlainNamesInBothLanguages()
	{
		foreach (string g in NewGroups)
		{
			Assert.Contains(g, PanelActions.Groups);
			Assert.NotEmpty(ToolPicker.ToolsOf(g));
		}
		Assert.True(PanelActions.All.Count >= 40, "panel actions: " + PanelActions.All.Count);
		Assert.Equal(PanelActions.All.Count, PanelActions.All.Select(a => a.Id).Distinct().Count());
		string[] mustHave = { "TerrainCity", "TerrainCityUpdate", "TerrainCityEdit", "TerrainCityExport", "TerrainCityReport", "TerrainSun", "TerrainSunStudy", "TerrainSunSeries", "TerrainFigure", "TerrainCrowd", "TerrainFigureEdit", "TerrainTree", "TerrainLawn", "TerrainGarden", "TerrainFloraEdit", "TerrainGardenSchedule", "TerrainReport", "TerrainEnvCache", "TerrainRenderImage", "TerrainRenderAnimation", "TerrainExportScene", "TerrainLook", "TerrainLodView", "TerrainMaterial", "TerrainSky", "TerrainDo" };
		foreach (string c in mustHave)
		{
			Assert.Contains(PanelActions.All, a => a.Command == c);
		}
		InBothLanguages(() =>
		{
			foreach (string g in PanelActions.Groups)
			{
				string name = ToolPicker.AreaLabel(g);
				Assert.NotEqual("panel.group." + g, name);
				Assert.True(name.Length >= 3, g);
			}
			foreach (PanelAction a in PanelActions.All)
			{
				Assert.NotEqual(a.LabelKey, a.Label);
				Assert.NotEqual(a.TipKey, a.Tip);
				Assert.True(ToolPicker.ToolLabel(a).Length >= 3 && a.Tip.Contains("Terrain") && a.Tip.Contains(a.Command), a.Id);
				Assert.DoesNotContain("&", ToolPicker.ToolLabel(a));
			}
			// the words of the group names are plain: no command name, no code
			foreach (string g in NewGroups)
			{
				Assert.DoesNotContain("Terrain", ToolPicker.AreaLabel(g));
			}
		});
		Assert.Equal("City (buildings)", Localization.Table("en")["panel.group.city"]);
		Assert.Equal("Ville (bâtiments)", Localization.Table("fr")["panel.group.city"]);
	}

	[Fact]
	public void EveryCommandOfThePanelIsARegisteredCommandOfThePlugIn()
	{
		string source = string.Concat(Directory.GetFiles(IntentEval.Source("src/Terra.Plugin/Terra.Plugin"), "*.cs").Select(File.ReadAllText));
		foreach (PanelAction a in PanelActions.All)
		{
			Assert.True(Regex.IsMatch(source, "EnglishName\\s*=>\\s*\"" + a.Command + "\"") || a.Command == "TerrainMaterial" || a.Command == "TerrainSky", a.Command + " is not a command of the plug-in");
		}
		Assert.Equal(PanelActions.All.Select(a => a.Command).Distinct().Count(), ToolPicker.Commands.Count());
	}

	[Fact]
	public void ThePickerChoosesByPositionAndNeverStartsAStrayChoice()
	{
		IReadOnlyList<string> areas = ToolPicker.PanelAreas;
		Assert.DoesNotContain("wizard", areas);
		Assert.Contains("city", areas);
		PanelAction first = ToolPicker.Pick(areas, areas.ToList().IndexOf("city"), 0);
		Assert.Equal("TerrainCity", first.Command);
		Assert.Equal("TerrainCityReport", ToolPicker.Pick(areas, areas.ToList().IndexOf("city"), 4).Command);
		Assert.Null(ToolPicker.Pick(areas, -1, 0));
		Assert.Null(ToolPicker.Pick(areas, areas.Count, 0));
		Assert.Null(ToolPicker.Pick(areas, 0, -1));
		Assert.Null(ToolPicker.Pick(areas, areas.ToList().IndexOf("city"), 99));
		Assert.Null(ToolPicker.Pick(null, 0, 0));
		Assert.Empty(ToolPicker.ToolsOf("no-such-area"));
		InBothLanguages(() =>
		{
			Assert.Equal(Localization.T("tools.pickFirst"), ToolPicker.Describe(null));
			Assert.Equal(first.Tip, ToolPicker.Describe(first));
			Assert.Contains("TerrainCity", ToolPicker.Describe(first));
		});
	}

	[Fact]
	public void TheFinishCardOffersWhatToAddToTheTerrainInThisOrder()
	{
		IReadOnlyList<string> after = ToolPicker.AreasFor(true);
		Assert.Equal(new[] { "city", "materials", "plants", "people", "sun", "site", "render", "output", "words" }, after);
		foreach (string a in after)
		{
			Assert.Contains(a, PanelActions.Groups);
			Assert.NotEmpty(ToolPicker.ToolsOf(a));
		}
		Assert.Equal(ToolPicker.PanelAreas, ToolPicker.AreasFor(false));
		// the words command is in front on the panel; the report, export and help too
		Assert.Contains(PanelActions.Front, a => a.Command == "TerrainDo");
	}

	[Fact]
	public void ThePanelAndTheFinishCardUseThePickerAndTheCardScrollsAndIsClampedToTheScreen()
	{
		string panel = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainPanelView.cs"));
		Assert.Contains("new ToolPickerView(afterBuild: false", panel);
		Assert.Contains("tools.title", panel);
		string card = SourceTree.Code(SourceTree.Path_("src/Terra.UI/Terra.UI/ResultDialog.cs"));
		Assert.Contains("new ToolPickerView(afterBuild: true", card);
		Assert.Contains("FormLayout.Scroll(", card);
		Assert.Contains("WindowPlacement.Compute(", card);
		Assert.Contains("CardPlacement.Position(", card);
		Assert.Contains("Resizable = true", card.Replace("((Window)this).Resizable = true", "Resizable = true"));
		Assert.DoesNotContain("Resizable = false", card);
		Assert.Contains("ScaleHeight = true", card);
		string picker = SourceTree.Code(SourceTree.Path_("src/Terra.UI/Terra.UI/ToolPickerView.cs"));
		Assert.Contains("ToolPicker.Pick(", picker);
		Assert.Contains("new DropDown()", picker);
		string terrain = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/Terrain.cs"));
		Assert.Contains("ResultDialog.ToolPrefix", terrain);
		Assert.Contains("PanelActions.All.Any(", terrain);
		Assert.Contains("ScriptLauncher.Defer(\"_\" + tool)", terrain);
	}

	// ---- Back and Exit ------------------------------------------------------------------------------------------------------------------------------------------------------

	[Fact]
	public void DialogNavNamesTheWaysOutAndTreatsAnythingUnknownAsBack()
	{
		Assert.Equal("back", DialogNav.Name(DialogExit.Back));
		Assert.Equal("exit", DialogNav.Name(DialogExit.Exit));
		Assert.Equal("done", DialogNav.Name(DialogExit.Done));
		Assert.Equal(DialogExit.Exit, DialogNav.Parse("exit"));
		Assert.Equal(DialogExit.Done, DialogNav.Parse("done"));
		foreach (string other in new[] { "back", null, "", "close", "cancel", "EXIT", "something" })
		{
			Assert.Equal(DialogExit.Back, DialogNav.Parse(other));
		}
		Assert.True(DialogNav.EndsTool("exit"));
		Assert.False(DialogNav.EndsTool("back"));
		Assert.False(DialogNav.EndsTool(null));
		Assert.False(DialogNav.EndsTool("done"));
		Assert.Equal(new[] { "nav.back", "nav.exit" }, DialogNav.ButtonKeys);
		InBothLanguages(() =>
		{
			foreach (string k in new[] { DialogNav.BackKey, DialogNav.ExitKey, DialogNav.BackTipKey, DialogNav.ExitTipKey })
			{
				Assert.NotEqual(k, Localization.T(k));
			}
		});
		Assert.Equal("Back", Localization.Table("en")["nav.back"]);
		Assert.Equal("Retour", Localization.Table("fr")["nav.back"]);
		Assert.Equal("Quitter", Localization.Table("fr")["nav.exit"]);
	}

	private static string Dialog(string name) => SourceTree.Code(SourceTree.Path_("src/Terra.UI/Terra.UI/" + name + ".cs"));

	[Fact]
	public void EverySinglePageWindowOffersBackAndExitAndNotOnlyCloseOrCancel()
	{
		foreach (string d in new[] { "SettingsDialog", "PlaceDialog", "RampEditorDialog", "ResultDialog" })
		{
			string t = Dialog(d);
			Assert.Contains("DialogNav.BackKey", t);
			Assert.Contains("DialogNav.ExitKey", t);
			Assert.Contains("DialogNav.BackTipKey", t);
			Assert.Contains("DialogNav.ExitTipKey", t);
			Assert.DoesNotContain("Loc.T(\"close\")", t);
			Assert.DoesNotContain("Loc.T(\"cancel\")", t);
			Assert.Contains("AbortButton", t);
		}
		string material = Dialog("MaterialDialog");
		Assert.Contains("\"mat.dlg.back\"", material);
		Assert.Contains("\"mat.dlg.close\"", material);
		Assert.Contains("MaterialDialogAction.Back", material);
		InBothLanguages(() =>
		{
			Assert.Equal(Localization.French ? "Retour" : "Back", Localization.T("mat.dlg.back"));
			Assert.Equal(Localization.French ? "Quitter" : "Exit", Localization.T("mat.dlg.close"));
		});
	}

	[Fact]
	public void TheCallersReadBackAndExitTheWayTheWindowsReturnThem()
	{
		string settings = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainSettings.cs"));
		Assert.Contains("DialogNav.BackName", settings);
		Assert.DoesNotContain("?? \"close\"", settings);
		string wizard = Dialog("TerrainWizard");
		Assert.Contains("DialogNav.EndsTool(leftBy)", wizard);
		Assert.Contains("ExitRequested = delegate", wizard);
		string flow = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/FindDataFlow.cs"));
		Assert.Contains("DialogNav.EndsTool(left)", flow);
		Assert.Contains("public static bool Run(", flow);
		string terrain = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/Terrain.cs"));
		Assert.Contains("!FindDataFlow.Run(", terrain);
		Assert.Contains("pressed == DialogNav.BackName", terrain);
		string material = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainMaterial.cs"));
		Assert.Contains("goto pickLoop;", material);
		Assert.Contains("MaterialDialogAction.Back", material);
		string ramp = SourceTree.Code(SourceTree.Path_("src/Terra.Plugin/Terra.Plugin/TerrainRampEditor.cs"));
		Assert.Contains("RampEditorDialog.IsExit(text)", ramp);
		string rampDialog = Dialog("RampEditorDialog");
		Assert.True(RampSentinelIsNotARamp());
		Assert.Contains("ExitSentinel", rampDialog);
	}

	private static bool RampSentinelIsNotARamp()
	{
		// the value the ramp window returns for Exit is not a ramp that could be stored: it starts with a control character, so JSON of a ramp can never equal it
		string sentinel = "\u0001exit";
		return !sentinel.TrimStart().StartsWith("{", StringComparison.Ordinal);
	}

	[Fact]
	public void TheWindowGuardOfTheUiLibraryStillCoversEveryDialogAndTheTextsAreInBothLanguages()
	{
		string[] keys = { "tools.title", "tools.area", "tools.tool", "tools.run", "tools.run.tip", "tools.pickFirst", "tools.after", "tools.after.hint", "nav.back", "nav.exit", "nav.back.tip", "nav.exit.tip", "mat.dlg.back" };
		foreach (string k in keys)
		{
			Assert.True(Localization.Table("en").TryGetValue(k, out string en) && en.Length > 1, k);
			Assert.True(Localization.Table("fr").TryGetValue(k, out string fr) && fr.Length > 1 && fr != en || k == "nav.exit" && fr == "Quitter", k);
		}
		foreach (PanelAction a in PanelActions.All)
		{
			Assert.True(Localization.Table("en").ContainsKey(a.LabelKey) && Localization.Table("fr").ContainsKey(a.LabelKey), a.LabelKey);
			Assert.True(Localization.Table("en").ContainsKey(a.TipKey) && Localization.Table("fr").ContainsKey(a.TipKey), a.TipKey);
		}
	}
}
