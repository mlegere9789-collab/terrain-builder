using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Audit;
using Terra.Core;
using Terra.IO;
using Xunit;

namespace Terra.Tests.FixAH;

/// <summary>Text point clouds and ASCII grids state no coordinate system: the file beside them is the only evidence (fix round AH). Small synthetic files; the data step without Rhino.</summary>
public class AhSidecarCrsTests
{
	private const string Geog = "GEOGCS[\"GCS_North_American_1983\",DATUM[\"D_North_American_1983\",SPHEROID[\"GRS_1980\",6378137.0,298.257222101]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]]";

	/// <summary>An ESRI-style .prj: no authority code.</summary>
	private static string Utm(int zone) => "PROJCS[\"NAD_1983_UTM_Zone_" + zone + "N\"," + Geog + ",PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"False_Easting\",500000.0],PARAMETER[\"False_Northing\",0.0],PARAMETER[\"Central_Meridian\"," + (zone * 6 - 183).ToString(CultureInfo.InvariantCulture) + ".0],PARAMETER[\"Scale_Factor\",0.9996],PARAMETER[\"Latitude_Of_Origin\",0.0],UNIT[\"Meter\",1.0]]";

	private static string Dir()
	{
		string d = Path.Combine(Path.GetTempPath(), "terra-fixah-" + Guid.NewGuid().ToString("N").Substring(0, 8));
		Directory.CreateDirectory(d);
		return d;
	}

	private static string Cloud(string dir, string name)
	{
		StringBuilder sb = new StringBuilder("x,y,z\n");
		for (int i = 0; i < 40; i++)
		{
			sb.AppendLine(FormattableString.Invariant($"{500000 + (i * 37) % 101 + 0.13 * i},{4500000 + (i * 53) % 97 + 0.29 * i},{10 + i % 5}"));
		}
		string p = Path.Combine(dir, name + ".csv");
		File.WriteAllText(p, sb.ToString());
		return p;
	}

	private static string Grid(string dir, string name)
	{
		string p = Path.Combine(dir, name + ".asc");
		File.WriteAllText(p, "ncols 4\nnrows 4\nxllcorner 500000\nyllcorner 4500000\ncellsize 1\nNODATA_value -9999\n1 2 3 4\n2 3 4 5\n3 4 5 6\n4 5 6 7\n");
		return p;
	}

	private static string Make(string kind, string dir, string name) => kind == "csv" ? Cloud(dir, name) : Grid(dir, name);

	private static DataFileInfo Facts(string path) => FileCheck.Run(path).Facts;

