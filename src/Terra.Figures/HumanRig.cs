using System;

namespace Terra.Figures;

/// <summary>Lengths of one person's body (metres), derived from the measures with age-dependent proportions.</summary>
public sealed class HumanDims
{
	public double H;
	public double HipZ;
	public double AnkleZ;
	public double KneeZ;
	public double Thigh;
	public double Shank;
	public double FootLen;
	public double FootBallFromAnkle;
	public double HipHalf;
	public double ShoulderHalf;
	public double UpperArm;
	public double Forearm;
	public double HandLen;
	public double TrunkLen;
	public double SpineZ;
	public double ChestZ;
	public double NeckZ;
	public double HeadZ;
	public double HeadHeight;
	public double ShoulderZ;
	public double CrotchZ;

	public double LegLength => HipZ - AnkleZ;
}

public sealed class HumanBody
{
	public Rig Rig;

	public HumanDims D;

	public BodyMeasures Measures;

	public int Pelvis, Spine, Chest, Neck, Head;

	public int[] Clav = new int[2], Shoulder = new int[2], Elbow = new int[2], Wrist = new int[2];

	public int[] Hip = new int[2], Knee = new int[2], Ankle = new int[2], Toes = new int[2];

	/// <summary>Index 0 = right, 1 = left.</summary>
	public static int SideIndex(bool right) => right ? 0 : 1;
}

public static class HumanRig
{
	private static double[] A(double a, double b, double c) => new[] { a, b, c };

	public static HumanDims Dimensions(BodyMeasures bm)
	{
		double H = bm.Stature;
		double mat = bm.Maturity;
		double masc = bm.Masculinity;
		double sit = bm.SittingHeight / H;
		HumanDims d = new HumanDims { H = H };
		d.HeadHeight = bm.HeadHeight;
		d.HipZ = (1.0 - sit) * H + 0.04 * H;
		d.AnkleZ = 0.039 * H * (1.0 + 0.18 * (1.0 - mat));
		double legLen = d.HipZ - d.AnkleZ;
		d.Thigh = 0.505 * legLen;
		d.Shank = legLen - d.Thigh;
		d.KneeZ = d.HipZ - d.Thigh;
		d.FootLen = 0.152 * H * (1.0 + 0.04 * (1.0 - mat));
		d.FootBallFromAnkle = 0.54 * d.FootLen;
		d.HipHalf = H * (0.0495 + 0.0040 * (1.0 - masc) * mat + 0.0015 * (1.0 - mat));
		d.ShoulderHalf = H * (0.1000 + 0.0050 * (masc - 0.5) * 2.0 * mat);
		d.UpperArm = 0.186 * H * (1.0 + 0.02 * (1.0 - mat));
		d.Forearm = 0.146 * H * (1.0 + 0.02 * (1.0 - mat));
		d.HandLen = 0.108 * H * (1.0 + 0.06 * (1.0 - mat));
		double neckVisible = H * (0.020 + 0.015 * mat);
		d.NeckZ = H - d.HeadHeight - neckVisible;
		d.HeadZ = H - 0.56 * d.HeadHeight;
		d.TrunkLen = d.NeckZ - d.HipZ;
		d.SpineZ = d.HipZ + 0.30 * d.TrunkLen;
		d.ChestZ = d.HipZ + 0.62 * d.TrunkLen;
		d.ShoulderZ = d.NeckZ - 0.025 * H;
		d.CrotchZ = d.HipZ - 0.052 * H * (0.85 + 0.15 * mat);
		return d;
	}

