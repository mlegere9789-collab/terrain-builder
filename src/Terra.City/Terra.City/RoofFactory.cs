using System;
using System.Collections.Generic;

namespace Terra.City;

/// <summary>Makes roofs from a form, a slope and an outline (used for edits, for filling in and for the tests' truth).</summary>
public static class RoofFactory
{
	/// <summary>The steep slope (degrees) of the lower part of a mansard roof.</summary>
	public const double MansardSteepDeg = 70.0;

	/// <summary>
	/// A roof of the given type over an outline. The ridge runs along the long side of the outline's best-fitting
	/// rectangle unless <paramref name="ridgeAxisDeg"/> (degrees counter-clockwise from east) is given.
	/// </summary>
	public static RoofSpec Make(RoofType type, Polygon fp, double eaveZ, double slopeDeg, double? ridgeAxisDeg = null, string source = "parametric")
	{
		RoofSpec r = new RoofSpec
		{
			Type = type,
			Source = source
		};
		if (type == RoofType.Flat || type == RoofType.Complex || fp.Outer.Length < 3)
		{
			r.Planes.Add(new Plane3(0.0, 0.0, eaveZ));
			return r;
		}
		Frame f = FrameOf(fp, ridgeAxisDeg);
		double t = Math.Tan(Math.Max(0.5, Math.Min(80.0, slopeDeg)) * Math.PI / 180.0);
		Pt u = f.U;
		Pt v = new Pt(-u.Y, u.X);
		double hl = f.Length / 2.0;
		double hw = f.Width / 2.0;
		switch (type)
		{
		case RoofType.Shed:
			// rises towards +v: the low (eave) side is at -v
			r.Planes.Add(Dir(f.Center, new Pt(-v.X, -v.Y), hw, t, eaveZ));
			break;
		case RoofType.Gable:
			r.Planes.Add(Dir(f.Center, v, hw, t, eaveZ));
			r.Planes.Add(Dir(f.Center, new Pt(-v.X, -v.Y), hw, t, eaveZ));
			break;
		case RoofType.Hip:
			r.Planes.Add(Dir(f.Center, v, hw, t, eaveZ));
			r.Planes.Add(Dir(f.Center, new Pt(-v.X, -v.Y), hw, t, eaveZ));
			r.Planes.Add(Dir(f.Center, u, hl, t, eaveZ));
			r.Planes.Add(Dir(f.Center, new Pt(-u.X, -u.Y), hl, t, eaveZ));
			break;
		case RoofType.Mansard:
		{
			double steep = Math.Tan(MansardSteepDeg * Math.PI / 180.0);
			double d1 = Math.Min(1.8, hw * 0.4);
			Pt[] dirs = new Pt[4]
			{
				v,
				new Pt(-v.X, -v.Y),
				u,
				new Pt(-u.X, -u.Y)
			};
			double[] half = new double[4] { hw, hw, hl, hl };
			for (int i = 0; i < 4; i++)
			{
				r.Planes.Add(Dir(f.Center, dirs[i], half[i], steep, eaveZ));
				r.Planes.Add(Dir(f.Center, dirs[i], half[i], t, eaveZ + (steep - t) * d1));
			}
			break;
		}
		}
		return r;
	}

	/// <summary>The plane that falls to the eave height at distance <c>half</c> from the centre in direction n: z = eave + t * (half - n.(p-c)).</summary>
	private static Plane3 Dir(Pt c, Pt n, double half, double t, double eaveZ)
	{
		double a = -t * n.X;
		double b = -t * n.Y;
		double cc = eaveZ + t * half + t * (n.X * c.X + n.Y * c.Y);
		return new Plane3(a, b, cc);
	}

	/// <summary>The best-fitting rectangle frame of an outline.</summary>
	public static Frame FrameOf(Polygon fp, double? ridgeAxisDeg)
	{
		OrientedRect r = Poly.MinAreaRect(fp.Outer);
		Frame f = new Frame
		{
			Center = r.Center,
			U = r.U,
			Length = r.Length,
			Width = r.Width
		};
		if (ridgeAxisDeg.HasValue)
		{
			double a = ridgeAxisDeg.Value * Math.PI / 180.0;
			Pt u = new Pt(Math.Cos(a), Math.Sin(a));
			Pt v = new Pt(-u.Y, u.X);
			double u0 = double.MaxValue;
			double u1 = double.MinValue;
			double v0 = double.MaxValue;
			double v1 = double.MinValue;
			foreach (Pt p in fp.Outer)
			{
				u0 = Math.Min(u0, p.Dot(u));
				u1 = Math.Max(u1, p.Dot(u));
				v0 = Math.Min(v0, p.Dot(v));
				v1 = Math.Max(v1, p.Dot(v));
			}
			f.U = u;
			f.Length = u1 - u0;
			f.Width = v1 - v0;
			double cu = (u0 + u1) / 2.0;
			double cv = (v0 + v1) / 2.0;
			f.Center = new Pt(u.X * cu + v.X * cv, u.Y * cu + v.Y * cv);
		}
		return f;
	}

	/// <summary>An outline-aligned frame: centre, unit vector along the ridge, extent along and across it.</summary>
	public struct Frame
	{
		public Pt Center;

		public Pt U;

		public double Length;

		public double Width;
	}
}
