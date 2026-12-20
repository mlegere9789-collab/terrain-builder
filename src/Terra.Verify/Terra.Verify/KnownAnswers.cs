using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.Surface;

namespace Terra.Verify;

public static class KnownAnswers
{
	public sealed record Row(string Surface, string Diagonal, double ExactVolume, double MeshVolume, double VolumeError, double VolumeTolerance, double ExactArea, double MeshArea, double AreaError, double AreaTolerance, bool Topology, bool Verified, bool Pass, string Detail);

	public static readonly string[] Names = new string[6] { "plane", "paraboloid", "sinusoid", "saddle", "cone", "pyramid" };

	private static double Quad(Func<double, double, double> f, double L, double W, int n = 160)
	{
		double[] array = new double[5] { 0.0, -0.5384693101056831, 0.5384693101056831, -0.906179845938664, 0.906179845938664 };
		double[] array2 = new double[5]
		{
			128.0 / 225.0,
			0.4786286704993665,
			0.4786286704993665,
			0.2369268850561891,
			0.2369268850561891
		};
		double num = L / (double)n;
		double num2 = W / (double)n;
		double num3 = 0.0;
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j < n; j++)
			{
				for (int k = 0; k < 5; k++)
				{
					for (int l = 0; l < 5; l++)
					{
						num3 += array2[k] * array2[l] * f(((double)i + 0.5 + array[k] / 2.0) * num, ((double)j + 0.5 + array[l] / 2.0) * num2);
					}
				}
			}
		}
		return num3 * num * num2 / 4.0;
	}

	public static KnownSurface Create(string name, int cols, int rows, double step)
	{
		if (cols < 5 || rows < 5 || !(step > 0.0))
		{
			throw new ArgumentException("at least 5 x 5 nodes and a positive step");
		}
		double L = (double)(cols - 1) * step;
		double W = (double)(rows - 1) * step;
		double LW = L * W;
		double z0 = 100.0;
		switch (name.ToLowerInvariant())
		{
		case "plane":
		{
			double a = 0.1;
			double b = -0.05;
			return new KnownSurface
			{
				Name = "plane",
				Description = $"z = {z0} + {a} p + ({b}) q: a tilted plane (linear interpolation reproduces it, only float32 rounding remains)",
				Height = (double p, double q) => z0 + a * p + b * q,
				Length = L,
				Width = W,
				Step = step,
				BaseHeight = z0 + Math.Min(0.0, b * W),
				Integral = z0 * LW + a * L * L * W / 2.0 + b * L * W * W / 2.0,
				Area = Math.Sqrt(1.0 + a * a + b * b) * LW,
				AreaIsClosedForm = true,
				MaxHeight = z0 + a * L,
				VolumeBound = (double _) => 0.0,
				AreaBound = (double _) => 0.0,
				BoundBasis = "second derivative 0: interpolation is exact"
			};
		}
		case "paraboloid":
		{
			double i = 0.002;
			double M = 2.0 * i;
			return new KnownSurface
			{
				Name = "paraboloid",
				Description = $"z = {z0} + {i} ((p - L/2)^2 + (q - W/2)^2): a bowl",
				Height = (double p, double q) => z0 + i * ((p - L / 2.0) * (p - L / 2.0) + (q - W / 2.0) * (q - W / 2.0)),
				Length = L,
				Width = W,
				Step = step,
				BaseHeight = z0,
				Integral = z0 * LW + i * (W * L * L * L / 12.0 + L * W * W * W / 12.0),
				Area = Quad((double p, double q) => Math.Sqrt(1.0 + 4.0 * i * i * ((p - L / 2.0) * (p - L / 2.0) + (q - W / 2.0) * (q - W / 2.0))), L, W),
				AreaIsClosedForm = false,
				MaxHeight = z0 + i * (L * L + W * W) / 4.0,
				VolumeBound = (double h) => LW * M * h * h / 4.0,
				AreaBound = (double h) => LW * 2.0 * M * Math.Sqrt(2.0) * h,
				BoundBasis = "volume: |f - If| <= M R^2 / 2 per triangle with circumradius R = h/sqrt(2), M = 2k; area: gradient error <= 2 M diam"
			};
		}
		case "saddle":
		{
			double a2 = 0.003;
			double M2 = 2.0 * a2;
			return new KnownSurface
			{
				Name = "saddle",
				Description = $"z = {z0} + {a2} ((p - L/2)^2 - (q - W/2)^2): a hyperbolic paraboloid",
				Height = (double p, double q) => z0 + a2 * ((p - L / 2.0) * (p - L / 2.0) - (q - W / 2.0) * (q - W / 2.0)),
				Length = L,
				Width = W,
				Step = step,
				BaseHeight = z0 - a2 * W * W / 4.0,
				Integral = z0 * LW + a2 * (W * L * L * L / 12.0 - L * W * W * W / 12.0),
				Area = Quad((double p, double q) => Math.Sqrt(1.0 + 4.0 * a2 * a2 * ((p - L / 2.0) * (p - L / 2.0) + (q - W / 2.0) * (q - W / 2.0))), L, W),
				AreaIsClosedForm = false,
				MaxHeight = z0 + a2 * L * L / 4.0,
				VolumeBound = (double h) => LW * M2 * h * h / 4.0,
				AreaBound = (double h) => LW * 2.0 * M2 * Math.Sqrt(2.0) * h,
				BoundBasis = "as the paraboloid with M = 2a"
			};
		}
		case "sinusoid":
		{
			double A = 3.0;
			double kx = 7.853981633974483 / L;
			double ky = 7.853981633974483 / W;
			double M3 = A * (kx * kx + ky * ky);
			return new KnownSurface
			{
				Name = "sinusoid",
				Description = $"z = {z0} + {A} sin({fmt(kx)} p) sin({fmt(ky)} q): 1.25 waves in each direction",
				Height = (double p, double q) => z0 + A * Math.Sin(kx * p) * Math.Sin(ky * q),
				Length = L,
				Width = W,
				Step = step,
				BaseHeight = z0 - A,
				Integral = z0 * LW + A * (1.0 - Math.Cos(kx * L)) * (1.0 - Math.Cos(ky * W)) / (kx * ky),
				Area = Quad(delegate(double p, double q)
				{
					double num8 = A * kx * Math.Cos(kx * p) * Math.Sin(ky * q);
					double num9 = A * ky * Math.Sin(kx * p) * Math.Cos(ky * q);
					return Math.Sqrt(1.0 + num8 * num8 + num9 * num9);
				}, L, W, 220),
				AreaIsClosedForm = false,
				MaxHeight = z0 + A,
				VolumeBound = (double h) => LW * M3 * h * h / 4.0,
				AreaBound = (double h) => LW * 2.0 * M3 * Math.Sqrt(2.0) * h,
				BoundBasis = "Hessian norm <= A (kx^2 + ky^2)"
			};
		}
		case "cone":
		{
			double j = 0.4;
			double R = Math.Sqrt(L * L + W * W) / 2.0;
			double num4 = L / 2.0;
			double num5 = W / 2.0;
			double num6 = (2.0 * num4 * num5 * R + num4 * num4 * num4 * Math.Log((num5 + R) / num4) + num5 * num5 * num5 * Math.Log((num4 + R) / num5)) / 6.0;
			double num7 = 4.0 * num6;
			return new KnownSurface
			{
				Name = "cone",
				Description = $"z = {z0} + {j} (R - r), r the distance from the centre, R the half diagonal: an upright cone (slope {j} everywhere)",
				Height = (double p, double q) => z0 + j * (R - Math.Sqrt((p - L / 2.0) * (p - L / 2.0) + (q - W / 2.0) * (q - W / 2.0))),
				Length = L,
				Width = W,
				Step = step,
				BaseHeight = z0,
				Integral = z0 * LW + j * (R * LW - num7),
				Area = Math.Sqrt(1.0 + j * j) * LW,
				AreaIsClosedForm = true,
				MaxHeight = z0 + j * R,
				VolumeBound = delegate(double h)
				{
					double num11 = Math.Sqrt(2.0) * h;
					return Math.PI * 9.0 * j * num11 * num11 * num11 + Math.PI * j * num11 * num11 * R;
				},
				AreaBound = delegate(double h)
				{
					double num10 = Math.Sqrt(2.0) * h;
					return Math.PI * 18.0 * num10 * num10 * j + Math.PI * 8.0 * j * num10 * R;
				},
				BoundBasis = "apex cells (r < 3 diam): Lipschitz bound k diam; elsewhere Hessian norm k / (r - diam)"
			};
		}
		case "pyramid":
		{
			double k = 0.4;
			double S = Math.Max(L, W) / 2.0;
			double num = Math.Max(L, W) / 2.0;
			double num2 = Math.Min(L, W) / 2.0;
			double num3 = 2.0 * num * num * num2 + 2.0 * num2 * num2 * num2 / 3.0;
			return new KnownSurface
			{
				Name = "pyramid",
				Description = $"z = {z0} + {k} (S - max(|p - L/2|, |q - W/2|)): a four-sided pyramid (slope {k} on every face)",
				Height = (double p, double q) => z0 + k * (S - Math.Max(Math.Abs(p - L / 2.0), Math.Abs(q - W / 2.0))),
				Length = L,
				Width = W,
				Step = step,
				BaseHeight = z0,
				Integral = z0 * LW + k * (S * LW - num3),
				Area = Math.Sqrt(1.0 + k * k) * LW,
				AreaIsClosedForm = true,
				MaxHeight = z0 + k * S,
				VolumeBound = delegate(double h)
				{
					double num13 = Math.Sqrt(2.0) * h;
					return k * num13 * (2.0 * Math.Sqrt(L * L + W * W) * 2.0 * num13);
				},
				AreaBound = delegate(double h)
				{
					double num12 = Math.Sqrt(2.0) * h;
					return 2.0 * k * (2.0 * Math.Sqrt(L * L + W * W) * 2.0 * num12);
				},
				BoundBasis = "only cells crossing the two diagonal creases are affected (width 2 diam); error per triangle <= k diam"
			};
		}
		default:
			throw new ArgumentException("unknown known-answer surface '" + name + "' (plane, paraboloid, sinusoid, saddle, cone, pyramid)");
		}
		static string fmt(double d)
		{
			return d.ToString("G6", CultureInfo.InvariantCulture);
		}
	}

	public static Row Check(KnownSurface s, DiagonalRule rule, double baseZ)
	{
		ArraySource arraySource = s.Build();
		GridInfo info = arraySource.Info;
		Aoi aoi = Aoi.Rect(info.X0, info.Y(info.Rows - 1), info.X(info.Cols - 1), info.Y0, s.Name);
		SurfaceResult surfaceResult = ExactGrid.Build(arraySource, aoi, new SurfaceOptions
		{
			Diagonal = rule,
			FaceBudget = long.MaxValue
		});
		SolidResult solidResult = SolidBuilder.Build(surfaceResult, new SolidOptions
		{
			BaseElevation = baseZ
		});
		VerificationReport verificationReport = Verifier.Verify(arraySource, aoi, solidResult.Vertices, solidResult.Triangles, new ModelTransform(), new VerifyContext
		{
			Mode = "EXACT",
			Tolerance = 0.0
		}, expectSolid: true);
		double signedVolume = verificationReport.Topology.SignedVolume;
		double num = s.ExactVolumeAbove(baseZ);
		double num2 = 0.0;
		double[] vertices = surfaceResult.Vertices;
		int[] triangles = surfaceResult.Triangles;
		for (int i = 0; i < triangles.Length; i += 3)
		{
			int num3 = triangles[i];
			int num4 = triangles[i + 1];
			int num5 = triangles[i + 2];
			double num6 = vertices[3 * num4] - vertices[3 * num3];
			double num7 = vertices[3 * num4 + 1] - vertices[3 * num3 + 1];
			double num8 = vertices[3 * num4 + 2] - vertices[3 * num3 + 2];
			double num9 = vertices[3 * num5] - vertices[3 * num3];
			double num10 = vertices[3 * num5 + 1] - vertices[3 * num3 + 1];
			double num11 = vertices[3 * num5 + 2] - vertices[3 * num3 + 2];
			double num12 = num7 * num11 - num8 * num10;
			double num13 = num8 * num9 - num6 * num11;
			double num14 = num6 * num10 - num7 * num9;
			num2 += 0.5 * Math.Sqrt(num12 * num12 + num13 * num13 + num14 * num14);
		}
		double num15 = Math.Abs(signedVolume - num);
		double num16 = Math.Abs(num2 - s.Area);
		double num17 = s.VolumeTolerance(s.Step);
		double num18 = s.AreaTolerance(s.Step);
		bool pass = num15 <= num17 && num16 <= num18 && verificationReport.Verified && verificationReport.Topology.IsValidSolid;
		return new Row(s.Name, rule.ToString(), num, signedVolume, num15, num17, s.Area, num2, num16, num18, verificationReport.Topology.IsValidSolid, verificationReport.Verified, pass, System.FormattableString.Invariant($"volume error {num15:E2} (bound {num17:E2}), area error {num16:E2} (bound {num18:E2}), Euler {verificationReport.Topology.EulerCharacteristic}, max |dz| at nodes {verificationReport.Nodes.MaxAbs:G3}"));
	}

	public static List<Row> RunAll(int cols = 101, int rows = 101, double step = 0.5)
	{
		List<Row> list = new List<Row>();
		string[] names = Names;
		for (int i = 0; i < names.Length; i++)
		{
			KnownSurface knownSurface = Create(names[i], cols, rows, step);
			double baseZ = Math.Floor(knownSurface.BaseHeight - 5.0);
			DiagonalRule[] array = new DiagonalRule[3]
			{
				DiagonalRule.FixedNW,
				DiagonalRule.FixedNE,
				DiagonalRule.BestFit
			};
			foreach (DiagonalRule rule in array)
			{
				list.Add(Check(knownSurface, rule, baseZ));
			}
		}
		return list;
	}
}
