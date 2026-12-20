using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

internal static partial class ActivitySolver
{
	/// <summary>Rotation whose X axis is a and whose Y axis is b made perpendicular to a (Z = a x b).</summary>
	internal static Q Frame(V3 a, V3 b)
	{
		V3 x = a.Normalized();
		V3 z = V3.Cross(x, b).Normalized();
		V3 y = V3.Cross(z, x).Normalized();
		return Q.FromAxes(x, y, z);
	}

	// ------------------------------------------------------------------ gait
	private static void Gait(Ctx c, int kind)
	{
		double H = c.H;
		double I = c.I;
		double L = c.D.LegLength;
		double stride = kind == 0 ? L * (1.05 + 0.45 * I) : (kind == 1 ? L * (1.55 + 0.40 * I) : L * (1.70 + 0.55 * I));
		if (c.S.Age > 60)
		{
			stride *= 1.0 - Math.Min(0.15, (c.S.Age - 60.0) * 0.006);
		}
		double fs = kind == 0 ? 0.62 : (kind == 1 ? 0.46 : 0.36);
		double a = stride / 4.0;
		double clear = kind == 0 ? 0.040 * H * (0.6 + 0.4 * I) : (kind == 1 ? 0.075 * H : 0.115 * H);
		double lateral = c.D.HipHalf + (kind == 0 ? 0.020 : 0.002) * H;
		double armA = (kind == 0 ? 16.0 + 18.0 * I : (kind == 1 ? 28.0 : 38.0 + 12.0 * I));
		double ya = 3.5 + 3.5 * I + kind * 1.5;
		double cs = Math.Cos(c.Ph * 2 * Math.PI);
		double lean = kind == 0 ? 1.0 : (kind == 1 ? 5.0 : 9.0);
		double k0 = Kyphosis(c);
		c.Set("Pelvis", -0.0, 0, ya * cs);
		c.Set("Spine", -0.25 * k0 - lean * 0.5, 0, -0.7 * ya * cs);
		c.Set("Chest", -0.40 * k0 - lean * 0.5, 0, -0.7 * ya * cs);
		c.Set("Head", 0.20 * k0 + lean * 0.7, 0, 0.9 * ya * cs);
		c.Side(0, "Shoulder", 2 - armA * cs, 8 + 3 * kind, 0);
		c.Side(1, "Shoulder", 2 + armA * cs, 8 + 3 * kind, 0);
		for (int s = 0; s < 2; s++)
		{
			double sw = s == 0 ? -cs : cs; // +1 when this arm is forward
			double elbow = kind == 0 ? 16.0 + 14.0 * Math.Max(0, sw) + 6 * I : 84.0 + 14.0 * sw;
			c.Side(s, "Elbow", elbow, 0, 0);
			c.Res.Curl[s] = kind == 0 ? 0.25 : 0.7;
		}
		double sx0 = 0;
		c.Goal(new PositionGoal(c.Mi("PelvisPt"), new V3(0.015 * H * Math.Sin(c.Ph * 2 * Math.PI), 0, 0), 0.35, true, true, false) { Soft = true });
		for (int s = 0; s < 2; s++)
		{
			double p = (c.Ph + (s == 0 ? 0.0 : 0.5)) % 1.0;
			double sgn = s == 0 ? 1 : -1;
			double fx = sgn * lateral;
			double yaw = -sgn * (kind == 0 ? 5.0 : 2.0);
			double hipSeed, kneeSeed;
			if (p < fs)
			{
				double u = p / fs;
				double y = a * (1.0 - 2.0 * u);
				FootMode m = u < 0.10 ? FootMode.Heel : (u < 0.42 ? FootMode.Flat : (u < 0.80 ? FootMode.Ball : FootMode.Toe));
				c.Foot(s, fx, y, yaw, m);
				hipSeed = Lerp(28, -16, u) * (kind == 0 ? 1.0 : 1.3);
				kneeSeed = -(4 + 22 * Math.Sin(Math.PI * Math.Min(1.0, u * 1.1)) + (u > 0.8 ? 25 * (u - 0.8) / 0.2 : 0));
				double footPitch = u < 0.10 ? 14 : (u < 0.42 ? 0 : -Lerp(0, 28, (u - 0.42) / 0.58));
				c.P.Set(c.J("Ankle" + (s == 0 ? "R" : "L")), footPitch, 0, 0);
			}
			else
			{
				double v = (p - fs) / (1.0 - fs);
				double sv = M.Smooth(v);
				double y = Lerp(-a * 1.05, a, sv);
				double z = c.D.AnkleZ + clear * Math.Sin(Math.PI * Math.Pow(v, 0.8)) + 0.060 * H * Math.Pow(1.0 - v, 1.5);
				c.Foot(s, fx, y, yaw, FootMode.Air, z);
				hipSeed = Lerp(-18, 30, sv) * (kind == 0 ? 1.0 : 1.4);
				kneeSeed = -(18 + (kind == 0 ? 42 : 75) * Math.Sin(Math.PI * Math.Pow(v, 0.7)));
				c.P.Set(c.J("Ankle" + (s == 0 ? "R" : "L")), Lerp(-18, 8, v), 0, 0);
			}
			c.Side(s, "Hip", hipSeed, 2, 0);
			c.Side(s, "Knee", kneeSeed, 0, 0);
			sx0 += 0;
		}
		c.FreeLegs();
		c.Free.Add(c.J("Spine"));
		c.After.Add((w, res) =>
		{
			double z = double.MaxValue;
			foreach (string m in HumanRig.FootContacts)
			{
				z = Math.Min(z, w.Marker(m).Z);
			}
			res.Airborne = Math.Max(0, z);
		});
		if (kind == 0 && false)
		{
			c.Res.Supports.AddRange(HumanRig.FootContacts);
		}
	}

