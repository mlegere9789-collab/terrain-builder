using System;
using System.Linq;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.FixO;

/// <summary>M3.a / ADD8 (fix agent O): the site data is fetched automatically after a build, only after the person agreed once, with a remembered, visible and revocable choice, and never offline or without a place.</summary>
[Collection("Localization")]
public sealed class EnvAutoFetchTests
{
	private static EnvSiteInputs Valparaiso()
	{
		return new EnvSiteInputs { Options = new EnvOptions { PlaceMode = EnvPlaceMode.Manual, Latitude = -33.05, Longitude = -71.62 }, DocumentName = "Casa" };
	}

	private static EnvSiteInputs Site(EnvOptions o)
	{
		return new EnvSiteInputs { Options = o, DocumentName = "Casa" };
	}

	private static EnvOptions Manual(Action<EnvOptions> change = null)
	{
		var o = new EnvOptions { PlaceMode = EnvPlaceMode.Manual, Latitude = -33.05, Longitude = -71.62 };
		change?.Invoke(o);
		return o;
	}

	[Fact]
	public void NothingHappensUntilThePersonSwitchesItOnAndTheDefaultIsOff()
	{
		Assert.False(new EnvOptions().AutoFetch);
		Assert.False(new EnvOptions().OnlineConsent);
		EnvOptions o = Manual();
		Assert.Equal(AutoFetchStep.Off, EnvAutoFetch.Decide(o, Site(o), new AutoFetchSession(), true).Step);
		// even with the permission for the internet, the automatic fetch stays off
		o.OnlineConsent = true;
		Assert.Equal(AutoFetchStep.Off, EnvAutoFetch.Decide(o, Site(o), new AutoFetchSession(), true).Step);
	}

	[Fact]
	public void SwitchedOnWithoutThePermissionItAsksOnceAndAYesRemembersBothSettings()
	{
		EnvOptions o = Manual(x => x.AutoFetch = true);
		var session = new AutoFetchSession();
		AutoFetchDecision d = EnvAutoFetch.Decide(o, Site(o), session, true);
		Assert.Equal(AutoFetchStep.NeedsConsent, d.Step);
		// the question says what is contacted and what is sent, in both languages
		string en = EnvAutoFetch.ConsentText(false);
		string fr = EnvAutoFetch.ConsentText(true);
		Assert.Contains("rounded coordinates", en);
		Assert.Contains("coordonnées arrondies", fr);
		Assert.Contains("open-meteo", en, StringComparison.OrdinalIgnoreCase);
		Assert.Contains("rest.isric.org", fr);
		// Yes: both settings are on (visible in Settings) and the fetch runs
		EnvAutoFetch.Accept(o);
		Assert.True(o.AutoFetch);
		Assert.True(o.OnlineConsent);
		d = EnvAutoFetch.Decide(o, Site(o), session, true);
		Assert.Equal(AutoFetchStep.Run, d.Step);
		Assert.Equal(-33.05, d.Place.Latitude, 6);
	}

	[Fact]
	public void NoAndNotNowAreRespectedAndRevokingSwitchesBothOff()
	{
		EnvOptions o = Manual(x => x.AutoFetch = true);
		var session = new AutoFetchSession();
		// "not now": this session only, the settings are untouched
		session.NotNow = true;
		Assert.Equal(AutoFetchStep.SkipNotNow, EnvAutoFetch.Decide(o, Site(o), session, true).Step);
		Assert.True(o.AutoFetch);
		// "no": the automatic fetch is switched off, the permission is left as it was
		o.OnlineConsent = true;
		EnvAutoFetch.Decline(o);
		Assert.False(o.AutoFetch);
		Assert.True(o.OnlineConsent);
		// revoking in Settings: both off
		o.AutoFetch = true;
		EnvAutoFetch.Revoke(o);
		Assert.False(o.AutoFetch);
		Assert.False(o.OnlineConsent);
		Assert.Equal(AutoFetchStep.Off, EnvAutoFetch.Decide(o, Site(o), new AutoFetchSession(), true).Step);
	}