	private static DataLine Line(DataFileInfo f) => DataLines.One(f, false);

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void ReadablePrj_IsUsed_AndTheLineSaysSo(string kind)
	{
		string d = Dir();
		string p = Make(kind, d, "tile");
		File.WriteAllText(Path.Combine(d, "tile.prj"), Utm(19));
		DataLine l = Line(Facts(p));
		Assert.True(l.Status == DataLineStatus.Ok, l.Status + ": " + l.Text);
		Assert.Contains("from the .prj beside the file", l.Text);
		Assert.Contains("19N", l.Text);
	}

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void AuxXml_IsUsed_AndTheLineSaysSo(string kind)
	{
		string d = Dir();
		string p = Make(kind, d, "tile");
		File.WriteAllText(p + ".aux.xml", "<PAMDataset><SRS>" + Utm(19).Replace("\"", "&quot;") + "</SRS></PAMDataset>");
		DataLine l = Line(Facts(p));
		Assert.True(l.Status == DataLineStatus.Ok, l.Status + ": " + l.Text);
		Assert.Contains("from the .aux.xml beside the file", l.Text);
	}

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void UnreadablePrj_IsSaidInPlainWords_AndTheChooserIsOffered(string kind)
	{
		string d = Dir();
		string p = Make(kind, d, "tile");
		File.WriteAllText(Path.Combine(d, "tile.prj"), "this is not a coordinate system");
		DataLine l = Line(Facts(p));
		Assert.True(l.Status == DataLineStatus.NeedsCrs, l.Status + ": " + l.Text);
		Assert.True(l.CanSetCrs);
		Assert.Contains("not known: choose one", l.Text);
		Assert.Contains("tile.prj beside the file cannot be read as a coordinate system", l.Text);
		Assert.DoesNotContain("Exception", l.Text + l.NextStep);
		DataLine chosen = Line(DataFileFacts.WithNamedCrs(Facts(p), "EPSG:26919"));
		Assert.True(chosen.Status == DataLineStatus.Ok, chosen.Status + ": " + chosen.Text);
		Assert.Contains("chosen by you", chosen.Text);
	}

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void NoPrj_IsNotKnown_ThenChosenByYou(string kind)
	{
		string p = Make(kind, Dir(), "tile");
		DataLine l = Line(Facts(p));
		Assert.True(l.Status == DataLineStatus.NeedsCrs, l.Status + ": " + l.Text);
		Assert.Contains("not known: choose one", l.Text);
		Assert.DoesNotContain(".prj", l.Text);
		Assert.Contains("chosen by you", Line(DataFileFacts.WithNamedCrs(Facts(p), "EPSG:26919")).Text);
	}

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void TwoFilesWithDifferentPrj_EachSaysItsSource_AndTheMixIsNamed(string kind)
	{
		string d = Dir();
		string a = Make(kind, d, "a");
		string b = Make(kind, d, "b");
		File.WriteAllText(Path.Combine(d, "a.prj"), Utm(19));
		File.WriteAllText(Path.Combine(d, "b.prj"), Utm(18));
		List<DataFileInfo> facts = new List<DataFileInfo> { Facts(a), Facts(b) };
		IReadOnlyList<DataLine> lines = DataLines.Build(facts, false);
		Assert.All(lines, l => Assert.Contains("from the .prj beside the file", l.Text));
		Assert.Contains("19N", lines[0].Text);
		Assert.Contains("18N", lines[1].Text);
		Assert.Equal(2, DataLines.SystemGroups(facts).Count);
		Assert.NotEqual("", DataLines.MixedText(DataLines.SystemGroups(facts), false));
	}

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void ChosenSystemThatDisagreesWithThePrj_IsReportedOnce_WithANextStep(string kind)
	{
		string d = Dir();
		string p = Make(kind, d, "tile");
		File.WriteAllText(Path.Combine(d, "tile.prj"), Utm(19));
		DataFileInfo f = Facts(p);
		DataFileInfo once = DataFileFacts.WithNamedCrs(f, "EPSG:32633");
		DataLine l = Line(DataFileFacts.WithNamedCrs(once, "EPSG:32633"));
		Assert.Equal(DataLineStatus.Ok, l.Status);
		string all = l.Text + " " + l.NextStep;
		Assert.Equal(2, all.Split("you chose").Length);
		Assert.Contains("EPSG:32633", all);
		Assert.Contains("rename or remove tile.prj", all);
		Assert.Contains("from the .prj beside the file", all);
		Assert.DoesNotContain("you chose", Line(DataFileFacts.WithNamedCrs(f, "EPSG:26919")).Text);
		// a later choice that agrees takes the note away
		Assert.DoesNotContain("you chose", Line(DataFileFacts.WithNamedCrs(once, "EPSG:26919")).Text);
	}

	[Fact]
	public void XyzLattice_UsesThePrj_AndTheLineSaysSo()
	{
		string d = Dir();
		StringBuilder sb = new StringBuilder();
		for (int r = 0; r < 6; r++)
		{
			for (int c = 0; c < 6; c++)
			{
				sb.AppendLine(FormattableString.Invariant($"{500000 + c} {4500000 + r} {r + c}"));
			}
		}
		string p = Path.Combine(d, "tile.xyz");
		File.WriteAllText(p, sb.ToString());
		File.WriteAllText(Path.Combine(d, "tile.prj"), Utm(19));
		DataLine l = Line(Facts(p));
		Assert.True(l.Status == DataLineStatus.Ok, l.Status + ": " + l.Text);
		Assert.Contains("from the .prj beside the file", l.Text);
	}

	[Theory]
	[InlineData("csv")]
	[InlineData("asc")]
	public void FrenchLines_SayTheSameThings(string kind)
	{
		string d = Dir();
		string p = Make(kind, d, "tile");
		Assert.Contains("choisissez-en un", DataLines.One(Facts(p), true).Text);
		Assert.Contains("choisi par vous", DataLines.One(DataFileFacts.WithNamedCrs(Facts(p), "EPSG:26919"), true).Text);
		File.WriteAllText(Path.Combine(d, "tile.prj"), Utm(19));
		Assert.Contains("vous avez choisi EPSG:32633", DataLines.One(DataFileFacts.WithNamedCrs(Facts(p), "EPSG:32633"), true).Text);
	}

	[Fact]
	public void CommentLineInTheTextFile_IsTheFilesOwnSystem()
	{
		string p = Cloud(Dir(), "tile");
		File.WriteAllText(p, "# EPSG:26919\n" + File.ReadAllText(p));
		DataLine l = Line(Facts(p));
		Assert.True(l.Status == DataLineStatus.Ok, l.Status + ": " + l.Text);
		Assert.DoesNotContain("beside the file", l.Text);
	}
}
