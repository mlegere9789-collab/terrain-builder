using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Sun;
using Xunit;

namespace Terra.Tests.Ux;

/// <summary>F7: the Rhino verification file is one consistent document a non-programmer can follow: one id scheme, every step says what to send back, no source file names, a Mac way next to every Windows-only path, the core steps (install, self-test, wizard, build, verify, export) are there, and every number it expects is computed here with the Sun module.</summary>
public sealed class VerificationDocTests
{
	private static readonly string Doc = File.ReadAllText(Path.Combine(RepoRoot.Path, "docs/RHINO_VERIFICATION.md"));

	private static readonly string[] Prefixes = { "CO", "AP", "FL", "MA", "SU", "CY", "FG", "IN", "PL", "EV", "RN" };

	private sealed record Step(string Id, string Prefix, int Number, string Title, string Body);

	private static List<Step> Steps()
	{
		List<Step> list = new List<Step>();
		MatchCollection ms = Regex.Matches(Doc, @"^### ([A-Z]{2})-(\d+)\. (.+)$", RegexOptions.Multiline | RegexOptions.CultureInvariant);
		for (int i = 0; i < ms.Count; i++)
		{
			int start = ms[i].Index + ms[i].Length;
			int end = i + 1 < ms.Count ? ms[i + 1].Index : Doc.Length;
			string body = Doc.Substring(start, end - start);
			int h = body.IndexOf("\n## ", StringComparison.Ordinal);
			if (h >= 0) body = body.Substring(0, h);
			list.Add(new Step(ms[i].Groups[1].Value + "-" + ms[i].Groups[2].Value, ms[i].Groups[1].Value, int.Parse(ms[i].Groups[2].Value, CultureInfo.InvariantCulture), ms[i].Groups[3].Value, body));
		}
		return list;
	}

	[Fact]
	public void OneIdSchemeOnePatternAndEveryStepSaysWhatToSendBack()
	{
		var steps = Steps();
		Assert.True(steps.Count >= 190, "steps: " + steps.Count);
		Assert.Single(Regex.Matches(Doc, @"^# ", RegexOptions.Multiline));
		foreach (string prefix in Prefixes)
		{
			var mine = steps.Where(s => s.Prefix == prefix).Select(s => s.Number).ToList();
			Assert.True(mine.Count >= 13, prefix + " has " + mine.Count);
			// the core steps CO-80 and above (the plan features that had no step, docs/traceability.json) are a second block, also without a hole
			var first = mine.Where(n => prefix != "CO" || n < 80).ToList();
			var second = mine.Where(n => prefix == "CO" && n >= 80 && n < 90).ToList();
			// the steps CO-90 and above (fix round S) are a third block
			var third = mine.Where(n => prefix == "CO" && n >= 90).ToList();
			Assert.Equal(Enumerable.Range(1, first.Count), first);
			Assert.Equal(Enumerable.Range(80, second.Count), second);
			Assert.Equal(Enumerable.Range(90, third.Count), third);
		}
		Assert.Equal(Prefixes.OrderBy(p => p), steps.Select(s => s.Prefix).Distinct().OrderBy(p => p));
		foreach (Step s in steps)
		{
			Assert.Equal(1, Regex.Matches(s.Body, @"\*\*Do and expect:\*\* \S").Count);
			Match send = Regex.Match(s.Body, @"\*\*Send back:\*\* (\S.*)");
			Assert.True(send.Success && send.Groups[1].Value.Length >= 5, s.Id + " does not say what to send back");
			Assert.True(s.Body.IndexOf("**Do and expect:**", StringComparison.Ordinal) < s.Body.IndexOf("**Send back:**", StringComparison.Ordinal), s.Id);
		}
		// no step in an older format is left
		Assert.Empty(Regex.Matches(Doc, @"^\d+\. \*\*", RegexOptions.Multiline));
		Assert.Empty(Regex.Matches(Doc, @"^\*\*[A-Z]{2}-\d+\.", RegexOptions.Multiline));
		Assert.DoesNotContain("*Send back:*", Doc.Replace("**Send back:**", ""));
	}

	[Fact]
	public void NoSourceFileNamesInternalTagsOrPlanReferencesAreShownToTheReader()
	{
		Assert.DoesNotMatch(@"\.cs\b", Doc);
		Assert.DoesNotContain("SkyAzimuthOffsetDeg", Doc);
		foreach (string tag in new[] { "M-FLORA", "M4-INTENT", "M-FIGURES", "(F-10)", "Phase-2", "the plan's", "src/", "tests/" })
		{
			Assert.DoesNotContain(tag, Doc);
		}
		// no one-country example is offered as the way to do a step
		Assert.DoesNotContain("14 IGN tiles", Doc);
		Assert.DoesNotContain("Lambert-93", Doc.Replace("anything about IGN, Lambert-93 or RAF20", ""));
	}

