using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using Xunit;

namespace Terra.Tests.FixR;

/// <summary>The documents of fix round R: verification steps CO-76 to CO-78 (English and French), the message codes, the data notices and the statements that were made true.</summary>
public class FixRDocsTests
{
	private static string Root()
	{
		string d = AppContext.BaseDirectory;
		while (d != null && !File.Exists(Path.Combine(d, "Terrain.sln")))
		{
			d = Path.GetDirectoryName(d);
		}
		return d;
	}

	private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { Root() }.Concat(parts).ToArray())).Replace('\u00a0', ' ');   // the French guides use no-break spaces before : ; ? ! (fix round V); these tests look for the words, not for the kind of space

	[Theory]
	[InlineData("RHINO_VERIFICATION.md", "**Do and expect:**", "**Send back:**")]
	[InlineData("RHINO_VERIFICATION.fr.md", "**Faire et attendre :**", "**Renvoyer :**")]
	public void TheThreeNewVerificationStepsAreInBothLanguagesWithTheSameIds(string file, string doWord, string sendWord)
	{
		string text = Read("docs", file);
		foreach (string id in new[] { "CO-76", "CO-77", "CO-78" })
		{
			int at = text.IndexOf("### " + id + ".", StringComparison.Ordinal);
			Assert.True(at >= 0, id + " is missing in " + file);
			string block = text.Substring(at, Math.Min(4000, text.Length - at));
			Assert.Contains(doWord, block);
			Assert.Contains(sendWord, block);
		}
	}

	[Fact]
	public void TheNewMessageCodesAreListedInsideTheirRange()
	{
		string text = Read("docs", "MESSAGE_CODES.md");
		foreach (string code in new[] { "W1220", "W1221", "E1222", "W1223", "W1224", "E1225" })
		{
			Assert.Contains("| " + code + " |", text);
			int n = int.Parse(code.Substring(1));
			Assert.InRange(n, 1220, 1239);
		}
		Assert.Contains("| 1220-1239 |", text);
	}

	[Fact]
	public void TheTimeZoneBoundaryDataIsCreditedWithItsLicenceAndItsHashIsTheHashOfTheFile()
	{
		string resource = Path.Combine(Root(), "src", "Terra.Sun", "Terra.Sun", "Terra.Sun.tzgrid.bin");
		string hash = BitConverter.ToString(SHA256.Create().ComputeHash(File.ReadAllBytes(resource))).Replace("-", "").ToLowerInvariant();
		string provenance = Read("docs", "PROVENANCE.md");
		Assert.Contains(hash, provenance);
		string notices = Read("docs", "THIRD-PARTY-NOTICES.md");
		Assert.Contains("Terra.Sun.tzgrid.bin", notices);
		Assert.Contains("ODbL", notices);
		Assert.Contains("OpenStreetMap contributors", notices);
		Assert.Contains("timezone-boundary-builder", notices);
		string sun = Read("docs", "sun", "SUN_MODULE.md");
		Assert.Contains("whose legal boundary contains the place", sun);
		Assert.DoesNotContain("No polygon data of zone boundaries is bundled", sun);
	}

	[Fact]
	public void TheStatementsThatWereWrongAreReplacedAndTheNewBehaviourIsDocumented()
	{
		Assert.Contains("<name>.bin", Read("docs", "RENDER.md"));
		string city = Read("docs", "CITY.md");
		Assert.Contains("W1221", city);
		Assert.Contains("E1222", city);
		Assert.Contains("Round buildings", city);
		string plants = Read("docs", "PLANTS.md");
		Assert.Contains("How good the offline hardiness zone is", plants);
		string diffs = Read("tests", "Terra.Tests.Differential", "IntentionalDiffs.md");
		Assert.Contains("Fix round R", diffs);
		string heldout = Read("docs", "INTENT_HELDOUT.md");
		Assert.Contains("heldout4_en.txt", heldout);
		Assert.Contains("heldout4_fr.txt", heldout);
	}
}
