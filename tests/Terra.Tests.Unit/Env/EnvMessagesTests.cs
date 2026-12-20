using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Env;
using Xunit;

namespace Terra.Tests.Env;

[Collection("Localization")]
public class EnvMessagesTests
{
	private static readonly string[] Codes = { "E1050", "E1051", "E1052", "E1053", "E1054", "E1055", "W1056", "W1057", "W1058", "I1059" };

	[Fact]
	public void TheModuleOwnsExactlyTheCodes1050To1059()
	{
		Assert.Equal(Codes.OrderBy(c => c), EnvMessages.Codes.Keys.OrderBy(c => c));
		Assert.All(Codes, c => Assert.InRange(int.Parse(c.Substring(1)), 1050, 1059));
	}

	[Fact]
	public void SeverityFollowsTheLetter()
	{
		foreach (KeyValuePair<string, Severity> kv in EnvMessages.Codes)
		{
			Assert.Equal(kv.Key[0] == 'E' ? Severity.Block : (kv.Key[0] == 'W' ? Severity.Warn : Severity.Info), kv.Value);
		}
	}

	[Fact]
	public void NoOtherModuleUsesTheseCodes()
	{
		IEnumerable<string> keys = Localization.Table("en").Keys.Where(k => Regex.IsMatch(k, @"^msg\.[EWI]105\d\."));
		Assert.Equal(Codes.Length * 4, keys.Count());
		Assert.All(keys, k => Assert.Contains(k.Substring(4, 5), Codes));
	}

	[Fact]
	public void EveryCodeHasEnglishAndFrenchWithTheSamePlaceholders()
	{
		foreach (string c in Codes)
		{
			string en = Localization.Table("en")["msg." + c + ".en"];
			string fr = Localization.Table("fr")["msg." + c + ".text"];
			Assert.NotEmpty(fr);
			Assert.Equal(Placeholders(en), Placeholders(fr));
			string fixEn = Localization.Table("en")["msg." + c + ".fixen"];
			string fixFr = Localization.Table("fr")["msg." + c + ".fix"];
			Assert.Equal(Placeholders(fixEn), Placeholders(fixFr));
			Assert.Equal(fixEn.Length == 0, fixFr.Length == 0);
			Assert.NotEqual(en, fr);
		}
	}

	private static string Placeholders(string s)
	{
		return string.Join(",", Regex.Matches(s, @"\{\d+\}").Cast<Match>().Select(m => m.Value).Distinct().OrderBy(x => x));
	}

	[Fact]
	public void TheFactoriesFillEveryPlaceholder()
	{
		Msg[] all =
		{
			EnvMessages.NoConsent("Open-Meteo forecast", "api.open-meteo.com"), EnvMessages.Offline("weather"), EnvMessages.BadData("ISRIC SoilGrids", "no layers"), EnvMessages.BadPlace("91, 0"),
			EnvMessages.NetworkFailure("USGS", "HTTP 503"), EnvMessages.Refused("x"), EnvMessages.StaleCopy("climate", "2026-01-02", "offline mode"), EnvMessages.ZoneGuess("Africa/Nairobi", 12.4),
			EnvMessages.Partial("soil, hazards"), EnvMessages.Summary(2, 3, 1)
		};
		Assert.Equal(Codes, all.Select(m => m.Code));
		foreach (Msg m in all)
		{
			Assert.DoesNotMatch(@"\{\d+\}", m.Text + m.Fix);
		}
		Assert.Contains("api.open-meteo.com", all[0].Text);
		Assert.Contains("12", all[7].Text);
		Assert.Equal("Site data: 2 from the internet, 3 from saved copies, 1 not available.", all[9].Text);
	}

	[Fact]
	public void FormatGivesTheFrenchTextWithoutTouchingTheGlobalLanguage()
	{
		bool before = Localization.French;
		try
		{
			Localization.French = false;
			Msg m = EnvMessages.NetworkFailure("USGS", "HTTP 503");
			string fr = EnvMessages.Format(m, true);
			Assert.False(Localization.French);
			Assert.Contains("n'a pas répondu", fr);
			Assert.Contains("USGS", fr);
			Assert.Contains("HTTP 503", fr);
			Assert.Contains("BLOCAGE", fr);
			Assert.Contains("Correction :", fr);
			string en = EnvMessages.Format(m, false);
			Assert.Contains("did not answer", en);
			Assert.Contains("BLOCK", en);
			Assert.Contains("Fix:", en);
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Fact]
	public void FormatEqualsTheGlobalLocalisationForBothLanguages()
	{
		bool before = Localization.French;
		try
		{
			Msg[] all = { EnvMessages.Summary(1, 2, 3), EnvMessages.ZoneGuess("Asia/Tokyo", 40.0), EnvMessages.BadPlace("x"), EnvMessages.NoConsent("A", "b.example") };
			foreach (Msg m in all)
			{
				Localization.French = true;
				Assert.Equal(m.ToString(), EnvMessages.Format(m, true));
				Localization.French = false;
				Assert.Equal(m.ToString(), EnvMessages.Format(m, false));
			}
		}
		finally
		{
			Localization.French = before;
		}
	}

	[Theory]
	[InlineData("elevation", "Altitude")]
	[InlineData("weather", "Météo")]
	[InlineData("climate", "Climat")]
	[InlineData("soil", "Sol")]
	[InlineData("hazards", "Aléas (séismes)")]
	[InlineData("place search", "Recherche de lieu")]
	public void TheTopicNamesOfTheOfflineAndStaleMessagesAreTranslated(string topic, string french)
	{
		string off = EnvMessages.Format(EnvMessages.Offline(topic), true);
		Assert.Contains("(thème : " + french + ")", off);
		Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(off, System.Text.RegularExpressions.Regex.Escape(french)).Count);
		string stale = EnvMessages.Format(EnvMessages.StaleCopy(topic, "2026-01-02", "no consent"), true);
		Assert.Contains("thème " + french, stale);
		Assert.Contains("2026-01-02", stale);
		Assert.Contains("no consent", stale);
		Assert.Contains("(topic: " + topic + ")", EnvMessages.Format(EnvMessages.Offline(topic), false));
	}

	[Fact]
	public void MessagesNameNoCountryAndNoDefaultPlace()
	{
		foreach (string c in Codes)
		{
			foreach (string lang in new[] { "en", "fr" })
			{
				string all = string.Join(" ", Localization.Table(lang).Where(kv => kv.Key.StartsWith("msg." + c + ".")).Select(kv => kv.Value));
				Assert.DoesNotMatch("France|Switzerland|Suisse|Lambert|IGN|swisstopo", all);
			}
		}
	}
}