	// ------------------------------------------------------------------ ball games
	private static double BallRadius(Ctx c) => M.Clamp(0.0625 * c.H, 0.075, 0.113);

	private static void KickBall(Ctx c)
	{
		double H = c.H;
		double r = BallRadius(c);
		double p = c.Ph;
		V3 spot = new V3(0.020 * H, 0.250 * H, r);
		// support foot beside the ball, kicking foot swings through it
		c.Foot(1, -0.125 * H, 0.150 * H, 4, FootMode.Flat);
		double ankleZ = c.D.AnkleZ;
		V3 ankle;
		if (p < 0.5)
		{
			double t = M.Smooth(p / 0.5);
			ankle = new V3(Lerp(0.09 * H, 0.075 * H, t), Keys(p, 0.0, -0.10 * H, 0.32, -0.36 * H, 0.5, 0.03 * H), Keys(p, 0.0, ankleZ + 0.045 * H, 0.32, ankleZ + 0.24 * H, 0.5, ankleZ + 0.05 * H));
		}
		else
		{
			ankle = new V3(Keys(p, 0.5, 0.075 * H, 0.75, 0.04 * H, 1.0, 0.02 * H), Keys(p, 0.5, 0.03 * H, 0.75, 0.44 * H, 1.0, 0.54 * H), Keys(p, 0.5, ankleZ + 0.05 * H, 0.75, ankleZ + 0.26 * H, 1.0, ankleZ + 0.32 * H));
		}
		if (p < 0.08)
		{
			c.Foot(0, 0.09 * H, -0.10 * H, -3, FootMode.Ball);
		}
		else if (p >= 0.46 && p <= 0.54)
		{
			// contact: the instep touches the back of the ball
			c.Goal(new PositionGoal(c.Mi("InstepR"), new V3(spot.X, spot.Y - r * 0.92, spot.Z), 1.0));
			c.Goal(new FloorGoal(c.Mi("FootBottomR"), 0.0));
			c.Goal(new FloorGoal(c.Mi("BallBottomR"), 0.0));
		}
		else
		{
			c.Goal(new PositionGoal(c.Mi("AnklePtR"), ankle, 1.0));
			c.Goal(new FloorGoal(c.Mi("FootBottomR"), 0.0));
			c.Goal(new FloorGoal(c.Mi("BallBottomR"), 0.0));
			c.Goal(new FloorGoal(c.Mi("ToeTipR"), 0.0));
		}
		double swing = Keys(p, 0.0, 0.0, 0.32, -1.0, 0.5, 0.3, 0.8, 1.0, 1.0, 0.9);
		c.Side(0, "Hip", 10 + 40 * swing, 4, 0);
		c.Side(0, "Knee", -(30 + (swing < 0 ? 85 * -swing : 18 * (1 - swing))), 0, 0);
		c.Side(0, "Ankle", -30, 0, 0);
		c.Set("Spine", 2 + 6 * Math.Max(0, swing), -5, 8 * swing);
		c.Set("Chest", 0, -4, 8 * swing);
		c.Side(1, "Shoulder", 10, 62, 0);
		c.Side(1, "Elbow", 18, 0, 0);
		c.Side(0, "Shoulder", 34, 22, -10);
		c.Side(0, "Elbow", 40, 0, 0);
		c.FreeLegs();
		c.Free.Add(c.J("Spine"));
		V3 ballPos = spot;
		if (p > 0.5)
		{
			double t = p - 0.5;
			ballPos = new V3(spot.X + 0.02 * H * t, spot.Y + 3.2 * H * t, Math.Max(r, r + 2.2 * H * t - 3.8 * H * t * t));
		}
		c.Res.Props.Add(new Prop { Kind = "Ball", Position = ballPos, Size = new V3(r, r, r), Rgb = 0xF2F2F0 });
		c.Res.Note = "ball " + ballPos;
	}

