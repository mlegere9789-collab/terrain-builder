using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.IO.Photos;

public static class GcpFit
{
	public static GcpFitResult Fit(IReadOnlyList<Gcp> gcps, GcpModel model = GcpModel.Auto)
	{
		int count = gcps.Count;
		if (count < 3)
		{
			throw new TerraException(Messages.E201($"{count} ground control point(s): at least 3 are needed"));
		}
		if (gcps.Any((Gcp g) => !Compat.IsFinite(g.Col) || !Compat.IsFinite(g.Row) || !Compat.IsFinite(g.X) || !Compat.IsFinite(g.Y)))
		{
			throw new TerraException(Messages.E201("ground control point with a non-numeric coordinate"));
		}
		if (model == GcpModel.Auto)
		{
			model = GcpModel.Affine;
		}
		if (model == GcpModel.Projective && count < 4)
		{
			throw new TerraException(Messages.E201("a projective fit needs at least 4 ground control points"));
		}
		double mc = gcps.Average((Gcp g) => g.Col);
		double mr = gcps.Average((Gcp g) => g.Row);
		double mx = gcps.Average((Gcp g) => g.X);
		double my = gcps.Average((Gcp g) => g.Y);
		double sc = Math.Max(1E-12, Math.Sqrt(gcps.Average((Gcp g) => (g.Col - mc) * (g.Col - mc) + (g.Row - mr) * (g.Row - mr))));
		double sg = Math.Max(1E-12, Math.Sqrt(gcps.Average((Gcp g) => (g.X - mx) * (g.X - mx) + (g.Y - my) * (g.Y - my))));
		(double, double, double, double)[] array = gcps.Select((Gcp g) => ((g.Col - mc) / sc, (g.Row - mr) / sc, (g.X - mx) / sg, (g.Y - my) / sg)).ToArray();
		IPixelMap map;
		if (model == GcpModel.Affine)
		{
			double[] array2 = Solve(array.Select(((double, double, double, double) p) => new double[3] { p.Item1, p.Item2, 1.0 }).ToArray(), array.Select(((double, double, double, double) p) => p.Item3).ToArray(), "control points are collinear or coincide");
			double[] array3 = Solve(array.Select(((double, double, double, double) p) => new double[3] { p.Item1, p.Item2, 1.0 }).ToArray(), array.Select(((double, double, double, double) p) => p.Item4).ToArray(), "control points are collinear or coincide");
			double num = sg / sc;
			map = new Affine(array2[0] * num, array2[1] * num, mx + sg * array2[2] - num * (array2[0] * mc + array2[1] * mr), array3[0] * num, array3[1] * num, my + sg * array3[2] - num * (array3[0] * mc + array3[1] * mr));
			if (!((Affine)(object)map).IsInvertible)
			{
				throw new TerraException(Messages.E201("control points define a singular placement"));
			}
		}
		else
		{
			List<double[]> list = new List<double[]>();
			List<double> list2 = new List<double>();
			(double, double, double, double)[] array4 = array;
			for (int i = 0; i < array4.Length; i++)
			{
				(double, double, double, double) tuple = array4[i];
				list.Add(new double[8]
				{
					tuple.Item1,
					tuple.Item2,
					1.0,
					0.0,
					0.0,
					0.0,
					(0.0 - tuple.Item3) * tuple.Item1,
					(0.0 - tuple.Item3) * tuple.Item2
				});
				list2.Add(tuple.Item3);
				list.Add(new double[8]
				{
					0.0,
					0.0,
					0.0,
					tuple.Item1,
					tuple.Item2,
					1.0,
					(0.0 - tuple.Item4) * tuple.Item1,
					(0.0 - tuple.Item4) * tuple.Item2
				});
				list2.Add(tuple.Item4);
			}
			double[] array5 = Solve(list.ToArray(), list2.ToArray(), "control points are degenerate for a projective fit");
			double[,] a = new double[3, 3]
			{
				{
					array5[0],
					array5[1],
					array5[2]
				},
				{
					array5[3],
					array5[4],
					array5[5]
				},
				{
					array5[6],
					array5[7],
					1.0
				}
			};
			double[,] b = new double[3, 3]
			{
				{
					1.0 / sc,
					0.0,
					(0.0 - mc) / sc
				},
				{
					0.0,
					1.0 / sc,
					(0.0 - mr) / sc
				},
				{ 0.0, 0.0, 1.0 }
			};
			double[,] array6 = Mul(new double[3, 3]
			{
				{ sg, 0.0, mx },
				{ 0.0, sg, my },
				{ 0.0, 0.0, 1.0 }
			}, Mul(a, b));
			double num2 = array6[2, 2];
			map = new HomographyMap(new double[8]
			{
				array6[0, 0] / num2,
				array6[0, 1] / num2,
				array6[0, 2] / num2,
				array6[1, 0] / num2,
				array6[1, 1] / num2,
				array6[1, 2] / num2,
				array6[2, 0] / num2,
				array6[2, 1] / num2
			});
		}
		double[] array7 = gcps.Select(delegate(Gcp g)
		{
			var (num3, num4) = map.ToGround(g.Col, g.Row);
			return Math.Sqrt((num3 - g.X) * (num3 - g.X) + (num4 - g.Y) * (num4 - g.Y));
		}).ToArray();
		double? rmsOther = null;
		if (model == GcpModel.Affine && count >= 4)
		{
			try
			{
				rmsOther = Fit(gcps, GcpModel.Projective).RmsGround;
			}
			catch (TerraException)
			{
			}
		}
		return new GcpFitResult
		{
			Map = map,
			Model = model,
			Residuals = array7,
			RmsGround = Math.Sqrt(array7.Sum((double r) => r * r) / (double)count),
			MaxResidual = array7.Max(),
			RmsOther = rmsOther
		};
	}

