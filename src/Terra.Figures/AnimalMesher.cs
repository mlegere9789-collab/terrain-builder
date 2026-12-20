using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

internal static class AnimalMesher
{
	private static V3[] AxesXZ(Q q) => new[] { q.Rotate(V3.UnitX), q.Rotate(V3.UnitZ) };

	private static V3[] AxesXY(Q q) => new[] { q.Rotate(V3.UnitX), q.Rotate(V3.UnitY) };

	private static int Hash(int a, int b, long seed)
	{
		unchecked
		{
			long h = seed * 2654435761L + a * 40503L + b * 9973L;
			h ^= h >> 13;
			h *= 0x5bd1e995;
			h ^= h >> 15;
			return (int)(h & 0x7fffffff);
		}
	}

	public static FigureMesh Mesh(AnimalBody body, WorldPose w, FigureAnimalOptions spec, FigureDetail detail, long seed)
	{
		MeshBuilder mb = new MeshBuilder();
		int seg = detail == FigureDetail.Low ? 8 : (detail == FigureDetail.High ? 16 : 12);
		double sp = body.D.Height * (detail == FigureDetail.Low ? 0.22 : (detail == FigureDetail.High ? 0.07 : 0.12));
		if (body.D.Info.Family == AnimalFamily.Quadruped)
		{
			Quadruped(mb, body, w, spec, seg, sp, seed, detail);
		}
		else
		{
			Bird(mb, body, w, spec, seg, sp, seed, detail);
		}
		return mb.Build();
	}

	private static List<Ring> Shift(List<Ring> rings, double down)
	{
		foreach (Ring r in rings)
		{
			r.C = r.C - r.Ey * (down * r.Ay);
		}
		return rings;
	}