	public static HumanBody Build(BodyMeasures bm)
	{
		HumanDims d = Dimensions(bm);
		Rig r = new Rig();
		HumanBody b = new HumanBody { Rig = r, D = d, Measures = bm };
		double H = d.H;
		b.Pelvis = r.Add("Pelvis", null, V3.Zero, 0, A(-180, -180, -180), A(180, 180, 180));
		b.Spine = r.Add("Spine", "Pelvis", new V3(0, 0, d.SpineZ - d.HipZ), 0, A(-45, -20, -30), A(25, 20, 30));
		b.Chest = r.Add("Chest", "Spine", new V3(0, 0, d.ChestZ - d.SpineZ), 0, A(-30, -15, -35), A(15, 15, 35));
		b.Neck = r.Add("Neck", "Chest", new V3(0, 0, d.NeckZ - d.ChestZ), 0, A(-45, -25, -45), A(35, 25, 45));
		b.Head = r.Add("Head", "Neck", new V3(0, 0, d.HeadZ - d.NeckZ), 0, A(-30, -20, -50), A(30, 20, 50));
		double clavX = 0.030 * H;
		for (int s = 0; s < 2; s++)
		{
			bool right = s == 0;
			int side = right ? 1 : -1;
			string sfx = right ? "R" : "L";
			b.Clav[s] = r.Add("Clav" + sfx, "Chest", new V3(side * clavX, 0.006 * H, d.NeckZ - d.ChestZ - 0.012 * H), side, A(-5, -10, -25), A(5, 35, 15));
			b.Shoulder[s] = r.Add("Shoulder" + sfx, "Clav" + sfx, new V3(side * (d.ShoulderHalf - clavX), -0.004 * H, d.ShoulderZ - (d.NeckZ - 0.012 * H)), side, A(-60, -40, -80), A(180, 180, 90));
			b.Elbow[s] = r.Add("Elbow" + sfx, "Shoulder" + sfx, new V3(0, 0, -d.UpperArm), side, A(-5, -5, -80), A(150, 5, 80));
			b.Wrist[s] = r.Add("Wrist" + sfx, "Elbow" + sfx, new V3(0, 0, -d.Forearm), side, A(-70, -25, -5), A(70, 35, 5));
			b.Hip[s] = r.Add("Hip" + sfx, "Pelvis", new V3(side * d.HipHalf, 0, 0), side, A(-25, -30, -45), A(125, 45, 45));
			b.Knee[s] = r.Add("Knee" + sfx, "Hip" + sfx, new V3(0, 0, -d.Thigh), side, A(-150, -4, -10), A(2, 4, 10));
			b.Ankle[s] = r.Add("Ankle" + sfx, "Knee" + sfx, new V3(0, 0, -d.Shank), side, A(-50, -25, -15), A(25, 25, 15));
			b.Toes[s] = r.Add("Toes" + sfx, "Ankle" + sfx, new V3(0, d.FootBallFromAnkle, -(d.AnkleZ - 0.025 * H)), side, A(-5, 0, 0), A(70, 0, 0));
			// markers
			r.AddMarker("FootBottom" + sfx, "Ankle" + sfx, new V3(0, -0.12 * d.FootLen, -d.AnkleZ));
			r.AddMarker("BallBottom" + sfx, "Toes" + sfx, new V3(0, 0, -0.025 * H));
			r.AddMarker("ToeTip" + sfx, "Toes" + sfx, new V3(0, 0.28 * d.FootLen, -0.018 * H));
			r.AddMarker("Grip" + sfx, "Wrist" + sfx, new V3(-side * 0.014 * H, 0.0, -0.46 * d.HandLen));
			r.AddMarker("Fingertip" + sfx, "Wrist" + sfx, new V3(0, 0, -d.HandLen));
			r.AddMarker("Palm" + sfx, "Wrist" + sfx, new V3(-side * 0.012 * H, 0, -0.30 * d.HandLen));
			r.AddMarker("AnklePt" + sfx, "Ankle" + sfx, V3.Zero);
			r.AddMarker("WristPt" + sfx, "Wrist" + sfx, V3.Zero);
			r.AddMarker("Instep" + sfx, "Ankle" + sfx, new V3(0, 0.30 * d.FootLen, -0.45 * d.AnkleZ));
			r.AddMarker("KneeCap" + sfx, "Knee" + sfx, new V3(0, 0.045 * H, 0.0));
			r.AddMarker("Knee" + sfx, "Knee" + sfx, new V3(0, 0.04 * H, 0));
			r.AddMarker("Elbow" + sfx, "Elbow" + sfx, new V3(0, -0.02 * H, 0));
		}
		r.AddMarker("PelvisPt", "Pelvis", V3.Zero);
		r.AddMarker("Eyes", "Head", new V3(0, 0.045 * H, 0.012 * H));
		r.AddMarker("HeadTop", "Head", new V3(0, 0.0, 0.56 * d.HeadHeight));
		r.AddMarker("Crotch", "Pelvis", new V3(0, 0.0, d.CrotchZ - d.HipZ));
		r.AddMarker("Seat", "Pelvis", new V3(0, -0.035 * H, d.CrotchZ - d.HipZ + 0.012 * H));
		r.AddMarker("Mouth", "Head", new V3(0, 0.055 * H, -0.045 * H));
		r.AddMarker("EarR", "Head", new V3(0.040 * H, 0.0, 0.010 * H));
		r.AddMarker("EarL", "Head", new V3(-0.040 * H, 0.0, 0.010 * H));
		r.AddMarker("ChestFront", "Chest", new V3(0, 0.055 * H, 0.0));
		r.AddMarker("Belly", "Spine", new V3(0, 0.060 * H, 0.0));
		return b;
	}

	/// <summary>The marker names that touch the ground in a standing pose.</summary>
	public static readonly string[] FootContacts = { "FootBottomR", "BallBottomR", "ToeTipR", "FootBottomL", "BallBottomL", "ToeTipL" };
}