	private static void ThrowBall(Ctx c)
	{
		double H = c.H;
		double p = c.Ph;
		double r = BallRadius(c) * 0.6;
		c.Foot(1, -0.100 * H, 0.250 * H, 12, FootMode.Flat);
		c.Foot(0, 0.110 * H, -0.100 * H, -50, FootMode.Flat);
		c.FreeLegs();
		double torsoYaw = Keys(p, 0.0, -28, 0.35, -40, 0.55, 12, 0.8, 38, 1.0, 40);
		c.Set("Pelvis", 0, 0, torsoYaw * 0.35);
		c.Set("Spine", Keys(p, 0, 3, 0.35, 8, 0.55, -12, 0.8, -26, 1.0, -26), 0, torsoYaw * 0.35);
		c.Set("Chest", Keys(p, 0, 0, 0.35, 5, 0.55, -8, 0.8, -14, 1.0, -14), 0, torsoYaw * 0.3);
		c.Set("Head", 0, 0, -torsoYaw * 0.5);
		c.Side(0, "Shoulder", Keys(p, 0, 40, 0.35, -12, 0.55, 150, 0.8, 55, 1.0, 50), Keys(p, 0, 40, 0.35, 92, 0.55, 20, 0.8, -15, 1.0, -18), Keys(p, 0, 0, 0.35, 70, 0.55, 0, 0.8, -20, 1.0, -20));
		c.Side(0, "Elbow", Keys(p, 0, 100, 0.35, 96, 0.55, 8, 0.8, 34, 1.0, 40), 0, 0);
		c.Side(1, "Shoulder", Keys(p, 0, 70, 0.35, 74, 0.55, 20, 0.8, 10, 1.0, 10), Keys(p, 0, 12, 0.35, 12, 0.55, 40, 0.8, 30, 1.0, 30), 0);
		c.Side(1, "Elbow", 14, 0, 0);
		c.Res.Curl[0] = 0.55;
		double rel = 0.55;
		V3 releasePoint = new V3(0.10 * H, 0.36 * H, 0.93 * H);
		c.After.Add((w, res) =>
		{
			V3 pos = p < rel ? w.Marker("GripR") + new V3(0, 0, r * 0.2) : releasePoint + new V3(0, 3.0 * H * (p - rel), 0.7 * H * (p - rel) - 1.4 * H * (p - rel) * (p - rel));
			res.Props.Add(new Prop { Kind = "Ball", Position = pos, Size = new V3(r, r, r), Rgb = 0xE5E04A });
		});
	}