	private static void Quadruped(MeshBuilder mb, AnimalBody b, WorldPose w, FigureAnimalOptions spec, int seg, double sp, long seed, FigureDetail detail)
	{
		AnimalDims d = b.D;
		SpeciesInfo info = d.Info;
		Rig rig = b.Rig;
		double W = d.Height, BL = d.Length;
		int coat = mb.Material("Coat", FigureColours.Resolve(spec.CoatColour, 0x6B4528), 0.85);
		int coat2 = mb.Material("Coat2", FigureColours.Resolve(spec.SecondaryColour, 0xEFE3C4), 0.85);
		int nose = mb.Material("Nose", 0x1B1B1D, 0.4);
		int eye = mb.Material("EyeBlack", 0x101012, 0.15);
		int hoof = mb.Material("Hoof", 0x2B2622, 0.6);
		double hw = d.HalfWidth, dh = d.Depth;
		int Pelvis = rig.Index("Pelvis"), Sp1 = rig.Index("Spine1"), Sp2 = rig.Index("Spine2"), N1 = rig.Index("Neck1"), N2 = rig.Index("Neck2"), Hd = rig.Index("Head");
		Q Bis(int a, int c2) => Q.Slerp(w.Rot[a], w.Rot[c2], 0.5);
		int pattern = info.CoatPattern;
		// ---- body
		{
			V3 rump = w.Point(Pelvis, new V3(0, -0.12 * BL, 0));
			V3[] pts = { rump, w.Pos[Pelvis], w.Pos[Sp1], w.Pos[Sp2], w.Pos[N1] + w.Rot[N1].Rotate(new V3(0, 0.03 * BL, 0)) };
			Q[] rots = { w.Rot[Pelvis], w.Rot[Pelvis], Bis(Pelvis, Sp1), Bis(Sp1, Sp2), w.Rot[Sp2] };
			Profile prof = new Profile(
				0.00, hw * 0.60, dh * 0.70,
				0.12, hw * 0.92, dh * 0.95,
				0.45, hw * 0.88, dh * 0.88,
				0.78, hw * 1.00, dh * 1.00,
				1.00, hw * 0.62, dh * 0.82);
			if (info.Species == AnimalSpecies.Rabbit)
			{
				prof = new Profile(0.0, hw * 0.75, dh * 0.85, 0.12, hw * 1.05, dh * 1.1, 0.5, hw * 0.9, dh * 0.95, 0.8, hw * 0.8, dh * 0.85, 1.0, hw * 0.55, dh * 0.7);
			}
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp, null, AxesXZ, out double[] so, out int[] zo);
			Shift(rings, 0.88);
			V3 fwd = (pts[4] - pts[3]).Normalized();
			rings = Sweeper.RoundEnds(rings, (pts[1] - pts[0]).Normalized() * -1.0 * -1.0, fwd, 0.04 * BL, 0.0, 3, out V3? a0, out V3? a1);
			int pad = 2;
			int seedI = (int)seed;
			mb.Tube("Body", rings, seg, (i, k) =>
			{
				double phi = 2 * Math.PI * (k + 0.5) / seg;
				bool under = Math.Sin(phi) < -0.45;
				if (pattern == 2)
				{
					return (Hash(i / 2, k / 2, seedI) & 3) == 0 ? coat2 : coat;
				}
				if (pattern == 1 && under)
				{
					return coat2;
				}
				return coat;
			}, true, true, a0, a1);
		}
		// ---- neck
		{
			V3[] pts = { w.Pos[N1], w.Pos[N2], w.Pos[Hd], w.Pos[Hd] + w.Rot[Hd].Rotate(new V3(0, 0.1 * d.Head, 0)) };
			Q[] rots = { w.Rot[N1], Bis(N1, N2), Bis(N2, Hd), w.Rot[Hd] };
			double baseR = dh * 0.82;
			double topR = Math.Max(d.Head * 0.14, dh * 0.34);
			Profile prof = new Profile(0.0, baseR * 0.95, baseR, 0.5, (baseR + topR) * 0.5 * 0.9, (baseR + topR) * 0.5, 1.0, topR, topR * 1.1);
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp, null, AxesXZ, out double[] so, out int[] zo);
			mb.Tube("Neck", rings, seg, (i, k) => coat, true, true);
		}
		// ---- head
		{
			double HL = d.Head;
			V3 hp = w.Pos[Hd];
			Q hq = w.Rot[Hd];
			V3 tip = hp + hq.Rotate(new V3(0, HL, 0));
			V3[] pts = { hp + hq.Rotate(new V3(0, -0.12 * HL, 0)), hp + hq.Rotate(new V3(0, 0.28 * HL, 0)), hp + hq.Rotate(new V3(0, 0.65 * HL, 0)), tip };
			Q[] rots = { hq, hq, hq, hq };
			double sk = Math.Max(0.24 * HL, 0.38 * dh), tall = sk * (info.Species == AnimalSpecies.Horse || info.Species == AnimalSpecies.Deer ? 1.25 : 1.0);
			double mz = sk * (info.Hooves ? 0.52 : 0.55);
			Profile prof = new Profile(0.0, sk * 0.85, tall * 0.9, 0.30, sk, tall, 0.55, mz * 1.05, mz * 1.0, 0.85, mz * 0.9, mz * 0.8, 1.0, mz * 0.8, mz * 0.7);
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp * 0.7, null, AxesXZ, out double[] so, out int[] zo);
			rings = Sweeper.RoundEnds(rings, (pts[1] - pts[0]).Normalized(), (pts[3] - pts[2]).Normalized(), 0.05 * HL, 0.05 * HL, 3, out V3? a0, out V3? a1);
			int pad = 2;
			bool light = pattern == 1 || info.Species == AnimalSpecies.Horse;
			mb.Tube("Skull", rings, seg, (i, k) => (light && i - pad > rings.Count * 0.55 - 2 * pad && info.Species != AnimalSpecies.Horse) ? coat2 : coat, true, true, a0, a1);
			// nose and eyes
			PropMeshes.Ellipsoid(mb, "Nose", tip + hq.Rotate(new V3(0, -0.02 * HL, 0.006 * HL)), hq, mz * 0.55, mz * 0.38, mz * 0.42, nose, 8, 5);
			for (int sd = -1; sd <= 1; sd += 2)
			{
				V3 e = hp + hq.Rotate(new V3(sd * sk * 0.82, 0.30 * HL, tall * 0.42));
				PropMeshes.Ellipsoid(mb, sd > 0 ? "EyeR" : "EyeL", e, hq, 0.07 * sk * 2.2 * 0.55, 0.07 * sk * 2.2 * 0.55, 0.07 * sk * 2.2 * 0.55, eye, 8, 5);
			}
			// ears
			double EL = info.EarLen * d.S * d.HeadScale;
			for (int sd = -1; sd <= 1; sd += 2)
			{
				bool flop = info.Species == AnimalSpecies.Dog || info.Species == AnimalSpecies.Sheep || info.Species == AnimalSpecies.Cow;
				V3 baseP = hp + hq.Rotate(new V3(sd * sk * 0.55, 0.05 * HL, tall * 0.85));
				Q er;
				if (flop)
				{
					er = hq * Q.RotY(sd * -1.0 * 0.9) * Q.RotX(0.4);
					if (info.Species == AnimalSpecies.Dog)
					{
						er = hq * Q.RotY(sd * -0.35) * Q.RotX(1.15);
					}
				}
				else if (info.Species == AnimalSpecies.Rabbit)
				{
					er = hq * Q.RotY(sd * -0.15) * Q.RotX(-0.2);
				}
				else
				{
					er = hq * Q.RotY(sd * -0.25) * Q.RotX(0.1);
				}
				double len = EL;
				V3 centre = baseP + er.Rotate(new V3(0, 0, len * 0.5));
				PropMeshes.Ellipsoid(mb, sd > 0 ? "EarR" : "EarL", centre, er, flop ? len * 0.30 : len * 0.20, 0.012 * Math.Max(0.4, d.S) + len * 0.06, len * 0.5, flop && info.Species != AnimalSpecies.Dog ? coat : coat, 8, 5);
			}
		}
		// ---- tail
		{
			int t1 = rig.Index("Tail1"), t2 = rig.Index("Tail2"), t3 = rig.Index("Tail3");
			V3 end = w.Pos[t3] + w.Rot[t3].Rotate(new V3(0, -d.Tail * 0.3, 0));
			V3[] pts = { w.Pos[t1], w.Pos[t2], w.Pos[t3], end };
			Q[] rots = { w.Rot[t1], w.Rot[t2], w.Rot[t3], w.Rot[t3] };
			double r0 = info.TailR * d.S, r1 = r0 * 0.55;
			if (info.Species == AnimalSpecies.Horse || info.Species == AnimalSpecies.Cow)
			{
				r0 *= 1.1; r1 *= 1.6;
			}
			Profile prof = new Profile(0.0, r0, r0, 0.5, (r0 + r1) * 0.5, (r0 + r1) * 0.5, 1.0, r1, r1);
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp, null, AxesXZ, out double[] so, out int[] zo);
			rings = Sweeper.RoundEnds(rings, (pts[1] - pts[0]).Normalized(), (pts[3] - pts[2]).Normalized(), 0.0, r1, 3, out V3? a0, out V3? a1);
			mb.Tube("Tail", rings, Math.Max(6, seg - 2), (i, k) => (pattern == 1 && info.Species == AnimalSpecies.Cat && i > rings.Count - 3) ? coat2 : coat, true, true, a0, a1);
		}
		// ---- legs
		for (int s = 0; s < 2; s++)
		{
			string x = s == 0 ? "R" : "L";
			for (int fh = 0; fh < 2; fh++)
			{
				bool front = fh == 0;
				string[] names = front ? new[] { "ShoulderF", "ElbowF", "CarpusF", "PawF" } : new[] { "HipH", "StifleH", "HockH", "PawH" };
				int j0 = rig.Index(names[0] + x), j1 = rig.Index(names[1] + x), j2 = rig.Index(names[2] + x), j3 = rig.Index(names[3] + x);
				V3 foot = w.Pos[j3] + w.Rot[j3].Rotate(new V3(0, 0, -d.PawH * 0.5));
				V3[] pts = { w.Pos[j0], w.Pos[j1], w.Pos[j2], w.Pos[j3], foot };
				Q[] rots = { w.Rot[j0], Bis(j0, j1), Bis(j1, j2), Bis(j2, j3), w.Rot[j3] };
				double rt = (front ? 0.052 : 0.072) * W * (info.Species == AnimalSpecies.Horse ? 0.95 : 1.0) * (info.LegR / 0.040);
				double rl = info.LegR * W;
				if (info.Species == AnimalSpecies.Rabbit) { rt = 0.10 * W; }
				Profile prof = new Profile(0.0, rt, rt, 0.28, rt * 0.82, rt * 0.82, 0.55, rl * 1.25, rl * 1.35, 0.78, rl, rl, 1.0, rl * 1.15, rl * 1.15);
				List<Zone> zones = new List<Zone>();
				if (info.Hooves)
				{
					zones.Add(new Zone(0.0, 0.90, coat));
					zones.Add(new Zone(0.90, 1.0, hoof, 1.12));
				}
				else if (pattern == 1)
				{
					zones.Add(new Zone(0.0, 0.80, coat));
					zones.Add(new Zone(0.80, 1.0, coat2));
				}
				else
				{
					zones.Add(new Zone(0.0, 1.0, coat));
				}
				List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp, zones, AxesXY, out double[] so, out int[] zo);
				V3 dir = (pts[4] - pts[3]).Normalized();
				rings = Sweeper.RoundEnds(rings, (pts[1] - pts[0]).Normalized(), dir, rt * 0.9, rl * 0.6, 3, out V3? a0, out V3? a1);
				int pad = 2;
				mb.Tube((front ? "ForeLeg" : "HindLeg") + x, rings, Math.Max(6, seg - 2), (i, k) =>
				{
					int idx = M.Clamp(i - pad + 1, 0, zo.Length - 1);
					return zo[idx] >= 0 ? zones[zo[idx]].Material : coat;
				}, true, true, a0, a1);
				if (!info.Hooves)
				{
					Q pq = w.Rot[j3];
					V3 pc = w.Pos[j3] + pq.Rotate(new V3(0, 0.15 * d.PawH, -0.45 * d.PawH));
					PropMeshes.Ellipsoid(mb, (front ? "PawFront" : "PawHind") + x, pc, pq, rl * 1.55, d.PawH * 0.8, d.PawH * 0.55, pattern == 1 ? coat2 : coat, 8, 5);
				}
			}
		}
	}

	private static void Bird(MeshBuilder mb, AnimalBody b, WorldPose w, FigureAnimalOptions spec, int seg, double sp, long seed, FigureDetail detail)
	{
		AnimalDims d = b.D;
		SpeciesInfo info = d.Info;
		Rig rig = b.Rig;
		double L = info.Length * d.S;
		double H = d.Height;
		int coat = mb.Material("Coat", FigureColours.Resolve(spec.CoatColour, 0x8A8D91), 0.85);
		int coat2 = mb.Material("Coat2", FigureColours.Resolve(spec.SecondaryColour, 0xB9BCC0), 0.85);
		int beakM = mb.Material("Beak", info.Species == AnimalSpecies.Duck ? 0xD9A21B : (info.Species == AnimalSpecies.Gull ? 0xE0A020 : 0x3A3A3A), 0.4);
		int legM = mb.Material("Leg", info.Species == AnimalSpecies.Crow ? 0x202020 : 0xC8643A, 0.6);
		int eye = mb.Material("EyeBlack", 0x101012, 0.15);
		double wd = info.Width * d.S * 0.5, dp = d.Depth;
		int Body = rig.Index("Body"), Ch = rig.Index("Chest"), N1 = rig.Index("Neck1"), N2 = rig.Index("Neck2"), Hd = rig.Index("Head"), Tl = rig.Index("Tail");
		Q Bis(int a, int c2) => Q.Slerp(w.Rot[a], w.Rot[c2], 0.5);
		// body
		{
			V3 rear = w.Pos[Body] + w.Rot[Body].Rotate(new V3(0, -0.24 * L, 0));
			V3[] pts = { rear, w.Pos[Body], w.Pos[Ch], w.Pos[N1] };
			Q[] rots = { w.Rot[Body], w.Rot[Body], Bis(Body, Ch), w.Rot[Ch] };
			Profile prof = new Profile(0.0, wd * 0.35, dp * 0.43, 0.30, wd * 0.74, dp * 0.74, 0.62, wd * 0.78, dp * 0.78, 1.0, wd * 0.43, dp * 0.47);
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp, null, AxesXZ, out double[] so, out int[] zo);
			rings = Sweeper.RoundEnds(rings, (pts[1] - pts[0]).Normalized(), (pts[3] - pts[2]).Normalized(), 0.05 * L, 0.0, 3, out V3? a0, out V3? a1);
			bool belly = info.CoatPattern == 3;
			mb.Tube("Body", rings, seg, (i, k) =>
			{
				double phi = 2 * Math.PI * (k + 0.5) / seg;
				return belly && Math.Sin(phi) < -0.30 ? coat2 : coat;
			}, true, true, a0, a1);
		}
		// neck and head
		{
			V3 hp = w.Pos[Hd];
			Q hq = w.Rot[Hd];
			double HL = d.Head;
			V3 headC = hp + hq.Rotate(new V3(0, 0.35 * HL, 0));
			V3[] pts = { w.Pos[N1], w.Pos[N2], hp };
			Q[] rots = { w.Rot[N1], Bis(N1, N2), w.Rot[Hd] };
			double nr = Math.Max(dp * 0.40, 0.003);
			Profile prof = new Profile(0.0, nr * 1.15, nr * 1.15, 1.0, nr * 0.85, nr * 0.85);
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, sp, null, AxesXZ, out double[] so, out int[] zo);
			mb.Tube("Neck", rings, Math.Max(6, seg - 2), (i, k) => coat, true, true);
			double hr = Math.Max(0.30 * HL, 0.004);
			PropMeshes.Ellipsoid(mb, "Head", headC, hq, hr, hr * 1.15, hr, coat, Math.Max(8, seg - 2), 6);
			V3 beakBase = hp + hq.Rotate(new V3(0, 0.62 * HL, -0.01 * HL));
			V3 beakTip = hp + hq.Rotate(new V3(0, 1.10 * HL, -0.02 * HL));
			double blen = (beakTip - beakBase).Length;
			V3[] bp = { beakBase, beakTip };
			Q[] br = { hq, hq };
			bool broad = info.Species == AnimalSpecies.Duck;
			Profile bprof = new Profile(0.0, hr * (broad ? 0.65 : 0.38), hr * 0.30, 1.0, hr * (broad ? 0.55 : 0.04), hr * 0.12);
			List<Ring> brs = Sweeper.Rings(bp, br, bprof, blen / 3, null, AxesXZ, out double[] so2, out int[] zo2);
			mb.Tube("Beak", brs, 8, (i, k) => beakM, true, true);
			for (int sd = -1; sd <= 1; sd += 2)
			{
				PropMeshes.Ellipsoid(mb, sd > 0 ? "EyeR" : "EyeL", hp + hq.Rotate(new V3(sd * hr * 0.82, 0.42 * HL, hr * 0.28)), hq, hr * 0.20, hr * 0.20, hr * 0.20, eye, 6, 4);
			}
		}
		// tail
		{
			Q tq = w.Rot[Tl];
			V3 root = w.Pos[Tl] + tq.Rotate(new V3(0, 0.02 * L, 0));
			V3 end = w.Pos[Tl] + tq.Rotate(new V3(0, -d.Tail, 0));
			V3[] pts = { root, end };
			Profile prof = new Profile(0.0, wd * 0.55, 0.004 + dp * 0.05, 1.0, wd * 0.95, 0.002 + dp * 0.03);
			List<Ring> rings = Sweeper.Rings(pts, new[] { tq, tq }, prof, d.Tail / 3, null, AxesXZ, out double[] so, out int[] zo);
			mb.Tube("TailFeathers", rings, 8, (i, k) => coat2, true, true);
		}
		// wings
		for (int s = 0; s < 2; s++)
		{
			string x = s == 0 ? "R" : "L";
			int sh = rig.Index("WShoulder" + x), el = rig.Index("WElbow" + x), wr = rig.Index("WWrist" + x), tp = rig.Index("WTip" + x);
			V3[] pts = { w.Pos[sh], w.Pos[el], w.Pos[wr], w.Pos[tp] };
			Q[] rots = { w.Rot[sh], Bis(sh, el), Bis(el, wr), w.Rot[wr] };
			double chord0 = 0.42 * L * 0.55, chord1 = 0.30 * L * 0.55;
			double th = Math.Max(0.003, dp * 0.12);
			Profile prof = new Profile(0.0, chord0 * 0.9, th * 2.0, 0.38, chord0, th * 1.4, 0.68, chord1, th, 1.0, chord1 * 0.35, th * 0.6);
			List<Zone> zones = new List<Zone> { new Zone(0.0, 0.55, coat), new Zone(0.55, 1.0, coat2) };
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, Math.Max(sp, 0.01), zones, AxesXY2, out double[] so, out int[] zo);
			mb.Tube("Wing" + x, rings, 8, (i, k) =>
			{
				int idx = M.Clamp(i + 1, 0, zo.Length - 1);
				return zo[idx] >= 0 ? zones[zo[idx]].Material : coat;
			}, true, true);
		}
		// legs
		for (int s = 0; s < 2; s++)
		{
			string x = s == 0 ? "R" : "L";
			int hp2 = rig.Index("HipB" + x), kn = rig.Index("KneeB" + x), an = rig.Index("AnkleB" + x), to = rig.Index("ToeB" + x);
			V3[] pts = { w.Pos[hp2], w.Pos[kn], w.Pos[an], w.Pos[to] };
			Q[] rots = { w.Rot[hp2], Bis(hp2, kn), Bis(kn, an), w.Rot[an] };
			double r = Math.Max(info.LegR * 1.2, 0.0025);
			Profile prof = new Profile(0.0, r * 2.4, r * 2.4, 0.3, r * 1.4, r * 1.4, 0.55, r, r, 1.0, r * 0.9, r * 0.9);
			List<Zone> zones = new List<Zone> { new Zone(0.0, 0.30, coat), new Zone(0.30, 1.0, legM) };
			List<Ring> rings = Sweeper.Rings(pts, rots, prof, Math.Max(sp, 0.01), zones, AxesXY, out double[] so, out int[] zo);
			mb.Tube("Leg" + x, rings, 6, (i, k) =>
			{
				int idx = M.Clamp(i + 1, 0, zo.Length - 1);
				return zo[idx] >= 0 ? zones[zo[idx]].Material : legM;
			}, true, true);
			// three toes forward and one back
			Q tq = w.Rot[to];
			for (int t = -1; t <= 1; t++)
			{
				V3 a = w.Pos[to];
				V3 dirToe = tq.Rotate(new V3(t * 0.45, 1.0, 0)).Normalized();
				V3 e = a + dirToe * (0.20 * H * 0.5);
				Profile tp2 = new Profile(0.0, r * 0.9, r * 0.8, 1.0, r * 0.5, r * 0.4);
				List<Ring> tr = Sweeper.Rings(new[] { a, e }, new[] { tq, tq }, tp2, 0.2 * H * 0.5 / 2, null, AxesXZ, out double[] so3, out int[] zo3);
				mb.Tube("Toe" + x + t, tr, 6, (i, k) => legM, true, true);
			}
		}
	}

	private static V3[] AxesXY2(Q q) => new[] { q.Rotate(V3.UnitY), q.Rotate(V3.UnitZ) };
}
