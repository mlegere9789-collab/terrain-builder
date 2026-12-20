using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

public sealed class AnimalPoseResult
{
	public Pose Pose;

	public double Residual;

	/// <summary>Height of the lowest point above the ground for flight (the figure is lifted by this much).</summary>
	public double Airborne;

	public bool SettleOnMesh;

	/// <summary>Floating birds: the waterline is at z = 0 and this share of the body height lies below it.</summary>
	public double WaterShare;

	public AnimalPose Pose2;
}

internal static class AnimalPoser
{
	private sealed class C
	{
		public AnimalBody B;
		public Rig R;
		public Pose P;
		public AnimalDims D;
		public double Ph;
		public List<IkGoal> Goals = new List<IkGoal>();
		public HashSet<int> Free = new HashSet<int>();
		public AnimalPoseResult Res = new AnimalPoseResult();
		public int J(string n) => R.Index(n);
		public int Mi(string n) => R.MarkerIndex(n);

		public void Set(string joint, double p, double r = 0, double y = 0) => P.Set(J(joint), p, r, y);

		public void Pair(string baseName, double p, double r = 0, double y = 0)
		{
			P.Set(J(baseName + "R"), p, r, y);
			P.Set(J(baseName + "L"), p, r, y);
		}

		public void FreeLegs()
		{
			foreach (string n in new[] { "ShoulderF", "ElbowF", "CarpusF", "PawF", "HipH", "StifleH", "HockH", "PawH" })
			{
				Free.Add(J(n + "R"));
				Free.Add(J(n + "L"));
			}
		}
	}

