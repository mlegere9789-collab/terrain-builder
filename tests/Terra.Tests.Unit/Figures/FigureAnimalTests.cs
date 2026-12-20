using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureAnimalTests
{
	public static IEnumerable<object[]> Species() => Enum.GetValues(typeof(AnimalSpecies)).Cast<AnimalSpecies>().Select(s => new object[] { s });

	private static FigureAnimalOptions Spec(AnimalSpecies s, AnimalPose p = AnimalPose.Stand, double phase = 0.3)
	{
		SpeciesInfo i = AnimalCatalog.Info(s);
		return new FigureAnimalOptions { Species = s, Pose = p, Phase = phase, CoatColour = i.DefaultCoat, SecondaryColour = i.DefaultSecondary };
	}

	[Fact]
	public void TwelveSpeciesWithNamesInBothLanguages()
	{
		Assert.Equal(12, Enum.GetValues(typeof(AnimalSpecies)).Length);
		Assert.Equal(12, AnimalCatalog.All.Count);
		foreach (AnimalSpecies s in Enum.GetValues(typeof(AnimalSpecies)))
		{
			Assert.False(string.IsNullOrEmpty(Localization.Table("fr")["fig.species." + s]));
			Assert.True(FigureColours.TryParse(AnimalCatalog.Info(s).DefaultCoat, out _));
			Assert.True(FigureColours.TryParse(AnimalCatalog.Info(s).DefaultSecondary, out _));
		}
		foreach (AnimalPose p in Enum.GetValues(typeof(AnimalPose)))
		{
			Assert.False(string.IsNullOrEmpty(Localization.Table("fr")["fig.pose." + p]));
		}
		Assert.Contains(AnimalSpecies.Dog, AnimalCatalog.All.Where(i => i.Family == AnimalFamily.Quadruped).Select(i => i.Species));
		Assert.Contains(AnimalSpecies.Gull, AnimalCatalog.All.Where(i => i.Family == AnimalFamily.Bird).Select(i => i.Species));
	}

	[Theory]
	[MemberData(nameof(Species))]
	public void EveryAllowedPoseBuildsInsideLimitsAndReachesItsContacts(AnimalSpecies sp)
	{
		foreach (AnimalPose pose in AnimalCatalog.PosesFor(sp))
		{
			foreach (double phase in new[] { 0.0, 0.25, 0.5, 0.75 })
			{
				AnimalFigure f = AnimalBuilder.Build(Spec(sp, pose, phase), FigureDetail.Low);
				string where = sp + " " + pose + " " + phase;
				Assert.True(f.Residual < 0.025, where + " residual " + f.Residual);
				Assert.True(f.Pose.LimitViolation(f.Body.Rig) < 1e-6, where);
				Assert.True(f.Mesh.TriangleCount > 700, where);
				f.Mesh.Bounds(out V3 mn, out V3 mx);
				Assert.True(mn.IsFinite && mx.IsFinite, where);
				if (pose != AnimalPose.Fly && pose != AnimalPose.Float)
				{
					Assert.InRange(mn.Z, -0.02 * AnimalCatalog.Info(sp).Height - 0.004, 0.02 * AnimalCatalog.Info(sp).Height + 0.004);
				}
			}
		}
	}

	[Theory]
	[MemberData(nameof(Species))]
	public void ShellsAreWatertightAndOutward(AnimalSpecies sp)
	{
		AnimalFigure f = AnimalBuilder.Build(Spec(sp), FigureDetail.Medium);
		for (int i = 0; i < f.Mesh.Shells.Count; i++)
		{
			var t = Kit.Topology(f.Mesh, i);
			Assert.True(t.open == 0, f.Mesh.Shells[i].Name + " has " + t.open + " unmatched edges");
			Assert.True(t.degenerate == 0, f.Mesh.Shells[i].Name + " degenerate " + t.degenerate);
			Assert.True(f.Mesh.Shells[i].Volume > 0, f.Mesh.Shells[i].Name);
		}
		for (int v = 0; v < f.Mesh.VertexCount; v++)
		{
			Assert.InRange(f.Mesh.Normal(v).Length, 0.999, 1.001);
			Assert.InRange(f.Mesh.Uv[v * 2], 0, 1);
		}
	}

	[Theory]
	[MemberData(nameof(Species))]
	public void StandingAnimalsHaveTheSizeOfTheirSpecies(AnimalSpecies sp)
	{
		SpeciesInfo info = AnimalCatalog.Info(sp);
		AnimalFigure f = AnimalBuilder.Build(Spec(sp), FigureDetail.Low);
		f.Mesh.Bounds(out V3 mn, out V3 mx);
		if (info.Family == AnimalFamily.Quadruped)
		{
			double withers = f.World.Pos[f.Body.Rig.Index("Spine2")].Z;
			Assert.InRange(withers / info.Height, 0.80, 1.08);
			double body = f.World.Pos[f.Body.Rig.Index("Spine2")].Y - f.World.Pos[f.Body.Rig.Index("Pelvis")].Y;
			Assert.InRange(body / info.Length, 0.9, 1.1);
		}
		else
		{
			Assert.InRange((mx.Z - mn.Z) / info.Height, 0.80, 1.25);
		}
		Assert.InRange(f.Mesh.Shells.Single(s => s.Name == "Body").Volume * 1010.0 / info.Mass, 0.3, 3.0);
	}

	[Fact]
	public void SizeScaleAndMaturityScaleTheAnimal()
	{
		Func<double, double, double> top = (size, mat) =>
		{
			FigureAnimalOptions o = Spec(AnimalSpecies.Dog);
			o.SizeScale = size;
			o.Maturity = mat;
			AnimalFigure f = AnimalBuilder.Build(o, FigureDetail.Low);
			return f.World.Pos[f.Body.Rig.Index("Spine2")].Z;
		};
		Assert.Equal(top(1.0, 1.0) * 1.3, top(1.3, 1.0), 2);
		Assert.True(top(1.0, 0.0) < 0.5 * top(1.0, 1.0));
		Assert.True(top(1.0, 0.0) > 0.3 * top(1.0, 1.0));
		// a young animal has a relatively bigger head
		Func<double, double> headShare = mat =>
		{
			FigureAnimalOptions o = Spec(AnimalSpecies.Dog);
			o.Maturity = mat;
			AnimalDims d = AnimalRig.Dimensions(o);
			return d.Head / d.Height;
		};
		Assert.True(headShare(0.0) > 1.2 * headShare(1.0));
	}

	[Fact]
	public void PosesASpeciesCannotTakeAreReplacedWithANote()
	{
		List<Msg> msgs = new List<Msg>();
		FigureAnimalOptions dogFly = AnimalBuilder.Normalize(Spec(AnimalSpecies.Dog, AnimalPose.Fly), msgs);
		Assert.Equal(AnimalPose.Stand, dogFly.Pose);
		Assert.Single(msgs, m => m.Code == "W1311");
		msgs.Clear();
		Assert.Equal(AnimalPose.Stand, AnimalBuilder.Normalize(Spec(AnimalSpecies.Pigeon, AnimalPose.Float), msgs).Pose);
		Assert.Equal(AnimalPose.Float, AnimalBuilder.Normalize(Spec(AnimalSpecies.Duck, AnimalPose.Float), msgs).Pose);
		Assert.Equal(AnimalPose.Sniff, AnimalCatalog.Allowed(AnimalSpecies.Horse, AnimalPose.Sniff) == AnimalPose.Graze ? AnimalPose.Sniff : AnimalPose.Stand);
		Assert.Equal(AnimalPose.Lie, AnimalCatalog.Allowed(AnimalSpecies.Cow, AnimalPose.Sit));
		Assert.Equal(AnimalPose.Peck, AnimalCatalog.Allowed(AnimalSpecies.Crow, AnimalPose.Graze));
		foreach (AnimalSpecies s in Enum.GetValues(typeof(AnimalSpecies)))
		{
			foreach (AnimalPose p in Enum.GetValues(typeof(AnimalPose)))
			{
				AnimalPose a = AnimalCatalog.Allowed(s, p);
				Assert.Equal(a, AnimalCatalog.Allowed(s, a));
			}
		}
	}

	[Fact]
	public void BadAnimalSettingsAreClampedOrRefused()
	{
		List<Msg> msgs = new List<Msg>();
		FigureAnimalOptions n = AnimalBuilder.Normalize(new FigureAnimalOptions { SizeScale = 9, Maturity = -1, Phase = 2 }, msgs);
		Assert.Equal(1.8, n.SizeScale);
		Assert.Equal(0, n.Maturity);
		Assert.Equal(1, n.Phase);
		Assert.Equal(3, msgs.Count(m => m.Code == "W1310"));
		Assert.Equal("E1300", Assert.Throws<TerraException>(() => AnimalBuilder.Normalize(new FigureAnimalOptions { CoatColour = "Zebra" }, msgs)).Msg.Code);
		Assert.Equal("E1300", Assert.Throws<TerraException>(() => AnimalBuilder.Normalize(new FigureAnimalOptions { SizeScale = double.NaN }, msgs)).Msg.Code);
	}

	[Fact]
	public void GaitsMoveTheLegsAndSittingLowersTheHaunches()
	{
		AnimalFigure stand = AnimalBuilder.Build(Spec(AnimalSpecies.Dog), FigureDetail.Low);
		AnimalFigure walk = AnimalBuilder.Build(Spec(AnimalSpecies.Dog, AnimalPose.Walk, 0.1), FigureDetail.Low);
		AnimalFigure walk2 = AnimalBuilder.Build(Spec(AnimalSpecies.Dog, AnimalPose.Walk, 0.6), FigureDetail.Low);
		Assert.True(V3.Distance(walk.World.Marker("PawBottomFR"), walk2.World.Marker("PawBottomFR")) > 0.05);
		AnimalFigure sit = AnimalBuilder.Build(Spec(AnimalSpecies.Dog, AnimalPose.Sit), FigureDetail.Low);
		Assert.True(sit.World.Pos[sit.Body.Rig.Index("Pelvis")].Z < 0.7 * stand.World.Pos[stand.Body.Rig.Index("Pelvis")].Z);
		AnimalFigure lie = AnimalBuilder.Build(Spec(AnimalSpecies.Dog, AnimalPose.Lie), FigureDetail.Low);
		lie.Mesh.Bounds(out V3 mn, out V3 mx);
		stand.Mesh.Bounds(out V3 smn, out V3 smx);
		Assert.True(mx.Z < 0.8 * smx.Z);
		Assert.InRange(mn.Z, -0.01, 0.01);
	}

	[Fact]
	public void GallopingHasAFlightPhase()
	{
		bool flight = false;
		for (double ph = 0; ph < 1; ph += 0.05)
		{
			AnimalFigure f = AnimalBuilder.Build(Spec(AnimalSpecies.Horse, AnimalPose.Run, ph), FigureDetail.Low);
			double low = new[] { "PawBottomFR", "PawBottomFL", "PawBottomHR", "PawBottomHL" }.Min(m => f.World.Marker(m).Z);
			if (low > 0.02)
			{
				flight = true;
			}
			Assert.True(low > -0.004);
		}
		Assert.True(flight, "no moment of the gallop has all four feet off the ground");
	}

	[Fact]
	public void BirdsFlyAboveTheGroundAndDucksFloatOnTheWaterline()
	{
		AnimalFigure fly = AnimalBuilder.Build(Spec(AnimalSpecies.Gull, AnimalPose.Fly, 0.2), FigureDetail.Low);
		fly.Mesh.Bounds(out V3 mn, out V3 mx);
		Assert.True(mn.Z > 0.3);
		Assert.True(mx.X - mn.X > 0.8 * AnimalCatalog.Info(AnimalSpecies.Gull).WingSpan * 0.5);
		AnimalFigure up = AnimalBuilder.Build(Spec(AnimalSpecies.Gull, AnimalPose.Fly, 0.0), FigureDetail.Low);
		AnimalFigure down = AnimalBuilder.Build(Spec(AnimalSpecies.Gull, AnimalPose.Fly, 0.5), FigureDetail.Low);
		Assert.True(V3.Distance(up.World.Marker("TarsusPtR"), down.World.Marker("TarsusPtR")) < 0.3);
		Assert.NotEqual(up.Mesh.GeometryHash(), down.Mesh.GeometryHash());
		AnimalFigure duck = AnimalBuilder.Build(Spec(AnimalSpecies.Duck, AnimalPose.Float), FigureDetail.Low);
		duck.Mesh.Bounds(out V3 dmn, out V3 dmx);
		Assert.True(dmx.Z > 0.05 && dmx.Z < 0.5);
		double bodyTop = duck.Mesh.Shells.First(s => s.Name == "Body").TriangleCount;
		Assert.True(dmx.Z > 0.03);
		FigureMesh m = duck.Mesh;
		double bodyMin = double.MaxValue, bodyMax = double.MinValue;
		ShellInfo body = m.Shells.First(s => s.Name == "Body");
		for (int t = body.FirstTriangle; t < body.FirstTriangle + body.TriangleCount; t++)
		{
			for (int k = 0; k < 3; k++)
			{
				double z = m.Vertex(m.Triangles[t * 3 + k]).Z;
				bodyMin = Math.Min(bodyMin, z);
				bodyMax = Math.Max(bodyMax, z);
			}
		}
		Assert.True(bodyMin < -0.005 && bodyMax > 0.01, "the waterline (z = 0) must cut the body: " + bodyMin + " .. " + bodyMax);
	}

	[Fact]
	public void CoatsCarryTheChosenColours()
	{
		FigureAnimalOptions o = Spec(AnimalSpecies.Cow);
		o.CoatColour = "#102030";
		o.SecondaryColour = "#A0B0C0";
		AnimalFigure f = AnimalBuilder.Build(o, FigureDetail.Low);
		Assert.Equal(0x102030, f.Mesh.Materials.First(m => m.Key == "Coat").Rgb);
		Assert.Equal(0xA0B0C0, f.Mesh.Materials.First(m => m.Key == "Coat2").Rgb);
		Assert.Contains(f.Mesh.TriangleMaterial, i => f.Mesh.Materials[i].Key == "Coat2"); // patches
	}

	[Fact]
	public void AnimalsAreDeterministicAndDetailChangesTheTriangleCount()
	{
		AnimalFigure a = AnimalBuilder.Build(Spec(AnimalSpecies.Horse, AnimalPose.Trot, 0.4), FigureDetail.Medium, 5);
		AnimalFigure b = AnimalBuilder.Build(Spec(AnimalSpecies.Horse, AnimalPose.Trot, 0.4), FigureDetail.Medium, 5);
		Assert.Equal(a.Mesh.GeometryHash(), b.Mesh.GeometryHash());
		int lo = AnimalBuilder.Build(Spec(AnimalSpecies.Dog), FigureDetail.Low).Mesh.TriangleCount;
		int hi = AnimalBuilder.Build(Spec(AnimalSpecies.Dog), FigureDetail.High).Mesh.TriangleCount;
		Assert.True(hi > 1.5 * lo);
		Assert.Equal(AnimalBuilder.Key(Spec(AnimalSpecies.Dog), FigureDetail.Low), AnimalBuilder.Key(Spec(AnimalSpecies.Dog), FigureDetail.Low));
		Assert.NotEqual(AnimalBuilder.Key(Spec(AnimalSpecies.Dog), FigureDetail.Low), AnimalBuilder.Key(Spec(AnimalSpecies.Cat), FigureDetail.Low));
	}
}