	[Fact]
	public void EveryWindowsOnlyPathHasAMacWayOnTheSameLine()
	{
		foreach (string line in Doc.Split('\n'))
		{
			if (Regex.IsMatch(line, @"%[A-Z]+%|\b[A-Z]:\\"))
			{
				Assert.True(line.Contains("Mac") || line.Contains("macOS") || line.Contains("$TMPDIR") || line.Contains("~/"), "Windows-only path without a Mac way: " + line.Substring(0, Math.Min(120, line.Length)));
			}
			Assert.DoesNotContain("Windows display", line);
			Assert.DoesNotContain("Windows scaling", line);
		}
		Assert.Contains("Small-screen test", Doc);
	}

	[Fact]
	public void TheCoreStepsCoverInstallSelfTestWizardBuildVerifyAndExport()
	{
		var core = Steps().Where(s => s.Prefix == "CO").ToList();
		Assert.True(core.Count >= 14);
		string all = string.Join("\n", core.Select(s => s.Body));
		foreach (string must in new[] { "_PackageManager", "TerrainAbout", "TerrainSelfTest", "SELF-TEST PASSED", "TerrainSpike", "`Terrain`", "quick screen", "Fast", "Balanced", "Exact", "TerrainBuild", "TerrainTutorial", "82,398", "80,806", "TerrainVerify", "VERIFIED", "TerrainExport", "TerrainContours", "TerrainSection", "TerrainProbe", "TerrainSettings", "SetDotNetRuntime", "Grasshopper", "E201" })
		{
			Assert.Contains(must, all);
		}
		Assert.Contains("Yak", all);
		Assert.Contains("/Applications/Rhino", all);
		// the smoke test names only steps that exist
		string smoke = Doc.Substring(Doc.IndexOf("## The smoke test", StringComparison.Ordinal));
		smoke = smoke.Substring(0, smoke.IndexOf("## Results sheet", StringComparison.Ordinal));
		var ids = Regex.Matches(smoke, @"^\| ([A-Z]{2}-\d+) \|", RegexOptions.Multiline).Select(m => m.Groups[1].Value).ToList();
		Assert.Equal(10, ids.Count);
		var known = Steps().Select(s => s.Id).ToHashSet();
		Assert.All(ids, id => Assert.Contains(id, known));
		// every step id mentioned inside a step exists
		foreach (Match m in Regex.Matches(Doc, @"\b(CO|AP|FL|MA|SU|CY|FG|IN|PL|EV|RN)-(\d+)\b"))
		{
			Assert.Contains(m.Value, known);
		}
		foreach (Step s in Steps().Where(s => s.Prefix != "CO"))
		{
			Assert.DoesNotContain("TerrainSelfTest", s.Title);
		}
	}

