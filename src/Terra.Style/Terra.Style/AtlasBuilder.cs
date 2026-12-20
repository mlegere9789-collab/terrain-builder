using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.Style;

public static class AtlasBuilder
{
	public static int MaxDegreeOfParallelism { get; set; } = -1;


	public static AtlasResult Build(AtlasRequest rq)
	{
		AtlasRequest rq2 = rq;
		TextureOptions opt = rq2.Options;
		double[] v = rq2.Verts;
		int[] tri = rq2.Triangles;
		int topTriangleCount = rq2.TopTriangleCount;
		List<string> list = new List<string>();
		if (topTriangleCount == 0)
		{
			throw new TerraException(Messages.E130("the terrain has no triangles to texture"));
		}
		double num = double.MaxValue;
		double num2 = double.MinValue;
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		double num5 = 0.0;
		for (int i = 0; i < topTriangleCount; i++)
		{
			double num6 = double.MaxValue;
			double num7 = double.MinValue;
			double num8 = double.MaxValue;
			double num9 = double.MinValue;
			for (int j = 0; j < 3; j++)
			{
				int num10 = tri[3 * i + j];
				double val = v[3 * num10];
				double val2 = v[3 * num10 + 1];
				num6 = Math.Min(num6, val);
				num7 = Math.Max(num7, val);
				num8 = Math.Min(num8, val2);
				num9 = Math.Max(num9, val2);
			}
			num = Math.Min(num, num6);
			num2 = Math.Max(num2, num7);
			num3 = Math.Min(num3, num8);
			num4 = Math.Max(num4, num9);
			num5 = Math.Max(num5, Math.Max(num7 - num6, num9 - num8));
		}
		double ps = ((opt.TexturePixelSize > 0.0) ? opt.TexturePixelSize : Math.Max(0.001, rq2.AutoPixelSize));
		double num11 = ps;
		int num12 = Compat.Clamp(opt.MaxTextureSize, 64, 16384);
		int num13 = Math.Max(0, opt.Padding);
		int num14 = 0;
		while (true)
		{
			long num15 = (long)Math.Ceiling((num2 - num) / ps) + 1;
			long num16 = (long)Math.Ceiling((num4 - num3) / ps) + 1;
			long num17 = num15 * num16;
			int num18 = (int)Math.Ceiling(num5 / ps) + 2;
			int num19 = num12 - 2 * num18 - 2 * num13 - 2;
			bool flag = num15 + 2 * num13 <= num12 && num16 + 2 * num13 <= num12;
			if (num17 <= opt.MaxTotalPixels && (flag || num19 >= Math.Max(16, num12 / 4)))
			{
				break;
			}
			ps *= 1.25;
			if (num14 > 60)
			{
				throw new TerraException(Messages.E110("a terrain too large for the texture limits", "raise MaxTotalPixels or MaxTextureSize"));
			}
			num14++;
		}
		if (ps > num11 * 1.0000001)
		{
			list.Add(System.FormattableString.Invariant($"the texel size was raised from {num11:0.###} m to {ps:0.###} m to respect the texture limits ({opt.MaxTotalPixels:N0} texels in total, {num12} per side)"));
		}
		double num20 = num - (double)num13 * ps * 0.0;
		double num21 = num4;
		long num22 = (long)Math.Ceiling((num2 - num) / ps) + 1;
		long num23 = (long)Math.Ceiling((num4 - num3) / ps) + 1;
		int num24 = (int)Math.Ceiling(num5 / ps) + 2;
		int num25 = ((num22 + 2 * num13 <= num12 && num23 + 2 * num13 <= num12) ? 536870911 : (num12 - 2 * num24 - 2 * num13 - 2));
		long num26 = ((num25 >= 268435455) ? 1 : ((num22 + num25 - 1) / num25));
		long num27 = ((num25 >= 268435455) ? 1 : ((num23 + num25 - 1) / num25));
		int[] cellOf = new int[topTriangleCount];
		for (int k = 0; k < topTriangleCount; k++)
		{
			double num28 = (v[3 * tri[3 * k]] + v[3 * tri[3 * k + 1]] + v[3 * tri[3 * k + 2]]) / 3.0;
			double num29 = (v[3 * tri[3 * k] + 1] + v[3 * tri[3 * k + 1] + 1] + v[3 * tri[3 * k + 2] + 1]) / 3.0;
			long num30 = ((num26 == 1) ? 0 : Math.Min(num26 - 1, (long)Math.Floor((num28 - num20) / ps / (double)num25)));
			long num31 = ((num27 == 1) ? 0 : Math.Min(num27 - 1, (long)Math.Floor((num21 - num29) / ps / (double)num25)));
			cellOf[k] = (int)(num31 * num26 + num30);
		}
		List<IGrouping<int, int>> list2 = (from t in Enumerable.Range(0, topTriangleCount)
			group t by cellOf[t] into g
			orderby g.Key
			select g).ToList();
		TextureSet textureSet = new TextureSet
		{
			Crs = rq2.Crs,
			PixelSize = ps,
			Format = ((opt.TextureFormat.ToLowerInvariant() == "jpeg" || opt.TextureFormat.ToLowerInvariant() == "jpg") ? "jpeg" : "png"),
			JpegQuality = opt.JpegQuality,
			Mode = opt.Mode.ToString(),
			Uncovered = opt.Uncovered.ToString()
		};
		textureSet.TriangleTile = new int[topTriangleCount];
		Compat.Fill(textureSet.TriangleTile, -1);
		long num32 = 0L;
		long num33 = 0L;
		bool flag2 = opt.Uncovered == UncoveredPolicy.Transparent;
		foreach (IGrouping<int, int> item in list2)
		{
			int[] array = item.ToArray();
			double num34 = double.MaxValue;
			double num35 = double.MinValue;
			double num36 = double.MaxValue;
			double num37 = double.MinValue;
			int[] array2 = array;
			foreach (int num38 in array2)
			{
				for (int m = 0; m < 3; m++)
				{
					int num39 = tri[3 * num38 + m];
					num34 = Math.Min(num34, v[3 * num39]);
					num35 = Math.Max(num35, v[3 * num39]);
					num36 = Math.Min(num36, v[3 * num39 + 1]);
					num37 = Math.Max(num37, v[3 * num39 + 1]);
				}
			}
			long num40 = (long)Math.Floor((num34 - num20) / ps) - num13;
			long num41 = (long)Math.Ceiling((num35 - num20) / ps) + num13 + 1;
			long num42 = (long)Math.Floor((num21 - num37) / ps) - num13;
			long num43 = (long)Math.Ceiling((num21 - num36) / ps) + num13 + 1;
			int w = (int)(num41 - num40);
			int num44 = (int)(num43 - num42);
			TextureTile tile = new TextureTile
			{
				Index = textureSet.Tiles.Count,
				Width = w,
				Height = num44,
				X0 = num20 + (double)num40 * ps,
				Y1 = num21 - (double)num42 * ps,
				PixelSize = ps,
				HasAlpha = flag2,
				TriangleCount = array.Length
			};
			byte[] rgba = new byte[(long)w * (long)num44 * 4];
			int[] owner = new int[(long)w * (long)num44];
			array2 = array;
			foreach (int num45 in array2)
			{
				int num46 = tri[3 * num45];
				int num47 = tri[3 * num45 + 1];
				int num48 = tri[3 * num45 + 2];
				double num49 = (v[3 * num46] - tile.X0) / ps;
				double num50 = (tile.Y1 - v[3 * num46 + 1]) / ps;
				double num51 = (v[3 * num47] - tile.X0) / ps;
				double num52 = (tile.Y1 - v[3 * num47 + 1]) / ps;
				double num53 = (v[3 * num48] - tile.X0) / ps;
				double num54 = (tile.Y1 - v[3 * num48 + 1]) / ps;
				double num55 = (num51 - num49) * (num54 - num50) - (num53 - num49) * (num52 - num50);
				if (Math.Abs(num55) < 1E-18)
				{
					continue;
				}
				int num56 = Math.Max(0, (int)Math.Floor(Math.Min(num49, Math.Min(num51, num53)) - 0.5));
				int num57 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(num49, Math.Max(num51, num53)) - 0.5));
				int num58 = Math.Max(0, (int)Math.Floor(Math.Min(num50, Math.Min(num52, num54)) - 0.5));
				int num59 = Math.Min(num44 - 1, (int)Math.Ceiling(Math.Max(num50, Math.Max(num52, num54)) - 0.5));
				for (int n = num58; n <= num59; n++)
				{
					for (int num60 = num56; num60 <= num57; num60++)
					{
						double num61 = (double)num60 + 0.5;
						double num62 = (double)n + 0.5;
						double num63 = ((num61 - num49) * (num54 - num50) - (num53 - num49) * (num62 - num50)) / num55;
						double num64 = ((num51 - num49) * (num62 - num50) - (num61 - num49) * (num52 - num50)) / num55;
						if (1.0 - num63 - num64 >= -1E-09 && num63 >= -1E-09 && num64 >= -1E-09)
						{
							owner[(long)n * (long)w + num60] = num45 + 1;
						}
					}
				}
				textureSet.TriangleTile[num45] = tile.Index;
			}
			long num65 = 0L;
			long num66 = 0L;
			long[] rowP = new long[num44];
			long[] rowC = new long[num44];
			Parallel.For(0, num44, new ParallelOptions
			{
				MaxDegreeOfParallelism = MaxDegreeOfParallelism
			}, delegate(int py)
			{
				long num67 = 0L;
				long num68 = 0L;
				for (int num69 = 0; num69 < w; num69++)
				{
					int num70 = owner[(long)py * (long)w + num69];
					if (num70 != 0)
					{
						int num71 = num70 - 1;
						num67++;
						int num72 = tri[3 * num71];
						int num73 = tri[3 * num71 + 1];
						int num74 = tri[3 * num71 + 2];
						double num75 = tile.X0 + ((double)num69 + 0.5) * ps;
						double num76 = tile.Y1 - ((double)py + 0.5) * ps;
						double num77 = v[3 * num72];
						double num78 = v[3 * num72 + 1];
						double num79 = v[3 * num73];
						double num80 = v[3 * num73 + 1];
						double num81 = v[3 * num74];
						double num82 = v[3 * num74 + 1];
						double num83 = (num79 - num77) * (num82 - num78) - (num81 - num77) * (num80 - num78);
						double num84 = ((num75 - num77) * (num82 - num78) - (num81 - num77) * (num76 - num78)) / num83;
						double num85 = ((num79 - num77) * (num76 - num78) - (num75 - num77) * (num80 - num78)) / num83;
						double value = 1.0 - num84 - num85;
						value = Compat.Clamp(value, 0.0, 1.0);
						num84 = Compat.Clamp(num84, 0.0, 1.0);
						num85 = Compat.Clamp(num85, 0.0, 1.0);
						double num86 = value + num84 + num85;
						value /= num86;
						num84 /= num86;
						num85 /= num86;
						double z = value * v[3 * num72 + 2] + num84 * v[3 * num73 + 2] + num85 * v[3 * num74 + 2];
						double num87 = ((rq2.Shade == null) ? 1.0 : (value * rq2.Shade[num72] + num84 * rq2.Shade[num73] + num85 * rq2.Shade[num74]));
						double[] array3 = new double[3];
						for (int num88 = 0; num88 < 3; num88++)
						{
							int num89 = 16 - 8 * num88;
							array3[num88] = value * (double)((rq2.BaseColors[num72] >> num89) & 0xFF) + num84 * (double)((rq2.BaseColors[num73] >> num89) & 0xFF) + num85 * (double)((rq2.BaseColors[num74] >> num89) & 0xFF);
						}
						long num90 = ((long)py * (long)w + num69) * 4;
						byte b = byte.MaxValue;
						double a;
						double a2;
						double a3;
						if (rq2.Painter.TryColor(num75, num76, z, num71, out var r, out var g2, out var b2))
						{
							num68++;
							double num91 = ((opt.Mode == PhotoMode.Blend) ? Compat.Clamp(opt.Opacity, 0.0, 1.0) : 1.0);
							double num92 = (opt.ModulateHillshade ? num87 : 1.0);
							a = (double)(int)r * num92 * num91 + array3[0] * (1.0 - num91);
							a2 = (double)(int)g2 * num92 * num91 + array3[1] * (1.0 - num91);
							a3 = (double)(int)b2 * num92 * num91 + array3[2] * (1.0 - num91);
						}
						else
						{
							switch (opt.Uncovered)
							{
							case UncoveredPolicy.Grey:
								a = (a2 = (a3 = 176.0));
								break;
							case UncoveredPolicy.Transparent:
								a = array3[0];
								a2 = array3[1];
								a3 = array3[2];
								b = 0;
								break;
							default:
								a = array3[0];
								a2 = array3[1];
								a3 = array3[2];
								break;
							}
						}
						rgba[num90] = (byte)Compat.Clamp(Math.Round(a), 0.0, 255.0);
						rgba[num90 + 1] = (byte)Compat.Clamp(Math.Round(a2), 0.0, 255.0);
						rgba[num90 + 2] = (byte)Compat.Clamp(Math.Round(a3), 0.0, 255.0);
						rgba[num90 + 3] = b;
					}
				}
				rowP[py] = num67;
				rowC[py] = num68;
			});
			num65 = rowP.Sum();
			num66 = rowC.Sum();
			num32 += num65;
			num33 += num66;
			Dilate(rgba, owner, w, num44, num13, flag2);
			tile.Rgba = rgba;
			textureSet.Tiles.Add(tile);
		}
		textureSet.CoveragePercent = ((num32 == 0L) ? 0.0 : (100.0 * (double)num33 / (double)num32));
		return new AtlasResult
		{
			Set = textureSet,
			PaintedTexels = num32,
			CoveredTexels = num33,
			RequestedPixelSize = num11,
			Notes = list
		};
	}

	private static void Dilate(byte[] rgba, int[] owner, int w, int h, int pad, bool alpha)
	{
		bool[] array = new bool[(long)w * (long)h];
		for (long num = 0L; num < array.Length; num++)
		{
			array[num] = owner[num] != 0;
		}
		for (int i = 0; i < pad; i++)
		{
			List<(long, long)> list = new List<(long, long)>();
			for (int j = 0; j < h; j++)
			{
				for (int k = 0; k < w; k++)
				{
					long num2 = (long)j * (long)w + k;
					if (!array[num2])
					{
						long num3 = -1L;
						if (k > 0 && array[num2 - 1])
						{
							num3 = num2 - 1;
						}
						else if (k < w - 1 && array[num2 + 1])
						{
							num3 = num2 + 1;
						}
						else if (j > 0 && array[num2 - w])
						{
							num3 = num2 - w;
						}
						else if (j < h - 1 && array[num2 + w])
						{
							num3 = num2 + w;
						}
						if (num3 >= 0)
						{
							list.Add((num2, num3));
						}
					}
				}
			}
			foreach (var (num4, num5) in list)
			{
				Buffer.BlockCopy(rgba, (int)(num5 * 4), rgba, (int)(num4 * 4), 4);
				array[num4] = true;
			}
		}
		for (long num6 = 0L; num6 < array.Length; num6++)
		{
			if (!array[num6])
			{
				nint num7;
				nint num8;
				checked
				{
					num7 = (nint)unchecked(4 * num6);
					num8 = (nint)unchecked(4 * num6 + 1);
				}
				byte b;
				rgba[4 * num6 + 2] = (b = 176);
				rgba[num7] = (rgba[num8] = b);
				rgba[4 * num6 + 3] = (byte)((!alpha) ? 255u : 0u);
			}
		}
	}
}
