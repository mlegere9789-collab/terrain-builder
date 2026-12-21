using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixQ;

/// <summary>Fix round Q: the documents say what is true, list the verification steps CO-73 to CO-75 in both languages and keep the message codes inside the allocated range.</summary>
public sealed class FixQDocsTests
{
	private static string Read(string rel) => Terra.Tests.FixK.KTestKit.ReadRepo(rel);

	[Fact]
	public void TheVerificationStepsOfThisRoundAreCo73ToCo75InBothLanguages()
	{
		foreach (string file in new[] { "docs/RHINO_VERIFICATION.md", "docs/RHINO_VERIFICATION.fr.md" })
		{
			string ver = Read(file);
			for (int n = 73; n <= 75; n++)
			{
				Assert.Matches("### CO-" + n + "\\. ", ver);
			}
		}
		string en = Read("docs/RHINO_VERIFICATION.md");
		foreach (string must in new[] { "TerrainLawn", "TerrainGarden", "never guessed from the latitude", "TerrainSection", "EPSG:27704", "Gap between tiles", "different coordinate systems" })
		{
			Assert.Contains(must, en);
		}
		string fr = Read("docs/RHINO_VERIFICATION.fr.md");
		foreach (string must in new[] { "TerrainLawn", "jamais devinée", "TerrainSection", "EPSG:27704", "Trou entre les dalles", "systèmes de coordonnées différents" })
		{
			Assert.Contains(must, fr);
		}
	}

	[Fact]
	public void TheNewMessageCodesStayInsideTheAllocatedRangeAndAreListedWithTheirTextsInBothLanguages()
	{
		string codes = Read("docs/MESSAGE_CODES.md");
		Assert.Contains("1210-1219", codes);
		foreach (string c in new[] { "E1210", "E1211", "W1212" })
		{
			int n = int.Parse(c.Substring(1), System.Globalization.CultureInfo.InvariantCulture);
			Assert.InRange(n, 1210, 1219);
			Assert.Matches("\\| " + c + " \\| " + (c[0] == 'W' ? "Warn" : "Block") + " \\|", codes);
			Assert.True(Localization.Table("en").ContainsKey("msg." + c + ".text"), c);
			Assert.True(Localization.Table("fr").ContainsKey("msg." + c + ".text"), c);
			Assert.NotEqual(Localization.Table("en")["msg." + c + ".text"], Localization.Table("fr")["msg." + c + ".text"]);
		}
	}

	[Fact]
	public void TheDocumentOfTheCoordinateSystemsThatAreNotImplementedSaysThereAreNoneAndListsTheTwentySixOfThisRound()
	{
		string doc = Read("docs/CRS_NOT_IMPLEMENTED.md");
		Assert.Contains("0 are left", doc);
		foreach (int code in new[] { 27701, 27707, 3993, 3295, 5224, 5516, 27200, 8441, 29701, 3139, 10622, 2963, 5017, 2985, 2986, 22700, 22300, 32600, 32700 })
		{
			Assert.Contains("EPSG:" + code.ToString(System.Globalization.CultureInfo.InvariantCulture) + " ", doc);
		}
		Assert.Empty(CrsRegistry.NotImplementedCodes());
		string generator = Read("tools/CrsRef/gen_registry.py");
		Assert.Contains("epsg_only", generator);
		Assert.Contains("un * ", generator.Replace("np.asarray(mx) * un", "un * "));   // the angular unit of the prime-meridian variants is applied
	}

	[Fact]
	public void TheRoundDocumentNamesEveryFindingAndTheTestingDocumentNoLongerCallsTheThreeAuditGapsNotDefects()
	{
		string doc = Read("docs/FIXQ.md");
		for (int i = 1; i <= 5; i++)
		{
			Assert.Matches("\\| " + i + "\\. ", doc);
		}
		Assert.Contains("compile-only", doc);
		Assert.Contains("CO-73 to CO-75", doc);
		string testing = Read("docs/TESTING.md");
		Assert.DoesNotContain("is not named by audit A-08 or A-10 (they look for tiles", testing);
		Assert.DoesNotContain("A separate text would need a message code", testing);
		Assert.Contains("W1212", testing);
		Assert.Contains("E1210", testing);
	}

	[Fact]
	public void TheDifferentialDocumentListsWhatThisRoundChangesAndTheNoticesNameTheCodeTakenFromProj()
	{
		string diffs = Read("tests/Terra.Tests.Differential/IntentionalDiffs.md");
		Assert.Contains("Fix round Q", diffs);
		foreach (string must in new[] { "run(s)", "A-08", "E1210", "Exit code 2", "terra help do", "SupportedMethods" })
		{
			Assert.Contains(must, diffs);
		}
		string notices = Read("docs/THIRD-PARTY-NOTICES.md");
		Assert.Contains("Map projections ported from PROJ", notices);
		Assert.Contains("### D5. MIT (PROJ", notices);
		foreach (string lang in new[] { "src/Terra.Core/Terra.RELEASE_NOTES.md", "src/Terra.Core/Terra.RELEASE_NOTES.fr.md" })
		{
			Assert.Contains("E1211", Read(lang));
		}
	}
}
