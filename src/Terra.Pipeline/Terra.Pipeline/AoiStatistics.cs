using System;
using System.Threading;
using Terra.Core;
using Terra.IO;
using Terra.Surface;

namespace Terra.Pipeline;

public static class AoiStatistics
{
	public static double Area(Aoi a)
	{
		return a.Shape switch
		{
			AoiShape.Rectangle => (a.XMax - a.XMin) * (a.YMax - a.YMin), 
			AoiShape.Circle => Math.PI * a.Radius * a.Radius, 
			_ => Math.Abs(AoiImport.SignedArea(a.PolygonXY)), 
		};
	}

	public static AoiStats Compute(IElevationSource src, Aoi aoi, SurfaceOptions? so = null, CancellationToken token = default(CancellationToken))
	{
		if (so == null)
		{
			so = new SurfaceOptions();
		}
		AoiGeometry.Require(aoi);
		GridInfo info = src.Info;
		GridWindow gridWindow = aoi.NodeWindow(info);
		GridWindow gridWindow2 = gridWindow.Intersect(info.Full);
		if (gridWindow2.IsEmpty)
		{
			throw new TerraException(Messages.E130("AOI " + aoi.Name));
		}
		bool[] array = aoi.NodeMask(info, gridWindow2);
		float noData = info.NoData;
		long num = 0L;
		long num2 = 0L;
		long num3 = 0L;
		double num4 = 0.0;
		double num5 = double.MaxValue;
		double num6 = double.MinValue;
		bool[] array2 = null;
		for (int i = 0; i < gridWindow2.Rows; i += 256)
		{
			token.ThrowIfCancellationRequested();
			int num7 = Math.Min(256, gridWindow2.Rows - i);
			float[] array3 = new float[gridWindow2.Cols * num7];
			src.Read(new GridWindow(gridWindow2.Col0, gridWindow2.Row0 + i, gridWindow2.Cols, num7), array3);
			for (int j = 0; j < num7; j++)
			{
				bool[] array4 = new bool[gridWindow2.Cols];
				for (int num8 = 0; num8 < gridWindow2.Cols; num8++)
				{
					int num9 = (i + j) * gridWindow2.Cols + num8;
					int num10;
					if (array != null)
					{
						num10 = (array[num9] ? 1 : 0);
						if (num10 == 0)
						{
							goto IL_0134;
						}
					}
					else
					{
						num10 = 1;
					}
					num2++;
					goto IL_0134;
					IL_0134:
					float num11 = array3[j * gridWindow2.Cols + num8];
					if (array4[num8] = num10 != 0 && num11 != noData && !float.IsNaN(num11) && !float.IsInfinity(num11))
					{
						num++;
						num4 += (double)num11;
						num5 = Math.Min(num5, num11);
						num6 = Math.Max(num6, num11);
					}
				}
				if (array2 != null)
				{
					for (int k = 0; k + 1 < gridWindow2.Cols; k++)
					{
						if (array2[k] && array2[k + 1] && array4[k] && array4[k + 1])
						{
							num3++;
						}
					}
				}
				array2 = array4;
			}
		}
		long num12 = num3 * 2;
		long estimatedFaces = num12;
		string facesBasis = "exact grid: two per complete cell";
		if (so.Mode != 0 && so.MaxError > 0.0 && num3 > 0 && so.Mode == SurfaceMode.AdaptiveTin)
		{
			(estimatedFaces, facesBasis) = EstimateAdaptive(src, aoi, gridWindow2, so, num12);
		}
		double num13 = Math.Abs(info.Dx * info.Dy);
		return new AoiStats(aoi.Name, gridWindow2, num2, num, num2 - num, (num > 0) ? num5 : 0.0, (num > 0) ? num6 : 0.0, (num > 0) ? (num4 / (double)num) : 0.0, Area(aoi), (double)num3 * num13, num12, estimatedFaces, facesBasis, gridWindow2 != gridWindow);
	}

	private static (long, string) EstimateAdaptive(IElevationSource src, Aoi aoi, GridWindow win, SurfaceOptions so, long exactFaces)
	{
		GridInfo info = src.Info;
		int num = 65;
		long num2 = 0L;
		long num3 = 0L;
		if (win.Cols < num || win.Rows < num)
		{
			return (exactFaces, "exact count (area too small to sample an adaptive reduction)");
		}
		double[] array = new double[3] { 0.2, 0.5, 0.8 };
		foreach (double num4 in array)
		{
			int num5 = win.Col0 + (int)((double)(win.Cols - num) * num4);
			int num6 = win.Row0 + (int)((double)(win.Rows - num) * num4);
			Aoi aoi2 = Aoi.Rect(info.X(num5), info.Y(num6 + num - 1), info.X(num5 + num - 1), info.Y(num6));
			try
			{
				SurfaceResult surfaceResult = AdaptiveTin.Build(src, aoi2, new SurfaceOptions
				{
					Mode = SurfaceMode.AdaptiveTin,
					MaxError = so.MaxError,
					Diagonal = so.Diagonal,
					FaceBudget = long.MaxValue
				});
				num2 += surfaceResult.TriangleCount;
				num3 += 2L * (long)(num - 1) * (num - 1);
			}
			catch (TerraException)
			{
			}
		}
		if (num3 == 0L)
		{
			return (exactFaces, "exact count (samples had no data)");
		}
		return (Math.Max(2L, (long)((double)exactFaces * (double)num2 / (double)num3)), System.FormattableString.Invariant($"adaptive e={so.MaxError:G4} m, measured on 3 sample blocks: {100.0 * (double)num2 / (double)num3:F1}% of the exact faces; boundary nodes are always kept, so this is a conservative (high) estimate for large areas"));
	}
}
