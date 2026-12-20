using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Sizes of one animal (metres) after species, size scale and maturity are applied.</summary>
public sealed class AnimalDims
{
	public SpeciesInfo Info;
	public double S;          // linear scale against the typical adult
	public double HeadScale;  // young animals have relatively larger heads
	public double Height;     // withers or standing height
	public double Length;
	public double HipZ;
	public double WithersZ;
	public double Neck;
	public double Head;
	public double Tail;
	public double U1, U2, U3, PawH;       // front leg bones
	public double T1, T2, T3;             // hind leg bones
	public double HalfWidth;
	public double Depth;
}

public sealed class AnimalBody
{
	public Rig Rig;
	public AnimalDims D;
	public FigureAnimalOptions Spec;
	public int Root;
}

public static class AnimalRig
{
	private static double[] A(double a, double b, double c) => new[] { a, b, c };

	public static AnimalDims Dimensions(FigureAnimalOptions spec)
	{
		SpeciesInfo info = AnimalCatalog.Info(spec.Species);
		double mat = M.Clamp(spec.Maturity, 0, 1);
		double youth = 0.42 + 0.58 * M.Smooth(mat);
		AnimalDims d = new AnimalDims { Info = info, S = spec.SizeScale * youth };
		d.HeadScale = 1.0 + 0.30 * (1.0 - mat);
		d.Height = info.Height * d.S;
		d.Length = info.Length * d.S;
		d.Neck = info.NeckLen * d.S;
		d.Head = info.HeadLen * d.S * d.HeadScale;
		d.Tail = info.TailLen * d.S;
		double W = d.Height;
		d.PawH = (info.Hooves ? 0.040 : 0.030) * W;
		d.HipZ = 0.96 * W;
		d.WithersZ = W;
		d.U1 = 0.27 * W;
		d.U2 = 0.32 * W;
		d.U3 = 0.9 * W - d.U1 - d.U2 - d.PawH;
		d.T1 = 0.30 * W;
		d.T2 = 0.31 * W;
		d.T3 = d.HipZ - d.T1 - d.T2 - d.PawH;
		bool quad = info.Family == AnimalFamily.Quadruped;
		d.HalfWidth = quad ? info.Width * d.Height * 0.5 : info.Width * d.S * 0.5;
		d.Depth = quad ? info.Depth * d.Height : info.Depth * d.S;
		if (info.Species == AnimalSpecies.Rabbit)
		{
			d.HipZ = 0.90 * W;
			d.U1 = 0.22 * W; d.U2 = 0.28 * W; d.U3 = 0.9 * W - d.U1 - d.U2 - d.PawH - 0.1 * W;
			d.T1 = 0.34 * W; d.T2 = 0.30 * W; d.T3 = d.HipZ - d.T1 - d.T2 - d.PawH;
		}
		return d;
	}

	public static AnimalBody Build(FigureAnimalOptions spec)
	{
		AnimalDims d = Dimensions(spec);
		AnimalBody b = new AnimalBody { D = d, Spec = spec };
		b.Rig = d.Info.Family == AnimalFamily.Quadruped ? BuildQuadruped(d) : BuildBird(d);
		return b;
	}

