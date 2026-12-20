using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

internal enum FootMode
{
	Flat,
	Heel,
	Ball,
	Toe,
	Air
}

/// <summary>Everything an activity recipe works with: the body, the pose being built, the goals for the solver and the props.</summary>
internal sealed class Ctx
{
	public HumanBody B;
	public HumanDims D;
	public Rig R;
	public Pose P;
	public FigurePersonOptions S;
	public double Ph;
	public double I;
	public List<IkGoal> Goals = new List<IkGoal>();
	public HashSet<int> Free = new HashSet<int>();
	public bool RootFree = true;
	public double PelvisDev = 20.0;
	public Action<Ctx, WorldPose> Stage2;
	public Pose Pose0;
	public ActivityResult Res = new ActivityResult();
	public List<Action<WorldPose, ActivityResult>> After = new List<Action<WorldPose, ActivityResult>>();
	public double H => D.H;
	public double Scale => M.Clamp(D.H / 1.75, 0.45, 1.2);

	public int J(string name) => R.Index(name);

	public void Set(string joint, double pitch, double roll = 0, double yaw = 0) => P.Set(J(joint), pitch, roll, yaw);

	public void Both(string joint, double pitch, double roll = 0, double yaw = 0)
	{
		P.Set(J(joint + "R"), pitch, roll, yaw);
		P.Set(J(joint + "L"), pitch, roll, yaw);
	}

	public void Side(int s, string joint, double pitch, double roll = 0, double yaw = 0) => P.Set(J(joint + (s == 0 ? "R" : "L")), pitch, roll, yaw);

	public V3 Mk(string name) => R.Forward(P).Marker(name);

	public WorldPose W() => R.Forward(P);

	public void FreeLegs()
	{
		foreach (string n in new[] { "HipR", "KneeR", "AnkleR", "ToesR", "HipL", "KneeL", "AnkleL", "ToesL" })
		{
			Free.Add(J(n));
		}
	}

	public void FreeArm(int s, bool withChest = false)
	{
		string x = s == 0 ? "R" : "L";
		foreach (string n in new[] { "Clav", "Shoulder", "Elbow", "Wrist" })
		{
			Free.Add(J(n + x));
		}
		if (withChest)
		{
			Free.Add(J("Chest"));
			Free.Add(J("Spine"));
		}
	}

	public void Goal(IkGoal g) => Goals.Add(g);

	public int Mi(string marker) => R.MarkerIndex(marker);

	/// <summary>Place a foot: ankle over (ax, ay) with the foot turned by yawDeg (counter-clockwise positive) and the chosen part on the ground.</summary>
	public void Foot(int s, double ax, double ay, double yawDeg, FootMode mode, double airZ = 0)
	{
		string x = s == 0 ? "R" : "L";
		Q yaw = Q.RotZ(yawDeg * M.Deg);
		V3 a = new V3(ax, ay, 0);
		V3 heel = a + yaw.Rotate(new V3(0, -0.20 * D.FootLen, 0));
		V3 ball = a + yaw.Rotate(new V3(0, D.FootBallFromAnkle, 0));
		V3 tip = ball + yaw.Rotate(new V3(0, 0.28 * D.FootLen, 0));
		switch (mode)
		{
		case FootMode.Flat:
			Goal(new PositionGoal(Mi("FootBottom" + x), new V3(heel.X, heel.Y, 0)));
			Goal(new PositionGoal(Mi("BallBottom" + x), new V3(ball.X, ball.Y, 0)));
			Goal(new FloorGoal(Mi("ToeTip" + x), 0.0));
			break;
		case FootMode.Heel:
			Goal(new PositionGoal(Mi("FootBottom" + x), new V3(heel.X, heel.Y, 0)));
			Goal(new FloorGoal(Mi("BallBottom" + x), 0.0));
			Goal(new FloorGoal(Mi("ToeTip" + x), 0.0));
			break;
		case FootMode.Ball:
			Goal(new PositionGoal(Mi("BallBottom" + x), new V3(ball.X, ball.Y, 0)));
			Goal(new FloorGoal(Mi("FootBottom" + x), 0.0));
			Goal(new FloorGoal(Mi("ToeTip" + x), 0.0));
			break;
		case FootMode.Toe:
			Goal(new PositionGoal(Mi("ToeTip" + x), new V3(tip.X, tip.Y, 0.0)));
			Goal(new FloorGoal(Mi("FootBottom" + x), 0.0));
			Goal(new FloorGoal(Mi("BallBottom" + x), 0.0));
			break;
		case FootMode.Air:
			Goal(new PositionGoal(Mi("AnklePt" + x), new V3(ax, ay, airZ)));
			Goal(new FloorGoal(Mi("FootBottom" + x), 0.0));
			Goal(new FloorGoal(Mi("BallBottom" + x), 0.0));
			Goal(new FloorGoal(Mi("ToeTip" + x), 0.0));
			break;
		}
	}