	private static void CatchBall(Ctx c)
	{
		double H = c.H;
		double p = c.Ph;
		double r = BallRadius(c) * 0.8;
		c.Foot(0, 0.105 * H, 0.070 * H, -8, FootMode.Flat);
		c.Foot(1, -0.105 * H, -0.060 * H, 8, FootMode.Flat);
		c.FreeLegs();
		c.Both("Knee", -22, 0, 0);
		c.Both("Hip", 18, 3, 0);
		c.Set("Spine", -10, 0, 0);
		c.Set("Chest", -6, 0, 0);
		double reach = Keys(p, 0.0, 0.0, 0.5, 1.0, 1.0, 0.7);
		V3 target = new V3(0, 0.40 * H, 0.80 * H);
		V3 hands = new V3(0, Lerp(0.30 * H, 0.40 * H, reach), 0.80 * H);
		c.Both("Shoulder", 85, 12, 0);
		c.Both("Elbow", 55, 0, 0);
		c.Hand(0, hands + new V3(r * 0.95, 0, 0));
		c.Hand(1, hands - new V3(r * 0.95, 0, 0));
		c.Res.Curl[0] = c.Res.Curl[1] = p < 0.5 ? 0.2 : 0.6;
		c.Goal(new AimGoal(c.J("Head"), V3.UnitY, target, 0.1));
		V3 ball;
		if (p < 0.5)
		{
			double t = (0.5 - p) / 0.5;
			ball = new V3(0, target.Y + 1.7 * H * t, target.Z + 0.25 * H * t);
		}
		else
		{
			ball = hands;
		}
		c.Res.Props.Add(new Prop { Kind = "Ball", Position = ball, Size = new V3(r, r, r), Rgb = 0xD64B2A });
	}

	private static void Jump(Ctx c)
	{
		double H = c.H;
		double p = c.Ph;
		double depth = Keys(p, 0.0, 0.15, 0.22, 1.0, 0.33, 0.0, 0.50, 0.55, 0.65, 0.25, 0.76, 1.0, 0.92, 0.2, 1.0, 0.0);
		double hj = 0.22 * H * (0.4 + 0.6 * c.I);
		double fly = p > 0.34 && p < 0.66 ? Math.Sin(Math.PI * (p - 0.34) / 0.32) : 0.0;
		double hz = hj * fly;
		double ankleZ = c.D.AnkleZ;
		double armUp = Keys(p, 0.0, 0.0, 0.2, -0.4, 0.33, 1.0, 0.55, 1.0, 0.7, 0.2, 1.0, 0.0);
		c.Both("Shoulder", Lerp(10, 165, Math.Max(0, armUp)) + (armUp < 0 ? 45 * armUp : 0), Lerp(8, 24, Math.Max(0, armUp)), 0);
		c.Both("Elbow", Lerp(20, 8, Math.Max(0, armUp)), 0, 0);
		c.Both("Hip", 8 + 60 * depth, 4, 0);
		c.Both("Knee", -(3 + 95 * depth), 0, 0);
		c.Set("Spine", -14 * depth, 0, 0);
		c.Set("Chest", -6 * depth, 0, 0);
		c.Both("Ankle", 8 * depth - 30 * fly, 0, 0);
		double stance = c.D.HipHalf + 0.030 * H;
		if (fly > 0.0)
		{
			double tuck = 0.5 * Math.Sin(Math.PI * (p - 0.34) / 0.32);
			c.Foot(0, stance, -0.02 * H, -5, FootMode.Air, ankleZ + hz + 0.04 * H + 0.05 * H * tuck);
			c.Foot(1, -stance, -0.02 * H, 5, FootMode.Air, ankleZ + hz + 0.04 * H + 0.05 * H * tuck);
			c.Both("Knee", -(25 + 55 * tuck), 0, 0);
			c.Both("Hip", 10 + 35 * tuck, 4, 0);
		}
		else if (p > 0.26 && p <= 0.34)
		{
			c.Foot(0, stance, 0, -5, FootMode.Ball);
			c.Foot(1, -stance, 0, 5, FootMode.Ball);
		}
		else
		{
			c.Foot(0, stance, 0, -5, FootMode.Flat);
			c.Foot(1, -stance, 0, 5, FootMode.Flat);
		}
		c.FreeLegs();
		c.Free.Add(c.J("Spine"));
		c.After.Add((w, res) =>
		{
			double z = double.MaxValue;
			foreach (string m in HumanRig.FootContacts)
			{
				z = Math.Min(z, w.Marker(m).Z);
			}
			res.Airborne = Math.Max(0, z);
		});
	}

