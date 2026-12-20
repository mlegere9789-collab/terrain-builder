using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public sealed class CameraModel
{
	public int Width { get; init; }

	public int Height { get; init; }

	public double Fx { get; set; }

	public double Fy { get; set; }

	public double Cx { get; set; }

	public double Cy { get; set; }

	public double Skew { get; set; }

	public double K1 { get; set; }

	public double K2 { get; set; }

	public double P1 { get; set; }

	public double P2 { get; set; }

	public double[] R { get; set; } = new double[9] { 1.0, 0.0, 0.0, 0.0, 1.0, 0.0, 0.0, 0.0, 1.0 };


	public double[] C { get; set; } = new double[3];


	public double[] Origin { get; set; } = new double[3];


	public string Source { get; set; } = "given";


	public double? RmsPixels { get; set; }

	public double? MaxPixels { get; set; }

	public int ControlPoints { get; set; }

	public (double x, double y, double z) Forward => (x: R[6], y: R[7], z: R[8]);

	public bool Project(double X, double Y, double Z, out double u, out double v, out double depth)
	{
		double num = X - C[0];
		double num2 = Y - C[1];
		double num3 = Z - C[2];
		double num4 = R[0] * num + R[1] * num2 + R[2] * num3;
		double num5 = R[3] * num + R[4] * num2 + R[5] * num3;
		double num6 = (depth = R[6] * num + R[7] * num2 + R[8] * num3);
		u = (v = 0.0);
		if (num6 <= 1E-09)
		{
			return false;
		}
		double num7 = num4 / num6;
		double num8 = num5 / num6;
		double num9 = num7 * num7 + num8 * num8;
		double num10 = 1.0 + K1 * num9 + K2 * num9 * num9;
		double num11 = num7 * num10 + 2.0 * P1 * num7 * num8 + P2 * (num9 + 2.0 * num7 * num7);
		double num12 = num8 * num10 + P1 * (num9 + 2.0 * num8 * num8) + 2.0 * P2 * num7 * num8;
		u = Fx * num11 + Skew * num12 + Cx;
		v = Fy * num12 + Cy;
		return true;
	}

	public (double x, double y, double z) ToCamera(double X, double Y, double Z)
	{
		double num = X - C[0];
		double num2 = Y - C[1];
		double num3 = Z - C[2];
		return (x: R[0] * num + R[1] * num2 + R[2] * num3, y: R[3] * num + R[4] * num2 + R[5] * num3, z: R[6] * num + R[7] * num2 + R[8] * num3);
	}

	public CameraModel Clone()
	{
		return new CameraModel
		{
			Width = Width,
			Height = Height,
			Fx = Fx,
			Fy = Fy,
			Cx = Cx,
			Cy = Cy,
			Skew = Skew,
			K1 = K1,
			K2 = K2,
			P1 = P1,
			P2 = P2,
			R = (double[])R.Clone(),
			C = (double[])C.Clone(),
			Origin = (double[])Origin.Clone(),
			Source = Source,
			RmsPixels = RmsPixels,
			MaxPixels = MaxPixels,
			ControlPoints = ControlPoints
		};
	}

	public static double[] RotationFromYawPitchRoll(double yawDeg, double pitchDeg, double rollDeg)
	{
		double num = yawDeg * Math.PI / 180.0;
		double num2 = pitchDeg * Math.PI / 180.0;
		double num3 = rollDeg * Math.PI / 180.0;
		double[] array = new double[3]
		{
			Math.Sin(num) * Math.Cos(num2),
			Math.Cos(num) * Math.Cos(num2),
			0.0 - Math.Sin(num2)
		};
		double[] array2 = new double[3]
		{
			Math.Cos(num),
			0.0 - Math.Sin(num),
			0.0
		};
		double[] array3 = Cross(array, array2);
		double num4 = Math.Cos(num3);
		double num5 = Math.Sin(num3);
		double[] array4 = new double[3];
		double[] array5 = new double[3];
		for (int i = 0; i < 3; i++)
		{
			array4[i] = array2[i] * num4 + array3[i] * num5;
			array5[i] = (0.0 - array2[i]) * num5 + array3[i] * num4;
		}
		return new double[9]
		{
			array4[0],
			array4[1],
			array4[2],
			array5[0],
			array5[1],
			array5[2],
			array[0],
			array[1],
			array[2]
		};
	}

	public static CameraModel FromSpec(CameraSpec s, int width, int height, double[] origin)
	{
		double num = ((s.FocalPx > 0.0) ? s.FocalPx : ((s.FocalMm > 0.0 && s.SensorWidthMm > 0.0) ? (s.FocalMm / s.SensorWidthMm * (double)width) : 0.0));
		double cx = s.Cx ?? ((double)(width - 1) / 2.0);
		double cy = s.Cy ?? ((double)(height - 1) / 2.0);
		if (s.Gcps.Count >= 4 && (s.Position == null || (s.Rotation == null && num == 0.0)) && s.Position == null)
		{
			List<CameraCorrespondence> pts = s.Gcps.Select((GcpSpec g) => new CameraCorrespondence(g.X, g.Y, g.Z, g.Col, g.Row)).ToList();
			CameraModel cameraModel = ((!(num > 0.0)) ? EstimateDlt(pts, width, height, s.Refine, origin) : EstimatePnP(pts, width, height, num, cx, cy, s.Refine, origin));
			cameraModel.K1 = s.K1;
			cameraModel.K2 = s.K2;
			cameraModel.P1 = s.P1;
			cameraModel.P2 = s.P2;
			return cameraModel;
		}
		if (num <= 0.0)
		{
			throw new TerraException(Messages.E201("camera photo without focal length (set FocalPx, or FocalMm and SensorWidthMm, or give at least 6 control points)"));
		}
		double[] position = s.Position;
		if (position == null || position.Length != 3)
		{
			throw new TerraException(Messages.E201("camera photo without position (set Position, or give control points)"));
		}
		CameraModel cameraModel2 = new CameraModel
		{
			Width = width,
			Height = height,
			Fx = num,
			Fy = num,
			Cx = cx,
			Cy = cy,
			K1 = s.K1,
			K2 = s.K2,
			P1 = s.P1,
			P2 = s.P2,
			C = (double[])s.Position.Clone(),
			Origin = origin,
			Source = "given pose"
		};
		position = s.Rotation;
		cameraModel2.R = ((position != null && position.Length == 9) ? ((double[])s.Rotation.Clone()) : RotationFromYawPitchRoll(s.YawDeg, s.PitchDeg, s.RollDeg));
		if (s.Gcps.Count > 0)
		{
			cameraModel2.ReportResiduals(s.Gcps.Select((GcpSpec g) => new CameraCorrespondence(g.X, g.Y, g.Z, g.Col, g.Row)).ToList());
		}
		return cameraModel2;
	}

	public void ReportResiduals(IReadOnlyList<CameraCorrespondence> pts)
	{
		double num = 0.0;
		double num2 = 0.0;
		int num3 = 0;
		foreach (CameraCorrespondence pt in pts)
		{
			if (!Project(pt.X, pt.Y, pt.Z, out var u, out var v, out var _))
			{
				num += 1000000000000.0;
				num2 = 1000000.0;
				num3++;
			}
			else
			{
				double num4 = (u - pt.Col) * (u - pt.Col) + (v - pt.Row) * (v - pt.Row);
				num += num4;
				num2 = Math.Max(num2, Math.Sqrt(num4));
				num3++;
			}
		}
		RmsPixels = Math.Sqrt(num / (double)Math.Max(1, num3));
		MaxPixels = num2;
		ControlPoints = num3;
	}

	public static CameraModel EstimateDlt(IReadOnlyList<CameraCorrespondence> pts, int width, int height, bool refine, double[]? origin = null)
	{
		double[] origin2 = origin;
		int count = pts.Count;
		if (count < 6)
		{
			throw new TerraException(Messages.E201($"{count} control points: a DLT needs at least 6 non-coplanar points (or known camera intrinsics and at least 4 points)"));
		}
		if (origin2 == null)
		{
			origin2 = new double[3]
			{
				pts.Average((CameraCorrespondence p) => p.X),
				pts.Average((CameraCorrespondence p) => p.Y),
				pts.Average((CameraCorrespondence p) => p.Z)
			};
		}
		double[][] array = pts.Select((CameraCorrespondence p) => new double[3]
		{
			p.X - origin2[0],
			p.Y - origin2[1],
			p.Z - origin2[2]
		}).ToArray();
		double[] mc = new double[3]
		{
			array.Average((double[] a) => a[0]),
			array.Average((double[] a) => a[1]),
			array.Average((double[] a) => a[2])
		};
		double num = Math.Sqrt(array.Average((double[] a) => (a[0] - mc[0]) * (a[0] - mc[0]) + (a[1] - mc[1]) * (a[1] - mc[1]) + (a[2] - mc[2]) * (a[2] - mc[2]))) / Math.Sqrt(3.0);
		if (num < 1E-09)
		{
			throw new TerraException(Messages.E201("control points coincide"));
		}
		double mu = pts.Average((CameraCorrespondence p) => p.Col);
		double mv = pts.Average((CameraCorrespondence p) => p.Row);
		double num2 = Math.Sqrt(pts.Average((CameraCorrespondence p) => (p.Col - mu) * (p.Col - mu) + (p.Row - mv) * (p.Row - mv))) / Math.Sqrt(2.0);
		if (num2 < 1E-09)
		{
			throw new TerraException(Messages.E201("control points coincide in the image"));
		}
		double[,] array2 = new double[3, 3];
		double[][] array3 = array;
		foreach (double[] array4 in array3)
		{
			for (int j = 0; j < 3; j++)
			{
				for (int k = 0; k < 3; k++)
				{
					array2[j, k] += (array4[j] - mc[j]) * (array4[k] - mc[k]) / (double)count;
				}
			}
		}
		double[] item = Linear.JacobiEigen(array2, 3).values;
		if (item[0] < 1E-06 * item[2])
		{
			throw new TerraException(new Msg("E214", Severity.Block, "The control points are (nearly) coplanar: a DLT cannot give the camera.", $"smallest/largest spread {Math.Sqrt(Math.Max(0.0, item[0]) / item[2]):G3}", "Add control points at different heights, or give the camera's focal length so that the pose can be solved from 4 or more points."));
		}
		double[,] array5 = new double[2 * count, 12];
		for (int l = 0; l < count; l++)
		{
			double num3 = (array[l][0] - mc[0]) / num;
			double num4 = (array[l][1] - mc[1]) / num;
			double num5 = (array[l][2] - mc[2]) / num;
			double num6 = (pts[l].Col - mu) / num2;
			double num7 = (pts[l].Row - mv) / num2;
			double[] array6 = new double[12]
			{
				num3,
				num4,
				num5,
				1.0,
				0.0,
				0.0,
				0.0,
				0.0,
				(0.0 - num6) * num3,
				(0.0 - num6) * num4,
				(0.0 - num6) * num5,
				0.0 - num6
			};
			double[] array7 = new double[12]
			{
				0.0,
				0.0,
				0.0,
				0.0,
				num3,
				num4,
				num5,
				1.0,
				(0.0 - num7) * num3,
				(0.0 - num7) * num4,
				(0.0 - num7) * num5,
				0.0 - num7
			};
			for (int m = 0; m < 12; m++)
			{
				array5[2 * l, m] = array6[m];
				array5[2 * l + 1, m] = array7[m];
			}
		}
		double[,] array8 = new double[12, 12];
		for (int n = 0; n < 12; n++)
		{
			for (int num8 = 0; num8 < 12; num8++)
			{
				double num9 = 0.0;
				for (int num10 = 0; num10 < 2 * count; num10++)
				{
					num9 += array5[num10, n] * array5[num10, num8];
				}
				array8[n, num8] = num9;
			}
		}
		double[,] item2 = Linear.JacobiEigen(array8, 12).vectors;
		double[] array9 = new double[12];
		for (int num11 = 0; num11 < 12; num11++)
		{
			array9[num11] = item2[num11, 0];
		}
		double[,] array10 = new double[3, 4];
		for (int num12 = 0; num12 < 3; num12++)
		{
			for (int num13 = 0; num13 < 4; num13++)
			{
				array10[num12, num13] = array9[4 * num12 + num13];
			}
		}
		double[,] array11 = new double[4, 4]
		{
			{
				1.0 / num,
				0.0,
				0.0,
				(0.0 - mc[0]) / num
			},
			{
				0.0,
				1.0 / num,
				0.0,
				(0.0 - mc[1]) / num
			},
			{
				0.0,
				0.0,
				1.0 / num,
				(0.0 - mc[2]) / num
			},
			{ 0.0, 0.0, 0.0, 1.0 }
		};
		double[,] array12 = new double[3, 3]
		{
			{ num2, 0.0, mu },
			{ 0.0, num2, mv },
			{ 0.0, 0.0, 1.0 }
		};
		double[,] array13 = new double[3, 4];
		double[,] array14 = new double[3, 4];
		for (int num14 = 0; num14 < 3; num14++)
		{
			for (int num15 = 0; num15 < 4; num15++)
			{
				for (int num16 = 0; num16 < 4; num16++)
				{
					array14[num14, num15] += array10[num14, num16] * array11[num16, num15];
				}
			}
		}
		for (int num17 = 0; num17 < 3; num17++)
		{
			for (int num18 = 0; num18 < 4; num18++)
			{
				for (int num19 = 0; num19 < 3; num19++)
				{
					array13[num17, num18] += array12[num17, num19] * array14[num19, num18];
				}
			}
		}
		CameraModel cameraModel = Decompose(array13, width, height, origin2);
		cameraModel.Source = $"DLT from {count} control points";
		cameraModel.ReportResiduals(pts.Select((CameraCorrespondence q) => new CameraCorrespondence(q.X, q.Y, q.Z, q.Col, q.Row)).ToList());
		if (refine)
		{
			cameraModel = RefineCamera(cameraModel, pts, intrinsics: true);
		}
		return cameraModel;
	}

	private static CameraModel Decompose(double[,] P, int width, int height, double[] origin)
	{
		double[,] array = new double[3, 3];
		for (int i = 0; i < 3; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				array[i, j] = P[i, j];
			}
		}
		if (Linear.Det3(array) < 0.0)
		{
			for (int k = 0; k < 3; k++)
			{
				for (int l = 0; l < 4; l++)
				{
					P[k, l] = 0.0 - P[k, l];
				}
			}
			for (int m = 0; m < 3; m++)
			{
				for (int n = 0; n < 3; n++)
				{
					array[m, n] = P[m, n];
				}
			}
		}
		double[,] array2 = Linear.Inv3(array);
		double[] array3 = new double[3];
		for (int num = 0; num < 3; num++)
		{
			array3[num] = 0.0 - (array2[num, 0] * P[0, 3] + array2[num, 1] * P[1, 3] + array2[num, 2] * P[2, 3]);
		}
		double[,] array4 = (double[,])array.Clone();
		double[,] a = Linear.Identity3();
		double num2 = Math.Sqrt(array4[2, 2] * array4[2, 2] + array4[2, 1] * array4[2, 1]);
		double num3 = (0.0 - array4[2, 2]) / num2;
		double num4 = array4[2, 1] / num2;
		double[,] b = new double[3, 3]
		{
			{ 1.0, 0.0, 0.0 },
			{
				0.0,
				num3,
				0.0 - num4
			},
			{ 0.0, num4, num3 }
		};
		array4 = Linear.Mul3(array4, b);
		a = Linear.Mul3(a, b);
		num2 = Math.Sqrt(array4[2, 2] * array4[2, 2] + array4[2, 0] * array4[2, 0]);
		num3 = array4[2, 2] / num2;
		num4 = array4[2, 0] / num2;
		double[,] b2 = new double[3, 3]
		{
			{ num3, 0.0, num4 },
			{ 0.0, 1.0, 0.0 },
			{
				0.0 - num4,
				0.0,
				num3
			}
		};
		array4 = Linear.Mul3(array4, b2);
		a = Linear.Mul3(a, b2);
		num2 = Math.Sqrt(array4[1, 1] * array4[1, 1] + array4[1, 0] * array4[1, 0]);
		num3 = (0.0 - array4[1, 1]) / num2;
		num4 = array4[1, 0] / num2;
		double[,] b3 = new double[3, 3]
		{
			{
				num3,
				0.0 - num4,
				0.0
			},
			{ num4, num3, 0.0 },
			{ 0.0, 0.0, 1.0 }
		};
		array4 = Linear.Mul3(array4, b3);
		a = Linear.Mul3(a, b3);
		double[,] array5 = Linear.Transpose3(a);
		double[] array6 = new double[3]
		{
			(!(array4[0, 0] < 0.0)) ? 1 : (-1),
			(!(array4[1, 1] < 0.0)) ? 1 : (-1),
			(!(array4[2, 2] < 0.0)) ? 1 : (-1)
		};
		for (int num5 = 0; num5 < 3; num5++)
		{
			for (int num6 = 0; num6 < 3; num6++)
			{
				array4[num5, num6] *= array6[num6];
				array5[num6, num5] *= array6[num6];
			}
		}
		double num7 = array4[2, 2];
		for (int num8 = 0; num8 < 3; num8++)
		{
			for (int num9 = 0; num9 < 3; num9++)
			{
				array4[num8, num9] /= num7;
			}
		}
		if (Linear.Det3(array5) < 0.0)
		{
			for (int num10 = 0; num10 < 3; num10++)
			{
				for (int num11 = 0; num11 < 3; num11++)
				{
					array5[num10, num11] = 0.0 - array5[num10, num11];
				}
			}
		}
		CameraModel cameraModel = new CameraModel
		{
			Width = width,
			Height = height,
			Fx = array4[0, 0],
			Fy = array4[1, 1],
			Cx = array4[0, 2],
			Cy = array4[1, 2],
			Skew = array4[0, 1],
			Origin = origin
		};
		cameraModel.R = new double[9]
		{
			array5[0, 0],
			array5[0, 1],
			array5[0, 2],
			array5[1, 0],
			array5[1, 1],
			array5[1, 2],
			array5[2, 0],
			array5[2, 1],
			array5[2, 2]
		};
		cameraModel.C = new double[3]
		{
			array3[0] + origin[0],
			array3[1] + origin[1],
			array3[2] + origin[2]
		};
		return cameraModel;
	}

	public static CameraModel EstimatePnP(IReadOnlyList<CameraCorrespondence> pts, int width, int height, double focalPx, double cx, double cy, bool refine = true, double[]? origin = null, double focalYPx = 0.0)
	{
		int count = pts.Count;
		if (count < 4)
		{
			throw new TerraException(Messages.E201($"{count} control points: at least 4 are needed to solve the camera pose"));
		}
		if (origin == null)
		{
			origin = new double[3]
			{
				pts.Average((CameraCorrespondence p) => p.X),
				pts.Average((CameraCorrespondence p) => p.Y),
				pts.Average((CameraCorrespondence p) => p.Z)
			};
		}
		CameraModel cameraModel = null;
		if (count >= 6)
		{
			try
			{
				cameraModel = EstimateDlt(pts, width, height, refine: false, origin);
			}
			catch (TerraException)
			{
				cameraModel = null;
			}
		}
		CameraModel cameraModel2 = new CameraModel
		{
			Width = width,
			Height = height,
			Fx = focalPx,
			Fy = ((focalYPx > 0.0) ? focalYPx : focalPx),
			Cx = cx,
			Cy = cy,
			Origin = origin,
			Source = $"PnP from {count} control points"
		};
		if (cameraModel != null)
		{
			cameraModel2.R = cameraModel.R;
			cameraModel2.C = cameraModel.C;
		}
		else
		{
			PlanarPose(cameraModel2, pts);
		}
		cameraModel2.ReportResiduals(pts);
		if (refine)
		{
			cameraModel2 = RefineCamera(cameraModel2, pts, intrinsics: false);
		}
		cameraModel2.Source = $"PnP from {count} control points";
		return cameraModel2;
	}

	private static void PlanarPose(CameraModel cam, IReadOnlyList<CameraCorrespondence> pts)
	{
		CameraModel cam2 = cam;
		double num = pts.Average((CameraCorrespondence p) => p.X);
		double num2 = pts.Average((CameraCorrespondence p) => p.Y);
		double num3 = pts.Average((CameraCorrespondence p) => p.Z);
		double[,] array = new double[3, 3];
		foreach (CameraCorrespondence pt in pts)
		{
			double[] array2 = new double[3]
			{
				pt.X - num,
				pt.Y - num2,
				pt.Z - num3
			};
			for (int i = 0; i < 3; i++)
			{
				for (int j = 0; j < 3; j++)
				{
					array[i, j] += array2[i] * array2[j];
				}
			}
		}
		(double[] values, double[,] vectors) tuple = Linear.JacobiEigen(array, 3);
		double[] item = tuple.values;
		double[,] item2 = tuple.vectors;
		double[] array3 = new double[3]
		{
			item2[0, 2],
			item2[1, 2],
			item2[2, 2]
		};
		double[] array4 = new double[3]
		{
			item2[0, 1],
			item2[1, 1],
			item2[2, 1]
		};
		double[] array5 = Cross(array3, array4);
		if (item[1] < 1E-09 * Math.Max(1E-12, item[2]))
		{
			throw new TerraException(Messages.E201("control points are collinear"));
		}
		List<(double, double, double, double)> list = new List<(double, double, double, double)>();
		foreach (CameraCorrespondence pt2 in pts)
		{
			double[] array6 = new double[3]
			{
				pt2.X - num,
				pt2.Y - num2,
				pt2.Z - num3
			};
			list.Add((array6[0] * array3[0] + array6[1] * array3[1] + array6[2] * array3[2], array6[0] * array4[0] + array6[1] * array4[1] + array6[2] * array4[2], (pt2.Col - cam2.Cx) / cam2.Fx, (pt2.Row - cam2.Cy) / cam2.Fy));
		}
		double num4 = Math.Sqrt(list.Average<(double, double, double, double)>(((double s, double t, double u, double v) q) => q.s * q.s + q.t * q.t)) / Math.Sqrt(2.0);
		if (num4 < 1E-12)
		{
			throw new TerraException(Messages.E201("control points coincide"));
		}
		double[,] array7 = new double[2 * list.Count, 9];
		for (int k = 0; k < list.Count; k++)
		{
			(double, double, double, double) tuple2 = list[k];
			double item3 = tuple2.Item1;
			double item4 = tuple2.Item2;
			double item5 = tuple2.Item3;
			double item6 = tuple2.Item4;
			item3 /= num4;
			item4 /= num4;
			double[] array8 = new double[9]
			{
				item3,
				item4,
				1.0,
				0.0,
				0.0,
				0.0,
				(0.0 - item5) * item3,
				(0.0 - item5) * item4,
				0.0 - item5
			};
			double[] array9 = new double[9]
			{
				0.0,
				0.0,
				0.0,
				item3,
				item4,
				1.0,
				(0.0 - item6) * item3,
				(0.0 - item6) * item4,
				0.0 - item6
			};
			for (int l = 0; l < 9; l++)
			{
				array7[2 * k, l] = array8[l];
				array7[2 * k + 1, l] = array9[l];
			}
		}
		double[,] array10 = new double[9, 9];
		for (int m = 0; m < 9; m++)
		{
			for (int n = 0; n < 9; n++)
			{
				double num5 = 0.0;
				for (int num6 = 0; num6 < 2 * list.Count; num6++)
				{
					num5 += array7[num6, m] * array7[num6, n];
				}
				array10[m, n] = num5;
			}
		}
		double[,] item7 = Linear.JacobiEigen(array10, 9).vectors;
		double[] array11 = new double[9];
		for (int num7 = 0; num7 < 9; num7++)
		{
			array11[num7] = item7[num7, 0];
		}
		double[] array12 = new double[3]
		{
			array11[0] / num4,
			array11[3] / num4,
			array11[6] / num4
		};
		double[] array13 = new double[3]
		{
			array11[1] / num4,
			array11[4] / num4,
			array11[7] / num4
		};
		double[] obj = new double[3]
		{
			array11[2],
			array11[5],
			array11[8]
		};
		double lam = 2.0 / (Norm(array12) + Norm(array13));
		if (obj[2] < 0.0)
		{
			lam = 0.0 - lam;
		}
		double[] array14 = array12.Select((double x) => x * lam).ToArray();
		double[] array15 = array13.Select((double x) => x * lam).ToArray();
		double[] array16 = obj.Select((double x) => x * lam).ToArray();
		double[] array17 = Cross(array14, array15);
		double[,] array18 = new double[3, 3];
		for (int num8 = 0; num8 < 3; num8++)
		{
			array18[num8, 0] = array14[num8];
			array18[num8, 1] = array15[num8];
			array18[num8, 2] = array17[num8];
		}
		array18 = Linear.NearestRotation(array18);
		double[,] array19 = new double[3, 3];
		for (int num9 = 0; num9 < 3; num9++)
		{
			array19[num9, 0] = array3[num9];
			array19[num9, 1] = array4[num9];
			array19[num9, 2] = array5[num9];
		}
		double[,] array20 = Linear.Mul3(array18, Linear.Transpose3(array19));
		double[,] array21 = Linear.Transpose3(array20);
		double[] array22 = new double[3];
		for (int num10 = 0; num10 < 3; num10++)
		{
			array22[num10] = num10 switch
			{
				1 => num2, 
				0 => num, 
				_ => num3, 
			} - (array21[num10, 0] * array16[0] + array21[num10, 1] * array16[1] + array21[num10, 2] * array16[2]);
		}
		cam2.R = new double[9]
		{
			array20[0, 0],
			array20[0, 1],
			array20[0, 2],
			array20[1, 0],
			array20[1, 1],
			array20[1, 2],
			array20[2, 0],
			array20[2, 1],
			array20[2, 2]
		};
		cam2.C = array22;
		pts.Count((CameraCorrespondence p) => cam2.ToCamera(p.X, p.Y, p.Z).z > 0.0);
		_ = pts.Count;
	}

	private static CameraModel RefineCamera(CameraModel start, IReadOnlyList<CameraCorrespondence> pts, bool intrinsics)
	{
		IReadOnlyList<CameraCorrespondence> pts2 = pts;
		int num = (intrinsics ? 9 : 6);
		int i = pts2.Count;
		CameraModel cameraModel = start.Clone();
		double[] array = ErrOf(cameraModel);
		double num2 = Cost(array);
		double num3 = 0.001;
		for (int j = 0; j < 80; j++)
		{
			double[,] array2 = new double[2 * i, num];
			for (int k = 0; k < num; k++)
			{
				double num4 = ((k < 3) ? 1E-07 : ((k < 6) ? (1E-06 * Math.Max(1.0, Math.Abs(cameraModel.C[k - 3] - cameraModel.Origin[k - 3])) * 0.0 + 1E-05) : 0.0001));
				double[] array3 = new double[num];
				array3[k] = num4;
				double[] array4 = new double[num];
				array4[k] = 0.0 - num4;
				double[] array5 = ErrOf(Apply(cameraModel, array3));
				double[] array6 = ErrOf(Apply(cameraModel, array4));
				for (int l = 0; l < 2 * i; l++)
				{
					array2[l, k] = (array5[l] - array6[l]) / (2.0 * num4);
				}
			}
			double[,] array7 = new double[num, num];
			double[] array8 = new double[num];
			for (int m = 0; m < num; m++)
			{
				for (int n = 0; n < num; n++)
				{
					double num5 = 0.0;
					for (int num6 = 0; num6 < 2 * i; num6++)
					{
						num5 += array2[num6, m] * array2[num6, n];
					}
					array7[m, n] = num5;
				}
				double num7 = 0.0;
				for (int num8 = 0; num8 < 2 * i; num8++)
				{
					num7 += array2[num8, m] * array[num8];
				}
				array8[m] = num7;
			}
			bool flag = false;
			for (int num9 = 0; num9 < 12; num9++)
			{
				double[,] array9 = (double[,])array7.Clone();
				for (int num10 = 0; num10 < num; num10++)
				{
					array9[num10, num10] += num3 * Math.Max(array7[num10, num10], 1E-12);
				}
				double[] array10 = Linear.SolveSym(array9, array8.Select((double x) => 0.0 - x).ToArray());
				if (array10 == null)
				{
					num3 *= 10.0;
					continue;
				}
				CameraModel cameraModel2 = Apply(cameraModel, array10);
				double[] array11 = ErrOf(cameraModel2);
				double num11 = Cost(array11);
				if (num11 < num2)
				{
					cameraModel = cameraModel2;
					array = array11;
					double num12 = num2 - num11;
					num2 = num11;
					num3 = Math.Max(num3 / 5.0, 1E-12);
					flag = true;
					if (num12 < 1E-18 * Math.Max(1.0, num2))
					{
						j = 1000;
					}
					break;
				}
				num3 *= 8.0;
			}
			if (!flag)
			{
				break;
			}
		}
		cameraModel.Source = start.Source + " + least-squares refinement";
		cameraModel.ReportResiduals(pts2);
		return cameraModel;
		CameraModel Apply(CameraModel c, double[] d)
		{
			CameraModel cameraModel3 = c.Clone();
			double[,] m2 = Linear.Mul3(Linear.Rodrigues(d[0], d[1], d[2]), Linear.From9(c.R));
			cameraModel3.R = Linear.To9(m2);
			cameraModel3.C = new double[3]
			{
				c.C[0] + d[3],
				c.C[1] + d[4],
				c.C[2] + d[5]
			};
			if (intrinsics)
			{
				double num13 = c.Fx + d[6];
				cameraModel3.Fy = c.Fy * num13 / c.Fx;
				cameraModel3.Fx = num13;
				cameraModel3.Cx = c.Cx + d[7];
				cameraModel3.Cy = c.Cy + d[8];
			}
			return cameraModel3;
		}
		static double Cost(double[] e)
		{
			double num14 = 0.0;
			foreach (double num16 in e)
			{
				num14 += num16 * num16;
			}
			return num14;
		}
		double[] ErrOf(CameraModel c)
		{
			double[] array12 = new double[2 * i];
			for (int num17 = 0; num17 < i; num17++)
			{
				if (!c.Project(pts2[num17].X, pts2[num17].Y, pts2[num17].Z, out var u, out var v, out var depth))
				{
					depth = (array12[2 * num17] = (array12[2 * num17 + 1] = 10000.0));
				}
				else
				{
					array12[2 * num17] = u - pts2[num17].Col;
					array12[2 * num17 + 1] = v - pts2[num17].Row;
				}
			}
			return array12;
		}
	}

	internal static double[] Cross(double[] a, double[] b)
	{
		return new double[3]
		{
			a[1] * b[2] - a[2] * b[1],
			a[2] * b[0] - a[0] * b[2],
			a[0] * b[1] - a[1] * b[0]
		};
	}

	private static double Norm(double[] a)
	{
		return Math.Sqrt(a[0] * a[0] + a[1] * a[1] + a[2] * a[2]);
	}
}