	private static double[,] Mul(double[,] a, double[,] b)
	{
		double[,] array = new double[3, 3];
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				for (int k = 0; k < 3; k++)
				{
					array[i, j] += a[i, k] * b[k, j];
				}
			}
		}
		return array;
	}

	private static double[] Solve(double[][] a, double[] b, string failure)
	{
		int num = a.Length;
		int num2 = a[0].Length;
		double[,] array = new double[num2, num2 + 1];
		for (int i = 0; i < num; i++)
		{
			for (int j = 0; j < num2; j++)
			{
				for (int k = 0; k < num2; k++)
				{
					array[j, k] += a[i][j] * a[i][k];
				}
				array[j, num2] += a[i][j] * b[i];
			}
		}
		for (int l = 0; l < num2; l++)
		{
			int num3 = l;
			for (int m = l + 1; m < num2; m++)
			{
				if (Math.Abs(array[m, l]) > Math.Abs(array[num3, l]))
				{
					num3 = m;
				}
			}
			if (Math.Abs(array[num3, l]) < 1E-12)
			{
				throw new TerraException(Messages.E201(failure));
			}
			if (num3 != l)
			{
				for (int n = 0; n <= num2; n++)
				{
					ref double reference = ref array[num3, n];
					ref double reference2 = ref array[l, n];
					double num4 = array[l, n];
					double num5 = array[num3, n];
					reference = num4;
					reference2 = num5;
				}
			}
			for (int num6 = 0; num6 < num2; num6++)
			{
				if (num6 != l)
				{
					double num7 = array[num6, l] / array[l, l];
					for (int num8 = l; num8 <= num2; num8++)
					{
						array[num6, num8] -= num7 * array[l, num8];
					}
				}
			}
		}
		double[] array2 = new double[num2];
		for (int num9 = 0; num9 < num2; num9++)
		{
			array2[num9] = array[num9, num2] / array[num9, num9];
		}
		return array2;
	}
}