	private static Rig BuildQuadruped(AnimalDims d)
	{
		Rig r = new Rig();
		double BL = d.Length;
		double W = d.Height;
		r.Add("Pelvis", null, V3.Zero, 0, A(-180, -180, -180), A(180, 180, 180));
		r.Add("Spine1", "Pelvis", new V3(0, BL * 0.5, 0.012 * W), 0, A(-25, -15, -35), A(25, 15, 35));
		r.Add("Spine2", "Spine1", new V3(0, BL * 0.5, d.WithersZ - d.HipZ - 0.012 * W), 0, A(-25, -15, -35), A(25, 15, 35));
		r.Add("Neck1", "Spine2", new V3(0, 0.05 * BL, 0.0), 0, A(-85, -30, -60), A(85, 30, 60));
		r.Add("Neck2", "Neck1", new V3(0, d.Neck * 0.5, 0), 0, A(-70, -25, -60), A(70, 25, 60));
		r.Add("Head", "Neck2", new V3(0, d.Neck * 0.5, 0), 0, A(-85, -40, -70), A(55, 40, 70));
		r.Add("Tail1", "Pelvis", new V3(0, -0.10 * BL, 0.03 * W), 0, A(-95, -45, -60), A(95, 45, 60));
		r.Add("Tail2", "Tail1", new V3(0, -d.Tail * 0.4, 0), 0, A(-70, -40, -60), A(70, 40, 60));
		r.Add("Tail3", "Tail2", new V3(0, -d.Tail * 0.3, 0), 0, A(-70, -40, -60), A(70, 40, 60));
		for (int s = 0; s < 2; s++)
		{
			string x = s == 0 ? "R" : "L";
			int side = s == 0 ? 1 : -1;
			r.Add("ShoulderF" + x, "Spine2", new V3(side * d.HalfWidth * 0.95, 0.0, -0.10 * W), side, A(-70, -35, -25), A(80, 35, 25));
			r.Add("ElbowF" + x, "ShoulderF" + x, new V3(0, 0, -d.U1), side, A(-145, -6, -10), A(15, 6, 10));
			r.Add("CarpusF" + x, "ElbowF" + x, new V3(0, 0, -d.U2), side, A(-140, -5, -5), A(35, 5, 5));
			r.Add("PawF" + x, "CarpusF" + x, new V3(0, 0, -d.U3), side, A(-40, -5, -5), A(60, 5, 5));
			r.Add("HipH" + x, "Pelvis", new V3(side * d.HalfWidth * 0.95, -0.02 * BL, 0.0), side, A(-40, -35, -25), A(90, 35, 25));
			r.Add("StifleH" + x, "HipH" + x, new V3(0, 0, -d.T1), side, A(-150, -6, -10), A(10, 6, 10));
			r.Add("HockH" + x, "StifleH" + x, new V3(0, 0, -d.T2), side, A(-10, -5, -5), A(150, 5, 5));
			r.Add("PawH" + x, "HockH" + x, new V3(0, 0, -d.T3), side, A(-40, -5, -5), A(60, 5, 5));
			r.AddMarker("PawBottomF" + x, "PawF" + x, new V3(0, 0, -d.PawH));
			r.AddMarker("PawBottomH" + x, "PawH" + x, new V3(0, 0, -d.PawH));
			r.AddMarker("PawFrontF" + x, "PawF" + x, new V3(0, 0.55 * d.PawH, -0.926 * d.PawH));
			r.AddMarker("PawFrontH" + x, "PawH" + x, new V3(0, 0.55 * d.PawH, -0.926 * d.PawH));
			r.AddMarker("PawBackF" + x, "PawF" + x, new V3(0, -0.40 * d.PawH, -0.85 * d.PawH));
			r.AddMarker("PawBackH" + x, "PawH" + x, new V3(0, -0.40 * d.PawH, -0.85 * d.PawH));
			r.AddMarker("PawPtF" + x, "PawF" + x, V3.Zero);
			r.AddMarker("PawPtH" + x, "PawH" + x, V3.Zero);
			r.AddMarker("ElbowPt" + x, "ElbowF" + x, V3.Zero);
			r.AddMarker("CarpusPt" + x, "CarpusF" + x, V3.Zero);
			r.AddMarker("HockPt" + x, "HockH" + x, V3.Zero);
			r.AddMarker("KneePt" + x, "StifleH" + x, V3.Zero);
		}
		r.AddMarker("Nose", "Head", new V3(0, d.Head, -0.02 * d.Head));
		r.AddMarker("Rump", "Pelvis", new V3(0, -0.10 * BL, 0.0));
		r.AddMarker("Chest", "Spine2", new V3(0, 0.02 * BL, -d.Depth * 1.85));
		r.AddMarker("Belly", "Spine1", new V3(0, 0, -d.Depth * 1.66));
		r.AddMarker("PelvisPt", "Pelvis", V3.Zero);
		r.AddMarker("EyeR", "Head", new V3(0.35 * d.HalfWidth, 0.55 * d.Head, 0.30 * d.Head * 0.35));
		return r;
	}