	private static void Dance(Ctx c)
	{
		double H = c.H;
		double s = Math.Sin(c.Ph * 2 * Math.PI);
		double up = 0.5 + 0.5 * s;
		double amp = 0.55 + 0.45 * c.I;
		c.Side(0, "Shoulder", 20 * up, 40 + 58 * up * amp, 0);
		c.Side(0, "Elbow", 40 + 40 * up, 0, 0);
		c.Side(1, "Shoulder", 30 * (1 - up), 40 + 58 * (1 - up) * amp, 0);
		c.Side(1, "Elbow", 40 + 40 * (1 - up), 0, 0);
		c.Set("Spine", -2, 10 * s * amp, 12 * s * amp);
		c.Set("Chest", 0, -8 * s * amp, -14 * s * amp);
		c.Set("Head", 0, 6 * s, -8 * s);
		int sup = s > 0 ? 1 : 0;
		double sg = sup == 0 ? 1 : -1;
		c.Foot(sup, sg * 0.06 * H, 0, -sg * 5, FootMode.Flat);
		c.Foot(1 - sup, -sg * (0.17 + 0.07 * amp) * H, 0.05 * H * (1 - Math.Abs(s)), sg * 10, FootMode.Ball);
		c.FreeLegs();
		c.Free.Add(c.J("Spine"));
		c.Both("Knee", -14, 0, 0);
	}

