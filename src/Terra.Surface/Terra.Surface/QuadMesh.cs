using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.Surface;

public sealed class QuadMesh
{
	public double[] Vertices { get; }

	public int[] Quads { get; }

	public int QuadCount => Quads.Length / 4;

	public int VertexCount => Vertices.Length / 3;

	public QuadMesh(double[] v, int[] q)
	{
		Vertices = v;
		Quads = q;
	}

	public static QuadMesh FromExactGrid(SurfaceResult s)
	{
		GridWindow window = s.NodeToVertex.Window;
		List<int> list = new List<int>();
		for (int i = 0; i < window.Rows - 1; i++)
		{
			for (int j = 0; j < window.Cols - 1; j++)
			{
				int num = s.NodeToVertex.Index[i * window.Cols + j];
				int num2 = s.NodeToVertex.Index[i * window.Cols + j + 1];
				int num3 = s.NodeToVertex.Index[(i + 1) * window.Cols + j];
				int num4 = s.NodeToVertex.Index[(i + 1) * window.Cols + j + 1];
				if (num >= 0 && num2 >= 0 && num3 >= 0 && num4 >= 0)
				{
					list.Add(num3);
					list.Add(num4);
					list.Add(num2);
					list.Add(num);
				}
			}
		}
		if (s.ModeLabel != "EXACT")
		{
			throw new TerraException(new Msg("E790", Severity.Block, "A quad mesh needs the exact grid surface.", s.ModeLabel, "Use the exact grid mode."));
		}
		return new QuadMesh(s.Vertices, list.ToArray());
	}

	public int[] ToTriangles(bool slash = true)
	{
		int[] array = new int[QuadCount * 6];
		for (int i = 0; i < QuadCount; i++)
		{
			int num = Quads[4 * i];
			int num2 = Quads[4 * i + 1];
			int num3 = Quads[4 * i + 2];
			int num4 = Quads[4 * i + 3];
			int num5 = 6 * i;
			if (slash)
			{
				array[num5] = num;
				array[num5 + 1] = num2;
				array[num5 + 2] = num3;
				array[num5 + 3] = num;
				array[num5 + 4] = num3;
				array[num5 + 5] = num4;
			}
			else
			{
				array[num5] = num;
				array[num5 + 1] = num2;
				array[num5 + 2] = num4;
				array[num5 + 3] = num2;
				array[num5 + 4] = num3;
				array[num5 + 5] = num4;
			}
		}
		return array;
	}

	public void WriteObj(string path, string header = "")
	{
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		string[] array = header.Split('\n', StringSplitOptions.RemoveEmptyEntries);
		foreach (string text in array)
		{
			streamWriter.WriteLine("# " + text);
		}
		streamWriter.WriteLine($"# quad mesh: {VertexCount} vertices, {QuadCount} quads (exact at the source nodes)");
		for (int j = 0; j < Vertices.Length; j += 3)
		{
			streamWriter.WriteLine($"v {D(Vertices[j])} {D(Vertices[j + 1])} {D(Vertices[j + 2])}");
		}
		for (int k = 0; k < Quads.Length; k += 4)
		{
			streamWriter.WriteLine($"f {Quads[k] + 1} {Quads[k + 1] + 1} {Quads[k + 2] + 1} {Quads[k + 3] + 1}");
		}
	}

