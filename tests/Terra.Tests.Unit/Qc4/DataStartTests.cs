using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Pipeline;
using Terra.Tests.Fix;
using Xunit;

namespace Terra.Tests.Qc4;

/// <summary>QC-4 M-4: the first-time user outside France is not stuck. The wizard offers the finder for any place, the Online data switch with its consent text, and the IGN France button only inside France; the area is checked before the gate and the contact is logged only when the request is made.</summary>
[Collection("NetworkGate")]
public sealed class DataStartTests
{
	private static string Read(string rel) => SourceTree.Read(rel);

	private static Job JobAt(string crs, double x0, double y0, double x1, double y1)
	{
		Job j = new Job();
		j.Place.Crs = crs;
		j.Aoi = Aoi.Rect(x0, y0, x1, y1, "area");
		return j;
	}

	// Lambert-93 box in Paris; UTM boxes in Nairobi (37 S), Utrecht (31 N), Valparaiso (19 S), Kyoto (53 N), Austin (14 N)
	public static IEnumerable<object[]> Outside()
	{
		yield return new object[] { "EPSG:32737", 257000.0, 9857000.0, 257500.0, 9857500.0 };
		yield return new object[] { "EPSG:32631", 641000.0, 5770000.0, 641500.0, 5770500.0 };
		yield return new object[] { "EPSG:32719", 262000.0, 6340000.0, 262500.0, 6340500.0 };
		yield return new object[] { "EPSG:32653", 586000.0, 3875000.0, 586500.0, 3875500.0 };
		yield return new object[] { "EPSG:32614", 621000.0, 3350000.0, 621500.0, 3350500.0 };
	}

	[Theory]
	[MemberData(nameof(Outside))]
	public void OutsideFranceTheNeutralFinderIsOfferedAndTheIgnButtonIsNot(string crs, double x0, double y0, double x1, double y1)
	{
		Job j = JobAt(crs, x0, y0, x1, y1);
		var card = DataStartModel.Decide(j, hasData: false, onlineData: false);
		Assert.True(card.ShowFind);
		Assert.True(card.FindIsPrimary);
		Assert.False(card.ShowIgn);
		Assert.True(card.ShowOnlineSwitch);
		Assert.False(card.OnlineOn);
		Assert.Equal("finddata.consent", card.ConsentKey);
		Assert.Equal("finddata.hint.nodata.off", card.HintKey);
		Assert.False(DataStartModel.InIgnCoverage(j));
	}

	[Fact]
	public void InsideFranceTheIgnButtonIsOfferedBesideTheFinder()
	{
		Job j = JobAt("EPSG:2154", 651000, 6862000, 651400, 6862400);
		var card = DataStartModel.Decide(j, hasData: false, onlineData: true);
		Assert.True(card.ShowFind && card.ShowIgn && card.ShowOnlineSwitch && card.OnlineOn);
		Assert.Equal("", card.ConsentKey);
		Assert.Equal("finddata.hint.nodata", card.HintKey);
	}

	[Fact]
	public void WithoutAnAreaOrWithoutANamedCrsTheIgnButtonIsHiddenButTheFinderIsThere()
	{
		var none = DataStartModel.Decide(new Job(), hasData: false, onlineData: false);
		Assert.True(none.ShowFind && !none.ShowIgn);
		Job unnamed = JobAt("", 651000, 6862000, 651400, 6862400);
		var card = DataStartModel.Decide(unnamed, hasData: true, onlineData: false);
		Assert.True(card.ShowFind && !card.ShowIgn);
		Assert.False(card.FindIsPrimary);
		Assert.Equal("finddata.hint.havedata", card.HintKey);
	}

	[Fact]
	public void TheAreaIsCheckedBeforeTheGateSoAPersonOutsideFranceIsNeverToldToSwitchTheInternetOnForIgn()
	{
		Job outside = JobAt("EPSG:32737", 257000, 9857000, 257500, 9857500);
		Assert.Equal(DataStartModel.IgnStep.RefuseArea, DataStartModel.IgnDownloadStep(outside, onlineOpen: false));
		Assert.Equal(DataStartModel.IgnStep.RefuseArea, DataStartModel.IgnDownloadStep(outside, onlineOpen: true));
		Job france = JobAt("EPSG:2154", 651000, 6862000, 651400, 6862400);
		Assert.Equal(DataStartModel.IgnStep.RefuseOffline, DataStartModel.IgnDownloadStep(france, onlineOpen: false));
		Assert.Equal(DataStartModel.IgnStep.Proceed, DataStartModel.IgnDownloadStep(france, onlineOpen: true));
		// the command does it in that order
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainDownload.cs");
		int area = cmd.IndexOf("IgnAccess.TryBox(", StringComparison.Ordinal);
		int gate = cmd.IndexOf("DataStartModel.IgnDownloadStep(", StringComparison.Ordinal);
		Assert.True(area > 0 && gate > area, "the area is checked before the gate");
		Assert.DoesNotContain("NetworkGate.Refused(\"data.geopf.fr\")", cmd);
	}

