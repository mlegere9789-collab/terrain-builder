using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Terra.City;
using Terra.Core;
using Xunit;

namespace Terra.Tests.City;

/// <summary>What the city does with data that is empty, tiny, flat, ground-less, noisy, far from the origin, or cancelled.</summary>
public class CityRobustnessTests
{
	private static CityResult Run(CityCloud c, CityOptions o = null)
	{
		return CityBuilder.Build(new CityRequest { Cloud = c, Options = o ?? new CityOptions() });
	}

	[Fact]
	public void AnEmptyCloudIsE900()
	{
		TerraException ex = Assert.Throws<TerraException>(() => Run(new CityCloud()));
		Assert.Equal("E900", ex.Msg.Code);
		Assert.Throws<TerraException>(() => CityBuilder.Build(new CityRequest { Cloud = null }));
	}

	[Fact]
	public void ATinyCloudDoesNotCrashAndSaysNoBuilding()
	{
		CityCloud c = new CityCloud();
		for (int i = 0; i < 10; i++)
		{
			c.Add(i, i * 0.5, 5.0, LasClass.Ground);
		}
		CityResult r = Run(c);
		Assert.Equal(0, r.Report.Objects);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W909");
	}

	[Fact]
	public void FlatGroundOnlyHasNoBuildings()
	{
		CityCloud c = new CityCloud();
		CityRng rng = new CityRng(1);
		for (int i = 0; i < 20000; i++)
		{
			c.Add(rng.Double() * 100.0, rng.Double() * 100.0, 20.0 + rng.Gauss() * 0.02, LasClass.Ground);
		}
		CityResult r = Run(c);
		Assert.Equal(0, r.Report.Objects);
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W909");
		Assert.Equal(0, r.Report.Roofs.Count);
	}

	[Fact]
	public void PointsWithoutAnyGroundStillGiveBuildingsAndASaidAssumption()
	{
		Func<CityCloud> make = delegate
		{
			CityCloud c = new CityCloud();
			CityRng rng = new CityRng(2);
			for (int i = 0; i < 4000; i++)
			{
				c.Add(10.0 + rng.Double() * 10.0, 10.0 + rng.Double() * 8.0, 6.0 + rng.Gauss() * 0.02, LasClass.Building);
			}
			return c;
		};
		// automatic mode cannot trust classes without any ground and says so
		CityResult auto = Run(make());
		Assert.Contains(auto.Messages, (Msg m) => m.Code == "W900");
		// the file classes can be forced: the buildings are then kept and the missing ground is said (W908)
		CityResult r = Run(make(), new CityOptions { ClassMode = CityClassMode.UseFile });
		Assert.Contains(r.Messages, (Msg m) => m.Code == "W908");
		Assert.True(r.Report.Buildings == 1, "buildings " + r.Report.Buildings);
		Assert.Equal(6.0, r.Model.Objects[0].TopZ, 1);
	}

	[Fact]
	public void NotANumberAndInfinitePointsAreSkipped()
	{
		PointSet ps = new PointSet();
		ps.Add(1, 1, 1, 2, 1, 1, 0);
		ps.Add(double.NaN, 1, 1, 2, 1, 1, 0);
		ps.Add(1, double.PositiveInfinity, 1, 2, 1, 1, 0);
		ps.Add(1, 1, double.NegativeInfinity, 2, 1, 1, 0);
		ps.Add(2, 2, 2, 2, 1, 1, 0);
		CityCloud c = CityCloud.FromPointSet(ps);
		Assert.Equal(2, c.Count);
	}

	[Fact]
	public void DuplicatePointsAndStrayNoiseDoNotChangeTheCity()
	{
		CityResult plain = Run(CityTestData.Cloud("detached", true));
		CityCloud noisy = CityTestData.Cloud("detached", true);
		int n = noisy.Count;
		for (int i = 0; i < n; i += 5)
		{
			noisy.Add(noisy.X[i], noisy.Y[i], noisy.Z[i], noisy.Class[i], noisy.ReturnNumber[i], noisy.NumberOfReturns[i], noisy.Intensity[i]);
		}
		CityRng rng = new CityRng(5);
		for (int i = 0; i < 30; i++)
		{
			noisy.Add(rng.Double() * 150.0, rng.Double() * 130.0, 300.0, LasClass.HighNoise);
			noisy.Add(rng.Double() * 150.0, rng.Double() * 130.0, -80.0, LasClass.LowPoint);
		}
		CityResult r = Run(noisy);
		Assert.Equal(plain.Report.Buildings, r.Report.Buildings);
		Assert.Equal(plain.Report.Sheds, r.Report.Sheds);
		Assert.Equal(plain.Report.Objects, r.Report.Objects);
	}