	public static QuadMesh ReadObj(string path)
	{
		List<double> list = new List<double>();
		List<int> list2 = new List<int>();
		foreach (string item in File.ReadLines(path))
		{
			if (item.StartsWith("v "))
			{
				string[] array = item.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				for (int i = 1; i <= 3; i++)
				{
					list.Add(double.Parse(array[i], CultureInfo.InvariantCulture));
				}
			}
			else if (item.StartsWith("f "))
			{
				int[] array2 = (from s in item.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)
					select int.Parse(s.Split('/')[0], CultureInfo.InvariantCulture) - 1).ToArray();
				if (array2.Length != 4)
				{
					throw new TerraException(new Msg("E790", Severity.Block, "The OBJ contains a face that is not a quad.", item, "Export the quad mesh again."));
				}
				list2.AddRange(array2);
			}
		}
		return new QuadMesh(list.ToArray(), list2.ToArray());
	}

	private static string D(double d)
	{
		return d.ToString("R", CultureInfo.InvariantCulture);
	}

	public QuadCheck Check(IElevationSource src, Aoi aoi, ModelTransform? xf = null)
	{
		if ((object)xf == null)
		{
			xf = new ModelTransform();
		}
		GridInfo info = src.Info;
		GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
		float[] array = new float[gridWindow.Count];
		src.Read(gridWindow, array);
		bool[] array2 = aoi.NodeMask(info, gridWindow);
		Dictionary<(long, long), double> dictionary = new Dictionary<(long, long), double>();
		for (int i = 0; i < Vertices.Length; i += 3)
		{
			dictionary[(BitConverter.DoubleToInt64Bits(Vertices[i]), BitConverter.DoubleToInt64Bits(Vertices[i + 1]))] = Vertices[i + 2];
		}
		long num = 0L;
		long num2 = 0L;
		double num3 = 0.0;
		bool[] array3 = new bool[VertexCount];
		int[] quads = Quads;
		foreach (int num4 in quads)
		{
			array3[num4] = true;
		}
		for (int k = 0; k < gridWindow.Rows; k++)
		{
			for (int l = 0; l < gridWindow.Cols; l++)
			{
				int num5 = k * gridWindow.Cols + l;
				if ((array2 != null && !array2[num5]) || array[num5] == info.NoData || float.IsNaN(array[num5]))
				{
					continue;
				}
				bool flag = false;
				for (int m = -1; m <= 0; m++)
				{
					if (flag)
					{
						break;
					}
					for (int n = -1; n <= 0; n++)
					{
						if (flag)
						{
							break;
						}
						int num6 = l + n;
						int num7 = k + m;
						if (num6 < 0 || num7 < 0 || num6 + 1 >= gridWindow.Cols || num7 + 1 >= gridWindow.Rows)
						{
							continue;
						}
						bool flag2 = true;
						(int, int)[] array4 = new(int, int)[4]
						{
							(num6, num7),
							(num6 + 1, num7),
							(num6, num7 + 1),
							(num6 + 1, num7 + 1)
						};
						for (int j = 0; j < array4.Length; j++)
						{
							(int, int) tuple = array4[j];
							int item = tuple.Item1;
							int num8 = tuple.Item2 * gridWindow.Cols + item;
							if ((array2 != null && !array2[num8]) || array[num8] == info.NoData || float.IsNaN(array[num8]))
							{
								flag2 = false;
							}
						}
						flag = flag2;
					}
				}
				if (flag)
				{
					num++;
					var (value, value2, num9) = xf.Apply(info.X(gridWindow.Col0 + l), info.Y(gridWindow.Row0 + k), array[num5]);
					if (dictionary.TryGetValue((BitConverter.DoubleToInt64Bits(value), BitConverter.DoubleToInt64Bits(value2)), out var value3))
					{
						num3 = Math.Max(num3, Math.Abs(value3 - num9));
					}
					else
					{
						num2++;
					}
				}
			}
		}
		long num10 = 0L;
		for (int num11 = 0; num11 < VertexCount; num11++)
		{
			if (array3[num11] && !Compat.IsFinite(Vertices[3 * num11 + 2]))
			{
				num10++;
			}
		}
		long num12 = 0L;
		for (int num13 = 0; num13 < Quads.Length; num13 += 4)
		{
			double num14 = 0.0;
			for (int num15 = 0; num15 < 4; num15++)
			{
				int num16 = Quads[num13 + num15];
				int num17 = Quads[num13 + (num15 + 1) % 4];
				num14 += Vertices[3 * num16] * Vertices[3 * num17 + 1] - Vertices[3 * num17] * Vertices[3 * num16 + 1];
			}
			if (!(num14 > 0.0))
			{
				num12++;
			}
		}
		long num18 = 0L;
		for (int num19 = 0; num19 + 1 < gridWindow.Rows; num19++)
		{
			for (int num20 = 0; num20 + 1 < gridWindow.Cols; num20++)
			{
				bool flag3 = true;
				(int, int)[] array4 = new(int, int)[4]
				{
					(num20, num19),
					(num20 + 1, num19),
					(num20, num19 + 1),
					(num20 + 1, num19 + 1)
				};
				for (int j = 0; j < array4.Length; j++)
				{
					(int, int) tuple3 = array4[j];
					int item2 = tuple3.Item1;
					int num21 = tuple3.Item2 * gridWindow.Cols + item2;
					if ((array2 != null && !array2[num21]) || array[num21] == info.NoData || float.IsNaN(array[num21]))
					{
						flag3 = false;
					}
				}
				if (flag3)
				{
					num18++;
				}
			}
		}
		return new QuadCheck(num, num2, num3, num10, num12, num18, QuadCount);
	}
}
