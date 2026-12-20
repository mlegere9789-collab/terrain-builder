using System;
using System.Globalization;
using Terra.Core;

namespace Terra.Surface;

public sealed class ControlSurface
{
	public const string Label = "APPROXIMATING";

	public int DegreeU { get; init; }

	public int DegreeV { get; init; }

	public double[] KnotsU { get; init; } = Array.Empty<double>();


	public double[] KnotsV { get; init; } = Array.Empty<double>();


	public int CountU { get; init; }

	public int CountV { get; init; }

	public double[,,] ControlPoints { get; init; } = new double[0, 0, 0];


	public double Tolerance { get; init; }

	public double MaxDeviation { get; init; }

	public double RmsDeviation { get; init; }

	public long NodeCount { get; init; }

	public bool MeetsTolerance => MaxDeviation <= Tolerance;

	public (double x0, double y0, double x1, double y1) Extent { get; init; }

	public string Description => System.FormattableString.Invariant($"{"APPROXIMATING"} control-point surface: degree {DegreeU}x{DegreeV}, {CountU} x {CountV} control points for {NodeCount:N0} nodes; max deviation {MaxDeviation:G4} m, RMS {RmsDeviation:G4} m (tolerance {Tolerance:G4} m)");

	public ControlSurface Transformed(ModelTransform xf)
	{
		double[,,] array = new double[CountU, CountV, 3];
		for (int i = 0; i < CountU; i++)
		{
			for (int j = 0; j < CountV; j++)
			{
				var (num, num2, num3) = xf.Apply(ControlPoints[i, j, 0], ControlPoints[i, j, 1], ControlPoints[i, j, 2]);
				array[i, j, 0] = num;
				array[i, j, 1] = num2;
				array[i, j, 2] = num3;
			}
		}
		double num4 = xf.Scale * xf.Exaggeration;
		return new ControlSurface
		{
			DegreeU = DegreeU,
			DegreeV = DegreeV,
			KnotsU = KnotsU,
			KnotsV = KnotsV,
			CountU = CountU,
			CountV = CountV,
			ControlPoints = array,
			Tolerance = Tolerance * num4,
			MaxDeviation = MaxDeviation * num4,
			RmsDeviation = RmsDeviation * num4,
			NodeCount = NodeCount,
			Extent = Extent
		};
	}

	public static int FindSpan(int n, int p, double u, double[] U)
	{
		if (u >= U[n + 1])
		{
			return n;
		}
		if (u <= U[p])
		{
			return p;
		}
		int num = p;
		int num2 = n + 1;
		int num3 = (num + num2) / 2;
		while (u < U[num3] || u >= U[num3 + 1])
		{
			if (u < U[num3])
			{
				num2 = num3;
			}
			else
			{
				num = num3;
			}
			num3 = (num + num2) / 2;
		}
		return num3;
	}

	public static double[] BasisFuns(int span, double u, int p, double[] U)
	{
		double[] array = new double[p + 1];
		double[] array2 = new double[p + 1];
		double[] array3 = new double[p + 1];
		array[0] = 1.0;
		for (int i = 1; i <= p; i++)
		{
			array2[i] = u - U[span + 1 - i];
			array3[i] = U[span + i] - u;
			double num = 0.0;
			for (int j = 0; j < i; j++)
			{
				double num2 = array[j] / (array3[j + 1] + array2[i - j]);
				array[j] = num + array3[j + 1] * num2;
				num = array2[i - j] * num2;
			}
			array[i] = num;
		}
		return array;
	}

	public static double[] ClampedKnots(int count, int degree)
	{
		double[] array = new double[count + degree + 1];
		int num = count - degree;
		for (int i = 0; i < array.Length; i++)
		{
			array[i] = ((i <= degree) ? 0.0 : ((i >= count) ? 1.0 : ((double)(i - degree) / (double)num)));
		}
		return array;
	}

	public (double x, double y, double z) Evaluate(double u, double v)
	{
		int num = FindSpan(CountU - 1, DegreeU, u, KnotsU);
		int num2 = FindSpan(CountV - 1, DegreeV, v, KnotsV);
		double[] array = BasisFuns(num, u, DegreeU, KnotsU);
		double[] array2 = BasisFuns(num2, v, DegreeV, KnotsV);
		double num3 = 0.0;
		double num4 = 0.0;
		double num5 = 0.0;
		for (int i = 0; i <= DegreeU; i++)
		{
			for (int j = 0; j <= DegreeV; j++)
			{
				double num6 = array[i] * array2[j];
				int num7 = num - DegreeU + i;
				int num8 = num2 - DegreeV + j;
				num3 += num6 * ControlPoints[num7, num8, 0];
				num4 += num6 * ControlPoints[num7, num8, 1];
				num5 += num6 * ControlPoints[num7, num8, 2];
			}
		}
		return (x: num3, y: num4, z: num5);
	}

	public double HeightAt(double x, double y)
	{
		(double, double, double, double) extent = Extent;
		return Evaluate((x - extent.Item1) / (extent.Item3 - extent.Item1), (y - extent.Item2) / (extent.Item4 - extent.Item2)).z;
	}