	public void Hand(int s, V3 target, double weight = 1.0)
	{
		string x = s == 0 ? "R" : "L";
		Goal(new PositionGoal(Mi("Grip" + x), target, weight));
		FreeArm(s);
	}

	public V3 AnkleRest(int s) => new V3((s == 0 ? 1 : -1) * (D.HipHalf + 0.028 * H), 0, 0);
}

internal static partial class ActivitySolver
{
	private static double Lerp(double a, double b, double t) => a + (b - a) * t;

	/// <summary>Smooth interpolation through keys given as (phase, value) pairs, wrapping around at 1.</summary>
	private static double Keys(double ph, params double[] pv)
	{
		int n = pv.Length / 2;
		if (ph <= pv[0])
		{
			return pv[1];
		}
		for (int i = 1; i < n; i++)
		{
			if (ph <= pv[i * 2])
			{
				double t = (ph - pv[(i - 1) * 2]) / (pv[i * 2] - pv[(i - 1) * 2]);
				return Lerp(pv[(i - 1) * 2 + 1], pv[i * 2 + 1], M.Smooth(t));
			}
		}
		return pv[(n - 1) * 2 + 1];
	}

	public static ActivityResult Solve(HumanBody b, FigurePersonOptions spec)
	{
		Ctx c = new Ctx { B = b, D = b.D, R = b.Rig, S = spec, Ph = M.Clamp(spec.Phase, 0, 1), I = M.Clamp(spec.Intensity, 0, 1) };
		c.P = b.Rig.NewPose();
		c.P.Root = new V3(0, 0, b.D.HipZ);
		BaseStand(c);
		c.Pose0 = c.P.Clone();
		c.Res.Pose = c.P;
		c.Res.Static = ActivityRules.IsStatic(spec.Activity);
		// the body stays near the figure's origin: a hand goal must bend the arm, not carry the whole body away
		c.Goal(new PositionGoal(c.Mi("PelvisPt"), V3.Zero, 0.25, true, true, false) { Soft = true });
		switch (spec.Activity)
		{
		case FigureActivity.Stand: Stand(c); break;
		case FigureActivity.StandRelaxed: StandRelaxed(c); break;
		case FigureActivity.ArmsCrossed: ArmsCrossed(c); break;
		case FigureActivity.HandsInPockets: HandsInPockets(c); break;
		case FigureActivity.Wave: Wave(c); break;
		case FigureActivity.Point: Point(c); break;
		case FigureActivity.Talk: Talk(c); break;
		case FigureActivity.PhoneCall: PhoneCall(c); break;
		case FigureActivity.PhoneText: PhoneText(c); break;
		case FigureActivity.Photograph: Photograph(c); break;
		case FigureActivity.Walk: Gait(c, 0); break;
		case FigureActivity.Jog: Gait(c, 1); break;
		case FigureActivity.Run: Gait(c, 2); break;
		case FigureActivity.CarryBag: CarryBag(c); break;
		case FigureActivity.KickBall: KickBall(c); break;
		case FigureActivity.ThrowBall: ThrowBall(c); break;
		case FigureActivity.CatchBall: CatchBall(c); break;
		case FigureActivity.Jump: Jump(c); break;
		case FigureActivity.Dance: Dance(c); break;
		case FigureActivity.Stretch: Stretch(c); break;
		case FigureActivity.YogaTree: YogaTree(c); break;
		case FigureActivity.SitChair: Sit(c, false, false, false); break;
		case FigureActivity.SitBench: Sit(c, true, false, false); break;
		case FigureActivity.SitGround: SitGround(c); break;
		case FigureActivity.ReadSitting: Sit(c, false, true, false); break;
		case FigureActivity.ReadStanding: ReadStanding(c); break;
		case FigureActivity.TypeLaptop: Sit(c, false, false, true); break;
		case FigureActivity.Crouch: Crouch(c); break;
		case FigureActivity.Kneel: Kneel(c); break;
		case FigureActivity.TieShoe: TieShoe(c); break;
		case FigureActivity.LieBack: LieBack(c); break;
		default: Stand(c); break;
		}
		Finish(c);
		return c.Res;
	}

