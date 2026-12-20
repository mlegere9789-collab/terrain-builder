using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

internal sealed class MesherOptions
{
	public int Seg = 12;

	public double Spacing = 0.07;

	public bool Fingers;

	public bool Face = true;

	public bool Ears = true;

	public bool Bare;

	public int CapSteps = 3;

	public int HeadSeg = 16;

	public int HeadRings = 18;
}

internal static class HumanMesher
{
	private const double Rho = 1010.0;

	private static MesherOptions OptionsFor(FigureDetail d, double H, bool bare)
	{
		double k = H / 1.75;
		switch (d)
		{
		case FigureDetail.Low:
			return new MesherOptions { Seg = 8, Spacing = 0.13 * k, Fingers = false, Face = false, Ears = false, Bare = bare, CapSteps = 2, HeadSeg = 8, HeadRings = 8 };
		case FigureDetail.High:
			return new MesherOptions { Seg = 16, Spacing = 0.035 * k, Fingers = true, Face = true, Ears = true, Bare = bare, CapSteps = 4, HeadSeg = 28, HeadRings = 30 };
		default:
			return new MesherOptions { Seg = 12, Spacing = 0.07 * k, Fingers = false, Face = true, Ears = true, Bare = bare, CapSteps = 3, HeadSeg = 20, HeadRings = 20 };
		}
	}

	private static V3[] AxesXY(Q q) => new[] { q.Rotate(V3.UnitX), q.Rotate(V3.UnitY) };

	private static V3[] AxesXZ(Q q) => new[] { q.Rotate(V3.UnitX), q.Rotate(V3.UnitZ) };

	/// <summary>Mean cross-section scale factors that make the body volume equal mass / density.</summary>
	internal sealed class Shape
	{
		public Profile Torso, Arm, Leg, Neck, Hand, Foot;
		public double TorsoLen, ArmLen, LegLen;
		public double FTorso = 1, FLimb = 1, G = 1;
		public double Maleness;
		public double HeadW, HeadL, HeadH;
	}

	internal static Shape ShapeFor(HumanBody b)
	{
		HumanDims d = b.D;
		BodyMeasures bm = b.Measures;
		double H = d.H;
		double mat = bm.Maturity;
		double m = (bm.Masculinity - 0.5) * 2.0 * M.Smooth((bm.Age - 10.0) / 7.0);
		Shape sh = new Shape { Maleness = m };
		// torso, in units of H (adult male reference, median build)
		Profile torso = new Profile(
			0.00, 0.060, 0.050,
			0.07, 0.085, 0.056,
			0.14, 0.098, 0.058,
			0.26, 0.090, 0.056,
			0.38, 0.083, 0.051,
			0.52, 0.088, 0.055,
			0.64, 0.095, 0.062,
			0.82, 0.098, 0.060,
			0.93, 0.090, 0.050,
			1.00, 0.066, 0.044);
		// sex shaping (broader shoulders and narrower hips for men, the reverse for women) and the rounder trunk of children
		double belly = 1.0 + 0.12 * (1.0 - mat);
		torso = torso.Shaped(
			s => 1.0 + m * (0.055 * Gauss(s, 0.85, 0.2) - 0.06 * Gauss(s, 0.2, 0.15)),
			s => 1.0 + 0.05 * m * Gauss(s, 0.65, 0.15) + 0.10 * Math.Max(0, -m) * Gauss(s, 0.68, 0.10) + (belly - 1.0) * Gauss(s, 0.40, 0.2));
		sh.Torso = torso.Scaled(H, H, 1.0);
		sh.Arm = new Profile(
			0.00, 0.031, 0.030,
			0.15, 0.029, 0.028,
			0.40, 0.0255, 0.0245,
			0.559, 0.0215, 0.021,
			0.66, 0.0235, 0.0225,
			0.85, 0.0170, 0.0145,
			1.00, 0.0150, 0.0115).Scaled(H, H, 1.0);
		sh.Leg = new Profile(
			0.00, 0.058, 0.056,
			0.12, 0.0585, 0.056,
			0.30, 0.0510, 0.0495,
			0.505, 0.0360, 0.0370,
			0.62, 0.0385, 0.0405,
			0.85, 0.0245, 0.0235,
			1.00, 0.0200, 0.0205).Scaled(H, H, 1.0);
		sh.Neck = new Profile(0.0, 0.0345, 0.0345, 0.5, 0.0305, 0.0320, 1.0, 0.0285, 0.0305).Scaled(H, H, 1.0 - 0.10 * (1.0 - mat));
		sh.Hand = new Profile(
			0.00, 0.0150, 0.0115,
			0.30, 0.0215, 0.0105,
			0.55, 0.0240, 0.0100,
			0.80, 0.0195, 0.0085,
			1.00, 0.0120, 0.0060).Scaled(H, H, 1.0);
		sh.HeadH = d.HeadHeight;
		sh.HeadW = 0.67 * d.HeadHeight * (1.0 + 0.04 * (1.0 - mat));
		sh.HeadL = 0.85 * d.HeadHeight;
		sh.TorsoLen = d.NeckZ - d.CrotchZ;
		sh.ArmLen = d.UpperArm + d.Forearm;
		sh.LegLen = d.Thigh + d.Shank;
		// calibrate: sum of volumes = mass / density
		double vTorso = sh.Torso.MeanArea() * sh.TorsoLen;
		double vArm = 2 * sh.Arm.MeanArea() * sh.ArmLen;
		double vLeg = 2 * sh.Leg.MeanArea() * sh.LegLen;
		double vFixed = Math.PI / 6.0 * sh.HeadW * sh.HeadL * sh.HeadH * 0.92
			+ sh.Neck.MeanArea() * (d.HeadZ - d.NeckZ)
			+ 2 * sh.Hand.MeanArea() * d.HandLen
			+ 2 * 0.55 * Math.PI * 0.030 * H * 0.020 * H * d.FootLen * 0.7;
		double target = bm.Mass / Rho;
		double lo = 0.2, hi = 4.0;
		for (int i = 0; i < 60; i++)
		{
			double g = 0.5 * (lo + hi);
			double fTor = Math.Pow(g, 0.70), fLim = Math.Pow(g, 0.45);
			double v = vTorso * fTor * fTor + (vArm + vLeg) * fLim * fLim + vFixed;
			if (v > target)
			{
				hi = g;
			}
			else
			{
				lo = g;
			}
		}
		sh.G = 0.5 * (lo + hi);
		sh.FTorso = Math.Pow(sh.G, 0.70);
		sh.FLimb = Math.Pow(sh.G, 0.45);
		return sh;
	}