	public static ControlSurface Fit(IElevationSource src, Aoi aoi, double tolerance, int degree = 3, BuildLog? log = null)
	{
		if (!(tolerance > 0.0) || !Compat.IsFinite(tolerance))
		{
			throw new TerraException(new Msg("E791", Severity.Block, "The tolerance of the control-point surface must be a positive number.", tolerance.ToString(CultureInfo.InvariantCulture), "Enter a tolerance in metres."));
		}
		if (degree < 2 || degree > 5)
		{
			throw new TerraException(new Msg("E791", Severity.Block, "The degree must be 2 to 5.", degree.ToString(), "Choose a degree between 2 and 5."));
		}
		if (aoi.Shape != 0)
		{
			throw new TerraException(new Msg("E791", Severity.Block, "A control-point surface needs a rectangular area.", aoi.Shape.ToString(), "Use a rectangle."));
		}
		GridInfo info = src.Info;
		GridWindow window = aoi.NodeWindow(info).Intersect(info.Full);
		if (window.IsEmpty)
		{
			throw new TerraException(Messages.E130(aoi.Name));
		}
		int cols = window.Cols;
		int rows = window.Rows;
		if (cols <= degree || rows <= degree)
		{
			throw new TerraException(new Msg("E791", Severity.Block, "The area has too few nodes for this degree.", $"{cols} x {rows} nodes, degree {degree}", "Use a larger area or a lower degree."));
		}
		float[] array = new float[window.Count];
		src.Read(window, array);
		for (int i = 0; i < array.Length; i++)
		{
			if (array[i] == info.NoData || float.IsNaN(array[i]) || float.IsInfinity(array[i]))
			{
				throw new TerraException(Messages.E150("a control-point surface cannot be fitted over nodata"));
			}
		}
		double x = info.X(window.Col0);
		double x2 = info.X(window.Col0 + cols - 1);
		double y = info.Y(window.Row0);
		double y2 = info.Y(window.Row0 + rows - 1);
		double[,] array2 = new double[cols, rows];
		for (int j = 0; j < rows; j++)
		{
			for (int k = 0; k < cols; k++)
			{
				array2[k, rows - 1 - j] = array[j * cols + k];
			}
		}
		int num = Math.Min(cols, Math.Max(degree + 1, cols / 8));
		int num2 = Math.Min(rows, Math.Max(degree + 1, rows / 8));
		ControlSurface controlSurface = null;
		while (true)
		{
			ControlSurface controlSurface2;
			try
			{
				controlSurface2 = FitOnce(array2, cols, rows, num, num2, degree, x, y2, x2, y, tolerance);
			}
			catch (TerraException) when (controlSurface != null)
			{
				log?.Add("controlsurface", $"fit with {num} x {num2} control points is singular; keeping the previous fit");
				break;
			}
			controlSurface = controlSurface2;
			log?.Add("controlsurface", controlSurface2.Description);
			if (controlSurface2.MeetsTolerance || (num >= cols && num2 >= rows))
			{
				break;
			}
			num = Math.Min(cols, (int)Math.Ceiling((double)num * 1.5) + 1);
			num2 = Math.Min(rows, (int)Math.Ceiling((double)num2 * 1.5) + 1);
		}
		return controlSurface;
	}