	private static double Worst(Ctx c)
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

	private static void Finish(Ctx c)
	{
		c.P.ClampToLimits(c.R);
		Pose seed = c.P.Clone();
		IkResult r = IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), c.RootFree, 150, 0.02, 5e-5, 70.0, c.PelvisDev);
		for (int again = 0; again < 2 && Worst(c) > 0.0012; again++)
		{
			IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), c.RootFree, 150, 0.01, 5e-5, 70.0, c.PelvisDev);
		}
		if (Worst(c) > 0.0015 && c.Stage2 == null)
		{
			// stuck in a local minimum: restart from the neutral stance and keep the better of the two
			Pose first = c.P.Clone();
			double firstWorst = Worst(c);
			foreach (int j in c.Free)
			{
				for (int a = 0; a < 3; a++)
				{
					c.P.A[j * 3 + a] = c.Pose0.A[j * 3 + a];
				}
			}
			c.P.Root = seed.Root;
			IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), c.RootFree, 300, 0.02, 5e-5, 70.0, c.PelvisDev);
			if (Worst(c) > firstWorst)
			{
				c.P.Root = first.Root;
				Array.Copy(first.A, c.P.A, first.A.Length);
			}
		}
		if (c.Stage2 != null)
		{
			c.Stage2(c, c.R.Forward(c.P));
			r = IkSolver.Solve(c.R, c.P, c.Goals, new List<int>(c.Free), c.RootFree, 250, 0.02, 5e-5, 70.0, c.PelvisDev);
		}
		c.Res.Pose = c.P;
		c.Res.Goals = c.Goals.Count;
		double worst = 0;
		WorldPose w = c.R.Forward(c.P);
		double[] buf = new double[3];
		foreach (IkGoal g in c.Goals)
		{
			if (g.Dimension == 3 && g is PositionGoal pg && !pg.Soft)
			{
				double[] rr = new double[3];
				g.Residual(w, rr, 0);
				double len = Math.Sqrt(rr[0] * rr[0] + rr[1] * rr[1] + rr[2] * rr[2]) / Math.Max(g.Weight, 1e-9);
				worst = Math.Max(worst, len);
			}
			else if (g is FloorGoal)
			{
				double[] rr = new double[1];
				g.Residual(w, rr, 0);
				worst = Math.Max(worst, Math.Abs(rr[0]) / Math.Max(g.Weight, 1e-9));
			}
		}
		c.Res.Residual = worst;
		if (Environment.GetEnvironmentVariable("FIG_DEBUG") == "1")
		{
			int gi = 0;
			foreach (IkGoal g in c.Goals)
			{
				double[] rr = new double[g.Dimension];
				g.Residual(w, rr, 0);
				double len = 0;
				foreach (double q in rr)
				{
					len += q * q;
				}
				Console.WriteLine("  goal " + gi++ + " " + g.GetType().Name + " w=" + g.Weight + " err=" + (Math.Sqrt(len) / Math.Max(g.Weight, 1e-9) * 1000).ToString("F1") + " mm");
			}
		}
		foreach (Action<WorldPose, ActivityResult> a in c.After)
		{
			a(w, c.Res);
		}
	}

	// ------------------------------------------------------------------ posture and base
	private static double Kyphosis(Ctx c)
	{
		double age = c.S.Age;
		double aging = age > 50 ? Math.Min(24.0, (age - 50.0) * 0.45) : 0.0;
		return c.S.Posture * 24.0 + aging;
	}

	private static void BaseStand(Ctx c)
	{
		double age = c.S.Age;
		double k = Kyphosis(c);
		c.Both("Shoulder", 4, 7, 0);
		c.Both("Elbow", 14, 0, 0);
		c.Both("Hip", 0, 3, 0);
		c.Both("Knee", -2, 0, 0);
		double child = age < 6 ? (6 - age) / 6.0 : 0.0;
		c.Both("Hip", 0, 3 + 4 * child, 0);
		c.Set("Spine", -0.25 * k + 3 * child, 0, 0);
		c.Set("Chest", -0.40 * k, 0, 0);
		c.Set("Neck", -0.15 * k, 0, 0);
		c.Set("Head", 0.20 * k, 0, 0);
		if (age > 60)
		{
			double kn = Math.Min(8.0, (age - 60.0) * 0.25);
			c.Both("Knee", -2 - kn, 0, 0);
			c.Both("Hip", kn * 0.6, 3, 0);
		}
	}

	private static void PlantFeet(Ctx c, double halfStance = -1, double yawOut = 8.0, double dyR = 0, double dyL = 0)
	{
		double hs = halfStance >= 0 ? halfStance : c.D.HipHalf + 0.028 * c.H;
		c.Foot(0, hs, dyR, -yawOut, FootMode.Flat);
		c.Foot(1, -hs, dyL, yawOut, FootMode.Flat);
		c.FreeLegs();
	}

	private static void Stand(Ctx c)
	{
		PlantFeet(c);
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void StandRelaxed(Ctx c)
	{
		int sup = c.Ph < 0.5 ? 0 : 1;
		int free = 1 - sup;
		double sg = sup == 0 ? 1 : -1;
		c.Foot(sup, sg * (c.D.HipHalf * 0.55), 0.0, -sg * 6, FootMode.Flat);
		c.Foot(free, -sg * (c.D.HipHalf + 0.075 * c.H), 0.11 * c.H, sg * 22, FootMode.Flat);
		c.FreeLegs();
		c.Side(sup == 0 ? 1 : 0, "Shoulder", 8, 12, 0);
		c.Side(sup == 0 ? 1 : 0, "Elbow", 28, 0, 0);
		c.Side(sup, "Shoulder", 4, 8, 0);
		c.Set("Head", 0, 0, 8 * Math.Sin(c.Ph * 2 * Math.PI));
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void ArmsCrossed(Ctx c)
	{
		PlantFeet(c);
		WorldPose w = c.W();
		V3 front = w.Marker("ChestFront");
		c.Both("Shoulder", 38, -8, -30);
		c.Both("Elbow", 105, 0, 0);
		c.Hand(0, front + new V3(-0.070 * c.H, 0.050 * c.H, -0.015 * c.H));
		c.Hand(1, front + new V3(0.070 * c.H, 0.075 * c.H, -0.030 * c.H));
		c.Res.Curl[0] = c.Res.Curl[1] = 0.35;
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void HandsInPockets(Ctx c)
	{
		PlantFeet(c);
		double px = c.D.HipHalf + 0.052 * c.H;
		c.Both("Shoulder", -4, 14, 0);
		c.Both("Elbow", 40, 0, 0);
		c.Hand(0, new V3(px, 0.012 * c.H, c.D.HipZ - 0.010 * c.H));
		c.Hand(1, new V3(-px, 0.012 * c.H, c.D.HipZ - 0.010 * c.H));
		c.Res.Curl[0] = c.Res.Curl[1] = 0.5;
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void Wave(Ctx c)
	{
		PlantFeet(c);
		double osc = Math.Sin(c.Ph * 2 * Math.PI);
		c.Side(0, "Shoulder", 12, 95 + 8 * c.I * osc, 80);
		c.Side(0, "Elbow", 105 + 6 * c.I * osc, 0, 10 * c.I * osc);
		c.Side(0, "Wrist", 0, 14 * c.I * osc, 0);
		c.Side(1, "Shoulder", 5, 8, 0);
		c.Set("Head", 0, 6, -6 * osc);
		c.Res.Curl[0] = 0.05;
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void Point(Ctx c)
	{
		PlantFeet(c);
		c.Set("Spine", 0, 0, -10);
		c.Set("Chest", 0, 0, -12);
		c.Set("Head", 0, 0, -14);
		c.Side(0, "Shoulder", 80, 22, 0);
		c.Side(0, "Elbow", 6, 0, 0);
		c.Res.IndexOut[0] = true;
		c.Res.Curl[0] = 0.9;
		c.Side(1, "Shoulder", 0, 10, 0);
		c.Side(1, "Elbow", 80, 0, 0);
		c.Hand(1, new V3(-(c.D.HipHalf + 0.04 * c.H), 0.02 * c.H, c.D.HipZ + 0.04 * c.H));
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void Talk(Ctx c)
	{
		PlantFeet(c);
		double o = Math.Sin(c.Ph * 2 * Math.PI);
		double o2 = Math.Sin(c.Ph * 2 * Math.PI + 1.3);
		double a = 0.5 + 0.5 * c.I;
		c.Side(0, "Shoulder", 38 + 14 * a * o, 18, 0);
		c.Side(0, "Elbow", 95 + 22 * a * o2, 0, 10);
		c.Side(0, "Wrist", -10 + 15 * o, 0, 0);
		c.Side(1, "Shoulder", 22 + 6 * o2, 14, 0);
		c.Side(1, "Elbow", 78, 0, 0);
		c.Set("Head", -2, 0, 8 * o);
		c.Set("Chest", -3, 0, 4 * o2);
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void PhoneCall(Ctx c)
	{
		PlantFeet(c);
		c.Set("Head", 0, -8, 0);
		c.Side(0, "Shoulder", 20, 28, 0);
		c.Side(0, "Elbow", 140, 0, 40);
		WorldPose w = c.W();
		V3 ear = w.Marker("EarR") + new V3(0.020 * c.H, -0.004 * c.H, 0.0);
		c.Hand(0, ear);
		c.Res.Curl[0] = 0.55;
		c.Side(1, "Shoulder", 8, 10, 0);
		c.Side(1, "Elbow", 80, 0, 0);
		c.Hand(1, new V3(-(c.D.HipHalf + 0.03 * c.H), 0.07 * c.H, c.D.HipZ + 0.09 * c.H), 0.6);
		double sc = c.Scale;
		c.After.Add((fw, res) =>
		{
			V3 g = fw.Marker("GripR");
			Q hr = fw.Rot[c.R.Index("WristR")];
			V3 along = hr.Rotate(-V3.UnitZ);
			V3 normal = hr.Rotate(new V3(-1, 0, 0)).Normalized();
			// the phone lies on the palm: its thin axis is the palm normal, its long axis follows the hand
			res.Props.Add(new Prop { Kind = "Phone", Position = g + along * (0.012 * c.H) + normal * (0.0045 * sc + 0.002), Rotation = Frame(V3.Cross(along, normal), along), Size = new V3(0.034 * sc, 0.074 * sc, 0.0045 * sc) });
		});
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void PhoneText(Ctx c)
	{
		PlantFeet(c);
		c.Both("Shoulder", 35, 6, 0);
		c.Both("Elbow", 100, 0, 0);
		c.Set("Neck", -22, 0, 0);
		c.Set("Head", -10, 0, 0);
		WorldPose w = c.W();
		V3 front = w.Marker("ChestFront");
		V3 p = front + new V3(0, 0.125 * c.H, 0.015 * c.H);
		c.Hand(0, p + new V3(0.024 * c.H, 0, 0));
		c.Hand(1, p - new V3(0.024 * c.H, 0, 0));
		c.Free.Add(c.J("Neck"));
		c.Free.Add(c.J("Head"));
		c.Goal(new AimGoal(c.J("Head"), V3.UnitY, p, 0.25));
		c.Res.Curl[0] = c.Res.Curl[1] = 0.5;
		double sc = c.Scale;
		c.After.Add((fw, res) =>
		{
			V3 mid = (fw.Marker("GripR") + fw.Marker("GripL")) * 0.5;
			V3 toEyes = (fw.Marker("Eyes") - mid).Normalized();
			V3 side = new V3(1, 0, 0);
			V3 up = V3.Cross(toEyes, side).Normalized();
			res.Props.Add(new Prop { Kind = "Phone", Position = mid, Rotation = Frame(side, up), Size = new V3(0.034 * sc, 0.074 * sc, 0.0045 * sc) });
		});
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void Photograph(Ctx c)
	{
		PlantFeet(c);
		c.Both("Shoulder", 52, 10, 0);
		c.Both("Elbow", 118, 0, 0);
		WorldPose w = c.W();
		V3 eyes = w.Marker("Eyes");
		V3 cam = eyes + new V3(0, 0.150 * c.H, -0.006 * c.H);
		c.Hand(0, cam + new V3(0.058 * c.H, -0.004 * c.H, -0.012 * c.H));
		c.Hand(1, cam - new V3(0.058 * c.H, 0.004 * c.H, 0.012 * c.H));
		c.Res.Curl[0] = c.Res.Curl[1] = 0.6;
		double sc = c.Scale;
		c.After.Add((fw, res) =>
		{
			V3 mid = (fw.Marker("GripR") + fw.Marker("GripL")) * 0.5;
			res.Props.Add(new Prop { Kind = "Camera", Position = mid + new V3(0, 0.002, 0.012 * c.H), Rotation = Q.Identity, Size = new V3(0.055 * sc, 0.030 * sc, 0.036 * sc) });
		});
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void CarryBag(Ctx c)
	{
		PlantFeet(c);
		double gx = c.D.HipHalf + 0.075 * c.H;
		c.Side(0, "Shoulder", 2, 12, 0);
		c.Side(0, "Elbow", 6, 0, 0);
		c.Hand(0, new V3(gx, 0.0, c.D.HipZ - 0.065 * c.H));
		c.Set("Spine", -0.25 * Kyphosis(c), -4, 0);
		c.Res.Curl[0] = 0.85;
		double sc = c.Scale;
		c.After.Add((fw, res) =>
		{
			V3 g = fw.Marker("GripR");
			res.Props.Add(new Prop { Kind = "Bag", Position = g + new V3(0.004, 0, -(0.052 + 0.14 * sc)), Size = new V3(0.15 * sc, 0.06 * sc, 0.14 * sc), Rgb = FigureColours.Resolve("Burgundy", 0x7A1F33), Rgb2 = 0x302020 });
		});
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void ReadStanding(Ctx c)
	{
		PlantFeet(c);
		HoldBook(c, false);
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	/// <summary>Two hands hold a book in front of the chest and the head looks at it.</summary>
	private static void HoldBook(Ctx c, bool seated)
	{
		c.Both("Shoulder", 34, 6, 0);
		c.Both("Elbow", 105, 0, 0);
		c.Set("Neck", -20, 0, 0);
		c.Set("Head", -8, 0, 0);
		WorldPose w = c.W();
		V3 front = w.Marker("ChestFront");
		double sc = c.Scale;
		V3 p = front + new V3(0, 0.115 * c.H, 0.045 * c.H);
		double half = 0.11 * sc;
		c.Hand(0, p + new V3(half * 0.92, -0.008, -0.012 * c.H));
		c.Hand(1, p - new V3(half * 0.92, 0.008, 0.012 * c.H));
		c.Free.Add(c.J("Neck"));
		c.Free.Add(c.J("Head"));
		c.Goal(new AimGoal(c.J("Head"), V3.UnitY, p, 0.25));
		c.Res.Curl[0] = c.Res.Curl[1] = 0.45;
		c.After.Add((fw, res) =>
		{
			V3 mid = (fw.Marker("GripR") + fw.Marker("GripL")) * 0.5;
			V3 toEyes = (fw.Marker("Eyes") - mid).Normalized();
			V3 side = new V3(1, 0, 0);
			V3 up = V3.Cross(toEyes, side).Normalized();
			res.Props.Add(new Prop { Kind = "Book", Position = mid, Rotation = Frame(toEyes, side), Size = new V3(0.014 * sc, 0.108 * sc, 0.080 * sc), Rgb = FigureColours.Resolve("Burgundy", 0x7A1F33) });
		});
	}
}
