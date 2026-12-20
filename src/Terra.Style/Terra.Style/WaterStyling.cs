using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.Surface;

namespace Terra.Style;

public static class WaterStyling
{
	public static (GridWaterMask mask, WaterRegionStats stats) DetectNearLevel(IElevationSource src, GridWindow win, WaterStyleOptions o)
	{
		GridInfo info = src.Info;
		float[] array = new float[win.Count];
		src.Read(win, array);
		int cols = win.Cols;
		int rows = win.Rows;
		bool[] array2 = new bool[array.Length];
		for (int i = 0; i < array.Length; i++)
		{
			array2[i] = array[i] != info.NoData && Compat.IsFinite(array[i]) && Math.Abs((double)array[i] - o.Level) <= o.Tolerance;
		}
		bool[] array3 = new bool[array.Length];
		bool[] array4 = new bool[array.Length];
		double num = Math.Abs(info.Dx * info.Dy);
		int num2 = 0;
		long num3 = 0L;
		Stack<int> stack = new Stack<int>();
		List<int> list = new List<int>();
		for (int j = 0; j < array2.Length; j++)
		{
			if (!array2[j] || array4[j])
			{
				continue;
			}
			list.Clear();
			stack.Push(j);
			array4[j] = true;
			while (stack.Count > 0)
			{
				int num4 = stack.Pop();
				list.Add(num4);
				int num5 = num4 % cols;
				int num6 = num4 / cols;
				if (num5 > 0 && array2[num4 - 1] && !array4[num4 - 1])
				{
					array4[num4 - 1] = true;
					stack.Push(num4 - 1);
				}
				if (num5 < cols - 1 && array2[num4 + 1] && !array4[num4 + 1])
				{
					array4[num4 + 1] = true;
					stack.Push(num4 + 1);
				}
				if (num6 > 0 && array2[num4 - cols] && !array4[num4 - cols])
				{
					array4[num4 - cols] = true;
					stack.Push(num4 - cols);
				}
				if (num6 < rows - 1 && array2[num4 + cols] && !array4[num4 + cols])
				{
					array4[num4 + cols] = true;
					stack.Push(num4 + cols);
				}
			}
			if (!((double)list.Count * num >= o.MinArea))
			{
				continue;
			}
			num2++;
			num3 += list.Count;
			foreach (int item in list)
			{
				array3[item] = true;
			}
		}
		return (mask: new GridWaterMask(win, array3), stats: new WaterRegionStats(num2, num3, (double)num3 * num));
	}

	public static IWaterMask? BuildMask(IElevationSource src, SurfaceResult top, WaterStyleOptions o)
	{
		return o.Source switch
		{
			WaterSource.Mask => o.Mask, 
			WaterSource.NearLevel => DetectNearLevel(src, top.Window, o).mask, 
			_ => null, 
		};
	}

	public static int Apply(int[] colors, SurfaceResult top, GridInfo g, IWaterMask mask, StyleOptions style)
	{
		WaterStyleOptions water = style.Water;
		if (!RampDefinition.TryParseColor(water.Color, out var c))
		{
			c = new Rgb(79, 134, 181);
		}
		c = ColorVision.Apply(c, style.ColorVision);
		double[] array = ((water.ShadeStrength > 0.0) ? Derivatives.VertexNormals(top.Vertices, top.Triangles) : null);
		double t = Compat.Clamp(water.Opacity, 0.0, 1.0);
		int num = 0;
		int num2 = Math.Min(top.VertexCount, colors.Length);
		for (int i = 0; i < num2; i++)
		{
			int col = (int)Math.Round((top.Vertices[3 * i] - g.X0) / g.Dx);
			int row = (int)Math.Round((top.Vertices[3 * i + 1] - g.Y0) / g.Dy);
			if (mask.IsWater(col, row))
			{
				Rgb rgb = Rgb.Lerp(new Rgb((byte)(colors[i] >> 16), (byte)(colors[i] >> 8), (byte)colors[i]), c, t);
				if (array != null)
				{
					double num3 = Derivatives.Hillshade(array[3 * i], array[3 * i + 1], array[3 * i + 2], style.SunAzimuth, style.SunAltitude, style.HillshadeMulti);
					double num4 = 1.0 - water.ShadeStrength * (1.0 - Compat.Clamp(num3 / Math.Max(1E-09, Math.Sin(style.SunAltitude * Math.PI / 180.0)), 0.0, 1.0));
					rgb = new Rgb((byte)Compat.Clamp((double)(int)rgb.R * num4, 0.0, 255.0), (byte)Compat.Clamp((double)(int)rgb.G * num4, 0.0, 255.0), (byte)Compat.Clamp((double)(int)rgb.B * num4, 0.0, 255.0));
				}
				colors[i] = rgb.ToArgb();
				num++;
			}
		}
		return num;
	}
}
