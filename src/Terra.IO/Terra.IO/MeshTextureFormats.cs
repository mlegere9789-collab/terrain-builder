using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace Terra.IO;

public static class MeshTextureFormats
{
	private static string D(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	public static void WriteObjAtlas(string path, MeshData m, int topTriangles, int[] triTile, double[] cornerUv, IReadOnlyList<string> tileFiles, string header = "")
	{
		string path2 = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
		StringBuilder stringBuilder = new StringBuilder();
		for (int i = 0; i < tileFiles.Count; i++)
		{
			StringBuilder stringBuilder2 = stringBuilder;
			StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(62, 2, stringBuilder2);
			handler.AppendLiteral("newmtl terra_tex_");
			handler.AppendFormatted(i);
			handler.AppendLiteral("\nKa 1 1 1\nKd 1 1 1\nKs 0 0 0\nillum 1\nmap_Kd ");
			handler.AppendFormatted(tileFiles[i]);
			handler.AppendLiteral("\n\n");
			stringBuilder2.Append(ref handler);
		}
		stringBuilder.Append("newmtl terra_base\nKa 0.69 0.69 0.69\nKd 0.69 0.69 0.69\nKs 0 0 0\nillum 1\n");
		File.WriteAllText(Path.Combine(path2, fileNameWithoutExtension + ".mtl"), stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		if (header.Length > 0)
		{
			string[] array = header.Split('\n');
			foreach (string text in array)
			{
				streamWriter.WriteLine("# " + text);
			}
		}
		streamWriter.WriteLine("mtllib " + fileNameWithoutExtension + ".mtl");
		for (int k = 0; k < m.Vertices.Length; k += 3)
		{
			streamWriter.WriteLine($"v {D(m.Vertices[k])} {D(m.Vertices[k + 1])} {D(m.Vertices[k + 2])}");
		}
		Dictionary<(int tile, int vert), int> vt = new Dictionary<(int, int), int>();
		List<(double, double)> vtList = new List<(double, double)>();
		List<string>[] array2 = new List<string>[tileFiles.Count + 1];
		for (int l = 0; l < array2.Length; l++)
		{
			array2[l] = new List<string>();
		}
		int num = m.Triangles.Length / 3;
		for (int n = 0; n < num; n++)
		{
			int num2 = m.Triangles[3 * n] + 1;
			int num3 = m.Triangles[3 * n + 1] + 1;
			int num4 = m.Triangles[3 * n + 2] + 1;
			if (n < topTriangles && triTile[n] >= 0)
			{
				int num5 = triTile[n];
				int value = Vt(num5, num2, cornerUv[6 * n], cornerUv[6 * n + 1]);
				int value2 = Vt(num5, num3, cornerUv[6 * n + 2], cornerUv[6 * n + 3]);
				int value3 = Vt(num5, num4, cornerUv[6 * n + 4], cornerUv[6 * n + 5]);
				array2[num5].Add($"f {num2}/{value} {num3}/{value2} {num4}/{value3}");
			}
			else
			{
				array2[tileFiles.Count].Add($"f {num2} {num3} {num4}");
			}
		}
		foreach (var (v2, v3) in vtList)
		{
			streamWriter.WriteLine("vt " + D(v2) + " " + D(v3));
		}
		for (int num6 = 0; num6 < tileFiles.Count; num6++)
		{
			if (array2[num6].Count <= 0)
			{
				continue;
			}
			streamWriter.WriteLine($"usemtl terra_tex_{num6}");
			foreach (string item in array2[num6])
			{
				streamWriter.WriteLine(item);
			}
		}
		if (array2[tileFiles.Count].Count <= 0)
		{
			return;
		}
		streamWriter.WriteLine("usemtl terra_base");
		foreach (string item2 in array2[tileFiles.Count])
		{
			streamWriter.WriteLine(item2);
		}
		int Vt(int tile, int vert, double u, double v)
		{
			if (!vt.TryGetValue((tile, vert), out var value4))
			{
				value4 = vtList.Count + 1;
				vt[(tile, vert)] = value4;
				vtList.Add((u, v));
			}
			return value4;
		}
	}

	public static void WritePlyAtlas(string path, MeshData m, int[]? argb, int topTriangles, int[] triTile, double[] cornerUv, IReadOnlyList<string> tileFiles, string comment = "")
	{
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		int num = m.Vertices.Length / 3;
		streamWriter.WriteLine("ply\nformat ascii 1.0");
		if (comment.Length > 0)
		{
			string[] array = comment.Split('\n');
			foreach (string text in array)
			{
				streamWriter.WriteLine("comment " + text);
			}
		}
		foreach (string tileFile in tileFiles)
		{
			streamWriter.WriteLine("comment TextureFile " + tileFile);
		}
		streamWriter.WriteLine($"element vertex {num}\nproperty double x\nproperty double y\nproperty double z");
		if (argb != null)
		{
			streamWriter.WriteLine("property uchar red\nproperty uchar green\nproperty uchar blue");
		}
		streamWriter.WriteLine($"element face {m.Triangles.Length / 3}\nproperty list uchar int vertex_indices\nproperty list uchar float texcoord\nproperty int texnumber\nend_header");
		for (int j = 0; j < num; j++)
		{
			streamWriter.Write($"{D(m.Vertices[3 * j])} {D(m.Vertices[3 * j + 1])} {D(m.Vertices[3 * j + 2])}");
			if (argb != null)
			{
				int num2 = argb[j];
				streamWriter.Write($" {(num2 >> 16) & 0xFF} {(num2 >> 8) & 0xFF} {num2 & 0xFF}");
			}
			streamWriter.WriteLine();
		}
		for (int k = 0; k < m.Triangles.Length / 3; k++)
		{
			streamWriter.Write($"3 {m.Triangles[3 * k]} {m.Triangles[3 * k + 1]} {m.Triangles[3 * k + 2]} ");
			if (k < topTriangles && triTile[k] >= 0)
			{
				streamWriter.Write("6");
				for (int l = 0; l < 6; l++)
				{
					streamWriter.Write(" " + ((float)cornerUv[6 * k + l]).ToString("R", CultureInfo.InvariantCulture));
				}
				streamWriter.WriteLine(" " + triTile[k]);
			}
			else
			{
				streamWriter.WriteLine("6 0 0 0 0 0 0 -1");
			}
		}
	}

	public static List<(int[] vertices, int tile, double[] uv)> ReadObjTexturedFaces(string path)
	{
		List<(double, double)> vt = new List<(double, double)>();
		List<(int[], int, double[])> list = new List<(int[], int, double[])>();
		int num = -1;
		foreach (string item in File.ReadLines(path))
		{
			if (item.StartsWith("vt "))
			{
				string[] array = item.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				vt.Add((double.Parse(array[1], CultureInfo.InvariantCulture), double.Parse(array[2], CultureInfo.InvariantCulture)));
			}
			else if (item.StartsWith("usemtl terra_tex_"))
			{
				string text = item;
				int length = "usemtl terra_tex_".Length;
				num = int.Parse(text.Substring(length, text.Length - length));
			}
			else if (item.StartsWith("usemtl"))
			{
				num = -1;
			}
			else if (item.StartsWith("f ") && num >= 0)
			{
				string[][] source = (from s in item.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1).Take(3)
					select s.Split('/')).ToArray();
				list.Add((source.Select((string[] x) => int.Parse(x[0], CultureInfo.InvariantCulture) - 1).ToArray(), num, source.SelectMany(delegate(string[] x)
				{
					var (num2, num3) = vt[int.Parse(x[1], CultureInfo.InvariantCulture) - 1];
					return new double[2] { num2, num3 };
				}).ToArray()));
			}
		}
		return list;
	}
}
