using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;
using Xunit;

namespace Terra.Tests.FixT;

/// <summary>
/// QC10-14: the 26 places of the world matrix (WorldMatrixTests) were judged by exit codes and wording; here the NUMBERS are judged too. For every place whose height conversion runs on this machine, the converted
/// height is 100 m minus (or plus) the geoid height N that PROJ gives at that place from the same model (tools/geoid/gen_world_matrix_numbers.py, PROJ 9.8.1 vgridshift): the world geoid EGM96 or the fixture grid.
/// The nine border places of the matrix (QC10-03) are in it too: beside France, never its national model.
/// </summary>
[Collection("NetworkGate")]
public sealed class FixTWorldNumbersTests : IDisposable
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
	private readonly string _grids = Path.Combine(Path.GetTempPath(), "terra-fixt-wm-" + Guid.NewGuid().ToString("N"));
	private readonly string _old;

	public FixTWorldNumbersTests()
	{
		Directory.CreateDirectory(_grids);
		_old = Environment.GetEnvironmentVariable("TERRA_GRID_DIR");
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _grids);
		GeoidStore.ForgetLoaded();
		HeightModels.Clear();
	}

	public void Dispose()
	{
		Environment.SetEnvironmentVariable("TERRA_GRID_DIR", _old);
		GeoidStore.ForgetLoaded();
		HeightModels.Clear();
		try { Directory.Delete(_grids, true); } catch (IOException) { }
	}

	private static string DataPath(params string[] parts) => Path.Combine(new[] { AppContext.BaseDirectory, "Geodesy", "Data" }.Concat(parts).ToArray());

	private sealed record Case(string Name, string Crs, string Vertical, double Lon, double Lat, double X, double Y, double Cell, string Expect);

	private static List<Case> Cases()
	{
		return File.ReadAllLines(DataPath("world_matrix_cases.csv")).Skip(1).Where(l => l.Trim().Length > 0).Select(l =>
		{
			string[] f = l.Split(',');
			return new Case(f[0], f[1], f[2], double.Parse(f[3], Inv), double.Parse(f[4], Inv), double.Parse(f[5], Inv), double.Parse(f[6], Inv), double.Parse(f[7], Inv), f[9]);
		}).ToList();
	}

	private static Dictionary<string, (string Model, double N)> Numbers()
	{
		var d = new Dictionary<string, (string, double)>();
		foreach (string l in File.ReadAllLines(DataPath("world_matrix_proj_numbers.csv")).Where(l => !l.StartsWith("#", StringComparison.Ordinal)).Skip(1))
		{
			string[] f = l.Split(',');
			d[f[0]] = (f[3], double.Parse(f[4], Inv));
		}
		return d;
	}

	public static IEnumerable<object[]> Judged() => Cases().Where(c => c.Expect == "ok" || c.Expect.StartsWith("approx", StringComparison.Ordinal) || c.Expect.StartsWith("ready:", StringComparison.Ordinal)).Select(c => new object[] { c.Name });

	[Theory]
	[MemberData(nameof(Judged))]
	public void TheConvertedHeightsAreTheInputMinusAndPlusTheGeoidHeightOfPROJ(string name)
	{
		Case c = Cases().First(x => x.Name == name);
		var (model, expected) = Numbers()[name];
		if (c.Expect.StartsWith("ready:", StringComparison.Ordinal))
		{
			File.Copy(DataPath("national_grids", c.Expect.Substring("ready:".Length)), Path.Combine(_grids, c.Expect.Substring("ready:".Length)));
			GeoidStore.ForgetLoaded();
		}
		double half = 5 * c.Cell;
		var info = new GridInfo(c.X - half, c.Y + half, c.Cell, -c.Cell, 11, 11, -9999f, c.Crs, c.Vertical);
		float[] flat = Enumerable.Repeat(100f, 121).ToArray();
		// 1 = ellipsoidal heights to heights above the datum (H = h - N), 2 = back (h = H + N): by position, the names of the enum change in fix round S
		foreach ((HeightMode mode, double sign) in new[] { ((HeightMode)1, -1.0), ((HeightMode)2, 1.0) })
		{
			var o = new HeightOptions { Mode = mode };
			if (c.Expect.StartsWith("approx", StringComparison.Ordinal))
			{
				o.Grid = "EGM96";
			}
			HeightHandling.Applied a = HeightHandling.Apply(o, new ArraySource(info, flat), Aoi.Rect(c.X - 3 * c.Cell, c.Y - 3 * c.Cell, c.X + 3 * c.Cell, c.Y + 3 * c.Cell));
			float[] node = new float[1];
			a.Source.Read(new GridWindow(5, 5, 1, 1), node);
			Assert.True(Math.Abs(node[0] - (100.0 + sign * expected)) < 0.002, c.Name + " (" + model + "): got " + node[0].ToString("0.0000", Inv) + ", PROJ says " + (100.0 + sign * expected).ToString("0.0000", Inv));
			// and the description names the model that was used, never another country's
			Assert.Contains(model == "EGM96" ? "EGM96" : Path.GetFileNameWithoutExtension(model), a.Description);
			Assert.DoesNotContain("RAF20", a.Description);
			Assert.DoesNotContain("IGN69", a.Description);
		}
	}

	[Fact]
	public void TheMatrixHasNineBorderPlacesBesideTheCountryOfTheShippedNationalModelAndEveryOneIsJudged()
	{
		List<Case> border = Cases().Where(c => c.Name.StartsWith("Border: ", StringComparison.Ordinal)).ToList();
		Assert.Equal(9, border.Count);
		var judged = Judged().Select(x => (string)x[0]).ToHashSet();
		foreach (Case c in border)
		{
			Assert.Contains(c.Name, judged);
			Assert.Equal("ok", c.Expect);
		}
		// they are in more than five coordinate systems of the neighbours, none of them French
		Assert.True(border.Select(c => c.Crs).Distinct().Count() >= 6);
		Assert.Equal(35, Cases().Count);
	}

	[Fact]
	public void TheReferenceNumbersCoverExactlyThePlacesThatAreConvertedOnThisMachine()
	{
		HashSet<string> numbered = Numbers().Keys.ToHashSet();
		HashSet<string> judged = Judged().Select(x => (string)x[0]).ToHashSet();
		Assert.True(numbered.SetEquals(judged), string.Join(", ", numbered.Except(judged).Concat(judged.Except(numbered))));
		// the EGM96 numbers agree with the reference file of the world geoid wherever the two share a place
		var world = File.ReadAllLines(DataPath("world_geoid_proj_reference.csv")).Where(l => !l.StartsWith("#", StringComparison.Ordinal)).Skip(1).Select(l => l.Split(',')).ToList();
		int shared = 0;
		foreach (var (name, (model, n)) in Numbers().Select(kv => (kv.Key, kv.Value)))
		{
			Case c = Cases().First(x => x.Name == name);
			string[] w = world.FirstOrDefault(r => Math.Abs(double.Parse(r[1], Inv) - c.Lon) < 1e-9 && Math.Abs(double.Parse(r[2], Inv) - c.Lat) < 1e-9);
			if (w != null && model == "EGM96")
			{
				Assert.Equal(double.Parse(w[3], Inv), n, 6);
				shared++;
			}
		}
		Assert.True(shared >= 4, "shared places: " + shared);
	}
}