	private static void Stretch(Ctx c)
	{
		double H = c.H;
		PlantFeet(c, c.D.HipHalf + 0.040 * H);
		double side = (2 * c.Ph - 1) * 18 * c.I;
		c.Both("Shoulder", 168, 14, 0);
		c.Both("Elbow", 3, 0, 0);
		c.Set("Spine", 5 + 5 * c.I, side, 0);
		c.Set("Chest", 4 + 4 * c.I, side * 0.8, 0);
		c.Set("Head", 8, 0, 0);
		c.Res.Curl[0] = c.Res.Curl[1] = 0.3;
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void YogaTree(Ctx c)
	{
		double H = c.H;
		c.Foot(1, -0.050 * H, 0, 4, FootMode.Flat);
		c.FreeLegs();
		c.Side(0, "Hip", 52, 62, 70);
		c.Side(0, "Knee", -125, 0, 0);
		c.Goal(new PositionGoal(c.Mi("AnklePtR"), new V3(-0.018 * H, 0.050 * H, c.D.KneeZ * 0.78), 1.0));
		c.Both("Shoulder", 172, 12, 0);
		c.Both("Elbow", 8, 0, 0);
		c.Set("Head", 0, 0, 0);
		c.Res.Curl[0] = c.Res.Curl[1] = 0.1;
		c.Res.Supports.AddRange(new[] { "FootBottomL", "BallBottomL", "ToeTipL" });
	}

	// ------------------------------------------------------------------ seats
	private static void Sit(Ctx c, bool bench, bool read, bool laptop)
	{
		double H = c.H;
		double sc = c.Scale;
		double seatH = c.D.KneeZ * 0.97;
		double thigh = c.D.Thigh;
		double hx = bench ? 0.55 * sc : 0.20 * sc;
		double hy = bench ? Math.Max(0.18 * sc, 0.12 * H) : Math.Max(0.20 * sc, 0.125 * H);
		double seatY = 0.095 * H;
		V3 seatTop = new V3(0, seatY, seatH);
		// start the solver with the pelvis at sitting height so that targets taken from the pose are the seated ones
		c.P.Root = new V3(0, -0.01 * H, seatH + 0.004 + (c.D.HipZ - c.D.CrotchZ) - 0.012 * H);
		c.Goal(new PositionGoal(c.Mi("Seat"), new V3(0, -0.01 * H, seatH + 0.004), 1.0));
		double stance = c.D.HipHalf + 0.020 * H;
		double fy = thigh * 0.985 + 0.015 * H;
		c.Foot(0, stance, fy, -6, FootMode.Flat);
		c.Foot(1, -stance, fy, 6, FootMode.Flat);
		c.FreeLegs();
		c.Both("Hip", 90, bench ? 8 : 3, 0);
		c.Both("Knee", -90, 0, 0);
		c.Both("Ankle", 0, 0, 0);
		double k = Kyphosis(c);
		c.Set("Spine", -0.30 * k, 0, 0);
		c.Set("Chest", -0.45 * k, 0, 0);
		c.Res.Supports.AddRange(new[] { "FootBottomR", "BallBottomR", "FootBottomL", "BallBottomL", "Seat" });
		c.Res.Props.Add(new Prop { Kind = bench ? "Bench" : "Chair", Position = seatTop, Size = new V3(hx, hy, seatH), Rgb = bench ? 0x8A6A45 : 0xA07850, Rgb2 = 0x4A4F55 });
		if (read)
		{
			HoldBook(c, true);
			c.Res.Props.RemoveAll(x => false);
		}
		else if (laptop)
		{
			double tableH = seatH + 0.155 * H;
			double ty = 0.150 * H + 0.36 * sc;
			c.Res.Props.Add(new Prop { Kind = "Table", Position = new V3(0, ty, tableH), Size = new V3(0.55 * sc, 0.36 * sc, tableH), Rgb = 0xB5946A });
			V3 lap = new V3(0, 0.150 * H + 0.22 * sc, tableH + 0.011 * sc);
			c.Res.Props.Add(new Prop { Kind = "Laptop", Position = lap, Size = new V3(0.17 * sc, 0.115 * sc, 0.011 * sc) });
			c.Both("Shoulder", 28, 6, 0);
			c.Both("Elbow", 88, 0, 0);
			double keyZ = tableH + 0.011 * sc * 2 + 0.014;
			c.Hand(0, new V3(0.050 * H, lap.Y - 0.030 * sc, keyZ));
			c.Hand(1, new V3(-0.050 * H, lap.Y - 0.030 * sc, keyZ));
			c.Res.Curl[0] = c.Res.Curl[1] = 0.35;
			c.Set("Neck", -12, 0, 0);
			c.Set("Head", -6, 0, 0);
			c.Goal(new AimGoal(c.J("Head"), V3.UnitY, new V3(0, lap.Y + 0.10 * sc, keyZ + 0.10 * sc), 0.15));
			c.Free.Add(c.J("Head"));
			c.Free.Add(c.J("Neck"));
		}
		else if (bench)
		{
			c.Set("Spine", -22, 0, 0);
			c.Set("Chest", -14, 0, 0);
			c.Set("Neck", 14, 0, 0);
			c.Both("Shoulder", 30, 4, 0);
			c.Both("Elbow", 80, 0, 0);
			c.Hand(0, new V3(0.040 * H, fy - 0.07 * H, seatH + 0.150 * H));
			c.Hand(1, new V3(-0.040 * H, fy - 0.07 * H, seatH + 0.150 * H));
			c.Free.Add(c.J("Spine"));
			c.Free.Add(c.J("Chest"));
			c.Res.Curl[0] = c.Res.Curl[1] = 0.5;
		}
		else
		{
			c.Both("Shoulder", 14, 8, 0);
			c.Both("Elbow", 62, 0, 0);
			double px = c.D.HipHalf + 0.006 * H;
			c.Hand(0, new V3(px, thigh * 0.55, seatH + 0.108 * H));
			c.Hand(1, new V3(-px, thigh * 0.55, seatH + 0.108 * H));
			c.Res.Curl[0] = c.Res.Curl[1] = 0.2;
		}
	}

	private static void SitGround(Ctx c)
	{
		double H = c.H;
		c.Res.SettleOnMesh = true;
		c.Side(0, "Hip", 62, 45, 45);
		c.Side(1, "Hip", 62, 45, 45);
		c.Both("Knee", -128, 0, 0);
		c.Both("Ankle", 5, 0, 0);
		c.Goal(new PositionGoal(c.Mi("Seat"), new V3(0, 0, 0.004), 0.5, false, false, true) { Soft = true });
		c.Goal(new PositionGoal(c.Mi("AnklePtR"), new V3(-0.075 * H, 0.150 * H, 0.034 * H), 0.4) { Soft = true });
		c.Goal(new PositionGoal(c.Mi("AnklePtL"), new V3(0.075 * H, 0.185 * H, 0.034 * H), 0.4) { Soft = true });
		c.P.Root = new V3(0, 0, 0.12 * H);
		c.Goal(new FloorGoal(c.Mi("FootBottomR"), 0.0));
		c.Goal(new FloorGoal(c.Mi("FootBottomL"), 0.0));
		c.FreeLegs();
		c.Both("Shoulder", 22, 14, 0);
		c.Both("Elbow", 48, 0, 0);
		c.FreeArm(0);
		c.FreeArm(1);
		c.Res.Curl[0] = c.Res.Curl[1] = 0.25;
		double k = Kyphosis(c);
		c.Set("Spine", -0.30 * k - 4, 0, 0);
		c.Res.Supports.Add("Seat");
		// the hands rest on the knees: take the knee positions from the first solution
		c.Free.Add(c.J("Spine"));
		c.Free.Add(c.J("Chest"));
		c.Stage2 = (cc, w) =>
		{
			cc.Goal(new PositionGoal(cc.Mi("GripR"), w.Marker("KneeCapR") + new V3(0.004, 0.0, 0.050 * cc.H), 1.0));
			cc.Goal(new PositionGoal(cc.Mi("GripL"), w.Marker("KneeCapL") + new V3(-0.004, 0.0, 0.050 * cc.H), 1.0));
		};
	}

	private static void Crouch(Ctx c)
	{
		double H = c.H;
		c.Foot(0, 0.105 * H, 0.0, -14, FootMode.Ball);
		c.Foot(1, -0.105 * H, 0.0, 14, FootMode.Ball);
		c.Goal(new PositionGoal(c.Mi("Crotch"), new V3(0, -0.10 * H, 0.105 * H), 0.2, false, true, true) { Soft = true });
		c.FreeLegs();
		c.Free.Add(c.J("Pelvis"));
		c.PelvisDev = 35;
		c.Both("Hip", 118, 18, 0);
		c.Both("Knee", -135, 0, 0);
		c.Both("Ankle", 22, 0, 0);
		c.Set("Spine", -22, 0, 0);
		c.Set("Chest", -10, 0, 0);
		c.Set("Neck", 22, 0, 0);
		c.Both("Shoulder", 55, 10, 0);
		c.Both("Elbow", 40, 0, 0);
		c.Hand(0, new V3(0.045 * H, 0.300 * H, 0.255 * H), 0.4);
		c.Hand(1, new V3(-0.045 * H, 0.300 * H, 0.255 * H), 0.4);
		c.Res.Curl[0] = c.Res.Curl[1] = 0.3;
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void Kneel(Ctx c)
	{
		double H = c.H;
		c.Foot(1, -0.095 * H, 0.290 * H, 6, FootMode.Flat);
		c.Goal(new PositionGoal(c.Mi("ToeTipR"), new V3(0.095 * H, -0.270 * H, 0.020 * H), 1.0));
		c.Goal(new FloorGoal(c.Mi("FootBottomR"), 0.0));
		c.Goal(new FloorGoal(c.Mi("BallBottomR"), 0.0));
		c.Goal(new PositionGoal(c.Mi("KneeCapR"), new V3(0.095 * H, 0.020 * H, 0.030 * H), 1.0));
		c.FreeLegs();
		c.Side(1, "Hip", 85, 6, 0);
		c.Side(1, "Knee", -95, 0, 0);
		c.Side(0, "Hip", 6, 5, 0);
		c.Side(0, "Knee", -100, 0, 0);
		c.Both("Shoulder", 18, 8, 0);
		c.Both("Elbow", 60, 0, 0);
		c.Hand(1, new V3(-0.075 * H, 0.250 * H, c.D.KneeZ + 0.06 * H), 0.6);
		c.Hand(0, new V3(0.040 * H, 0.255 * H, c.D.KneeZ + 0.07 * H), 0.6);
		c.Res.Curl[0] = c.Res.Curl[1] = 0.25;
		c.Res.Supports.AddRange(new[] { "FootBottomL", "BallBottomL", "KneeCapR", "ToeTipR" });
	}

	private static void TieShoe(Ctx c)
	{
		double H = c.H;
		c.Foot(0, 0.100 * H, 0.250 * H, -6, FootMode.Flat);
		c.Foot(1, -0.100 * H, -0.040 * H, 8, FootMode.Ball);
		c.Goal(new PositionGoal(c.Mi("Crotch"), new V3(0, -0.12 * H, 0.200 * H), 0.1, false, true, true) { Soft = true });
		c.FreeLegs();
		c.Free.Add(c.J("Pelvis"));
		c.PelvisDev = 35;
		c.Side(0, "Hip", 92, 8, 0);
		c.Side(0, "Knee", -100, 0, 0);
		c.Side(1, "Hip", 118, 18, 0);
		c.Side(1, "Knee", -135, 0, 0);
		c.Side(1, "Ankle", 20, 0, 0);
		c.Set("Spine", -40, 0, 0);
		c.Set("Chest", -22, 0, 0);
		c.Set("Neck", -8, 0, 0);
		c.Both("Shoulder", 50, 8, 0);
		c.Both("Elbow", 70, 0, 0);
		c.FreeArm(0);
		c.FreeArm(1);
		c.Stage2 = (cc, w) =>
		{
			V3 shoe = w.Marker("InstepR");
			cc.Goal(new PositionGoal(cc.Mi("GripR"), shoe + new V3(0.030 * cc.H, 0.0, 0.030 * cc.H), 1.0));
			cc.Goal(new PositionGoal(cc.Mi("GripL"), shoe + new V3(-0.030 * cc.H, 0.012 * cc.H, 0.034 * cc.H), 1.0));
		};
		c.Free.Add(c.J("Spine"));
		c.Free.Add(c.J("Chest"));
		c.Res.Curl[0] = c.Res.Curl[1] = 0.6;
		c.Res.Supports.AddRange(HumanRig.FootContacts);
	}

	private static void LieBack(Ctx c)
	{
		double H = c.H;
		c.Res.SettleOnMesh = true;
		c.RootFree = false;
		c.P.Root = new V3(0, 0, 0.07 * H);
		c.Set("Pelvis", 90, 0, 0);
		c.Set("Spine", 0, 0, 0);
		c.Set("Chest", -4, 0, 0);
		c.Set("Head", 0, 0, 0);
		c.Side(0, "Shoulder", 150, 36, 20);
		c.Side(0, "Elbow", 105, 0, 0);
		c.Side(1, "Shoulder", -5, 22, 0);
		c.Side(1, "Elbow", 12, 0, 0);
		c.Side(0, "Hip", 62, 6, 0);
		c.Side(0, "Knee", -105, 0, 0);
		c.Side(0, "Ankle", 10, 0, 0);
		c.Side(1, "Hip", 4, 10, 8);
		c.Side(1, "Knee", -4, 0, 0);
		c.Res.Curl[0] = c.Res.Curl[1] = 0.2;
		c.Res.Supports.Add("Seat");
	}
}