	[Fact]
	public void EveryNumberTheSunStepsExpectIsComputedWithTheSunModule()
	{
		Dictionary<string, Step> step = Steps().ToDictionary(s => s.Id);
		Observer bern = new Observer(46.95, 7.45);
		ZoneInfo zurich = TimeZoneDb.Find("Europe/Zurich");
		Observer valpo = new Observer(-33.05, -71.60);
		ZoneInfo santiago = TimeZoneDb.Find("America/Santiago");

		// SU-2: Bern, 21 June
		SunDay june = SunEvents.ForDay(bern, zurich, new DateTime(2026, 6, 21));
		Assert.Equal("15 h 53 min", HoursMinutes(june.DaylightHours));
		Assert.Contains("daylight 15 h 53 min", step["SU-2"].Body);
		Assert.InRange(june.SolarNoon.AzimuthDeg, 179.5, 180.5);
		Assert.Equal(66.5, june.SolarNoon.ElevationDeg, 1);
		Assert.Contains("about 66.5 deg", step["SU-2"].Body);
		Assert.Equal("05:3", june.Sunrise.Local.ToString("HH:mm", CultureInfo.InvariantCulture).Substring(0, 4));
		Assert.Equal("21:2", june.Sunset.Local.ToString("HH:mm", CultureInfo.InvariantCulture).Substring(0, 4));
		Assert.Contains("05:3x", step["SU-2"].Body);
		Assert.Contains("21:2x", step["SU-2"].Body);

		// SU-5: Valparaiso, both solstices (this was wrong: 9 h 50)
		SunDay dec = SunEvents.ForDay(valpo, santiago, new DateTime(2026, 12, 21));
		SunDay jun2 = SunEvents.ForDay(valpo, santiago, new DateTime(2026, 6, 21));
		Assert.Equal("14 h 20 min", HoursMinutes(dec.DaylightHours));
		Assert.Equal("9 h 58 min", HoursMinutes(jun2.DaylightHours));
		Assert.Equal(80.4, dec.SolarNoon.ElevationDeg, 1);
		Assert.Equal(33.5, jun2.SolarNoon.ElevationDeg, 1);
		string su5 = step["SU-5"].Body;
		Assert.Contains("14 h 20 min", su5);
		Assert.Contains("9 h 58 min", su5);
		Assert.DoesNotContain("9 h 50", Doc);
		Assert.Contains("about 80 deg", su5);
		Assert.Contains("about 33 deg", su5);

		// SU-11: hours of direct sun on the four walls of a box at 47 N on the March equinox, in 10 minute steps with the sun above 0 degrees
		Assert.Equal(12.0, WallHours(bern, zurich, new DateTime(2026, 3, 21), 180.0), 0);
		Assert.True(WallHours(bern, zurich, new DateTime(2026, 3, 21), 0.0) < 0.5);
		Assert.Equal(6.0, WallHours(bern, zurich, new DateTime(2026, 3, 21), 90.0), 0);
		Assert.Equal(6.0, WallHours(bern, zurich, new DateTime(2026, 3, 21), 270.0), 0);
		string su11 = step["SU-11"].Body;
		Assert.Contains("about 12 h", su11);
		Assert.Contains("east and west walls about 6 h", su11);
		Assert.Contains("differs from 12 h", su11);

		// SU-14: Tromso is in polar day in June and polar night in December, with twilight at noon
		Observer tromso = new Observer(69.65, 18.96);
		ZoneInfo oslo = TimeZoneDb.Find("Europe/Oslo");
		Assert.Equal(SunDayState.PolarDay, SunEvents.ForDay(tromso, oslo, new DateTime(2026, 6, 21)).State);
		SunDay night = SunEvents.ForDay(tromso, oslo, new DateTime(2026, 12, 21));
		Assert.Equal(SunDayState.PolarNight, night.State);
		Assert.InRange(night.MaxElevationDeg, -6.0, 0.0);
		Assert.Contains("Polar day", step["SU-14"].Body);
		Assert.Contains("midday twilight", step["SU-14"].Body);
		Assert.Contains("polar night and a day length of 0 h; in June 24 h", step["EV-7"].Body);

		// IN-9: sunset in Valparaiso on 21 December is about 20:55 summer time
		Assert.Equal("20:5", dec.Sunset.Local.ToString("HH:mm", CultureInfo.InvariantCulture).Substring(0, 4));
		Assert.Contains("about 20:55 local summer time", step["IN-9"].Body);

		// RN-2: Valparaiso at noon on 21 December, in the north about 80 degrees high
		Assert.Contains("about 80 degrees high", step["RN-2"].Body);
		// RN-4: Bern at 15:00 on 21 June: the sun is in the south-west, the shadow falls north-east; Valparaiso: the sun is north-north-west and 25 degrees high
		SunPosition bernAt = Solar.AtLocal(bern, zurich, new DateTime(2026, 6, 21, 15, 0, 0));
		Assert.InRange(bernAt.Azimuth, 180.0, 270.0);
		SunPosition valpoAt = Solar.AtLocal(valpo, santiago, new DateTime(2026, 6, 21, 15, 0, 0));
		Assert.InRange(valpoAt.Azimuth, 315.0, 340.0);
		Assert.InRange(valpoAt.Elevation, 23.0, 27.0);
		Assert.Contains("north-north-west (about 25 degrees high)", step["RN-4"].Body);
		Assert.Contains("south-south-east", step["RN-4"].Body);
	}

	private static string HoursMinutes(double hours)
	{
		int total = (int)Math.Round(hours * 60.0);
		return (total / 60).ToString(CultureInfo.InvariantCulture) + " h " + (total % 60).ToString(CultureInfo.InvariantCulture) + " min";
	}

	private static double WallHours(Observer o, ZoneInfo zone, DateTime day, double wallAzimuth)
	{
		int steps = 0;
		for (int m = 0; m < 24 * 60; m += 10)
		{
			SunPosition p = Solar.AtLocal(o, zone, day.AddMinutes(m + 5));
			if (p.Elevation > 0.0 && Math.Cos((p.Azimuth - wallAzimuth) * Math.PI / 180.0) > 0.0)
			{
				steps++;
			}
		}
		return steps * 10 / 60.0;
	}