	[Fact]
	public void OfflineModeAFailedBuildAndAMissingPlaceNeverFetch()
	{
		EnvOptions o = Manual(x => { x.AutoFetch = true; x.OnlineConsent = true; x.OfflineMode = true; });
		Assert.Equal(AutoFetchStep.SkipOffline, EnvAutoFetch.Decide(o, Site(o), new AutoFetchSession(), true).Step);
		o.OfflineMode = false;
		Assert.Equal(AutoFetchStep.SkipBuildFailed, EnvAutoFetch.Decide(o, Site(o), new AutoFetchSession(), false).Step);
		// no place anywhere: W1191, and nothing is guessed
		EnvOptions none = new EnvOptions { AutoFetch = true, OnlineConsent = true, PlaceMode = EnvPlaceMode.Auto };
		AutoFetchDecision d = EnvAutoFetch.Decide(none, Site(none), new AutoFetchSession(), true);
		Assert.Equal(AutoFetchStep.SkipNoPlace, d.Step);
		Assert.Equal("W1191", d.Message.Code);
	}

	[Fact]
	public void TheSameSiteIsFetchedOncePerSessionAndAgainWhenTheSiteOrTheTopicsChange()
	{
		EnvOptions o = Manual(x => { x.AutoFetch = true; x.OnlineConsent = true; });
		var session = new AutoFetchSession();
		AutoFetchDecision d = EnvAutoFetch.Decide(o, Site(o), session, true);
		Assert.Equal(AutoFetchStep.Run, d.Step);
		EnvAutoFetch.MarkDone(session, d.Key);
		Assert.Equal(AutoFetchStep.SkipDone, EnvAutoFetch.Decide(o, Site(o), session, true).Step);
		o.IncludeHazards = false;
		Assert.Equal(AutoFetchStep.Run, EnvAutoFetch.Decide(o, Site(o), session, true).Step);
		o.IncludeHazards = true;
		o.Latitude = 52.09; o.Longitude = 5.12;
		Assert.Equal(AutoFetchStep.Run, EnvAutoFetch.Decide(o, Site(o), session, true).Step);
	}

	[Fact]
	public void TheRunOptionsAreACopyThatDoesNotOpenTheBrowserAndLeavesThePersonsOptionsAlone()
	{
		EnvOptions o = Manual(x => { x.AutoFetch = true; x.OnlineConsent = true; x.OpenReport = true; x.Units = EnvUnits.Imperial; x.PrivacyDecimals = 1; });
		EnvOptions c = EnvAutoFetch.OptionsForRun(o);
		Assert.False(c.OpenReport);
		Assert.True(o.OpenReport);
		Assert.Equal(EnvUnits.Imperial, c.Units);
		Assert.Equal(1, c.PrivacyDecimals);
		Assert.Equal(-33.05, c.Latitude, 6);
		Assert.True(c.OnlineConsent);
	}

	[Fact]
	public void TheSettingsMessagesAndTheWizardAreWiredInBothLanguages()
	{
		SettingEntry e = SettingsCatalog.All.First(x => x.Path == "Env.AutoFetch");
		foreach (bool fr in new[] { false, true })
		{
			bool old = Localization.French;
			Localization.French = fr;
			try
			{
				Assert.NotEmpty(e.Label());
				Assert.NotEmpty(e.Tip());
				Assert.Contains(fr ? "accord" : "agree", e.Tip());
			}
			finally { Localization.French = old; }
		}
		foreach (string code in new[] { "I1190", "W1191", "W1192" })
		{
			Assert.True(EnvAutoMessages.Codes.ContainsKey(code));
		}
		Assert.Contains("AutoFetch", EnvDialogModel.DataFields);
		string build = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.Plugin/Terra.Plugin/BuildRunner.cs");
		Assert.Contains("EnvAutoRun.AfterBuild", build);
		string wizard = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.UI/Terra.UI/TerrainWizard.cs");
		Assert.Contains("AutoFetchGet", wizard);
		string run = Terra.Tests.FixK.KTestKit.ReadRepo("src/Terra.Plugin/Terra.Plugin/EnvAutoRun.cs");
		Assert.Contains("EnvAutoFetch.Decide", run);
		Assert.Contains("ShowMessageButton.YesNoCancel", run);
		Assert.Equal("Env.AutoFetch", e.Path);
	}
}
