using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureActivityTests
{
	public static IEnumerable<object[]> AllActivities() => Kit.AllActivities.Select(a => new object[] { a });

	[Fact]
	public void ThereAreThirtyOneActivitiesWithNamesInBothLanguages()
	{
		Assert.Equal(31, Kit.AllActivities.Length);
		foreach (FigureActivity a in Kit.AllActivities)
		{
			Assert.False(string.IsNullOrEmpty(Localization.Table("en")["fig.activity." + a]));
			Assert.False(string.IsNullOrEmpty(Localization.Table("fr")["fig.activity." + a]));
			Assert.Equal(Localization.Table("en")["fig.activity." + a], ActivityRules.Label(a, false));
			Assert.Equal(Localization.Table("fr")["fig.activity." + a], ActivityRules.Label(a, true));
		}
	}

	[Theory]
	[MemberData(nameof(AllActivities))]
	public void EveryActivityMeetsItsGoalsAndStaysInsideTheJointLimits(FigureActivity act)
	{
		foreach (double age in new[] { 4.0, 12.0, 35.0, 80.0 })
		{
			foreach (FigureSex sex in new[] { FigureSex.Female, FigureSex.Male })
			{
				foreach (double phase in new[] { 0.0, 0.2, 0.4, 0.6, 0.8 })
				{
					PersonFigure f = PersonBuilder.Build(Kit.Person(age, sex, act, phase), FigureDetail.Low);
					string where = act + " age " + age + " " + sex + " phase " + phase;
					Assert.True(f.IkResidual < 0.010, where + " residual " + f.IkResidual);
					Assert.True(f.Pose.LimitViolation(f.Body.Rig) < 1e-6, where + " limits");
					foreach (double v in f.Pose.A)
					{
						Assert.True(M(v), where);
					}
					Assert.True(f.Pose.Root.IsFinite, where);
				}
			}
		}
	}

	private static bool M(double v) => !(double.IsNaN(v) || double.IsInfinity(v));

	[Theory]
	[MemberData(nameof(AllActivities))]
	public void NoPartOfTheBodyGoesBelowTheGroundAndTheFigureTouchesIt(FigureActivity act)
	{
		foreach (double age in new[] { 6.0, 35.0, 75.0 })
		{
			PersonFigure f = PersonBuilder.Build(Kit.Person(age, FigureSex.Neutral, act, 0.3), FigureDetail.Low);
			f.Mesh.Bounds(out V3 min, out V3 max);
			bool flying = f.Airborne > 0.001;
			if (!flying)
			{
				Assert.InRange(min.Z, -0.006, 0.006);
			}
			else
			{
				Assert.True(min.Z > -0.006);
			}
			Assert.True(max.Z > 0.2 * f.Measures.Stature);
		}
	}

	[Theory]
	[MemberData(nameof(AllActivities))]
	public void StaticPosesAreBalancedOverTheirSupport(FigureActivity act)
	{
		if (!ActivityRules.IsStatic(act))
		{
			return;
		}
		foreach (double age in new[] { 6.0, 35.0, 75.0 })
		{
			PersonFigure f = PersonBuilder.Build(Kit.Person(age, FigureSex.Neutral, act, 0.3), FigureDetail.Low);
			Assert.NotEmpty(f.Activity.Supports);
			List<V3> support = new List<V3>();
			foreach (string s in f.Activity.Supports)
			{
				support.Add(f.World.Marker(s));
			}
			if (f.Activity.Props.Any(p => p.Kind == "Chair" || p.Kind == "Bench"))
			{
				// sitting: the chair's seat and the feet carry the weight; add the seat rectangle
				Prop seat = f.Activity.Props.First(p => p.Kind == "Chair" || p.Kind == "Bench");
				support.Add(new V3(seat.Position.X - seat.Size.X, seat.Position.Y - seat.Size.Y, seat.Position.Z));
				support.Add(new V3(seat.Position.X + seat.Size.X, seat.Position.Y + seat.Size.Y, seat.Position.Z));
			}
			if (act == FigureActivity.SitGround || act == FigureActivity.LieBack)
			{
				V3 lo = f.Mesh.Vertex(0);
				f.Mesh.Bounds(out V3 mn, out V3 mx);
				support.Add(new V3(mn.X, mn.Y, 0));
				support.Add(new V3(mx.X, mx.Y, 0));
				support.Add(new V3(mn.X, mx.Y, 0));
				support.Add(new V3(mx.X, mn.Y, 0));
			}
			V3 com = Kit.CentreOfMass(f);
			double d = Kit.DistanceToHull(support, com);
			Assert.True(d < 0.07 * f.Measures.Stature, act + " age " + age + ": centre of mass " + d.ToString("0.000") + " m outside its support");
		}
	}

	[Fact]
	public void StandingFeetAreFlatAndHipWidthApart()
	{
		PersonFigure f = PersonBuilder.Build(Kit.Person(35, FigureSex.Male), FigureDetail.Low);
		WorldPose w = f.World;
		foreach (string m in HumanRig.FootContacts)
		{
			Assert.InRange(w.Marker(m).Z, -0.002, 0.014);
		}
		Assert.InRange(w.Marker("FootBottomR").Z, -0.002, 0.002);
		Assert.InRange(w.Marker("BallBottomR").Z, -0.002, 0.002);
		double sep = Math.Abs(w.Marker("AnklePtR").X - w.Marker("AnklePtL").X);
		Assert.InRange(sep / f.Measures.Stature, 0.12, 0.22);
		Assert.InRange(Math.Abs(w.Marker("AnklePtR").X + w.Marker("AnklePtL").X), 0, 0.005);
	}

	[Fact]
	public void WalkingSwingsTheLegsInOppositionAndTheArmsAgainstThem()
	{
		HumanBody b = HumanRig.Build(Anthropometry.Measure(35, FigureSex.Male, 0, 50, 50));
		PersonFigure at0 = PersonBuilder.Build(Kit.Person(35, FigureSex.Male, FigureActivity.Walk, 0.0), FigureDetail.Low);
		PersonFigure at5 = PersonBuilder.Build(Kit.Person(35, FigureSex.Male, FigureActivity.Walk, 0.5), FigureDetail.Low);
		// at the start of the cycle the right heel strikes in front, half a cycle later the left foot does
		Assert.True(at0.World.Marker("AnklePtR").Y > at0.World.Marker("AnklePtL").Y + 0.15);
		Assert.True(at5.World.Marker("AnklePtL").Y > at5.World.Marker("AnklePtR").Y + 0.15);
		// the arm opposite the front leg is forward
		Assert.True(at0.World.Marker("WristPtL").Y > at0.World.Marker("WristPtR").Y + 0.05);
		Assert.True(at5.World.Marker("WristPtR").Y > at5.World.Marker("WristPtL").Y + 0.05);
		// the pose at 0.5 mirrors the pose at 0 (left and right exchanged)
		for (int j = 0; j < at0.Body.Rig.Count; j++)
		{
			string n = at0.Body.Rig.Joints[j].Name;
			if (n.EndsWith("R") && at0.Body.Rig.TryIndex(n.Substring(0, n.Length - 1) + "L", out int jl) && (n.StartsWith("Hip") || n.StartsWith("Knee")))
			{
				Assert.Equal(at0.Pose.Get(j, 0), at5.Pose.Get(jl, 0), 0);
			}
		}
	}

	[Fact]
	public void StridesGetLongerAndHigherWithSpeed()
	{
		Func<FigureActivity, double, double> span = (a, i) =>
		{
			PersonFigure f = PersonBuilder.Build(Kit.Person(35, FigureSex.Male, a, 0.0, i), FigureDetail.Low);
			return Math.Abs(f.World.Marker("AnklePtR").Y - f.World.Marker("AnklePtL").Y);
		};
		Assert.True(span(FigureActivity.Walk, 1.0) > span(FigureActivity.Walk, 0.0) + 0.05);
		Assert.True(span(FigureActivity.Run, 0.5) > span(FigureActivity.Walk, 0.5));
	}

	[Fact]
	public void RunningHasAFlightPhaseAndWalkingDoesNot()
	{
		bool flight = false;
		for (double ph = 0; ph < 1.0; ph += 0.05)
		{
			PersonFigure r = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.Run, ph), FigureDetail.Low);
			if (r.Airborne > 0.02)
			{
				flight = true;
			}
			PersonFigure w = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.Walk, ph), FigureDetail.Low);
			Assert.True(w.Airborne < 0.012, "walking feet leave the ground at " + ph);
		}
		Assert.True(flight);
	}

	[Fact]
	public void TheInstepMeetsTheBallAtTheMomentOfTheKickAndTheBallThenFliesAway()
	{
		foreach (double age in new[] { 8.0, 30.0 })
		{
			PersonFigure f = PersonBuilder.Build(Kit.Person(age, FigureSex.Male, FigureActivity.KickBall, 0.5), FigureDetail.Low);
			Prop ball = f.Props.Single(p => p.Kind == "Ball");
			double r = ball.Size.X;
			double d = V3.Distance(f.World.Marker("InstepR"), ball.Position);
			Assert.InRange(d, r * 0.8, r * 1.2);
			PersonFigure early = PersonBuilder.Build(Kit.Person(age, FigureSex.Male, FigureActivity.KickBall, 0.2), FigureDetail.Low);
			PersonFigure late = PersonBuilder.Build(Kit.Person(age, FigureSex.Male, FigureActivity.KickBall, 0.9), FigureDetail.Low);
			Assert.Equal(ball.Position.Y, early.Props.Single(p => p.Kind == "Ball").Position.Y, 6);
			Assert.True(late.Props.Single(p => p.Kind == "Ball").Position.Y > ball.Position.Y + 0.5);
			Assert.Equal(r, early.Props.Single(p => p.Kind == "Ball").Position.Z, 6);
			// the support foot is flat beside the ball
			Assert.InRange(f.World.Marker("FootBottomL").Z, -0.002, 0.002);
			Assert.InRange(f.World.Marker("BallBottomL").Z, -0.002, 0.002);
		}
	}

	[Fact]
	public void TheThrownBallIsInTheHandUntilReleaseThenTravelsForward()
	{
		PersonFigure held = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.ThrowBall, 0.3), FigureDetail.Low);
		Assert.True(V3.Distance(held.Props.Single(p => p.Kind == "Ball").Position, held.World.Marker("GripR")) < 0.06);
		PersonFigure flying = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.ThrowBall, 0.9), FigureDetail.Low);
		Assert.True(flying.Props.Single(p => p.Kind == "Ball").Position.Y > 1.0);
		// the throwing arm is raised high at release
		PersonFigure release = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.ThrowBall, 0.55), FigureDetail.Low);
		Assert.True(release.World.Marker("GripR").Z > release.World.Pos[release.Body.Shoulder[0]].Z);
	}

	[Fact]
	public void TheCaughtBallEndsBetweenTheHands()
	{
		PersonFigure f = PersonBuilder.Build(Kit.Person(25, FigureSex.Female, FigureActivity.CatchBall, 0.8), FigureDetail.Low);
		Prop ball = f.Props.Single(p => p.Kind == "Ball");
		V3 mid = (f.World.Marker("GripR") + f.World.Marker("GripL")) * 0.5;
		Assert.True(V3.Distance(ball.Position, mid) < 0.03);
		PersonFigure incoming = PersonBuilder.Build(Kit.Person(25, FigureSex.Female, FigureActivity.CatchBall, 0.1), FigureDetail.Low);
		Assert.True(incoming.Props.Single(p => p.Kind == "Ball").Position.Y > ball.Position.Y + 0.5);
	}

	[Fact]
	public void AJumpLeavesTheGroundAtTheApexAndLandsAgain()
	{
		PersonFigure apex = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.Jump, 0.5, 1.0), FigureDetail.Low);
		PersonFigure start = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.Jump, 0.0, 1.0), FigureDetail.Low);
		PersonFigure end = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.Jump, 1.0, 1.0), FigureDetail.Low);
		Assert.True(apex.Airborne > 0.10);
		Assert.Equal(0, start.Airborne, 2);
		Assert.Equal(0, end.Airborne, 2);
		PersonFigure lazy = PersonBuilder.Build(Kit.Person(25, FigureSex.Male, FigureActivity.Jump, 0.5, 0.0), FigureDetail.Low);
		Assert.True(lazy.Airborne < apex.Airborne);
	}

	[Fact]
	public void SittingRestsOnTheSeatWithTheFeetOnTheFloor()
	{
		foreach (FigureActivity a in new[] { FigureActivity.SitChair, FigureActivity.SitBench, FigureActivity.ReadSitting, FigureActivity.TypeLaptop })
		{
			foreach (double age in new[] { 5.0, 30.0, 80.0 })
			{
				PersonFigure f = PersonBuilder.Build(Kit.Person(age, FigureSex.Female, a), FigureDetail.Low);
				Prop seat = f.Props.First(p => p.Kind == "Chair" || p.Kind == "Bench");
				Assert.InRange(f.World.Marker("Seat").Z, seat.Position.Z - 0.01, seat.Position.Z + 0.015);
				Assert.InRange(seat.Position.Z / f.Measures.Stature, 0.22, 0.29);
				Assert.InRange(f.World.Marker("FootBottomR").Z, -0.003, 0.003);
				Assert.InRange(f.World.Marker("FootBottomL").Z, -0.003, 0.003);
				// thighs roughly horizontal
				double thighRise = Math.Abs(f.World.Pos[f.Body.Hip[0]].Z - f.World.Pos[f.Body.Knee[0]].Z);
				Assert.True(thighRise < 0.07 * f.Measures.Stature, a + " " + age);
				// the seat is in front of the back of the pelvis and under it
				Assert.InRange(f.World.Marker("Seat").Y, seat.Position.Y - seat.Size.Y, seat.Position.Y + seat.Size.Y);
			}
		}
	}

	[Fact]
	public void ReadingKeepsTheBookInBothHandsAndTheEyesOnIt()
	{
		foreach (FigureActivity a in new[] { FigureActivity.ReadStanding, FigureActivity.ReadSitting })
		{
			PersonFigure f = PersonBuilder.Build(Kit.Person(40, FigureSex.Male, a), FigureDetail.Low);
			Prop book = f.Props.Single(p => p.Kind == "Book");
			double hand = book.Size.Y * 1.25;
			Assert.True(V3.Distance(f.World.Marker("GripR"), book.Position) < hand + 0.02, a.ToString());
			Assert.True(V3.Distance(f.World.Marker("GripL"), book.Position) < hand + 0.02, a.ToString());
			V3 gaze = f.World.Rot[f.Body.Head].Rotate(V3.UnitY);
			V3 toBook = (book.Position - f.World.Marker("Eyes")).Normalized();
			Assert.True(V3.Dot(gaze, toBook) > 0.80, a + " looks away from the book");
			Assert.InRange(V3.Distance(f.World.Marker("Eyes"), book.Position), 0.15, 0.55);
		}
	}

	[Fact]
	public void PhoneCallsTouchTheEarAndTextingHoldsThePhoneWithBothHands()
	{
		PersonFigure call = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.PhoneCall), FigureDetail.Low);
		Assert.True(V3.Distance(call.World.Marker("GripR"), call.World.Marker("EarR")) < 0.045);
		Assert.Single(call.Props, p => p.Kind == "Phone");
		PersonFigure text = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.PhoneText), FigureDetail.Low);
		Prop phone = text.Props.Single(p => p.Kind == "Phone");
		Assert.True(V3.Distance(text.World.Marker("GripR"), phone.Position) < 0.08);
		Assert.True(V3.Distance(text.World.Marker("GripL"), phone.Position) < 0.08);
		Assert.True(phone.Position.Z < text.World.Marker("Eyes").Z - 0.15);
	}

	[Fact]
	public void WavingRaisesOneHandAboveTheHead()
	{
		PersonFigure f = PersonBuilder.Build(Kit.Person(30, FigureSex.Female, FigureActivity.Wave, 0.25, 0.8), FigureDetail.Low);
		Assert.True(f.World.Marker("WristPtR").Z > f.World.Marker("Eyes").Z - 0.05);
		Assert.True(f.World.Marker("WristPtL").Z < f.World.Pos[f.Body.Shoulder[1]].Z - 0.2);
	}

	[Fact]
	public void LyingDownIsHorizontalAndSittingOnTheGroundIsLow()
	{
		PersonFigure lie = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.LieBack), FigureDetail.Low);
		V3 axis = lie.World.Pos[lie.Body.Neck] - lie.World.Pos[lie.Body.Pelvis];
		Assert.True(Math.Abs(axis.Z) < 0.2 * axis.Length);
		lie.Mesh.Bounds(out V3 mn, out V3 mx);
		Assert.True(mx.Z < 0.45 * lie.Measures.Stature);
		Assert.InRange(mn.Z, -0.01, 0.01);
		PersonFigure sit = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.SitGround), FigureDetail.Low);
		sit.Mesh.Bounds(out V3 smn, out V3 smx);
		Assert.InRange(smn.Z, -0.01, 0.01);
		Assert.InRange(smx.Z, 0.45 * sit.Measures.Stature, 0.75 * sit.Measures.Stature);
	}

	[Fact]
	public void CrouchingKneelingAndTyingAShoeLowerTheBody()
	{
		double stand = PersonBuilder.Build(Kit.Person(30, FigureSex.Male), FigureDetail.Low).World.Marker("HeadTop").Z;
		foreach (FigureActivity a in new[] { FigureActivity.Crouch, FigureActivity.Kneel, FigureActivity.TieShoe })
		{
			PersonFigure f = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, a), FigureDetail.Low);
			Assert.True(f.World.Marker("HeadTop").Z < 0.85 * stand, a.ToString());
		}
		PersonFigure kneel = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.Kneel), FigureDetail.Low);
		Assert.InRange(kneel.World.Marker("KneeCapR").Z, 0.0, 0.07);
	}

	[Fact]
	public void YogaTreeStandsOnOneLegWithTheOtherFootHigh()
	{
		PersonFigure f = PersonBuilder.Build(Kit.Person(30, FigureSex.Female, FigureActivity.YogaTree), FigureDetail.Low);
		Assert.True(f.World.Marker("AnklePtR").Z > 0.12 * f.Measures.Stature);
		Assert.InRange(f.World.Marker("FootBottomL").Z, -0.002, 0.002);
		Assert.True(f.World.Marker("WristPtR").Z > f.World.Marker("HeadTop").Z - 0.12);
	}

	[Fact]
	public void PosturAndAgeBendTheBack()
	{
		Func<double, double, double> lean = (age, posture) =>
		{
			FigurePersonOptions s = Kit.Person(age, FigureSex.Male);
			s.Posture = posture;
			PersonFigure f = PersonBuilder.Build(s, FigureDetail.Low);
			return f.World.Pos[f.Body.Neck].Y - f.World.Pos[f.Body.Pelvis].Y;
		};
		Assert.True(lean(35, 1.0) > lean(35, 0.0) + 0.04);
		Assert.True(lean(85, 0.0) > lean(30, 0.0) + 0.03);
	}

	[Fact]
	public void IntensityAndPhaseChangeThePose()
	{
		PersonFigure a = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.Talk, 0.1), FigureDetail.Low);
		PersonFigure b = PersonBuilder.Build(Kit.Person(30, FigureSex.Male, FigureActivity.Talk, 0.6), FigureDetail.Low);
		Assert.True(V3.Distance(a.World.Marker("GripR"), b.World.Marker("GripR")) > 0.03);
	}

	[Fact]
	public void ActivitiesAreDeterministic()
	{
		foreach (FigureActivity act in Kit.AllActivities)
		{
			PersonFigure a = PersonBuilder.Build(Kit.Person(33, FigureSex.Female, act, 0.37), FigureDetail.Low);
			PersonFigure b = PersonBuilder.Build(Kit.Person(33, FigureSex.Female, act, 0.37), FigureDetail.Low);
			Assert.Equal(a.Mesh.GeometryHash(), b.Mesh.GeometryHash());
		}
	}

	[Fact]
	public void SolvingAPoseIsFastEnoughForCrowds()
	{
		System.Diagnostics.Stopwatch sw = System.Diagnostics.Stopwatch.StartNew();
		for (int i = 0; i < 20; i++)
		{
			PersonBuilder.Build(Kit.Person(20 + i, FigureSex.Male, FigureActivity.Walk, i / 20.0), FigureDetail.Low);
		}
		Assert.True(sw.ElapsedMilliseconds < 20000, sw.ElapsedMilliseconds + " ms");
	}
}