	/// <summary>Italic words are the names of buttons, labels and messages: each must be a real one (a string of the product in either language, a setting label or tip) except the listed menus of Rhino, example data names and shapes of messages with a number in them.</summary>
	private static readonly string[] NotProductLabels =
	{
		".NET Core", ".NET Framework", "Settings > System > Display", "System Settings > Displays", "Larger text", "Document Properties > Units", "Document Properties > Units > Earth anchor point",
		"File > Import > glTF", "File > Special Folders > Components Folder", "Tools > Options > Appearance > Language", "Properties > Attribute User Text", "Attribute user text",
		"English oak", "Apple tree", "Japanese cherry", "Red maple", "Small-leaved lime", "Quercus robur", "quercus", "Terrain Flora - Leaf", "Copernicus DEM GLO-30",
		"TextSize", "BuildReport", "Tree.Date", "results sheet",
		"All N checks passed", "N notes - review", "N file(s) in <folder>", "Planted N plants in the bed", "The garden calendar has N tasks", "swisstopo swissALTI3D ...: N tile(s), X MB",
		"Found: Utrecht, NL - 52.09070, 5.12140 (known place, accurate to about 1.5 km)", "Country: Netherlands (NL)", "Automatic map zone: EPSG:32631 (WGS 84 / UTM zone 31N)",
		"Source credit: Contains modified Copernicus DEM GLO-30 data ...", "Use the automatic map zone (EPSG:32632)", "Pays : Japon (JP)", "Zone de carte automatique",
		"Checked: matches your data exactly", "within 5 cm of your data", "Rhino > Settings", "Undo TerrainBuild", "Custom units", "Same random seed", "Render and export", "Rendu et export", "New here? Type a place...",
	};

	[Fact]
	public void EveryButtonOrLabelNamedInItalicsIsARealOneOrIsListed()
	{
		string root = RepoRoot.Path;
		List<string> vocab = new List<string>();
		foreach (string f in new[] { "src/Terra.Core/Terra.Strings.Strings.en.json", "src/Terra.Core/Terra.Strings.Strings.fr.json" })
		{
			using JsonDocument d = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, f)));
			vocab.AddRange(d.RootElement.EnumerateObject().Select(p => p.Value.GetString().ToLowerInvariant()));
		}
		foreach (string f in Directory.GetFiles(Path.Combine(root, "src"), "*SettingsCatalog.json", SearchOption.AllDirectories).Where(p => !p.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !p.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)))
		{
			using JsonDocument d = JsonDocument.Parse(File.ReadAllText(f));
			foreach (JsonElement s in d.RootElement.GetProperty("settings").EnumerateArray())
			{
				foreach (string lang in new[] { "en", "fr" })
				{
					vocab.Add(s.GetProperty(lang).GetProperty("label").GetString().ToLowerInvariant());
					vocab.Add(s.GetProperty(lang).GetProperty("tip").GetString().ToLowerInvariant());
				}
			}
		}
		foreach (Terra.Materials.PbrMaterial m in Terra.Materials.MaterialLibrary.All)
		{
			vocab.Add(m.NameEn.ToLowerInvariant());
			vocab.Add(m.NameFr.ToLowerInvariant());
		}
		foreach (Terra.Materials.SkySpec s in Terra.Materials.SkyLibrary.All)
		{
			vocab.Add(s.NameEn.ToLowerInvariant());
			vocab.Add(s.NameFr.ToLowerInvariant());
		}
		string big = string.Join("\n", vocab);
		var wrong = new List<string>();
		foreach (Match m in Regex.Matches(Doc, @"(?<![*\w])\*([^*\n]{3,80}?)\*(?![*\w])"))
		{
			string label = m.Groups[1].Value;
			if (NotProductLabels.Contains(label))
			{
				continue;
			}
			string probe = Regex.Replace(label.TrimEnd('.', ':'), @"^\d+ ", "").Replace("...", "").ToLowerInvariant();
			if (!big.Contains(probe))
			{
				wrong.Add(label);
			}
		}
		Assert.True(wrong.Distinct().Count() == 0, "labels in italics that no string of the product has: " + string.Join(" | ", wrong.Distinct()));
	}

	[Fact]
	public void TheFixedLabelsAreTheRealOnes()
	{
		Assert.DoesNotContain("*A picture of the model*", Doc);
		Assert.DoesNotContain("*Roof clay tiles*", Doc);
		Assert.Contains("*A realistic picture of the model*", Doc);
		Assert.Contains("*Clay roof tiles*", Doc);
		Assert.Equal("A realistic picture of the model", Terra.Core.Localization.Table("en")["render.ui.action.image"]);
		Assert.Contains(Terra.Materials.MaterialLibrary.All, m => m.NameEn == "Clay roof tiles");
	}
}