	[Fact]
	public void ACloudFarFromTheOriginGivesTheSameCityAsOneNearIt()
	{
		CityCloud src = CityTestData.Cloud("detached", true);
		PointSet nearWorld = new PointSet();
		PointSet farWorld = new PointSet();
		for (int i = 0; i < src.Count; i++)
		{
			nearWorld.Add(src.X[i] + 300.0, src.Y[i] + 500.0, src.Z[i] + 20.0, src.Class[i], src.ReturnNumber[i], src.NumberOfReturns[i], src.Intensity[i]);
			farWorld.Add(src.X[i] + 6000300.0, src.Y[i] + 9000500.0, src.Z[i] + 1220.0, src.Class[i], src.ReturnNumber[i], src.NumberOfReturns[i], src.Intensity[i]);
		}
		CityResult a = Run(CityCloud.FromPointSet(nearWorld));
		CityResult b = Run(CityCloud.FromPointSet(farWorld));
		Assert.Equal(a.Report.Objects, b.Report.Objects);
		for (int i = 0; i < a.Model.Objects.Count; i++)
		{
			Assert.Equal(a.Model.Objects[i].Height, b.Model.Objects[i].Height, 3);
			Assert.Equal(a.Model.Objects[i].Area, b.Model.Objects[i].Area, 2);
			Assert.Equal(a.Model.Objects[i].Roof.Type, b.Model.Objects[i].Roof.Type);
		}
	}

	[Fact]
	public void ARotatedCityGivesTheSameBuildings()
	{
		CityCloud src = CityTestData.Cloud("detached", true);
		CityCloud rot = src.Empty();
		double a = 37.0 * Math.PI / 180.0;
		for (int i = 0; i < src.Count; i++)
		{
			rot.Add(src.X[i] * Math.Cos(a) - src.Y[i] * Math.Sin(a) + 200.0, src.X[i] * Math.Sin(a) + src.Y[i] * Math.Cos(a) + 50.0, src.Z[i], src.Class[i], src.ReturnNumber[i], src.NumberOfReturns[i], src.Intensity[i]);
		}
		CityResult r0 = Run(CityTestData.Cloud("detached", true));
		CityResult r1 = Run(rot);
		Assert.Equal(r0.Report.Buildings, r1.Report.Buildings);
		Assert.Equal(r0.Report.Sheds, r1.Report.Sheds);
		foreach (RoofType t in Enum.GetValues(typeof(RoofType)))
		{
			Assert.Equal(r0.Report.Roofs.TryGetValue(t, out int x) ? x : 0, r1.Report.Roofs.TryGetValue(t, out int y) ? y : 0);
		}
		Assert.Equal(r0.Report.TotalFootprintArea, r1.Report.TotalFootprintArea, -1 + 1);
	}

	[Fact]
	public void AVeryDenseSmallAreaWorks()
	{
		SynthScene s = CityTestData.Scene("village");
		CityCloud c = CityFixtures.ToCloud(s, new SynthOptions { Density = 40.0, Classified = true, Seed = 3 });
		CityResult r = Run(c);
		Assert.True(r.Report.Objects >= 8);
		Assert.True(r.Report.CellSize <= 0.5, "cell " + r.Report.CellSize);
	}

	[Fact]
	public void CancellationStopsTheBuildWithAnException()
	{
		CityCloud c = CityTestData.Cloud("rows", true);
		int calls = 0;
		Assert.Throws<OperationCanceledException>(() => CityBuilder.Build(new CityRequest { Cloud = c, Options = new CityOptions(), Cancelled = () => ++calls > 3 }));
		Assert.True(calls > 3);
	}

