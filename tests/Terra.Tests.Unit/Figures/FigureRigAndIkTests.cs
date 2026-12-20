using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Xunit;

namespace Terra.Tests.Figures;

public class FigureRigAndIkTests
{
	private static HumanBody BodyOf(double age, FigureSex sex) => HumanRig.Build(Anthropometry.Measure(age, sex, 0, 50, 50));

	[Fact]
	public void RestPoseStandsOnTheGroundAndIsAsTallAsTheMeasure()
	{
		foreach (double age in Kit.Ages)
		{
			foreach (FigureSex sex in new[] { FigureSex.Female, FigureSex.Male })
			{
				HumanBody b = BodyOf(age, sex);
				Pose p = b.Rig.NewPose();
				p.Root = new V3(0, 0, b.D.HipZ);
				WorldPose w = b.Rig.Forward(p);
				double lowest = HumanRig.FootContacts.Min(m => w.Marker(m).Z);
				Assert.InRange(lowest, -0.002, 0.012 * b.D.H);
				Assert.Equal(0, w.Marker("FootBottomR").Z, 6);
				Assert.Equal(0, w.Marker("BallBottomL").Z, 6);
				double top = w.Marker("HeadTop").Z;
				Assert.InRange(top / b.D.H, 0.995, 1.005);
			}
		}
	}

	[Fact]
	public void BoneLengthsNeverChangeWhateverThePose()
	{
		Rng rng = new Rng(3);
		HumanBody b = BodyOf(30, FigureSex.Female);
		Pose rest = b.Rig.NewPose();
		rest.Root = new V3(0, 0, b.D.HipZ);
		WorldPose w0 = b.Rig.Forward(rest);
		for (int trial = 0; trial < 50; trial++)
		{
			Pose p = b.Rig.NewPose();
			p.Root = new V3(rng.Range(-1, 1), rng.Range(-1, 1), rng.Range(0, 1));
			for (int i = 0; i < p.A.Length; i++)
			{
				p.A[i] = rng.Range(-120, 120);
			}
			WorldPose w = b.Rig.Forward(p);
			for (int j = 1; j < b.Rig.Count; j++)
			{
				int par = b.Rig.Joints[j].Parent;
				Assert.Equal(b.Rig.Joints[j].Offset.Length, V3.Distance(w.Pos[j], w.Pos[par]), 9);
			}
		}
	}