	public static AnimalPoseResult Solve(AnimalBody b, AnimalPose pose, double phase)
	{
		C c = new C { B = b, R = b.Rig, D = b.D, Ph = M.Clamp(phase, 0, 1) };
		c.P = b.Rig.NewPose();
		c.P.Root = new V3(0, 0, b.D.Info.Family == AnimalFamily.Quadruped ? b.D.HipZ : b.D.Height * 0.55);
		c.Res.Pose = c.P;
		c.Res.Pose2 = pose;
		if (b.D.Info.Family == AnimalFamily.Quadruped)
		{
			Quadruped(c, pose);
		}
		else
		{
			Bird(c, pose);
		}
		c.P.ClampToLimits(c.R);
		Pose seed = c.P.Clone();
		IkResult r = IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), true, 200, 0.02, 5e-5, 80.0, 25.0);
		for (int again = 0; again < 3 && Worst(c) > 0.0012; again++)
		{
			IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), true, 200, 0.01, 5e-5, 80.0, 25.0);
		}
		if (Worst(c) > 0.002)
		{
			// stuck in a local minimum: start again from the recipe with a weaker pull and more iterations, keep the better
			Pose first = c.P.Clone();
			double firstWorst = Worst(c);
			c.P = seed.Clone();
			c.Res.Pose = c.P;
			IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), true, 500, 0.004, 5e-5, 120.0, 40.0);
			if (Worst(c) > firstWorst)
			{
				c.P = first;
			}
		}
		c.Res.Residual = Worst(c);
		c.Res.Pose = c.P;
		return c.Res;
	}

	private static double Worst(C c)
	{
		WorldPose w = c.R.Forward(c.P);
		double worst = 0;
		foreach (IkGoal g in c.Goals)
		{
			if (g is PositionGoal pg && !pg.Soft)
			{
				double[] rr = new double[3];
				g.Residual(w, rr, 0);
				worst = Math.Max(worst, Math.Sqrt(rr[0] * rr[0] + rr[1] * rr[1] + rr[2] * rr[2]) / Math.Max(g.Weight, 1e-9));
			}
			else if (g is FloorGoal)
			{
				double[] rr = new double[1];
				g.Residual(w, rr, 0);
				worst = Math.Max(worst, Math.Abs(rr[0]) / Math.Max(g.Weight, 1e-9));
			}
		}
		return worst;
	}

	private static double Lerp(double a, double b, double t) => a + (b - a) * t;

	private static void Paw(C c, string marker, double x, double y, double z, double w = 1.0, bool soft = false)
	{
		c.Goal(new PositionGoal(c.Mi(marker), new V3(x, y, z), w) { Soft = soft });
	}

	private static void Goal(this C c, IkGoal g) => c.Goals.Add(g);

	private static void Floor(C c, string marker)
	{
		c.Goal(new FloorGoal(c.Mi(marker), 0.0));
		if (marker.StartsWith("PawFront", StringComparison.Ordinal))
		{
			c.Goal(new FloorGoal(c.Mi("PawBack" + marker.Substring("PawFront".Length)), 0.0));
		}
	}

	// ------------------------------------------------------------------ quadruped
	private static void Quadruped(C c, AnimalPose pose)
	{
		AnimalDims d = c.D;
		SpeciesInfo info = d.Info;
		double BL = d.Length, W = d.Height;
		double hw = d.HalfWidth * 0.95;
		// body line: neck raised, head level
		double neckUp = info.Species == AnimalSpecies.Horse ? 38 : (info.Species == AnimalSpecies.Deer ? 44 : (info.Species == AnimalSpecies.Cow ? 10 : (info.Species == AnimalSpecies.Sheep ? 24 : (info.Species == AnimalSpecies.Rabbit ? 20 : 26))));
		bool hunched = info.Species == AnimalSpecies.Rabbit;
		c.Set("Neck1", neckUp, 0, 0);
		c.Set("Neck2", 6, 0, 0);
		c.Set("Head", -neckUp * 1.05 - 6 - (info.Species == AnimalSpecies.Horse ? 8 : 0), 0, 0);
		double[] tail = TailSeed(info.Species);
		c.Set("Tail1", tail[0]);
		c.Set("Tail2", tail[1]);
		c.Set("Tail3", tail[2]);
		StandSeeds(c, hunched);
		double yF = BL, yH = -0.03 * BL;
		c.FreeLegs();
		if (pose != AnimalPose.Run && pose != AnimalPose.Trot)
		{
			c.Goals.Add(new PositionGoal(c.Mi("PelvisPt"), new V3(0, 0, 0), 0.3, true, true, false) { Soft = true });
		}
		if (pose == AnimalPose.Stand || pose == AnimalPose.Walk || pose == AnimalPose.Trot || pose == AnimalPose.Run)
		{
			// joints and body must not dip into the ground either (a flexed leg has its elbow or knee low)
			double m = d.Height;
			foreach (string x in new[] { "R", "L" })
			{
				c.Goal(new FloorGoal(c.Mi("ElbowPt" + x), 0.030 * m));
				c.Goal(new FloorGoal(c.Mi("KneePt" + x), 0.030 * m));
				c.Goal(new FloorGoal(c.Mi("CarpusPt" + x), 0.020 * m));
				c.Goal(new FloorGoal(c.Mi("HockPt" + x), 0.020 * m));
			}
			c.Goal(new FloorGoal(c.Mi("Belly"), 0.004));
			c.Goal(new FloorGoal(c.Mi("Chest"), 0.004));
		}
		switch (pose)
		{
		case AnimalPose.Stand:
			PawsFlat(c, hw, yF, yH);
			break;
		case AnimalPose.Walk:
			Cycle(c, hw, yF, yH, 0, 0.17 * W, 0.10 * W, 0.70, new[] { 0.0, 0.5, 0.25, 0.75 });
			break;
		case AnimalPose.Trot:
			Cycle(c, hw, yF, yH, 1, 0.20 * W, 0.15 * W, 0.52, new[] { 0.0, 0.0, 0.5, 0.5 });
			break;
		case AnimalPose.Run:
			Cycle(c, hw, yF, yH, 2, 0.17 * W, 0.15 * W, 0.34, new[] { 0.0, 0.08, 0.50, 0.58 });
			break;
		case AnimalPose.Sit:
			SitQuad(c, hw, yF, yH);
			break;
		case AnimalPose.Lie:
		case AnimalPose.Sleep:
			LieQuad(c, hw, yF, yH, pose == AnimalPose.Sleep);
			break;
		case AnimalPose.Graze:
		case AnimalPose.Sniff:
			PawsFlat(c, hw, yF + (pose == AnimalPose.Graze ? 0.0 : 0.0), yH);
			double reach = d.Neck + d.Head * 0.9;
			c.Set("Neck1", -30);
			c.Set("Neck2", -25);
			c.Set("Head", -20);
			c.Free.Add(c.J("Neck1"));
			c.Free.Add(c.J("Neck2"));
			c.Free.Add(c.J("Head"));
			Paw(c, "Nose", 0, yF + 0.04 * BL + reach * 0.50, Math.Max(0.03 * d.S + 0.012, 0.97 * (W - 0.90 * (d.Neck + d.Head))), 1.0);
			c.Free.Add(c.J("Spine1"));
			c.Free.Add(c.J("Spine2"));
			if (pose == AnimalPose.Sniff)
			{
				c.Set("PawFR", 6, 0, 0);
			}
			break;
		default:
			PawsFlat(c, hw, yF, yH);
			break;
		}
	}

	private static double[] TailSeed(AnimalSpecies s)
	{
		switch (s)
		{
		case AnimalSpecies.Dog: return new[] { -50.0, -20.0, -10.0 };
		case AnimalSpecies.Cat: return new[] { -20.0, -5.0, 25.0 };
		case AnimalSpecies.Horse: return new[] { 35.0, 20.0, 10.0 };
		case AnimalSpecies.Cow: return new[] { 40.0, 15.0, 5.0 };
		case AnimalSpecies.Sheep: return new[] { 15.0, 10.0, 5.0 };
		case AnimalSpecies.Deer: return new[] { -15.0, 0.0, 0.0 };
		default: return new[] { -25.0, 0.0, 0.0 };
		}
	}

	private static void StandSeeds(C c, bool hunched)
	{
		double f = hunched ? 1.5 : 1.0;
		c.Pair("ShoulderF", -12 * f);
		c.Pair("ElbowF", 12 * f);
		c.Pair("CarpusF", 0);
		c.Pair("PawF", 0);
		c.Pair("HipH", 28 * f);
		c.Pair("StifleH", -58 * f);
		c.Pair("HockH", 30 * f);
		c.Pair("PawH", 0);
		if (hunched)
		{
			c.Set("Spine1", -8);
			c.Set("Spine2", -10);
		}
	}

	private static void PawsFlat(C c, double hw, double yF, double yH)
	{
		Paw(c, "PawBottomFR", hw, yF, 0);
		Paw(c, "PawBottomFL", -hw, yF, 0);
		Paw(c, "PawBottomHR", hw, yH, 0);
		Paw(c, "PawBottomHL", -hw, yH, 0);
		Floor(c, "PawFrontFR");
		Floor(c, "PawFrontFL");
		Floor(c, "PawFrontHR");
		Floor(c, "PawFrontHL");
	}

	/// <summary>Four-legged gait: each leg has a phase offset; legs on the ground move back, legs in the air swing forward with a lift.</summary>
	private static void Cycle(C c, double hw, double yF, double yH, int kind, double a, double lift, double duty, double[] offsets)
	{
		string[] markers = { "PawBottomHR", "PawBottomHL", "PawBottomFR", "PawBottomFL" };
		// offsets order: HR, HL, FR, FL
		for (int i = 0; i < 4; i++)
		{
			bool front = i >= 2;
			double side = (i % 2 == 0) ? 1 : -1;
			double p = (c.Ph + offsets[i]) % 1.0;
			double y0 = front ? yF : yH;
			double x = side * hw;
			string tag = markers[i].Substring("PawBottom".Length);
			if (p < duty)
			{
				double u = p / duty;
				if (u > 0.8)
				{
					// toe-off: the foot is already leaving the ground, so it is a guide rather than a contact
					Paw(c, markers[i], x, y0 + a * (1 - 1.6 * u), lift * 0.35 * (u - 0.8) / 0.2, 1.0, true);
				}
				else
				{
					Paw(c, markers[i], x, y0 + a * (1 - 1.6 * u), 0);
				}
				Floor(c, "PawFront" + tag);
			}
			else
			{
				double v = (p - duty) / (1 - duty);
				double sv = M.Smooth(v);
				double z = lift * Math.Sin(Math.PI * v) + 0.01 * c.D.Height;
				Paw(c, markers[i], x, y0 + Lerp(-0.6 * a, a, sv), z, 1.0, true);
				Floor(c, "PawFront" + tag);
			}
			double sw = Math.Sin(Math.PI * 2 * p);
			string jn = front ? "ElbowF" : "StifleH";
			double flex = p < duty ? 0.0 : Math.Sin(Math.PI * (p - duty) / (1 - duty));
			c.Set(jn + (side > 0 ? "R" : "L"), (front ? 12.0 - 60.0 * flex : -58.0 - 40.0 * flex));
		}
		bool anyStance = false;
		for (int i = 0; i < 4; i++)
		{
			if ((c.Ph + offsets[i]) % 1.0 < duty)
			{
				anyStance = true;
			}
		}
		if (!anyStance)
		{
			// all four feet are in the air: the body rises
			c.Goals.Add(new PositionGoal(c.Mi("PelvisPt"), new V3(0, 0, c.D.HipZ + 0.16 * c.D.Height), 0.9, false, false, true) { Soft = true });
		}
		if (kind == 2)
		{
			double s = Math.Sin(2 * Math.PI * c.Ph);
			c.Set("Spine1", -10 * s);
			c.Set("Spine2", -12 * s);
			c.Set("Neck1", 40 + 8 * s);
		}
		else if (kind == 1)
		{
			c.Set("Spine1", 0, 3 * Math.Sin(2 * Math.PI * c.Ph));
		}
	}

	private static void SitQuad(C c, double hw, double yF, double yH)
	{
		AnimalDims d = c.D;
		double BL = d.Length, W = d.Height;
		c.Set("Pelvis", 38, 0, 0);
		c.Pair("HipH", 55, 14);
		c.Pair("StifleH", -135);
		c.Pair("HockH", 110);
		c.Set("Neck1", 12);
		c.Set("Neck2", 0);
		c.Set("Head", -45);
		c.Set("Spine1", -8);
		c.Set("Spine2", -12);
		c.P.Root = new V3(0, -0.1 * BL, 0.28 * W);
		double yFront = 0.78 * BL;
		Paw(c, "PawBottomFR", hw, yFront, 0);
		Paw(c, "PawBottomFL", -hw, yFront, 0);
		Floor(c, "PawFrontFR");
		Floor(c, "PawFrontFL");
		Paw(c, "PawBottomHR", hw * 1.7, 0.10 * BL, 0);
		Paw(c, "PawBottomHL", -hw * 1.7, 0.10 * BL, 0);
		Floor(c, "PawFrontHR");
		Floor(c, "PawFrontHL");
		c.Goals.Add(new PositionGoal(c.Mi("Rump"), new V3(0, -0.16 * BL, 0.04 * W), 0.5, false, false, true) { Soft = true });
		c.Res.SettleOnMesh = true;
	}

	private static void LieQuad(C c, double hw, double yF, double yH, bool sleep)
	{
		AnimalDims d = c.D;
		double BL = d.Length, W = d.Height;
		bool hoofed = d.Info.Hooves;
		c.Pair("HipH", 80, 20);
		c.Pair("StifleH", -150);
		c.Pair("HockH", 140);
		if (hoofed)
		{
			c.Pair("ShoulderF", 25);
			c.Pair("ElbowF", -135);
			c.Pair("CarpusF", -130);
		}
		else
		{
			c.Pair("ShoulderF", 78);
			c.Pair("ElbowF", -4);
			c.Pair("CarpusF", 0);
		}
		c.Set("Neck1", sleep ? 10 : 28);
		c.Set("Neck2", sleep ? -5 : 4);
		c.Set("Head", sleep ? -35 : -30);
		c.P.Root = new V3(0, 0, 0.30 * W);
		if (sleep && !hoofed)
		{
			c.Set("Spine1", 0, 0, 14);
			c.Set("Spine2", 0, 0, 22);
			c.Set("Neck1", 5, 0, 35);
			c.Set("Neck2", 0, 0, 30);
			c.Set("Head", -25, 0, 20);
		}
		c.FreeLegs();
		c.Goals.Add(new PositionGoal(c.Mi("Belly"), new V3(0, 0, 0.0), 0.6, false, false, true) { Soft = true });
		c.Goals.Clear();
		c.Goals.Add(new PositionGoal(c.Mi("PelvisPt"), new V3(0, 0, 0.30 * W), 0.2, true, true, true) { Soft = true });
		c.Res.SettleOnMesh = true;
		c.Free.Clear();
	}

	// ------------------------------------------------------------------ birds
	private static void Bird(C c, AnimalPose pose)
	{
		AnimalDims d = c.D;
		SpeciesInfo info = d.Info;
		double H = d.Height;
		double L = info.Length * d.S;
		bool upright = info.Species == AnimalSpecies.Pigeon || info.Species == AnimalSpecies.Crow || info.Species == AnimalSpecies.Gull;
		double tilt = upright ? 28 : (info.Species == AnimalSpecies.Duck ? 22 : 38);
		c.Set("Body", tilt);
		c.Set("Chest", -5);
		c.Set("Neck1", upright ? 25 : 30, 0, 0);
		c.Set("Neck2", -15);
		c.Set("Head", -tilt - 2);
		c.Set("Tail", -tilt + 10);
		FoldWings(c);
		double foot = d.Info.Width * d.S * 0.35;
		foreach (string n in new[] { "HipB", "KneeB", "AnkleB", "ToeB" })
		{
			c.Free.Add(c.J(n + "R"));
			c.Free.Add(c.J(n + "L"));
		}
		c.Pair("HipB", 40);
		c.Pair("KneeB", -75);
		c.Pair("AnkleB", 45);
		c.Pair("ToeB", -10);
		c.Goals.Add(new PositionGoal(c.Mi("BodyPt"), new V3(0, 0, 0), 0.3, true, true, false) { Soft = true });
		switch (pose)
		{
		case AnimalPose.Stand:
		case AnimalPose.Sit:
			if (pose == AnimalPose.Sit)
			{
				BirdRest(c, false);
				break;
			}
			FeetFlat(c, foot, 0.0);
			break;
		case AnimalPose.Walk:
		case AnimalPose.Run:
		case AnimalPose.Trot:
			BirdWalk(c, foot, 0.30 * H);
			break;
		case AnimalPose.Peck:
			FeetFlat(c, foot, 0.0);
			c.Set("Body", 8);
			c.Set("Neck1", -50);
			c.Set("Neck2", -35);
			c.Set("Head", -30);
			c.Free.Add(c.J("Neck1"));
			c.Free.Add(c.J("Neck2"));
			c.Free.Add(c.J("Head"));
			c.Goals.Add(new PositionGoal(c.Mi("Beak"), new V3(0, 0.45 * L, 0.006 + 0.01 * H), 1.0));
			break;
		case AnimalPose.Fly:
			BirdFly(c);
			break;
		case AnimalPose.Float:
			c.Set("Body", 6);
			c.Set("Neck1", 40);
			c.Set("Neck2", -10);
			c.Set("Head", -36);
			c.Set("Tail", -8);
			c.Pair("HipB", -20);
			c.Pair("KneeB", -40);
			c.Pair("AnkleB", 30);
			c.Free.Clear();
			c.Goals.Clear();
			c.P.Root = new V3(0, 0, 0.35 * info.Depth * d.S);
			c.Res.WaterShare = 0.38;
			break;
		case AnimalPose.Sleep:
			BirdRest(c, true);
			break;
		default:
			FeetFlat(c, foot, 0.0);
			break;
		}
	}

	private static void FoldWings(C c)
	{
		foreach (string x in new[] { "R", "L" })
		{
			c.Set("WShoulder" + x, 0, -4, 100);
			c.Set("WElbow" + x, 0, 0, -150);
			c.Set("WWrist" + x, 0, 0, 140);
		}
	}

	private static void FeetFlat(C c, double foot, double y0)
	{
		Paw(c, "FootBottomR", foot, y0, 0);
		Paw(c, "FootBottomL", -foot, y0, 0);
		Floor(c, "ToeFrontR");
		Floor(c, "ToeFrontL");
	}

	private static void BirdWalk(C c, double foot, double a)
	{
		for (int s = 0; s < 2; s++)
		{
			double p = (c.Ph + (s == 0 ? 0 : 0.5)) % 1.0;
			double sg = s == 0 ? 1 : -1;
			string x = s == 0 ? "R" : "L";
			if (p < 0.6)
			{
				double u = p / 0.6;
				Paw(c, "FootBottom" + x, sg * foot, a * 0.5 * (1 - 2 * u), 0);
			}
			else
			{
				double v = (p - 0.6) / 0.4;
				Paw(c, "FootBottom" + x, sg * foot, a * 0.5 * (-1 + 2 * M.Smooth(v)), 0.35 * c.D.Height * 0.2 * Math.Sin(Math.PI * v) + 0.004);
			}
			Floor(c, "ToeFront" + x);
		}
		double sw = Math.Sin(2 * Math.PI * c.Ph);
		c.Set("Head", -30 + 6 * sw);
		c.Set("Neck1", 25 - 8 * sw);
	}

	private static void BirdFly(C c)
	{
		double ph = c.Ph;
		double ang = 32 * Math.Cos(2 * Math.PI * ph) + 10;
		c.Set("Body", 8);
		c.Set("Neck1", 5);
		c.Set("Neck2", 0);
		c.Set("Head", -8);
		c.Set("Tail", 6);
		foreach (string x in new[] { "R", "L" })
		{
			c.Set("WShoulder" + x, 0, ang, -10);
			c.Set("WElbow" + x, 0, ang * 0.55, 0);
			c.Set("WWrist" + x, 0, ang * 0.5, 0);
		}
		c.Pair("HipB", -75);
		c.Pair("KneeB", -30);
		c.Pair("AnkleB", 70);
		c.Pair("ToeB", 10);
		c.Free.Clear();
		c.Goals.Clear();
		c.P.Root = new V3(0, 0, 0);
		c.Res.SettleOnMesh = true;
		c.Res.Airborne = Math.Max(0.6, 3.0 * c.D.Height);
	}

	private static void BirdRest(C c, bool sleep)
	{
		c.Set("Body", 4);
		c.Set("Neck1", sleep ? 5 : 35);
		c.Set("Neck2", sleep ? -5 : -20);
		c.Set("Head", sleep ? -20 : -25);
		if (sleep)
		{
			c.Set("Neck1", 0, 0, 70);
			c.Set("Neck2", 0, 0, 80);
			c.Set("Head", -10, 0, 80);
		}
		c.Pair("HipB", 85);
		c.Pair("KneeB", -150);
		c.Pair("AnkleB", 150);
		c.Pair("ToeB", 0);
		c.Free.Clear();
		c.Goals.Clear();
		c.P.Root = new V3(0, 0, 0.5 * c.D.Info.Depth * c.D.S);
		c.Res.SettleOnMesh = true;
	}
}