	[Fact]
	public void ProgressIsReportedInOrderOnTheCallingThread()
	{
		CityCloud c = CityTestData.Cloud("detached", true);
		int thread = Thread.CurrentThread.ManagedThreadId;
		List<string> steps = new List<string>();
		bool sameThread = true;
		CityBuilder.Build(new CityRequest
		{
			Cloud = c,
			Options = new CityOptions { Threads = 4 },
			Progress = delegate(CityProgress p)
			{
				sameThread &= Thread.CurrentThread.ManagedThreadId == thread;
				if (steps.Count == 0 || steps[steps.Count - 1] != p.Step)
				{
					steps.Add(p.Step);
				}
			}
		});
		Assert.True(sameThread, "progress must be called on the calling thread");
		string[] expect = new string[7] { "city.step.prepare", "city.step.classify", "city.step.ground", "city.step.blocks", "city.step.roofs", "city.step.structures", "city.step.done" };
		Assert.Equal(expect, steps.ToArray());
	}

	[Fact]
	public void DetectionSwitchesRemoveOnlyTheirKind()
	{
		CityCloud c = CityTestData.Cloud("village", true);
		CityResult all = Run(CityTestData.Cloud("village", true));
		CityResult noFence = Run(c, new CityOptions { DetectFences = false });
		Assert.Equal(all.Report.Fences, noFence.Report.Fences + all.Report.Fences);
		Assert.Equal(0, noFence.Report.Fences);
		Assert.Equal(all.Report.Walls, noFence.Report.Walls);
		CityResult noShed = Run(CityTestData.Cloud("village", true), new CityOptions { DetectSheds = false, DetectWalls = false });
		Assert.Equal(0, noShed.Report.Sheds);
		Assert.Equal(0, noShed.Report.Walls);
		Assert.Equal(all.Report.Buildings, noShed.Report.Buildings);
		CityResult noTower = Run(CityTestData.Cloud("rows", true), new CityOptions { DetectTowers = false });
		Assert.Equal(0, noTower.Report.Towers);
		CityResult noBridge = Run(CityTestData.Cloud("canal", true), new CityOptions { DetectBridges = false });
		Assert.Equal(0, noBridge.Report.Bridges);
		Assert.Equal(1, Run(CityTestData.Cloud("canal", true)).Report.Bridges);
	}

	[Fact]
	public void MinimumHeightAndAreaFilterBuildings()
	{
		CityResult hi = Run(CityTestData.Cloud("detached", true), new CityOptions { MinHeight = 9.0, DetectSheds = false });
		Assert.Equal(0, hi.Report.Buildings);
		CityResult big = Run(CityTestData.Cloud("detached", true), new CityOptions { MinArea = 400.0, DetectSheds = false });
		Assert.Equal(0, big.Report.Buildings);
		CityResult normal = Run(CityTestData.Cloud("detached", true));
		Assert.Equal(8, normal.Report.Buildings);
	}

	[Fact]
	public void TheBaseModeChoosesLowestOrMedianGround()
	{
		CityCloud a = CityTestData.Cloud("hillside", true);
		CityCloud b = CityTestData.Cloud("hillside", true);
		CityResult low = Run(a, new CityOptions { BaseMode = CityBaseMode.Lowest });
		CityResult med = Run(b, new CityOptions { BaseMode = CityBaseMode.Median });
		for (int i = 0; i < low.Model.Objects.Count; i++)
		{
			Assert.True(low.Model.Objects[i].BaseZ <= med.Model.Objects[i].BaseZ + 1E-9, low.Model.Objects[i].Id);
		}
		Assert.Contains(Enumerable.Range(0, low.Model.Objects.Count), (int i) => med.Model.Objects[i].BaseZ - low.Model.Objects[i].BaseZ > 0.05);
	}

	[Fact]
	public void TheCellSizeOptionIsUsed()
	{
		CityResult r = Run(CityTestData.Cloud("detached", true), new CityOptions { CellSize = 1.0 });
		Assert.Equal(1.0, r.Report.CellSize);
		Assert.Equal(8, r.Report.Buildings);
	}

	[Fact]
	public void UnclassifiedAndClassifiedAgreeOnTheNumberOfBuildings()
	{
		foreach (string style in new string[4] { "detached", "rows", "mansard", "highrise" })
		{
			Assert.Equal(CityTestData.Run(style, true).Report.Buildings, CityTestData.Run(style, false).Report.Buildings);
		}
	}
}