	[Fact]
	public void AContactIsRecordedWhenTheRequestIsAboutToBeMadeNotBeforeThePersonHasChosen()
	{
		string cmd = Read("src/Terra.Plugin/Terra.Plugin/TerrainDownload.cs");
		int product = cmd.IndexOf("CmdOpt.Pair(\"Product\")", StringComparison.Ordinal);
		int firstRecord = cmd.IndexOf("NetworkGate.Record(", StringComparison.Ordinal);
		int query = cmd.IndexOf("index.QueryAsync(", StringComparison.Ordinal);
		Assert.True(product > 0 && firstRecord > product, "nothing is recorded before the product is chosen");
		Assert.True(firstRecord < query, "the contact is recorded before the query is made");
		Assert.Equal(2, cmd.Split(new[] { "NetworkGate.Record(" }, StringSplitOptions.None).Length - 1);
		// the gate itself records nothing when it refuses
		NetworkGate.ResetRecord();
		NetworkGate.SetOnlineDataSource(() => false);
		Assert.False(NetworkGate.IsOpen(NetPurpose.Download));
		Assert.Throws<TerraException>(() => NetworkGate.Require(NetPurpose.Download, NetworkGate.IgnHost));
		Assert.Empty(NetworkGate.Allowed);
	}

	[Fact]
	public void TheWizardHostsTheFinderTheSwitchAndTheLabelledIgnButtonInBothDataCards()
	{
		string wiz = Read("src/Terra.UI/Terra.UI/TerrainWizard.cs");
		Assert.Equal(2, wiz.Split(new[] { "MakeFindDataBlock()" }, StringSplitOptions.None).Length - 1 - 1); // two uses and one definition
		Assert.Contains("WizardAction.FindData", wiz);
		Assert.DoesNotContain("Loc.T(\"download.tiles\")", wiz); // the IGN button lives in the block, shown by the model
		string block = Read("src/Terra.UI/Terra.UI/FindDataBlock.cs");
		Assert.Contains("DataStartModel.Decide(", block);
		Assert.Contains("_ign.Visible = card.ShowIgn", block);
		Assert.Contains("Loc.T(\"place.onlinedata.tip\")", block); // the consent text
		string term = Read("src/Terra.Plugin/Terra.Plugin/Terrain.cs");
		Assert.Contains("WizardAction.FindData", term);
		Assert.Contains("FindDataFlow.Run(", term);
		Assert.Contains("OnlineDataGet = ", term);
		Assert.Contains("OnlineDataSet = ", term);
		string flow = Read("src/Terra.Plugin/Terra.Plugin/FindDataFlow.cs");
		Assert.Contains("TerrainProviders.Run(doc)", flow);
		Assert.Contains("new PlaceDialog(", flow);
		// the box's own "Find data..." button must not start a command from inside the running one: it closes the window and the flow runs the finder
		Assert.Contains("class DialogHost : IPlaceHost", flow);
		Assert.Contains("CloseDialog?.Invoke();", flow);
		Assert.DoesNotContain("RunScript", flow);
		Assert.Contains("internal static Result Run(RhinoDoc doc)", Read("src/Terra.Plugin/Terra.Plugin/TerrainProviders.cs"));
	}

	[Fact]
	public void TheTextsSayWhatTheButtonsDoInBothLanguages()
	{
		foreach (string lang in new[] { "en", "fr" })
		{
			var t = Localization.Table(lang);
			Assert.Contains("IGN", t["download.tiles"]);
			Assert.Contains("France", t["download.tiles"]);
			Assert.Contains("France", t["download.tiles.tip"]);
			Assert.DoesNotContain("IGN", t["finddata.button"]);
			foreach (string k in new[] { "finddata.button", "finddata.button.tip", "finddata.online", "finddata.consent", "finddata.hint.nodata", "finddata.hint.nodata.off", "finddata.hint.havedata", "finddata.dlg.title", "finddata.dlg.go", "finddata.dlg.help" })
			{
				Assert.True(t.ContainsKey(k) && t[k].Length > 5, lang + " " + k);
			}
			// the consent text says what is sent and what never is
			Assert.Matches(lang == "en" ? "never your files" : "jamais vos fichiers", t["finddata.consent"]);
			// the old "Switch OnlineData on" text no longer sends a beginner to an option name they cannot find
			Assert.DoesNotContain("Switch OnlineData on", t["cmd.prov.offline"]);
			Assert.DoesNotContain("Activez DonneesEnLigne", t["cmd.prov.offline"]);
			Assert.DoesNotContain("in the settings", t["msg.W1044.fixen"]);
		}
		Assert.DoesNotContain("in the settings", NetworkGate.Refused("h").Fix);
	}
}