	private static double Gauss(double x, double mu, double sigma)
	{
		double z = (x - mu) / sigma;
		return Math.Exp(-0.5 * z * z);
	}

	public static FigureMesh Mesh(HumanBody body, WorldPose w, FigurePersonOptions spec, FigureDetail detail, IList<Prop> props, bool bare, ActivityResult act = null)
	{
		HumanDims d = body.D;
		double H = d.H;
		BodyMeasures bm = body.Measures;
		MesherOptions o = OptionsFor(detail, H, bare);
		PersonLook look = PersonLook.From(spec);
		Shape sh = ShapeFor(body);
		MeshBuilder mb = new MeshBuilder();
		int mSkin = mb.Material("Skin", look.Skin, 0.62);
		int mHair = mb.Material("Hair", look.Hair, 0.8);
		int mUnder = mb.Material("Underwear", look.Underwear, 0.85);
		int mTop = mb.Material("Top", look.Top, 0.85);
		int mBottom = mb.Material("Bottom", look.Bottom, 0.85);
		bool hasTop = !bare && spec.Top != FigureTop.None;
		bool dress = !bare && spec.Top == FigureTop.Dress;
		bool hasBottom = !bare && spec.Bottom != FigureBottom.None && !dress;
		int seg = o.Seg;
		Rig rig = body.Rig;
		// ---------- torso ----------
		{
			double ext = 0.02 * H;
			V3 crotch = w.Point(body.Pelvis, new V3(0, 0, d.CrotchZ - d.HipZ));
			V3 top = w.Point(body.Neck, new V3(0, 0, 0.0));
			V3[] pts = { crotch, w.Pos[body.Pelvis], w.Pos[body.Spine], w.Pos[body.Chest], top };
			Q[] rots = { w.Rot[body.Pelvis], w.Rot[body.Pelvis], Bis(w, body.Pelvis, body.Spine), Bis(w, body.Spine, body.Chest), Bis(w, body.Chest, body.Neck) };
			Profile prof = sh.Torso.Scaled(sh.FTorso, sh.FTorso, 1.0);
			List<Zone> zones = new List<Zone>();
			double hem = spec.Top == FigureTop.Jacket ? 0.20 : 0.30;
			if (dress)
			{
				zones.Add(new Zone(0, 0.93, mTop, 1.03));
				zones.Add(new Zone(0.93, 1.0, mSkin));
			}
			else
			{
				int lower = hasBottom ? mBottom : mUnder;
				zones.Add(new Zone(0, hem, lower, hasBottom ? 1.03 : 1.015));
				int upper = hasTop ? mTop : mUnder;
				double mul = spec.Top == FigureTop.Jacket ? 1.07 : (hasTop ? 1.035 : 1.012);
				zones.Add(new Zone(hem, 0.93, upper, mul));
				zones.Add(new Zone(0.93, 1.0, hasTop ? mTop : mUnder, hasTop ? 1.035 : 1.012));
			}
			// when the vest is a plain underlayer keep the top skin tone away: the neck tube covers the join
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, o.Spacing, zones, AxesXY, out double[] sOf, out int[] zOf);
			V3 upDir = w.Rot[body.Chest].Rotate(V3.UnitZ);
			rings = Sweeper.RoundEnds(rings, w.Rot[body.Pelvis].Rotate(V3.UnitZ), upDir, 0.035 * H, 0.030 * H, o.CapSteps + 1, out V3? a0, out V3? a1);
			int pad = o.CapSteps;
			Func<int, int, int> mat = (i, k) =>
			{
				int idx = i - pad;
				idx = M.Clamp(idx + 1, 0, zOf.Length - 1);
				int z = zOf[idx];
				return z >= 0 ? zones[z].Material : mSkin;
			};
			mb.Tube("Torso", rings, seg, mat, true, true, a0, a1);
		}
		// ---------- neck ----------
		{
			V3 p0 = w.Pos[body.Neck] - w.Rot[body.Neck].Rotate(V3.UnitZ) * (0.03 * H);
			V3 p1 = w.Pos[body.Head] + w.Rot[body.Head].Rotate(V3.UnitZ) * (0.02 * H);
			V3[] pts = { p0, w.Pos[body.Neck], w.Pos[body.Head], p1 };
			Q[] rots = { w.Rot[body.Neck], w.Rot[body.Neck], Bis(w, body.Neck, body.Head), w.Rot[body.Head] };
			Profile prof = sh.Neck.Scaled(sh.FTorso, sh.FTorso, 1.0);
			List<Zone> zones = null;
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, o.Spacing, zones, AxesXY, out double[] sOf, out int[] zOf);
			mb.Tube("Neck", rings, seg, (i, k) => mSkin, true, true);
		}
		// ---------- head ----------
		HeadParts(mb, body, w, sh, spec, look, o, mSkin, mHair, bm);
		// ---------- arms and hands ----------
		for (int s = 0; s < 2; s++)
		{
			int sh0 = body.Shoulder[s], el = body.Elbow[s], wr = body.Wrist[s];
			V3 end = w.Pos[wr];
			V3[] pts = { w.Pos[sh0], w.Pos[el], end };
			Q[] rots = { w.Rot[sh0], Bis(w, sh0, el), w.Rot[el] };
			Profile prof = sh.Arm.Scaled(sh.FLimb, sh.FLimb, 1.0);
			List<Zone> zones = new List<Zone>();
			double sleeve = 0;
			if (hasTop)
			{
				switch (spec.Top)
				{
				case FigureTop.TShirt:
					sleeve = 0.30;
					break;
				case FigureTop.LongSleeve:
				case FigureTop.Jacket:
					sleeve = 0.97;
					break;
				case FigureTop.Dress:
					sleeve = 0.20;
					break;
				}
			}
			else if (dress)
			{
				sleeve = 0.20;
			}
			if (sleeve > 0)
			{
				zones.Add(new Zone(0, sleeve, mTop, spec.Top == FigureTop.Jacket ? 1.07 : 1.04));
				zones.Add(new Zone(sleeve, 1.0, mSkin));
			}
			else
			{
				zones.Add(new Zone(0, 1.0, mSkin));
			}
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, o.Spacing, zones, AxesXY, out double[] sOf, out int[] zOf);
			V3 outward = (w.Pos[wr] - w.Pos[el]).Normalized();
			rings = Sweeper.RoundEnds(rings, (w.Pos[el] - w.Pos[sh0]).Normalized(), outward, 0.022 * H, 0.0, o.CapSteps + 1, out V3? a0, out V3? a1);
			int pad = o.CapSteps;
			mb.Tube(s == 0 ? "ArmR" : "ArmL", rings, seg, (i, k) =>
			{
				int idx = M.Clamp(i - pad + 1, 0, zOf.Length - 1);
				int z = zOf[idx];
				return z >= 0 ? zones[z].Material : mSkin;
			}, true, true, a0, a1);
			Hand(mb, body, w, sh, o, s, mSkin, act == null ? 0.25 : act.Curl[s], act != null && act.IndexOut[s]);
		}
		// ---------- legs and feet ----------
		for (int s = 0; s < 2; s++)
		{
			int hip = body.Hip[s], kn = body.Knee[s], an = body.Ankle[s];
			V3[] pts = { w.Pos[hip], w.Pos[kn], w.Pos[an] };
			Q[] rots = { w.Rot[hip], Bis(w, hip, kn), w.Rot[kn] };
			Profile prof = sh.Leg.Scaled(sh.FLimb, sh.FLimb, 1.0);
			List<Zone> zones = new List<Zone>();
			if (hasBottom && spec.Bottom == FigureBottom.Trousers)
			{
				zones.Add(new Zone(0, 0.965, mBottom, 1.035));
				zones.Add(new Zone(0.965, 1.0, mSkin));
			}
			else if (hasBottom && spec.Bottom == FigureBottom.Shorts)
			{
				zones.Add(new Zone(0, 0.40, mBottom, 1.04));
				zones.Add(new Zone(0.40, 1.0, mSkin));
			}
			else
			{
				zones.Add(new Zone(0, 1.0, mSkin));
			}
			bool boots = !bare && spec.Shoes == FigureShoes.Boots;
			if (boots)
			{
				int mShoe = mb.Material("Shoes", look.Shoes, 0.6);
				List<Zone> z2 = new List<Zone>();
				foreach (Zone z in zones)
				{
					if (z.S1 <= 0.78)
					{
						z2.Add(z);
					}
					else if (z.S0 < 0.78)
					{
						z2.Add(new Zone(z.S0, 0.78, z.Material, z.Mul));
					}
				}
				z2.Add(new Zone(0.78, 1.0, mShoe, 1.10));
				zones = z2;
			}
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, o.Spacing, zones, AxesXY, out double[] sOf, out int[] zOf);
			V3 fwd = (w.Pos[an] - w.Pos[kn]).Normalized();
			rings = Sweeper.RoundEnds(rings, (w.Pos[kn] - w.Pos[hip]).Normalized(), fwd, 0.030 * H, 0.0, o.CapSteps + 1, out V3? a0, out V3? a1);
			int pad = o.CapSteps;
			mb.Tube(s == 0 ? "LegR" : "LegL", rings, seg, (i, k) =>
			{
				int idx = M.Clamp(i - pad + 1, 0, zOf.Length - 1);
				int z = zOf[idx];
				return z >= 0 ? zones[z].Material : mSkin;
			}, true, true, a0, a1);
			Foot(mb, body, w, o, spec, look, s, mSkin, bare);
		}
		// ---------- skirt ----------
		if (!bare && (spec.Bottom == FigureBottom.Skirt || dress))
		{
			Skirt(mb, body, w, o, dress ? mTop : mBottom, sh);
		}
		// ---------- accessories ----------
		if (!bare)
		{
			Accessories(mb, body, w, spec, look, o);
		}
		if (props != null)
		{
			foreach (Prop p in props)
			{
				PropMeshes.Add(mb, p, seg);
			}
		}
		return mb.Build();
	}

	private static Q Bis(WorldPose w, int a, int b) => Q.Slerp(w.Rot[a], w.Rot[b], 0.5);

	// ------------------------------------------------------------------ head
	private static void HeadParts(MeshBuilder mb, HumanBody body, WorldPose w, Shape sh, FigurePersonOptions spec, PersonLook look, MesherOptions o, int mSkin, int mHair, BodyMeasures bm)
	{
		HumanDims d = body.D;
		double H = d.H;
		double HH = sh.HeadH;
		Q hq = w.Rot[body.Head];
		V3 hp = w.Pos[body.Head];
		V3 X = hq.Rotate(V3.UnitX), Y = hq.Rotate(V3.UnitY), Z = hq.Rotate(V3.UnitZ);
		double mat = bm.Maturity;
		double chinZ = -0.44 * HH;
		double age = bm.Age;
		double ageFeat = 0.5 + 0.5 * mat;
		double[] ks = { 0.00, 0.06, 0.15, 0.30, 0.45, 0.60, 0.75, 0.88, 0.96, 1.00 };
		double[] kax = { 0.12, 0.55, 0.80, 0.92, 0.98, 1.00, 0.95, 0.78, 0.45, 0.0 };
		double[] kay = { 0.10, 0.50, 0.62, 0.72, 0.86, 1.00, 0.98, 0.86, 0.55, 0.0 };
		double[] kyc = { 0.040, 0.030, 0.020, 0.012, 0.005, 0.000, -0.004, -0.006, -0.006, -0.006 };
		int n = o.HeadRings;
		List<Ring> rings = new List<Ring>();
		for (int i = 1; i < n; i++)
		{
			double s = (double)i / n;
			double ax = M.Table(ks, kax, s) * sh.HeadW * 0.5;
			double ay = M.Table(ks, kay, s) * sh.HeadL * 0.5;
			double yc = M.Table(ks, kyc, s) * H;
			double z = chinZ + s * HH;
			double sc = s;
			Func<double, double> shape = null;
			if (o.Face)
			{
				shape = phi =>
				{
					double f = 1.0;
					double front = Math.Exp(-0.5 * Sq((M.WrapPi(phi - Math.PI / 2)) / 0.26));
					double wide = Math.Exp(-0.5 * Sq((M.WrapPi(phi - Math.PI / 2)) / 0.75));
					double mid = Math.Exp(-0.5 * Sq((M.WrapPi(phi - Math.PI / 2)) / 0.45));
					f += 0.20 * ageFeat * front * Gauss(sc, 0.345, 0.055);         // nose
					f += 0.045 * wide * Gauss(sc, 0.57, 0.035);                   // brow
					f += 0.050 * ageFeat * mid * Gauss(sc, 0.20, 0.03);           // lips
					f += 0.060 * mid * Gauss(sc, 0.04, 0.04);                     // chin
					f += 0.030 * Math.Exp(-0.5 * Sq((Math.Abs(M.WrapPi(phi - Math.PI / 2)) - 0.9) / 0.25)) * Gauss(sc, 0.38, 0.07); // cheek bones
					f -= 0.040 * Math.Exp(-0.5 * Sq((Math.Abs(M.WrapPi(phi - Math.PI / 2)) - 0.35) / 0.18)) * Gauss(sc, 0.53, 0.03); // eye hollows
					return f;
				};
			}
			rings.Add(new Ring { C = hp + Y * yc + Z * z, Ex = X, Ey = Y, Ax = ax, Ay = ay, Shape = shape });
		}
		V3 chinApex = hp + Y * (0.040 * H) + Z * chinZ;
		V3 crownApex = hp + Y * (-0.006 * H) + Z * (chinZ + HH);
		mb.Tube("Head", rings, o.HeadSeg, (i, k) => mSkin, true, true, chinApex, crownApex);
		// eyes
		if (o.Face && (o.Seg >= 12))
		{
			double ez = chinZ + 0.53 * HH;
			double ex = 0.0185 * H * (0.9 + 0.1 * mat);
			double er = 0.0072 * H * (1.0 + 0.25 * (1.0 - mat));
			double ey = M.Table(ks, kyc, 0.53) * H + M.Table(ks, kay, 0.53) * sh.HeadL * 0.5 - 0.0100 * H * (1.0 + 0.25 * (1.0 - mat));
			int mEye = mb.Material("EyeWhite", 0xF1EEE8, 0.2);
			int mIris = mb.Material("Iris", look.Eye, 0.2);
			for (int sd = -1; sd <= 1; sd += 2)
			{
				V3 c = hp + X * (sd * ex) + Y * ey + Z * ez;
				PropMeshes.Ellipsoid(mb, sd > 0 ? "EyeR" : "EyeL", c, hq, er, er, er, mEye, 10, 6);
				PropMeshes.Ellipsoid(mb, sd > 0 ? "IrisR" : "IrisL", c + Y * (er * 0.78), hq, er * 0.52, er * 0.28, er * 0.52, mIris, 8, 4);
			}
		}
		if (o.Ears)
		{
			double ez = chinZ + 0.50 * HH;
			double ex = sh.HeadW * 0.5 * 0.98;
			double ey = M.Table(ks, kyc, 0.5) * H - 0.004 * H;
			for (int sd = -1; sd <= 1; sd += 2)
			{
				V3 c = hp + X * (sd * ex) + Y * ey + Z * ez;
				PropMeshes.Ellipsoid(mb, sd > 0 ? "EarR" : "EarL", c, hq * Q.RotZ(sd * -0.25), 0.0055 * H, 0.0155 * H, 0.0275 * H * (0.7 + 0.3 * mat), mSkin, 8, 5);
			}
		}
		Hair(mb, body, w, sh, spec, look, o, mHair, ks, kax, kay, kyc, hp, X, Y, Z, chinZ);
	}

	private static double Sq(double v) => v * v;

	private static void Hair(MeshBuilder mb, HumanBody body, WorldPose w, Shape sh, FigurePersonOptions spec, PersonLook look, MesherOptions o, int mHair, double[] ks, double[] kax, double[] kay, double[] kyc, V3 hp, V3 X, V3 Y, V3 Z, double chinZ)
	{
		FigureHairStyle style = spec.HairStyle;
		if (style == FigureHairStyle.Bald)
		{
			return;
		}
		double H = body.D.H;
		double HH = sh.HeadH;
		double thick = style == FigureHairStyle.Buzz ? 0.0025 * H / 0.0175 * 0.7 : (style == FigureHairStyle.Short ? 0.010 * H : (style == FigureHairStyle.Curly ? 0.026 * H : 0.015 * H));
		thick = style == FigureHairStyle.Buzz ? 0.0035 * H : thick;
		int n = Math.Max(6, o.HeadRings * 2 / 3);
		List<Ring> rings = new List<Ring>();
		// hair covers the upper head; the face part of the ring is pulled inside the skull so only the back and top show
		double s0 = 0.42;
		for (int i = 0; i <= n; i++)
		{
			double s = s0 + (0.995 - s0) * i / n;
			double ax = M.Table(ks, kax, s) * sh.HeadW * 0.5;
			double ay = M.Table(ks, kay, s) * sh.HeadL * 0.5;
			double yc = M.Table(ks, kyc, s) * H;
			double z = chinZ + s * HH;
			double sc = s;
			Func<double, double> shape = phi =>
			{
				double dir = Math.Sin(phi); // +1 at the face
				// the lower edge of the hair: low at the back of the neck, above the ears at the sides, at the hairline in front
				double lowEdge = 0.40 + 0.22 * Math.Pow((dir + 1.0) * 0.5, 0.7);
				double frontCover = M.Smooth((sc - 0.70) / 0.10);
				double t = thick * (dir > 0.25 ? frontCover : 1.0);
				double gain = style == FigureHairStyle.Curly ? 1.0 + 0.06 * Math.Sin(7 * phi + 11 * sc) : 1.0;
				double r = 1.0 + (t * gain) / Math.Max(ax, 0.01);
				if ((dir > 0.25 && sc < 0.72) || sc < lowEdge)
				{
					r = 0.985;
				}
				double faceInside = 0.0;
				return r + faceInside;
			};
			rings.Add(new Ring { C = hp + Y * yc + Z * z, Ex = X, Ey = Y, Ax = ax, Ay = ay, Shape = shape });
		}
		V3 apex = hp + Y * (-0.006 * H) + Z * (chinZ + HH + 0.3 * thick);
		mb.Tube("Hair", rings, o.HeadSeg, (i, k) => mHair, true, true, null, apex);
		// extra masses
		double back = -(sh.HeadL * 0.5) + M.Table(ks, kyc, 0.6) * H;
		if (style == FigureHairStyle.Long)
		{
			// a curtain down the back of the neck to the shoulder blades
			V3 a = hp + Y * (-0.032 * H) + Z * (chinZ + 0.55 * HH);
			V3 b = w.Pos[body.Neck] + w.Rot[body.Chest].Rotate(new V3(0, -0.050 * H, -0.02 * H));
			V3 c = w.Pos[body.Chest] + w.Rot[body.Chest].Rotate(new V3(0, -0.062 * H, 0.03 * H));
			Chain(mb, "HairLong", new[] { a, b, c }, new[] { w.Rot[body.Head], w.Rot[body.Neck], w.Rot[body.Chest] }, new[] { 0.062 * H, 0.060 * H, 0.052 * H }, new[] { 0.026 * H, 0.020 * H, 0.016 * H }, mHair, o.Seg, o.Spacing, 0.02 * H);
		}
		else if (style == FigureHairStyle.Ponytail)
		{
			V3 a = hp + Y * (-0.045 * H) + Z * (chinZ + 0.72 * HH);
			V3 b = a + Y * (-0.040 * H) + Z * (-0.030 * H);
			V3 c = b + Y * (-0.015 * H) + Z * (-0.085 * H);
			Chain(mb, "Ponytail", new[] { a, b, c }, new[] { w.Rot[body.Head], w.Rot[body.Head], w.Rot[body.Neck] }, new[] { 0.014 * H, 0.020 * H, 0.012 * H }, new[] { 0.014 * H, 0.020 * H, 0.012 * H }, mHair, Math.Max(8, o.Seg - 2), o.Spacing, 0.012 * H);
		}
		else if (style == FigureHairStyle.Bun)
		{
			V3 c = hp + Y * (-0.040 * H) + Z * (chinZ + 0.93 * HH);
			PropMeshes.Ellipsoid(mb, "Bun", c, w.Rot[body.Head], 0.026 * H, 0.026 * H, 0.022 * H, mHair, Math.Max(8, o.Seg - 2), 6);
		}
		else if (style == FigureHairStyle.Medium)
		{
			V3 a = hp + Y * (-0.030 * H) + Z * (chinZ + 0.45 * HH);
			V3 b = hp + Y * (-0.032 * H) + Z * (chinZ + 0.18 * HH);
			Chain(mb, "HairMedium", new[] { a, b }, new[] { w.Rot[body.Head], w.Rot[body.Head] }, new[] { 0.068 * H, 0.060 * H }, new[] { 0.020 * H, 0.018 * H }, mHair, o.Seg, o.Spacing, 0.015 * H);
		}
	}

	/// <summary>A short tube along given points with elliptical sections (hair masses, straps).</summary>
	private static void Chain(MeshBuilder mb, string name, V3[] pts, Q[] rots, double[] ax, double[] ay, int mat, int seg, double spacing, double round)
	{
		double[] s = new double[ax.Length];
		double[] sx = new double[ax.Length * 3];
		for (int i = 0; i < ax.Length; i++)
		{
			sx[i * 3] = (double)i / (ax.Length - 1);
			sx[i * 3 + 1] = ax[i];
			sx[i * 3 + 2] = ay[i];
		}
		Profile prof = new Profile(sx);
		List<Ring> rings = Sweeper.Rings(pts, rots, prof, spacing, null, AxesXY, out double[] sOf, out int[] zOf);
		V3 d0 = (pts[1] - pts[0]).Normalized();
		V3 d1 = (pts[pts.Length - 1] - pts[pts.Length - 2]).Normalized();
		rings = Sweeper.RoundEnds(rings, d0, d1, round, round, 3, out V3? a0, out V3? a1);
		mb.Tube(name, rings, seg, (i, k) => mat, true, true, a0, a1);
	}

	// ------------------------------------------------------------------ hands
	private static void Hand(MeshBuilder mb, HumanBody body, WorldPose w, Shape sh, MesherOptions o, int s, int mSkin, double curl, bool indexOut)
	{
		HumanDims d = body.D;
		double H = d.H;
		int wr = body.Wrist[s];
		Q q = w.Rot[wr];
		V3 p = w.Pos[wr];
		double HL = d.HandLen;
		int side = s == 0 ? 1 : -1;
		V3 down = q.Rotate(-V3.UnitZ);
		V3 wide = q.Rotate(V3.UnitY);               // thumb side to little-finger side
		V3 palmN = q.Rotate(new V3(-side, 0, 0));   // out of the palm
		Func<Q, V3[]> axes = qq => new[] { qq.Rotate(V3.UnitY), qq.Rotate(new V3(-side, 0, 0)) };
		double fingerCurl = indexOut ? Math.Max(curl, 0.9) : curl;
		double th1 = fingerCurl * 62.0 * M.Deg, th2 = fingerCurl * 78.0 * M.Deg;
		V3 knuckle = p + down * (0.52 * HL);
		string nm = s == 0 ? "HandR" : "HandL";
		Q[] qs;
		if (o.Fingers)
		{
			// palm only; each finger is its own tube
			V3[] pp = { p - down * (0.04 * HL), p, p + down * (0.26 * HL), knuckle };
			Profile palm = new Profile(0.0, 0.0150 * H, 0.0115 * H, 0.45, 0.0215 * H, 0.0105 * H, 1.0, 0.0240 * H, 0.0100 * H);
			qs = new[] { q, q, q, q };
			List<Ring> pr = Sweeper.Rings(pp, qs, palm, o.Spacing * 0.7, null, axes, out double[] so1, out int[] zo1);
			pr = Sweeper.RoundEnds(pr, -down, down, 0.012 * H, 0.0, 3, out V3? a0, out V3? a1);
			mb.Tube(nm, pr, Math.Max(8, o.Seg - 2), (i, k) => mSkin, true, true, a0, a1);
		}
		else
		{
			V3 d1 = down * Math.Cos(th1) + palmN * Math.Sin(th1);
			V3 d2 = down * Math.Cos(th1 + th2) + palmN * Math.Sin(th1 + th2);
			V3 k1 = knuckle + d1 * (0.24 * HL);
			V3 k2 = k1 + d2 * (0.24 * HL);
			V3[] pp = { p - down * (0.04 * HL), p, p + down * (0.26 * HL), knuckle, k1, k2 };
			double L0 = 0.04 * HL + 0.52 * HL;
			double tot = L0 + 0.48 * HL;
			Profile mit = new Profile(
				0.00, 0.0150 * H, 0.0115 * H,
				L0 * 0.55 / tot, 0.0215 * H, 0.0105 * H,
				L0 / tot, 0.0240 * H, 0.0100 * H,
				(L0 + 0.24 * HL) / tot, 0.0200 * H, 0.0092 * H,
				1.0, 0.0125 * H, 0.0068 * H);
			qs = new[] { q, q, q, q, q, q };
			List<Ring> hr = Sweeper.Rings(pp, qs, mit, o.Spacing * 0.6, null, axes, out double[] so2, out int[] zo2);
			hr = Sweeper.RoundEnds(hr, -down, (k2 - k1).Normalized(), 0.012 * H, 0.010 * H, 3, out V3? b0, out V3? b1);
			mb.Tube(nm, hr, Math.Max(8, o.Seg - 2), (i, k) => mSkin, true, true, b0, b1);
		}
		// thumb
		double tc = M.Clamp(curl, 0, 1);
		V3 t0 = p + down * (0.18 * HL) + wide * (0.021 * H);
		V3 dirA = (down * 0.55 + wide * 0.55).Normalized();
		V3 t1 = t0 + dirA * (0.26 * HL);
		V3 dirB = (down * 0.75 + wide * 0.3).Normalized();
		dirB = (dirB * Math.Cos(tc * 55.0 * M.Deg) + palmN * Math.Sin(tc * 55.0 * M.Deg) - wide * (0.35 * tc)).Normalized();
		V3 t2 = t1 + dirB * (0.22 * HL);
		Chain(mb, s == 0 ? "ThumbR" : "ThumbL", new[] { t0, t1, t2 }, new[] { q, q, q }, new[] { 0.0105 * H, 0.0092 * H, 0.0078 * H }, new[] { 0.0100 * H, 0.0088 * H, 0.0074 * H }, mSkin, 8, o.Spacing, 0.0065 * H);
		if (o.Fingers)
		{
			double[] yf = { 0.8, 0.27, -0.27, -0.8 };
			double[] lens = { 0.98, 1.0, 0.94, 0.80 };
			for (int f = 0; f < 4; f++)
			{
				V3 b0 = knuckle + wide * (yf[f] * 0.0185 * H);
				double L = lens[f] * 0.46 * HL;
				double c0 = (f == 0 && indexOut) ? 0.0 : (indexOut ? 0.95 : curl);
				V3 e1 = down * Math.Cos(c0 * 62.0 * M.Deg) + palmN * Math.Sin(c0 * 62.0 * M.Deg);
				V3 e2 = down * Math.Cos(c0 * 140.0 * M.Deg) + palmN * Math.Sin(c0 * 140.0 * M.Deg);
				V3 e3 = down * Math.Cos(c0 * 200.0 * M.Deg) + palmN * Math.Sin(c0 * 200.0 * M.Deg);
				V3 b1 = b0 + e1 * (L * 0.45);
				V3 b2 = b1 + e2 * (L * 0.32);
				V3 b3 = b2 + e3 * (L * 0.23);
				double r = 0.0078 * H * (f == 3 ? 0.85 : 1.0);
				Chain(mb, "Finger" + f + (s == 0 ? "R" : "L"), new[] { b0, b1, b2, b3 }, new[] { q, q, q, q }, new[] { r, r * 0.95, r * 0.88, r * 0.78 }, new[] { r * 0.95, r * 0.9, r * 0.84, r * 0.75 }, mSkin, 8, o.Spacing, r * 0.8);
			}
		}
		else if (indexOut)
		{
			V3 b0 = knuckle + wide * (0.0150 * H);
			V3 b1 = b0 + down * (0.46 * HL * 0.98);
			double r = 0.0076 * H;
			Chain(mb, "IndexFinger" + (s == 0 ? "R" : "L"), new[] { b0 - down * (0.03 * HL), b1 }, new[] { q, q }, new[] { r, r * 0.8 }, new[] { r * 0.95, r * 0.75 }, mSkin, 8, o.Spacing, r * 0.8);
		}
	}

	internal static V3 RotateAbout(V3 v, V3 axis, double rad) => Q.FromAxisAngle(axis, rad).Rotate(v);

	// ------------------------------------------------------------------ feet
	private static void Foot(MeshBuilder mb, HumanBody body, WorldPose w, MesherOptions o, FigurePersonOptions spec, PersonLook look, int s, int mSkin, bool bare)
	{
		HumanDims d = body.D;
		double H = d.H;
		int an = body.Ankle[s], to = body.Toes[s];
		Q qa = w.Rot[an], qt = w.Rot[to];
		double FL = d.FootLen;
		double aZ = d.AnkleZ;
		double top = 0.5 * (aZ + 0.012 * H);
		V3 heel = w.Point(an, new V3(0, -0.20 * FL, -aZ + top * 0.80));
		V3 mid = w.Point(an, new V3(0, 0.12 * FL, -aZ + top * 1.05));
		V3 ball = w.Point(to, new V3(0, 0, -0.025 * H + 0.5 * 0.046 * H));
		V3 tip = w.Point(to, new V3(0, 0.28 * FL, -0.025 * H + 0.5 * 0.022 * H));
		V3[] pts = { heel, mid, ball, tip };
		Q[] rots = { qa, qa, Q.Slerp(qa, qt, 0.5), qt };
		double wide = 0.0205 * H;
		Profile prof = new Profile(
			0.00, 0.0150 * H, top * 0.80,
			0.30, 0.0190 * H, top * 1.00,
			0.62, wide * 1.35, 0.5 * 0.046 * H,
			1.00, 0.0150 * H, 0.5 * 0.022 * H);
		bool shoe = !bare && spec.Shoes != FigureShoes.Barefoot;
		int mShoe = mb.Material("Shoes", look.Shoes, 0.6);
		int mSole = mb.Material("Sole", look.Sole, 0.9);
		List<Zone> zones = new List<Zone>();
		double mul = 1.0;
		if (shoe)
		{
			mul = spec.Shoes == FigureShoes.Sandals ? 1.0 : 1.10;
			zones.Add(new Zone(0, 1.0, spec.Shoes == FigureShoes.Sandals ? mSkin : mShoe, mul));
		}
		else
		{
			zones.Add(new Zone(0, 1.0, mSkin, 1.0));
		}
		if (shoe && spec.Shoes == FigureShoes.Sandals)
		{
			// sandals: bare foot with one strap across the middle of the foot
			zones.Clear();
			zones.Add(new Zone(0, 0.40, mSkin, 1.0));
			zones.Add(new Zone(0.40, 0.52, mShoe, 1.07));
			zones.Add(new Zone(0.52, 1.0, mSkin, 1.0));
		}
		List<Ring> rings = Sweeper.Rings(pts, rots, prof, o.Spacing * 0.8, zones, AxesXZ, out double[] sOf, out int[] zOf);
		// a shoe is thicker than the foot but its sole stays where the foot's underside was: lift the rings by what they grew
		for (int i = 0; i < rings.Count; i++)
		{
			int zi = zOf[i];
			double grow = zi >= 0 ? zones[zi].Mul : 1.0;
			rings[i].C = rings[i].C + rings[i].Ey * (rings[i].Ay - rings[i].Ay / grow);
		}
		V3 fwd = qt.Rotate(V3.UnitY);
		rings = Sweeper.RoundEnds(rings, -qa.Rotate(V3.UnitY), fwd, 0.0, 0.0, 3, out V3? a0, out V3? a1);
		int pad = 2;
		bool sole = shoe;
		int seg = Math.Max(8, o.Seg);
		mb.Tube(s == 0 ? "FootR" : "FootL", rings, seg, (i, k) =>
		{
			double phi = 2 * Math.PI * (k + 0.5) / seg;
			bool lower = Math.Sin(phi) < -0.55;
			int idx = M.Clamp(i - pad + 1, 0, zOf.Length - 1);
			int z = zOf[idx];
			int baseMat = z >= 0 ? zones[z].Material : mSkin;
			if (sole && lower)
			{
				return mSole;
			}
			return baseMat;
		}, true, true, a0, a1);
	}

	// ------------------------------------------------------------------ skirt
	private static void Skirt(MeshBuilder mb, HumanBody body, WorldPose w, MesherOptions o, int mat, Shape sh)
	{
		HumanDims d = body.D;
		double H = d.H;
		Q q = w.Rot[body.Pelvis];
		V3 top = w.Pos[body.Spine] - q.Rotate(V3.UnitZ) * (0.0 * H);
		double len = 0.26 * H;
		V3 waist = w.Pos[body.Spine] + q.Rotate(new V3(0, 0, -0.02 * H));
		V3 hem = w.Pos[body.Pelvis] + new V3(0, 0, 0) - q.Rotate(V3.UnitZ) * (len - 0.07 * H);
		V3 mid = V3.Lerp(waist, hem, 0.45);
		V3[] pts = { waist, mid, hem };
		Q[] rots = { q, q, q };
		double wx = sh.Torso.Ax[3] * sh.FTorso * 1.07, wy = sh.Torso.Ay[3] * sh.FTorso * 1.10;
		Profile prof = new Profile(0.0, wx * 0.95, wy * 0.95, 0.45, wx * 1.32, wy * 1.35, 1.0, wx * 1.75, wy * 1.80);
		List<Ring> rings = Sweeper.Rings(pts, rots, prof, o.Spacing, null, AxesXY, out double[] sOf, out int[] zOf);
		rings = Sweeper.RoundEnds(rings, (mid - waist).Normalized(), (hem - mid).Normalized(), 0.012 * H, 0.0, 2, out V3? a0, out V3? a1);
		mb.Tube("Skirt", rings, o.Seg, (i, k) => mat, true, true, a0, a1);
	}

	// ------------------------------------------------------------------ hat, glasses, backpack
	private static void Accessories(MeshBuilder mb, HumanBody body, WorldPose w, FigurePersonOptions spec, PersonLook look, MesherOptions o)
	{
		HumanDims d = body.D;
		double H = d.H;
		Q hq = w.Rot[body.Head];
		V3 hp = w.Pos[body.Head];
		double HH = d.HeadHeight;
		double chinZ = -0.44 * HH;
		V3 Z = hq.Rotate(V3.UnitZ), Y = hq.Rotate(V3.UnitY), X = hq.Rotate(V3.UnitX);
		double headW = 0.67 * HH * 0.5;
		double headL = 0.85 * HH * 0.5;
		if (spec.Hat != FigureHat.None)
		{
			int mHat = mb.Material("Hat", look.Hat, 0.85);
			double baseZ = chinZ + 0.66 * HH;
			double r1 = headW * 1.07, r2 = headL * 1.07;
			List<Ring> rings = new List<Ring>();
			int n = 8;
			double domeH = spec.Hat == FigureHat.Beanie ? 0.36 * HH : 0.32 * HH;
			for (int i = 0; i <= n; i++)
			{
				double a = (double)i / n * (Math.PI / 2) * 0.96;
				double zz = baseZ + domeH * Math.Sin(a);
				double k = Math.Cos(a);
				rings.Add(new Ring { C = hp + Y * (-0.006 * H) + Z * zz, Ex = X, Ey = Y, Ax = r1 * k, Ay = r2 * k });
			}
			// rings run base -> crown
			mb.Tube("Hat", rings, o.Seg, (i, k) => mHat, true, true, null, hp + Y * (-0.006 * H) + Z * (baseZ + domeH * 1.0));
			double brim = spec.Hat == FigureHat.WideHat ? 0.085 * H : (spec.Hat == FigureHat.Cap ? 0.034 * H : 0.0);
			if (brim > 0)
			{
				bool full = spec.Hat == FigureHat.WideHat;
				List<Ring> br = new List<Ring>();
				V3 c0 = hp + Y * (-0.006 * H) + Z * (baseZ + 0.002 * H);
				if (full)
				{
					br.Add(new Ring { C = c0, Ex = X, Ey = Y, Ax = r1 * 1.0, Ay = r2 * 1.0 });
					br.Add(new Ring { C = c0 + Z * (-0.004 * H), Ex = X, Ey = Y, Ax = r1 + brim, Ay = r2 + brim });
					br.Add(new Ring { C = c0 + Z * (-0.008 * H), Ex = X, Ey = Y, Ax = r1 + brim * 1.0, Ay = r2 + brim * 1.0 });
					br.Add(new Ring { C = c0 + Z * (-0.010 * H), Ex = X, Ey = Y, Ax = r1 * 1.0, Ay = r2 * 1.0 });
					mb.Tube("HatBrim", br, o.Seg, (i, k) => mHat, true, true);
				}
				else
				{
					// cap peak: a flat wedge sticking out of the front
					V3 front = c0 + Y * (r2 * 0.9);
					mb.Box("CapPeak", front + Y * (brim * 0.5) + Z * (-0.004 * H), hq, headW * 0.78, brim * 0.5, 0.0035 * H, mHat);
				}
			}
		}
		if (spec.Glasses && o.Face)
		{
			int mFrame = mb.Material("GlassesFrame", 0x1E1E20, 0.4, 0.4);
			int mLens = mb.Material("GlassesLens", 0xBFD6E4, 0.1, 0.0, 0.35);
			double ez = chinZ + 0.53 * HH;
			double ey = 0.075 * H;
			for (int sd = -1; sd <= 1; sd += 2)
			{
				V3 c = hp + X * (sd * 0.034 * H) + Y * ey + Z * ez;
				mb.Box(sd > 0 ? "LensR" : "LensL", c, hq, 0.0165 * H, 0.0012 * H, 0.0125 * H, mLens);
				mb.Box(sd > 0 ? "FrameR" : "FrameL", c + Y * (-0.0003 * H), hq, 0.0185 * H, 0.0008 * H, 0.0145 * H, mFrame);
				mb.Box(sd > 0 ? "ArmR2" : "ArmL2", hp + X * (sd * (headW * 1.0 + 0.002 * H)) + Y * (ey - 0.045 * H) + Z * ez, hq, 0.0012 * H, 0.050 * H, 0.0015 * H, mFrame);
			}
			mb.Box("Bridge", hp + Y * ey + Z * (ez + 0.003 * H), hq, 0.008 * H, 0.0012 * H, 0.0015 * H, mFrame);
		}
		if (spec.Backpack)
		{
			int mPack = mb.Material("Backpack", FigureColours.Resolve("Olive", 0x6B7436), 0.9);
			Q cq = w.Rot[body.Chest];
			V3 c = w.Pos[body.Chest] + cq.Rotate(new V3(0, -0.108 * H, 0.015 * H));
			mb.Box("BackpackBody", c, cq, 0.078 * H, 0.038 * H, 0.105 * H, mPack);
			mb.Box("BackpackPocket", c + cq.Rotate(new V3(0, -0.040 * H, -0.045 * H)), cq, 0.055 * H, 0.012 * H, 0.050 * H, mPack);
			for (int sd = -1; sd <= 1; sd += 2)
			{
				V3 a = w.Pos[body.Neck] + cq.Rotate(new V3(sd * 0.038 * H, -0.010 * H, -0.020 * H));
				mb.Box(sd > 0 ? "StrapR" : "StrapL", w.Pos[body.Chest] + cq.Rotate(new V3(sd * 0.050 * H, 0.0 * H, 0.050 * H)), cq, 0.010 * H, 0.0 + 0.060 * H, 0.0040 * H, mPack);
			}
		}
	}
}