	private static Rig BuildBird(AnimalDims d)
	{
		Rig r = new Rig();
		double L = d.Info.Length * d.S;
		double H = d.Height;
		r.Add("Body", null, V3.Zero, 0, A(-180, -180, -180), A(180, 180, 180));
		r.Add("Chest", "Body", new V3(0, 0.20 * L, 0.0), 0, A(-30, -20, -35), A(30, 20, 35));
		r.Add("Neck1", "Chest", new V3(0, 0.12 * L, 0.0), 0, A(-90, -35, -70), A(90, 35, 70));
		r.Add("Neck2", "Neck1", new V3(0, d.Neck * 0.5, 0), 0, A(-90, -35, -70), A(90, 35, 70));
		r.Add("Head", "Neck2", new V3(0, d.Neck * 0.5, 0), 0, A(-80, -40, -90), A(60, 40, 90));
		r.Add("Tail", "Body", new V3(0, -0.20 * L, 0.0), 0, A(-60, -30, -50), A(60, 30, 50));
		double span = d.Info.WingSpan * d.S;
		double arm = span * 0.5 - 0.5 * d.Info.Width * d.S;
		for (int s = 0; s < 2; s++)
		{
			string x = s == 0 ? "R" : "L";
			int side = s == 0 ? 1 : -1;
			r.Add("WShoulder" + x, "Chest", new V3(side * d.Info.Width * d.S * 0.45, 0.0, 0.25 * d.Info.Depth * d.S), side, A(-80, -70, -140), A(80, 100, 60));
			r.Add("WElbow" + x, "WShoulder" + x, new V3(side * 0, 0, 0) + new V3(0, 0, 0), side, A(-60, -60, -170), A(60, 60, 170));
			r.Add("WWrist" + x, "WElbow" + x, new V3(0, 0, 0), side, A(-60, -60, -170), A(60, 60, 170));
			r.Add("WTip" + x, "WWrist" + x, new V3(0, 0, 0), side, A(0, 0, 0), A(0, 0, 0));
			// the wing bones lie along the side axis: offsets are set along X below
			Joint e = r.Joints[r.Index("WElbow" + x)];
			e.Offset = new V3(side * arm * 0.38, 0, 0);
			Joint wr = r.Joints[r.Index("WWrist" + x)];
			wr.Offset = new V3(side * arm * 0.30, 0, 0);
			Joint tp = r.Joints[r.Index("WTip" + x)];
			tp.Offset = new V3(side * arm * 0.32, 0, 0);
			r.Add("HipB" + x, "Body", new V3(side * d.Info.Width * d.S * 0.35, -0.02 * L, -0.30 * d.Info.Depth * d.S), side, A(-100, -40, -40), A(100, 40, 40));
			double thigh = H * 0.12, tib = H * 0.23, tars = H * 0.19;
			r.Add("KneeB" + x, "HipB" + x, new V3(0, 0, -thigh), side, A(-150, -10, -10), A(10, 10, 10));
			r.Add("AnkleB" + x, "KneeB" + x, new V3(0, 0, -tib), side, A(-10, -10, -10), A(150, 10, 10));
			r.Add("ToeB" + x, "AnkleB" + x, new V3(0, 0, -tars), side, A(-60, -5, -5), A(70, 5, 5));
			r.AddMarker("FootBottom" + x, "ToeB" + x, new V3(0, 0, -0.004 * H));
			r.AddMarker("ToeFront" + x, "ToeB" + x, new V3(0, 0.18 * H * 0.4, -0.004 * H));
			r.AddMarker("TarsusPt" + x, "ToeB" + x, V3.Zero);
		}
		r.AddMarker("Beak", "Head", new V3(0, d.Head * 1.0, 0));
		r.AddMarker("BodyPt", "Body", V3.Zero);
		return r;
	}
}