	private static ControlSurface FitOnce(double[,] D, int W, int H, int nu, int nv, int p, double x0, double y0, double x1, double y1, double tol)
	{
		double[] array = ClampedKnots(nu, p);
		double[] array2 = ClampedKnots(nv, p);
		(int, double[])[] array3 = BasisRows(W, nu, p, array);
		(int, double[])[] array4 = BasisRows(H, nv, p, array2);
		double[,] array5 = new double[nu, H];
		for (int i = 0; i < W; i++)
		{
			(int, double[]) tuple = array3[i];
			int item = tuple.Item1;
			double[] item2 = tuple.Item2;
			for (int j = 0; j <= p; j++)
			{
				int num = item - p + j;
				double num2 = item2[j];
				for (int k = 0; k < H; k++)
				{
					array5[num, k] += num2 * D[i, k];
				}
			}
		}
		double[,] array6 = new double[nu, nv];
		for (int l = 0; l < H; l++)
		{
			(int, double[]) tuple2 = array4[l];
			int item3 = tuple2.Item1;
			double[] item4 = tuple2.Item2;
			for (int m = 0; m <= p; m++)
			{
				int num3 = item3 - p + m;
				double num4 = item4[m];
				for (int n = 0; n < nu; n++)
				{
					array6[n, num3] += num4 * array5[n, l];
				}
			}
		}
		double[,] a = Gram(array3, nu, p);
		double[,] a2 = Gram(array4, nv, p);
		double[,] l2 = Cholesky(a, nu);
		double[,] l3 = Cholesky(a2, nv);
		double[,] array7 = new double[nu, nv];
		double[] array8 = new double[nu];
		for (int num5 = 0; num5 < nv; num5++)
		{
			for (int num6 = 0; num6 < nu; num6++)
			{
				array8[num6] = array6[num6, num5];
			}
			SolveChol(l2, nu, array8);
			for (int num7 = 0; num7 < nu; num7++)
			{
				array7[num7, num5] = array8[num7];
			}
		}
		double[] array9 = new double[nv];
		double[,] array10 = new double[nu, nv];
		for (int num8 = 0; num8 < nu; num8++)
		{
			for (int num9 = 0; num9 < nv; num9++)
			{
				array9[num9] = array7[num8, num9];
			}
			SolveChol(l3, nv, array9);
			for (int num10 = 0; num10 < nv; num10++)
			{
				array10[num8, num10] = array9[num10];
			}
		}
		double[,,] array11 = new double[nu, nv, 3];
		double[] array12 = Greville(nu, p, array);
		double[] array13 = Greville(nv, p, array2);
		for (int num11 = 0; num11 < nu; num11++)
		{
			for (int num12 = 0; num12 < nv; num12++)
			{
				array11[num11, num12, 0] = x0 + array12[num11] * (x1 - x0);
				array11[num11, num12, 1] = y0 + array13[num12] * (y1 - y0);
				array11[num11, num12, 2] = array10[num11, num12];
			}
		}
		double num13 = 0.0;
		double num14 = 0.0;
		double[] array14 = new double[nu];
		for (int num15 = 0; num15 < H; num15++)
		{
			var (num16, array15) = array4[num15];
			Compat.Clear(array14);
			for (int num17 = 0; num17 <= p; num17++)
			{
				int num18 = num16 - p + num17;
				for (int num19 = 0; num19 < nu; num19++)
				{
					array14[num19] += array15[num17] * array10[num19, num18];
				}
			}
			for (int num20 = 0; num20 < W; num20++)
			{
				(int, double[]) tuple4 = array3[num20];
				int item5 = tuple4.Item1;
				double[] item6 = tuple4.Item2;
				double num21 = 0.0;
				for (int num22 = 0; num22 <= p; num22++)
				{
					num21 += item6[num22] * array14[item5 - p + num22];
				}
				double num23 = Math.Abs(num21 - D[num20, num15]);
				num13 = Math.Max(num13, num23);
				num14 += num23 * num23;
			}
		}
		return new ControlSurface
		{
			DegreeU = p,
			DegreeV = p,
			KnotsU = array,
			KnotsV = array2,
			CountU = nu,
			CountV = nv,
			ControlPoints = array11,
			Tolerance = tol,
			MaxDeviation = num13,
			RmsDeviation = Math.Sqrt(num14 / ((double)W * (double)H)),
			NodeCount = (long)W * (long)H,
			Extent = (x0: x0, y0: y0, x1: x1, y1: y1)
		};
	}

	private static (int span, double[] N)[] BasisRows(int m, int n, int p, double[] K)
	{
		(int, double[])[] array = new(int, double[])[m];
		for (int i = 0; i < m; i++)
		{
			double u = ((m == 1) ? 0.0 : ((double)i / (double)(m - 1)));
			int num = FindSpan(n - 1, p, u, K);
			array[i] = (num, BasisFuns(num, u, p, K));
		}
		return array;
	}

	private static double[] Greville(int n, int p, double[] K)
	{
		double[] array = new double[n];
		for (int i = 0; i < n; i++)
		{
			double num = 0.0;
			for (int j = 1; j <= p; j++)
			{
				num += K[i + j];
			}
			array[i] = num / (double)p;
		}
		return array;
	}

	private static double[,] Gram((int span, double[] N)[] rows, int n, int p)
	{
		double[,] array = new double[n, n];
		for (int i = 0; i < rows.Length; i++)
		{
			(int span, double[] N) tuple = rows[i];
			int item = tuple.span;
			double[] item2 = tuple.N;
			for (int j = 0; j <= p; j++)
			{
				for (int k = 0; k <= p; k++)
				{
					array[item - p + j, item - p + k] += item2[j] * item2[k];
				}
			}
		}
		return array;
	}

	private static double[,] Cholesky(double[,] A, int n)
	{
		double[,] array = new double[n, n];
		for (int i = 0; i < n; i++)
		{
			for (int j = 0; j <= i; j++)
			{
				double num = A[i, j];
				for (int k = 0; k < j; k++)
				{
					num -= array[i, k] * array[j, k];
				}
				if (i == j)
				{
					if (!(num > 0.0))
					{
						throw new TerraException(new Msg("E791", Severity.Block, "The control-point fit is singular.", $"pivot {num}", "Use fewer control points or a lower degree."));
					}
					array[i, i] = Math.Sqrt(num);
				}
				else
				{
					array[i, j] = num / array[j, j];
				}
			}
		}
		return array;
	}

	private static void SolveChol(double[,] L, int n, double[] b)
	{
		for (int i = 0; i < n; i++)
		{
			double num = b[i];
			for (int j = 0; j < i; j++)
			{
				num -= L[i, j] * b[j];
			}
			b[i] = num / L[i, i];
		}
		for (int num2 = n - 1; num2 >= 0; num2--)
		{
			double num3 = b[num2];
			for (int k = num2 + 1; k < n; k++)
			{
				num3 -= L[k, num2] * b[k];
			}
			b[num2] = num3 / L[num2, num2];
		}
	}
}
