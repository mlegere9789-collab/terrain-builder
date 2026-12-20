using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Surface;

public static class DiagonalRuleTable
{
	private struct Kahan
	{
		public double Sum;

		public double C;

		public void Add(double x)
		{
			double num = x - C;
			double num2 = Sum + num;
			C = num2 - Sum - num;
			Sum = num2;
		}
	}

	public static readonly DiagonalRule[] Rules = new DiagonalRule[5]
	{
		DiagonalRule.FixedNE,
		DiagonalRule.FixedNW,
		DiagonalRule.Alternating,
		DiagonalRule.Shortest,
		DiagonalRule.BestFit
	};

	public static IReadOnlyList<DiagonalRuleRow> Compute(IElevationSource src, Aoi aoi, DiagonalRule reference = DiagonalRule.BestFit, int bandRows = 256)
	{
		GridInfo info = src.Info;
		GridWindow w = aoi.NodeWindow(info).Intersect(info.Full);
		List<DiagonalRuleRow> list = new List<DiagonalRuleRow>();
		if (w.IsEmpty || w.Cols < 2 || w.Rows < 2)
		{
			return list;
		}
		bool[] mask = ((aoi.Shape == AoiShape.Rectangle) ? null : aoi.NodeMask(info, w));
		float nd = info.NoData;
		double num = Math.Abs(info.Dx);
		double num2 = Math.Abs(info.Dy);
		int W = w.Cols;
		double num3 = double.MaxValue;
		for (int k = 0; k < w.Rows; k += bandRows)
		{
			Cancel.Poll();
			int num4 = Math.Min(bandRows, w.Rows - k);
			float[] array = new float[(long)num4 * (long)W];
			src.Read(new GridWindow(w.Col0, w.Row0 + k, W, num4), array);
			for (int l = 0; l < num4; l++)
			{
				for (int n = 0; n < W; n++)
				{
					int num5 = l * W + n;
					if (Ok(array, num5, mask, (long)(k + l) * (long)W + n))
					{
						num3 = Math.Min(num3, array[num5]);
					}
				}
			}
		}
		if (num3 == double.MaxValue)
		{
			return list;
		}
		Kahan[] array2 = new Kahan[Rules.Length];
		Kahan[] array3 = new Kahan[Rules.Length];
		long[] array4 = new long[Rules.Length];
		double[] array5 = new double[Rules.Length];
		int num6 = Array.IndexOf(Rules, reference);
		long num7 = 0L;
		for (int num8 = 0; num8 < w.Rows - 1; num8 += bandRows)
		{
			Cancel.Poll();
			int top = Math.Max(0, num8 - 1);
			int num9 = Math.Min(w.Rows, num8 + bandRows + 1 + 1);
			int j = num9 - top;
			float[] z2 = new float[(long)j * (long)W];
			src.Read(new GridWindow(w.Col0, w.Row0 + top, W, j), z2);
			GridWindow win = new GridWindow(w.Col0, w.Row0 + top, W, j);
			for (int num10 = num8; num10 < Math.Min(w.Rows - 1, num8 + bandRows); num10++)
			{
				int num11 = num10 - top;
				for (int num12 = 0; num12 < W - 1; num12++)
				{
					if (!Valid(num12, num11) || !Valid(num12 + 1, num11) || !Valid(num12, num11 + 1) || !Valid(num12 + 1, num11 + 1))
					{
						continue;
					}
					num7++;
					double num13 = z2[num11 * W + num12];
					double num14 = z2[num11 * W + num12 + 1];
					double num15 = z2[(num11 + 1) * W + num12];
					double num16 = z2[(num11 + 1) * W + num12 + 1];
					double num17 = (num13 + num16) / 2.0;
					double num18 = (num15 + num14) / 2.0;
					double num19 = Math.Abs(num17 - num18);
					bool[] array6 = new bool[Rules.Length];
					for (int num20 = 0; num20 < Rules.Length; num20++)
					{
						array6[num20] = ExactGrid.UseBackslash(Rules[num20], num12, num11, win, z2, W, j, info, nd, Valid);
					}
					for (int num21 = 0; num21 < Rules.Length; num21++)
					{
						(double, double, double, double, double, double, double, double, double, double, double, double, double, double, double, double, double, double) tuple = ((!array6[num21]) ? (0.0, 1.0, num13, 0.0, 0.0, num15, 1.0, 1.0, num14, 0.0, 0.0, num15, 1.0, 0.0, num16, 1.0, 1.0, num14) : (0.0, 1.0, num13, 0.0, 0.0, num15, 1.0, 0.0, num16, 0.0, 1.0, num13, 1.0, 0.0, num16, 1.0, 1.0, num14));
						array2[num21].Add(num * num2 / 2.0 * ((tuple.Item3 + tuple.Item6 + tuple.Rest.Item2) / 3.0 - num3) + num * num2 / 2.0 * ((tuple.Rest.Item5 + tuple.Rest.Rest.Item1 + tuple.Rest.Rest.Item4) / 3.0 - num3));
						array3[num21].Add(Tri(num, num2, tuple.Item1, tuple.Item2, tuple.Item3, tuple.Item4, tuple.Item5, tuple.Item6, tuple.Item7, tuple.Rest.Item1, tuple.Rest.Item2) + Tri(num, num2, tuple.Rest.Item3, tuple.Rest.Item4, tuple.Rest.Item5, tuple.Rest.Item6, tuple.Rest.Item7, tuple.Rest.Rest.Item1, tuple.Rest.Rest.Item2, tuple.Rest.Rest.Item3, tuple.Rest.Rest.Item4));
						if (num21 != num6 && array6[num21] != array6[num6] && num19 > 0.0)
						{
							array4[num21]++;
							if (num19 > array5[num21])
							{
								array5[num21] = num19;
							}
						}
					}
				}
			}
			bool Valid(int c, int r)
			{
				if (c >= 0 && r >= 0 && c < W && r < j)
				{
					return Ok(z2, r * W + c, mask, (long)(top + r) * (long)W + c);
				}
				return false;
			}
		}
		for (int num22 = 0; num22 < Rules.Length; num22++)
		{
			list.Add(new DiagonalRuleRow(Rules[num22], array2[num22].Sum, array3[num22].Sum, array2[num22].Sum - array2[num6].Sum, array3[num22].Sum - array3[num6].Sum, array4[num22], (num7 == 0L) ? 0.0 : ((double)array4[num22] / (double)num7), array5[num22]));
		}
		return list;
		bool Ok(float[] z, int i, bool[]? m, long maskIndex)
		{
			if ((m == null || m[maskIndex]) && z[i] != nd && !float.IsNaN(z[i]))
			{
				return !float.IsInfinity(z[i]);
			}
			return false;
		}
	}

