using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureCrowdTests
{
	private static List<V2> Rect(double w, double h) => new List<V2> { new V2(0, 0), new V2(w, 0), new V2(w, h), new V2(0, h) };

	private static List<V2> LShape() => new List<V2> { new V2(0, 0), new V2(40, 0), new V2(40, 15), new V2(15, 15), new V2(15, 40), new V2(0, 40) };

	[Fact]
	public void EveryoneStandsInsideTheAreaAndKeepsTheirDistance()
	{
		foreach (List<V2> poly in new[] { Rect(30, 20), LShape() })
		{
			foreach (CrowdArrangement arr in Enum.GetValues(typeof(CrowdArrangement)))
			{
				FigureCrowdOptions o = new FigureCrowdOptions { DensityPerSquareMetre = 0.15, Arrangement = arr, Seed = 11, MinSpacing = 0.6, GroupShare = 0.5, FlowDeg = 35 };
				CrowdResult r = CrowdPlanner.Plan(poly, o);
				Assert.NotEmpty(r.Members);
				foreach (CrowdMember m in r.Members)
				{
					Assert.True(CrowdPlanner.Inside(poly, m.X, m.Y), arr + " person outside");
				}
				for (int i = 0; i < r.Members.Count; i++)
				{
					for (int j = i + 1; j < r.Members.Count; j++)
					{
						double d = Math.Sqrt(Math.Pow(r.Members[i].X - r.Members[j].X, 2) + Math.Pow(r.Members[i].Y - r.Members[j].Y, 2));
						bool together = r.Members[i].Group >= 0 && r.Members[i].Group == r.Members[j].Group;
						Assert.True(d >= (together ? 0.7 * 0.6 : 0.6) - 1e-9, arr + ": " + d.ToString("0.000") + " m apart (together " + together + ")");
					}
				}
			}
		}
	}

	[Fact]
	public void CountOverridesDensityAndDensityGivesAboutTheRightNumber()
	{
		CrowdResult byCount = CrowdPlanner.Plan(Rect(40, 30), new FigureCrowdOptions { Count = 137, Seed = 3 });
		Assert.Equal(137, byCount.Members.Count);
		CrowdResult byDensity = CrowdPlanner.Plan(Rect(40, 30), new FigureCrowdOptions { DensityPerSquareMetre = 0.2, Seed = 3 });
		Assert.Equal(240, byDensity.Requested);
		Assert.InRange(byDensity.Members.Count, 230, 240);
		Assert.Equal(1200.0, byDensity.AreaSquareMetres, 6);
	}

	[Fact]
	public void TheSameSeedGivesTheSameCrowdAndAnotherSeedAnotherOne()
	{
		FigureCrowdOptions o = new FigureCrowdOptions { Count = 60, Seed = 99 };
		CrowdResult a = CrowdPlanner.Plan(Rect(25, 25), o), b = CrowdPlanner.Plan(Rect(25, 25), o);
		Assert.Equal(a.Members.Count, b.Members.Count);
		for (int i = 0; i < a.Members.Count; i++)
		{
			Assert.Equal(a.Members[i].X, b.Members[i].X);
			Assert.Equal(a.Members[i].HeadingDeg, b.Members[i].HeadingDeg);
			Assert.Equal(a.Members[i].Variant, b.Members[i].Variant);
		}
		for (int i = 0; i < a.Variants.Count; i++)
		{
			Assert.Equal(PersonSpecs.ToJson(a.Variants[i]), PersonSpecs.ToJson(b.Variants[i]));
		}
		o.Seed = 100;
		CrowdResult c = CrowdPlanner.Plan(Rect(25, 25), o);
		Assert.NotEqual(a.Members[0].X, c.Members[0].X);
	}

	[Fact]
	public void TooManyPeopleForTheAreaGiveANoteAndAsManyAsFit()
	{
		CrowdResult r = CrowdPlanner.Plan(Rect(5, 5), new FigureCrowdOptions { Count = 400, MinSpacing = 1.0, Seed = 2 });
		Assert.True(r.Members.Count < 100);
		Assert.True(r.Members.Count > 15);
		Msg w = Assert.Single(r.Messages, m => m.Code == "W1332");
		Assert.Contains("400", w.Text);
		Assert.Contains(r.Messages, m => m.Code == "I1336");
	}

	[Fact]
	public void AnInvalidAreaIsRefused()
	{
		Assert.Equal("E1322", Assert.Throws<TerraException>(() => CrowdPlanner.Plan(new List<V2> { new V2(0, 0), new V2(1, 1) }, new FigureCrowdOptions())).Msg.Code);
		Assert.Equal("E1322", Assert.Throws<TerraException>(() => CrowdPlanner.Plan(null, new FigureCrowdOptions())).Msg.Code);
		Assert.Equal("E1322", Assert.Throws<TerraException>(() => CrowdPlanner.Plan(new List<V2> { new V2(0, 0), new V2(5, 5), new V2(10, 10) }, new FigureCrowdOptions())).Msg.Code);
	}

	[Fact]
	public void VariantsAreLimitedAndEveryPersonUsesOne()
	{
		CrowdResult r = CrowdPlanner.Plan(Rect(40, 40), new FigureCrowdOptions { Count = 300, Variants = 12, Seed = 5 });
		Assert.Equal(12, r.Variants.Count);
		Assert.All(r.Members, m => Assert.InRange(m.Variant, 0, 11));
		Assert.Equal(12, r.Members.Select(m => m.Variant).Distinct().Count());
		CrowdResult few = CrowdPlanner.Plan(Rect(40, 40), new FigureCrowdOptions { Count = 5, Variants = 50, Seed = 5 });
		Assert.Equal(5, few.Variants.Count);
		Assert.All(r.Members, m => Assert.InRange(m.Scale, 0.9, 1.1));
	}

	[Theory]
	[InlineData(CrowdProfile.Mixed)]
	[InlineData(CrowdProfile.Young)]
	[InlineData(CrowdProfile.Mature)]
	[InlineData(CrowdProfile.Ageing)]
	[InlineData(CrowdProfile.Children)]
	[InlineData(CrowdProfile.YoungAdults)]
	public void AgeMixFollowsTheProfile(CrowdProfile p)
	{
		Rng rng = new Rng(1234);
		FigureCrowdOptions o = new FigureCrowdOptions { Profile = p };
		int n = 4000;
		int[] bands = new int[11];
		double[] lo = { 0, 5, 10, 15, 20, 30, 40, 50, 60, 70, 80 };
		double[] hi = { 5, 10, 15, 20, 30, 40, 50, 60, 70, 80, 99 };
		int tooYoung = 0;
		for (int i = 0; i < n; i++)
		{
			double age = CrowdPlanner.MakeVariant(rng, o).Age;
			if (age < CrowdPlanner.MinCrowdAge)
			{
				tooYoung++;
			}
			for (int b = 0; b < 11; b++)
			{
				if (age >= lo[b] && age < hi[b] + 1e-9)
				{
					bands[b]++;
					break;
				}
			}
		}
		Assert.Equal(0, tooYoung);
		double[] expect = CrowdPlanner.AgeBands(p);
		double sum = expect.Sum();
		// children under three are not modelled: their share is moved to the three to five band
		double share0 = expect[0] / sum;
		for (int b = 0; b < 11; b++)
		{
			double e = expect[b] / sum;
			double got = bands[b] / (double)n;
			Assert.True(Math.Abs(got - e) < 0.025 + 0.15 * e, p + " band " + b + ": expected " + e.ToString("0.000") + " got " + got.ToString("0.000"));
		}
		Assert.True(share0 >= 0);
	}

	[Fact]
	public void ProfilesDifferInTheirMedianAge()
	{
		Func<CrowdProfile, double> median = p =>
		{
			Rng rng = new Rng(8);
			List<double> ages = Enumerable.Range(0, 2000).Select(i => CrowdPlanner.MakeVariant(rng, new FigureCrowdOptions { Profile = p }).Age).OrderBy(a => a).ToList();
			return ages[ages.Count / 2];
		};
		Assert.True(median(CrowdProfile.Children) < 12);
		Assert.InRange(median(CrowdProfile.YoungAdults), 19, 27);
		Assert.True(median(CrowdProfile.Young) < median(CrowdProfile.Mixed));
		Assert.True(median(CrowdProfile.Mixed) < median(CrowdProfile.Ageing));
		Assert.True(median(CrowdProfile.Ageing) > 50);
	}

	[Fact]
	public void SkinShadesStayInsideTheChosenRange()
	{
		Rng rng = new Rng(4);
		FigureCrowdOptions o = new FigureCrowdOptions { SkinShadeMin = 0.55, SkinShadeMax = 0.8 };
		for (int i = 0; i < 400; i++)
		{
			double s = CrowdPlanner.MakeVariant(rng, o).SkinShade;
			Assert.InRange(s, 0.55, 0.8);
		}
		FigureCrowdOptions swapped = new FigureCrowdOptions { SkinShadeMin = 0.9, SkinShadeMax = 0.1 };
		Assert.InRange(CrowdPlanner.MakeVariant(new Rng(1), swapped).SkinShade, 0.1, 0.9);
		Rng wide = new Rng(5);
		List<double> all = Enumerable.Range(0, 600).Select(i => CrowdPlanner.MakeVariant(wide, new FigureCrowdOptions()).SkinShade).ToList();
		Assert.True(all.Min() < 0.1 && all.Max() > 0.9);
	}

	[Fact]
	public void FlowingCrowdsWalkTheWayTheyAreSentGatheringsFaceTheCentreAndQueuesLineUp()
	{
		CrowdResult flow = CrowdPlanner.Plan(Rect(40, 40), new FigureCrowdOptions { Count = 100, Arrangement = CrowdArrangement.Flow, FlowDeg = 70, Seed = 3 });
		double meanSin = flow.Members.Average(m => Math.Sin(m.HeadingDeg * Math.PI / 180)), meanCos = flow.Members.Average(m => Math.Cos(m.HeadingDeg * Math.PI / 180));
		double mean = Math.Atan2(meanSin, meanCos) * 180 / Math.PI;
		Assert.InRange(mean, 62, 78);
		Assert.All(flow.Variants, v => Assert.True(v.Activity == FigureActivity.Walk || v.Activity == FigureActivity.CarryBag || v.Activity == FigureActivity.Jog || v.Age < 4));
		CrowdResult gather = CrowdPlanner.Plan(Rect(30, 30), new FigureCrowdOptions { Count = 80, Arrangement = CrowdArrangement.Gathering, Seed = 3, GroupShare = 0 });
		int facing = 0;
		foreach (CrowdMember m in gather.Members)
		{
			double want = CrowdPlanner.HeadingOf(15 - m.X, 15 - m.Y);
			double diff = Math.Abs(CrowdPlanner.NormalizeDeg(m.HeadingDeg - want));
			if (diff < 70)
			{
				facing++;
			}
		}
		Assert.True(facing > 0.9 * gather.Members.Count);
		double meanR = gather.Members.Average(m => Math.Sqrt(Math.Pow(m.X - 15, 2) + Math.Pow(m.Y - 15, 2)));
		CrowdResult scatter = CrowdPlanner.Plan(Rect(30, 30), new FigureCrowdOptions { Count = 80, Arrangement = CrowdArrangement.Scattered, Seed = 3 });
		Assert.True(meanR < scatter.Members.Average(m => Math.Sqrt(Math.Pow(m.X - 15, 2) + Math.Pow(m.Y - 15, 2))));
		CrowdResult queue = CrowdPlanner.Plan(Rect(40, 12), new FigureCrowdOptions { Count = 20, Arrangement = CrowdArrangement.Queue, FlowDeg = 90, MinSpacing = 0.6, Seed = 1 });
		Assert.Equal(20, queue.Members.Count);
		Assert.All(queue.Members, m => Assert.InRange(m.HeadingDeg, 70, 110));
		double ySpread = queue.Members.Max(m => m.Y) - queue.Members.Min(m => m.Y);
		Assert.True(ySpread < 4.5, "queue is not a line: " + ySpread);
	}

	[Fact]
	public void GroupsStandTogether()
	{
		CrowdResult r = CrowdPlanner.Plan(Rect(40, 40), new FigureCrowdOptions { Count = 120, GroupShare = 1.0, Seed = 21, MinSpacing = 0.6 });
		var groups = r.Members.Where(m => m.Group >= 0).GroupBy(m => m.Group).ToList();
		Assert.True(groups.Count > 10);
		foreach (var g in groups)
		{
			Assert.InRange(g.Count(), 2, 3);
			List<CrowdMember> l = g.ToList();
			for (int i = 0; i < l.Count; i++)
			{
				for (int j = i + 1; j < l.Count; j++)
				{
					double d = Math.Sqrt(Math.Pow(l[i].X - l[j].X, 2) + Math.Pow(l[i].Y - l[j].Y, 2));
					Assert.InRange(d, 0.42 - 1e-9, 1.2);
				}
			}
		}
		CrowdResult none = CrowdPlanner.Plan(Rect(40, 40), new FigureCrowdOptions { Count = 120, GroupShare = 0.0, Seed = 21 });
		Assert.All(none.Members, m => Assert.Equal(-1, m.Group));
	}

	[Fact]
	public void EveryVariantBuildsAndHasAnActivityItsAgeCanDo()
	{
		CrowdResult r = CrowdPlanner.Plan(Rect(30, 30), new FigureCrowdOptions { Count = 40, Variants = 40, Seed = 77, Profile = CrowdProfile.Mixed });
		foreach (FigurePersonOptions v in r.Variants)
		{
			Assert.Equal(v.Activity, ActivityRules.Allowed(v.Age, v.Activity));
			PersonFigure f = PersonBuilder.Build(v, FigureDetail.Low);
			Assert.True(f.Mesh.TriangleCount > 1000);
			Assert.Empty(f.Messages.Where(m => m.Severity == Severity.Warn || m.Severity == Severity.Block));
		}
		// a variety of looks and sizes
		Assert.True(r.Variants.Select(v => v.TopColour).Distinct().Count() > 8);
		Assert.True(r.Variants.Max(v => v.Age) - r.Variants.Min(v => v.Age) > 40);
	}

	[Fact]
	public void BigCrowdsArePlannedQuickly()
	{
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		CrowdResult r = CrowdPlanner.Plan(Rect(200, 100), new FigureCrowdOptions { Count = 5000, Variants = 20, Seed = 1, MinSpacing = 0.7 });
		Assert.Equal(5000, r.Members.Count);
		Assert.True(sw.ElapsedMilliseconds < 20000, sw.ElapsedMilliseconds + " ms");
	}

	[Fact]
	public void PreviewDrawsEachPersonAndTheOutline()
	{
		List<V2> poly = Rect(30, 20);
		CrowdResult r = CrowdPlanner.Plan(poly, new FigureCrowdOptions { Count = 30, Seed = 2 });
		Raster pic = CrowdPreview.Render(r, poly, 300, 300);
		int dots = 0;
		for (int i = 0; i < 300 * 300; i++)
		{
			if (pic.Pixels[i * 4] == 0x2F && pic.Pixels[i * 4 + 1] == 0x62) { dots++; }
		}
		Assert.True(dots > 30);
	}

	[Fact]
	public void PlacementUsesTheTerrainWhereItExistsAndReportsTheRest()
	{
		List<PlacementItem> items = new List<PlacementItem>
		{
			new PlacementItem { X = 1, Y = 1 }, new PlacementItem { X = 50, Y = 50 }, new PlacementItem { X = 2, Y = 3 }
		};
		Func<double, double, double?> terrain = (x, y) => x < 10 ? (double?)(100 + x + y) : null;
		int missed = FigurePlacement.Resolve(items, terrain, 7.5, true);
		Assert.Equal(1, missed);
		Assert.Equal(102, items[0].Z);
		Assert.Equal(7.5, items[1].Z);
		Assert.Equal(105, items[2].Z);
		Assert.True(items[0].OnTerrain && !items[1].OnTerrain);
		Assert.Equal(0, FigurePlacement.Resolve(items, terrain, 3.0, false));
		Assert.All(items, i => Assert.Equal(3.0, i.Z));
		Assert.Equal(0, FigurePlacement.Resolve(items, null, 3.0, true));
		Assert.Equal(-Math.PI / 2, FigurePlacement.YawRadians(90), 12);
		Assert.Equal(0, FigurePlacement.YawRadians(0), 12);
	}

	[Fact]
	public void PolygonHelpersMeasureAreaAndInsideness()
	{
		Assert.Equal(600, CrowdPlanner.PolygonArea(Rect(30, 20)), 9);
		Assert.Equal(1600 - 625, CrowdPlanner.PolygonArea(LShape()), 9);
		Assert.True(CrowdPlanner.Inside(LShape(), 5, 30));
		Assert.False(CrowdPlanner.Inside(LShape(), 30, 30));
		Assert.Equal(2.0, CrowdPlanner.DistanceToBoundary(Rect(10, 10), 2, 5), 9);
		Assert.Equal(0, CrowdPlanner.HeadingOf(0, 5), 9);
		Assert.Equal(90, CrowdPlanner.HeadingOf(5, 0), 9);
		Assert.Equal(-170, CrowdPlanner.NormalizeDeg(190), 9);
	}
}
