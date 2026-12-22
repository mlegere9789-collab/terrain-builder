using System;
using System.IO;
using System.Linq;
using Terra.Core;
using Xunit;

namespace Terra.Tests.FixZ;

/// <summary>FIXZ-40..: command-line parity. <c>terra audit/build --crs EPSG:2249 --vertical-unit usft</c> says to the audit the same as "Set the coordinate system..." says in the wizard; <c>terra crs suggest</c> is the "Suggest from the data" button.</summary>
[Collection("Localization")]
public sealed class FixZCliTests
{
	private static (int code, string output, string error) Run(params string[] args)
	{
		var so = new StringWriter();
		var se = new StringWriter();
		var oo = Console.Out;
		var oe = Console.Error;
		Console.SetOut(so);
		Console.SetError(se);
		try
		{
			int code = global::Cli.Run(args);
			return (code, so.ToString(), se.ToString());
		}
		finally
		{
			Console.SetOut(oo);
			Console.SetError(oe);
		}
	}

	[Fact]
	public void AuditBlocksWithoutTheOption_AndPassesTheCrsWithIt_AndNamesTheUnit()
	{
		string cloud = ZKit.Cloud("nocrs_las12_fmt1.laz");
		string dir = ZKit.TempDir();
		try
		{
			var without = Run("audit", cloud, "--out", dir);
			Assert.Equal(2, without.code);
			Assert.Contains("no coordinate system", without.output);
			var with = Run("audit", cloud, "--crs", "EPSG:2249", "--vertical-unit", "usft", "--out", dir);
			Assert.Equal(0, with.code);
			Assert.Contains("CRS assumed", with.output);
			Assert.Contains("Height unit named by you: usft", with.output);
		}
		finally { Directory.Delete(dir, true); }
	}

	[Fact]
	public void ABadSystemOrUnit_IsRefusedWithASentence_NotIgnored()
	{
		string cloud = ZKit.Cloud("nocrs_las12_fmt1.laz");
		var badCrs = Run("audit", cloud, "--crs", "EPSG:99999999");
		Assert.Equal(2, badCrs.code);
		Assert.Contains("EPSG:99999999", badCrs.error);
		var badUnit = Run("audit", cloud, "--crs", "EPSG:2249", "--vertical-unit", "furlongs");
		Assert.Equal(2, badUnit.code);
		Assert.Contains("--vertical-unit takes m, usft or ft", badUnit.error);
	}

	[Fact]
	public void BuildReadsTheSameOptions_IntoTheSourcesOfTheJob()
	{
#if !TERRA_TESTS_NET48_LIBS
		// the command-line program is not loaded next to the net48 libraries: its own function is called here only in the net8 run (the audit test above runs the tool in both)
		Job job = new Job();
		job.Sources.Add(new JobSource { Path = "/x/a.laz" });
		job.Sources.Add(new JobSource { Path = "/x/b.laz", Crs = "EPSG:32631", VerticalUnit = "m" });
		string problem = Terra.Cli.InputCrsCli.Apply(job, new[] { "build", "job.terrajob", "--crs", "EPSG:2249", "--vertical-unit", "ftus" });
		Assert.Null(problem);
		Assert.Equal(("EPSG:2249", "usft"), (job.Sources[0].Crs, job.Sources[0].VerticalUnit));
		Assert.Equal(("EPSG:32631", "m"), (job.Sources[1].Crs, job.Sources[1].VerticalUnit));
#endif
		string cli = Terra.Tests.City.RepoFiles.Read("src/Terra.Cli/Cli.cs");
		Assert.Equal(2, System.Text.RegularExpressions.Regex.Matches(cli, "InputCrsCli\\.Apply\\(job, a\\)").Count);
	}

	[Fact]
	public void CrsSuggest_ListsTheSystemsForAFileWithoutOne_AndNeverAppliesAnything()
	{
		var r = Run("crs", "suggest", ZKit.Cloud("nocrs_las12_fmt1.laz"), "--place", "42.3736, -71.1106");
		Assert.Equal(0, r.code);
		Assert.Contains("Suggestions to confirm", r.output);
		Assert.Contains("EPSG:2249", r.output);
		Assert.Contains("US survey feet", r.output);
		var none = Run("crs", "suggest", ZKit.Cloud("nocrs_las12_fmt1.laz"), "--place", "-1.29, 36.82");
		Assert.DoesNotContain("EPSG:2249", none.output);
		var stated = Run("crs", "suggest", ZKit.Cloud("wkt1_2249_las14_fmt6.laz"));
		Assert.Contains("states its own coordinate system", stated.output);
	}
}
