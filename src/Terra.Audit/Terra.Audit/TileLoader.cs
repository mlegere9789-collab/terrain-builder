using System;
using System.IO;
using Terra.Core;
using Terra.IO;

namespace Terra.Audit;

public static class TileLoader
{
	public static (GeoTiffSource? src, TileInfo info) Load(string path, AuditOptions opt, int band = 0)
	{
		string fileName = Path.GetFileName(path);
		IgnNameParser.TryParse(fileName, out IgnName name);
		Sidecar sidecar = Sidecar.TryLoadFor(path);
		long num = 0L;
		string sha = "";
		try
		{
			num = new FileInfo(path).Length;
			sha = Hashing.Sha256File(path);
			FileKind fileKind = FileDetect.DetectFile(path);
			if ((uint)(fileKind - 1) > 3u)
			{
				return (src: null, info: new TileInfo(path, fileName, default(GridInfo), null, name, sidecar, sha, num, null, Messages.E101($"{fileName}: detected {fileKind}")));
			}
			GeoTiffSource geoTiffSource = new GeoTiffSource(path, sha, sidecar?.Fields, memoryMap: true, null, band, allowAffine: true);
			TileStats stats = ComputeStats(geoTiffSource, opt);
			return (src: geoTiffSource, info: new TileInfo(path, fileName, geoTiffSource.Info, geoTiffSource.Header, name, sidecar, sha, num, stats, null));
		}
		catch (TerraException ex)
		{
			return (src: null, info: new TileInfo(path, fileName, default(GridInfo), null, name, sidecar, sha, num, null, ex.Msg));
		}
		catch (IOException ex2)
		{
			return (src: null, info: new TileInfo(path, fileName, default(GridInfo), null, name, sidecar, sha, num, null, Messages.E102(0L, num, ex2.Message)));
		}
		catch (Exception ex3) when (((ex3 is InvalidDataException || ex3 is ArgumentException || ex3 is OverflowException || ex3 is IndexOutOfRangeException || ex3 is InvalidOperationException || ex3 is NotSupportedException || ex3 is FormatException) ? 1 : 0) != 0)
		{
			return (src: null, info: new TileInfo(path, fileName, default(GridInfo), null, name, sidecar, sha, num, null, Messages.E102(0L, num, $"{fileName}: {ex3.GetType().Name}: {ex3.Message}")));
		}
	}

	public static TileStats ComputeStats(IElevationSource src, AuditOptions opt)
	{
		GridInfo info = src.Info;
		float noData = info.NoData;
		long num = 0L;
		long num2 = 0L;
		long num3 = 0L;
		long num4 = 0L;
		long num5 = 0L;
		double num6 = 0.0;
		float num7 = float.MaxValue;
		float num8 = float.MinValue;
		int num9 = int.MaxValue;
		int num10 = int.MaxValue;
		int num11 = -1;
		int num12 = -1;
		byte[] array = null;
		byte[] array2 = null;
		for (int i = 0; i < info.Rows; i += 256)
		{
			int num13 = Math.Min(256, info.Rows - i);
			int num14 = Math.Max(0, i - 1);
			int num15 = Math.Min(info.Rows, i + num13 + 1);
			GridWindow window = new GridWindow(0, num14, info.Cols, num15 - num14);
			float[] array3 = new float[window.Count];
			src.Read(window, array3);
			for (int j = i; j < i + num13; j++)
			{
				if ((j & 0xF) == 0)
				{
					Cancel.Poll();
				}
				for (int k = 0; k < info.Cols; k++)
				{
					float num16 = array3[(j - num14) * info.Cols + k];
					if (num16 == noData)
					{
						num2++;
						num9 = Math.Min(num9, k);
						num11 = Math.Max(num11, k);
						num10 = Math.Min(num10, j);
						num12 = Math.Max(num12, j);
						if (array == null)
						{
							array = new byte[((long)info.Cols * (long)info.Rows + 7) / 8];
						}
						long num17 = (long)j * (long)info.Cols + k;
						array[num17 >> 3] |= (byte)(1 << (int)(num17 & 7));
						continue;
					}
					if (float.IsNaN(num16) || float.IsInfinity(num16))
					{
						num3++;
						continue;
					}
					num++;
					num6 += (double)num16;
					num7 = Math.Min(num7, num16);
					num8 = Math.Max(num8, num16);
					if (j == 0 || k == 0 || j == info.Rows - 1 || k == info.Cols - 1)
					{
						bool flag = (double)Math.Abs(num16) <= 0.05;
						for (int l = -1; l <= 1 && flag; l++)
						{
							for (int m = -1; m <= 1; m++)
							{
								int num18 = j + l;
								int num19 = k + m;
								if ((l != 0 || m != 0) && num18 >= 0 && num19 >= 0 && num18 < info.Rows && num19 < info.Cols)
								{
									float num20 = array3[(num18 - num14) * info.Cols + num19];
									if (num20 == noData || float.IsNaN(num20) || (double)Math.Abs(num20) > 0.05)
									{
										flag = false;
										break;
									}
								}
							}
						}
						if (flag)
						{
							if (array2 == null)
							{
								array2 = new byte[((long)info.Cols * (long)info.Rows + 7) / 8];
							}
							long num21 = (long)j * (long)info.Cols + k;
							array2[num21 >> 3] |= (byte)(1 << (int)(num21 & 7));
						}
						continue;
					}
					bool flag2 = true;
					bool flag3 = true;
					bool flag4 = (double)Math.Abs(num16) <= 0.05;
					bool flag5 = true;
					for (int n = -1; n <= 1 && flag5; n++)
					{
						for (int num22 = -1; num22 <= 1; num22++)
						{
							if (n != 0 || num22 != 0)
							{
								float num23 = array3[(j + n - num14) * info.Cols + k + num22];
								if (num23 == noData || float.IsNaN(num23))
								{
									flag5 = false;
									break;
								}
								if (!((double)(num16 - num23) > opt.SpikeThreshold))
								{
									flag2 = false;
								}
								if (!((double)(num23 - num16) > opt.SpikeThreshold))
								{
									flag3 = false;
								}
								if ((double)Math.Abs(num23) > 0.05)
								{
									flag4 = false;
								}
							}
						}
					}
					if (!flag5)
					{
						continue;
					}
					if (flag2 || flag3)
					{
						num4++;
					}
					if (flag4)
					{
						num5++;
						if (array2 == null)
						{
							array2 = new byte[((long)info.Cols * (long)info.Rows + 7) / 8];
						}
						long num24 = (long)j * (long)info.Cols + k;
						array2[num24 >> 3] |= (byte)(1 << (int)(num24 & 7));
					}
				}
			}
		}
		return new TileStats(num, num2, num3, (num > 0) ? num7 : 0f, (num > 0) ? num8 : 0f, (num > 0) ? (num6 / (double)num) : 0.0, (num2 > 0) ? new(int, int, int, int)?((num9, num10, num11, num12)) : null, num4, num5)
		{
			NodataBits = array,
			FlatAreas = ((array2 == null) ? null : FlatAreaLabeller.Label(array2, info.Cols, info.Rows))
		};
	}
}