	private static double Tri(double sx, double sy, double ax, double ay, double az, double bx, double by, double bz, double cx, double cy, double cz)
	{
		double num = (bx - ax) * sx;
		double num2 = (by - ay) * sy;
		double num3 = bz - az;
		double num4 = (cx - ax) * sx;
		double num5 = (cy - ay) * sy;
		double num6 = cz - az;
		double num7 = num2 * num6 - num3 * num5;
		double num8 = num3 * num4 - num * num6;
		double num9 = num * num5 - num2 * num4;
		return 0.5 * Math.Sqrt(num7 * num7 + num8 * num8 + num9 * num9);
	}

	private static string F(double v, string f)
	{
		return v.ToString(f, Terra.Core.FrFormat.RunCulture);
	}

	public static ReportTable ToReportTable(IReadOnlyList<DiagonalRuleRow> rows, DiagonalRule reference = DiagonalRule.BestFit)
	{
		return new ReportTable("Diagonal sensitivity per rule", $"Each grid cell can be split along either diagonal. For every rule: the volume under the surface it builds (above the lowest node of the area), its surface area, and how it differs from the reference rule {reference}: cells triangulated differently and the largest height difference at a cell centre. " + "At a cell centre the two possible triangulations of a grid cell differ by |z00 + z11 - z10 - z01| / 2. A source model built from selected points (a TIN) rather than from the grid nodes cannot be recovered by any diagonal rule; the rule only decides which of the two grid surfaces is built.", new string[8]
		{
			"Rule",
			"Volume (m3)",
			"Volume vs " + reference.ToString() + " (m3)",
			"Surface area (m2)",
			"Area vs " + reference.ToString() + " (m2)",
			"Cells differing",
			"Differing (%)",
			"Max dz at a centre (m)"
		}, ((IEnumerable<DiagonalRuleRow>)rows).Select((Func<DiagonalRuleRow, IReadOnlyList<string>>)((DiagonalRuleRow r) => new string[8]
		{
			r.Rule.ToString() + ((r.Rule == reference) ? " (reference)" : ""),
			F(r.Volume, "F3"),
			F(r.DeltaVolume, "+0.000;-0.000;0.000"),
			F(r.Area, "F3"),
			F(r.DeltaArea, "+0.000;-0.000;0.000"),
			r.CellsDifferent.ToString("N0", CultureInfo.InvariantCulture),
			F(100.0 * r.FractionDifferent, "F2"),
			F(r.MaxDz, "F4")
		})).ToList());
	}
}
