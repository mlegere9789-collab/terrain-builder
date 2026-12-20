using System.IO;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixK;

/// <summary>
/// QC-6 m-3: wording that named France or IGN for data of any place: "tiles with a parsed IGN file name: 0" in every verification report, "0 follow the usual IGN layout" in terra ingest, "that IGN specifies" in W330
/// whoever set the density, a default of IGN69/RAF20 in terra height, "(Lambert-93 metres)" in terra origin. The wording is neutral unless the data actually is French / IGN (then it says so, because then it is true).
/// </summary>
[Collection("WorkingFolder")]
public sealed class NeutralWordingTests
{
	private static string ReadAllReports(string dir)
	{
		return string.Concat(Directory.GetFiles(dir, "*.html").Select(File.ReadAllText));
	}

	[Fact]
	public void AVerificationReportOfDataOfAnotherPlaceNamesNoIgn()
	{
		string dir = KTestKit.NewFolder("w1");
		try
		{
			KTestKit.WriteTile(dir, "tile.asc", 420000.0, 7210000.0);
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), KTestKit.JobText("tile.asc", "EPSG:32735", 420000.0, 7210000.0));
			foreach (string lang in new[] { "en", "fr" })
			{
				var r = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out-" + lang, "--lang", lang);
				Assert.True(r.Code == 0, r.Out + r.Err);
				string reports = ReadAllReports(Path.Combine(dir, "out-" + lang));
				Assert.Contains("Terrain", reports);
				Assert.DoesNotContain("IGN file name", reports);
				Assert.DoesNotContain("nom de fichier IGN", reports);
				Assert.DoesNotContain("parsed IGN", reports);
				Assert.DoesNotContain("IGN", reports);
				Assert.DoesNotContain("Lambert", reports);
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void AReportOfIgnNamedTilesStillSaysSoBecauseThenItIsTrue()
	{
		string dir = KTestKit.NewFolder("w2");
		try
		{
			// a tile named in the IGN scheme, placed where its name says (Lambert-93; the first node is 1 m inside the corner 975000, 6410000 of the name)
			string name = "LHD_FXX_0975_6410_MNT_O_0M50_LAMB93_IGN69.asc";
			KTestKit.WriteTile(dir, name, 974999.0, 6409881.0);
			File.WriteAllText(Path.Combine(dir, "j.terrajob"), KTestKit.JobText(name, "EPSG:2154", 974999.0, 6409881.0));
			var r = KTestKit.RunTerra(dir, "build", "j.terrajob", "--out", "out");
			Assert.True(r.Code == 0, r.Out + r.Err);
			string reports = ReadAllReports(Path.Combine(dir, "out"));
			Assert.Contains("tiles with a parsed IGN file name", reports);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TerraIngestDoesNotCallTheLayoutOfADeliveryIgn()
	{
		string dir = KTestKit.NewFolder("w3");
		try
		{
			KTestKit.WriteTile(dir, "tile.asc", 420000.0, 7210000.0);
			foreach (string lang in new[] { "en", "fr" })
			{
				var r = KTestKit.RunTerra(dir, "ingest", "tile.asc", "--lang", lang);
				Assert.Equal(0, r.Code);
				Assert.DoesNotContain("IGN", r.Out + r.Err);
			}
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheLowDensityWarningNamesNoAgencyWhoeverSetTheExpectedDensity()
	{
		foreach (bool fr in new[] { false, true })
		{
			bool old = Localization.French;
			Localization.French = fr;
			try
			{
				Msg m = PointMessages.W330(1.5, 12.0, "cloud.laz");
				string all = m.ToString();   // the text of the language of the run, as every command prints it
				Assert.DoesNotContain("IGN", all);
				Assert.Contains("12", all);
				Assert.Contains(fr ? "attendu" : "expected", all);
			}
			finally { Localization.French = old; }
		}
	}

	[Fact]
	public void TerraOriginNamesTheUnitOfTheJobAndNotLambert93()
	{
		string dir = KTestKit.NewFolder("w4");
		try
		{
			var bad = KTestKit.RunTerra(dir, "origin", "--aoi", "1,2,3", "--mode", "sw");
			Assert.Equal(2, bad.Code);
			Assert.DoesNotContain("Lambert", bad.Out + bad.Err);
			Assert.Contains("xmin,ymin,xmax,ymax", bad.Err);
			var frBad = KTestKit.RunTerra(dir, "origin", "--aoi", "1,2,3", "--mode", "sw", "--lang", "fr");
			Assert.Equal(2, frBad.Code);
			Assert.DoesNotContain("Lambert", frBad.Out + frBad.Err);
			var ok = KTestKit.RunTerra(dir, "origin", "--aoi", "420000,7210000,420100,7210100", "--mode", "sw");
			Assert.Equal(0, ok.Code);
			Assert.DoesNotContain("Lambert", ok.Out + ok.Err);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void TheHeightCommandAndItsHelpDoNotAssumeFrance()
	{
		string dir = KTestKit.NewFolder("w5");
		try
		{
			foreach (string lang in new[] { "en", "fr" })
			{
				var help = KTestKit.RunTerra(dir, "help", "height", "--lang", lang);
				Assert.Equal(0, help.Code);
				Assert.DoesNotContain("French IGN69", help.Out);
				Assert.DoesNotContain("IGN69 système français", help.Out);
				var none = KTestKit.RunTerra(dir, "height", "--lang", lang);
				Assert.Equal(2, none.Code);
				Assert.DoesNotContain("French IGN69", none.Err);
			}
		}
		finally { Directory.Delete(dir, true); }
	}
}