	[Fact]
	public void LeftAndRightJointsMirrorEachOther()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		Pose p = b.Rig.NewPose();
		p.Root = new V3(0, 0, b.D.HipZ);
		foreach (string j in new[] { "Shoulder", "Elbow", "Hip", "Knee", "Ankle", "Wrist" })
		{
			p.Set(b.Rig.Index(j + "R"), 33, 41, 17);
			p.Set(b.Rig.Index(j + "L"), 33, 41, 17);
		}
		WorldPose w = b.Rig.Forward(p);
		foreach (string m in new[] { "Grip", "Fingertip", "ToeTip", "FootBottom", "AnklePt", "WristPt" })
		{
			V3 r = w.Marker(m + "R"), l = w.Marker(m + "L");
			Assert.Equal(-r.X, l.X, 9);
			Assert.Equal(r.Y, l.Y, 9);
			Assert.Equal(r.Z, l.Z, 9);
		}
	}

	[Fact]
	public void LimitsAreSaneAndEveryMovableJointHasARange()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		foreach (Joint j in b.Rig.Joints)
		{
			for (int a = 0; a < 3; a++)
			{
				Assert.True(j.Min[a] <= j.Max[a], j.Name);
				Assert.InRange(j.Min[a], -180, 0);
				Assert.InRange(j.Max[a], 0, 180);
			}
		}
		Joint knee = b.Rig.Joints[b.Hip[0] + 1];
		Assert.Equal("KneeR", knee.Name);
		Assert.True(knee.Max[0] <= 5, "the knee must not bend backwards");
		Assert.Equal(-150, knee.Min[0]);
		Joint elbow = b.Rig.Joints[b.Elbow[0]];
		Assert.True(elbow.Min[0] >= -10 && elbow.Max[0] >= 140);
	}

	[Fact]
	public void ClampBringsAnyPoseInsideTheLimits()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		Rng rng = new Rng(9);
		Pose p = b.Rig.NewPose();
		for (int i = 0; i < p.A.Length; i++)
		{
			p.A[i] = rng.Range(-400, 400);
		}
		Assert.True(p.LimitViolation(b.Rig) > 100);
		int n = p.ClampToLimits(b.Rig);
		Assert.True(n > 20);
		Assert.Equal(0, p.LimitViolation(b.Rig), 12);
	}

	[Fact]
	public void SolverReachesATargetWithinTheJointLimits()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		Pose p = b.Rig.NewPose();
		p.Root = new V3(0, 0, b.D.HipZ);
		V3 target = new V3(0.25, 0.35, 1.20);
		int grip = b.Rig.MarkerIndex("GripR");
		List<IkGoal> goals = new List<IkGoal> { new PositionGoal(grip, target) };
		List<int> free = new List<int> { b.Clav[0], b.Shoulder[0], b.Elbow[0], b.Wrist[0] };
		IkResult r = IkSolver.Solve(b.Rig, p, goals, free, false, 200);
		WorldPose w = b.Rig.Forward(p);
		Assert.True(V3.Distance(w.Marker(grip), target) < 0.002, "residual " + r.Residual);
		Assert.Equal(0, p.LimitViolation(b.Rig), 9);
	}

	[Fact]
	public void SolverNeverBreaksTheLimitsEvenForAnUnreachableTarget()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		Pose p = b.Rig.NewPose();
		p.Root = new V3(0, 0, b.D.HipZ);
		List<IkGoal> goals = new List<IkGoal> { new PositionGoal(b.Rig.MarkerIndex("GripR"), new V3(2.0, 2.0, 2.0)) };
		IkSolver.Solve(b.Rig, p, goals, new List<int> { b.Shoulder[0], b.Elbow[0], b.Wrist[0], b.Clav[0] }, false, 100);
		Assert.Equal(0, p.LimitViolation(b.Rig), 9);
		WorldPose w = b.Rig.Forward(p);
		double reach = b.D.UpperArm + b.D.Forearm + 0.0;
		Assert.True(V3.Distance(w.Pos[b.Shoulder[0]], w.Marker("WristPtR")) <= reach + 1e-6);
	}

	[Fact]
	public void FloorGoalKeepsAFootAboveTheGround()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		Pose p = b.Rig.NewPose();
		p.Root = new V3(0, 0, b.D.HipZ * 0.5);
		int ball = b.Rig.MarkerIndex("BallBottomR");
		List<IkGoal> goals = new List<IkGoal> { new FloorGoal(ball, 0.0, 5.0), new PositionGoal(b.Rig.MarkerIndex("HeadTop"), new V3(0, 0, b.D.H * 0.5), 0.5) { Soft = true } };
		IkSolver.Solve(b.Rig, p, goals, new List<int> { b.Hip[0], b.Knee[0], b.Ankle[0] }, true, 100);
		Assert.True(b.Rig.Forward(p).Marker(ball).Z > -0.002);
	}

	[Fact]
	public void AimGoalTurnsTheHeadToTheTarget()
	{
		HumanBody b = BodyOf(30, FigureSex.Male);
		Pose p = b.Rig.NewPose();
		p.Root = new V3(0, 0, b.D.HipZ);
		V3 target = new V3(0.5, 1.0, b.D.H * 0.9);
		IkSolver.Solve(b.Rig, p, new List<IkGoal> { new AimGoal(b.Head, V3.UnitY, target, 1.0) }, new List<int> { b.Neck, b.Head }, false, 100);
		WorldPose w = b.Rig.Forward(p);
		V3 dir = w.Rot[b.Head].Rotate(V3.UnitY);
		V3 want = (target - w.Pos[b.Head]).Normalized();
		Assert.True(V3.Dot(dir, want) > 0.97);
	}

	[Fact]
	public void CholeskySolvesASymmetricSystem()
	{
		double[,] a = { { 4, 1, 0 }, { 1, 3, 1 }, { 0, 1, 2 } };
		double[] b = { 1, 2, 3 };
		MethodInfoCall.Check(a, b);
	}

	[Fact]
	public void ChildProportionsDifferFromAdultProportions()
	{
		HumanBody child = BodyOf(3, FigureSex.Neutral), adult = BodyOf(30, FigureSex.Neutral);
		Assert.True(child.D.HeadHeight / child.D.H > 1.3 * adult.D.HeadHeight / adult.D.H);
		Assert.True(child.D.LegLength / child.D.H < adult.D.LegLength / adult.D.H);
		Assert.True(child.D.HipZ / child.D.H < adult.D.HipZ / adult.D.H);
		Assert.InRange(adult.D.UpperArm / adult.D.H, 0.18, 0.195);
		Assert.InRange(adult.D.Thigh / adult.D.H, 0.23, 0.26);
		Assert.InRange(adult.D.FootLen / adult.D.H, 0.148, 0.160);
	}
}

internal static class MethodInfoCall
{
	public static void Check(double[,] a, double[] b)
	{
		System.Reflection.MethodInfo m = typeof(IkSolver).GetMethod("SolveSpd", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
		double[] x = (double[])m.Invoke(null, new object[] { a, b, 3 });
		for (int i = 0; i < 3; i++)
		{
			double s = 0;
			for (int j = 0; j < 3; j++)
			{
				s += a[i, j] * x[j];
			}
			Xunit.Assert.Equal(b[i], s, 10);
		}
		Xunit.Assert.Null((double[])m.Invoke(null, new object[] { new double[,] { { 1, 2, 0 }, { 2, 1, 0 }, { 0, 0, 1 } }, b, 3 }));
	}
}
