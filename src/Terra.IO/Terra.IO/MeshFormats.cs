using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.IO;

public static class MeshFormats
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string D(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	public static void WriteObj(string path, MeshData m, string header = "")
	{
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
		for (int j = 0; j < m.Vertices.Length; j += 3)
		{
			Cancel.Poll();
			streamWriter.WriteLine($"v {D(m.Vertices[j])} {D(m.Vertices[j + 1])} {D(m.Vertices[j + 2])}");
		}
		for (int k = 0; k < m.Triangles.Length; k += 3)
		{
			Cancel.Poll();
			streamWriter.WriteLine($"f {m.Triangles[k] + 1} {m.Triangles[k + 1] + 1} {m.Triangles[k + 2] + 1}");
		}
	}

	public static void WriteObjTextured(string path, MeshData m, double[] uv, string textureSource, string header = "")
	{
		string path2 = Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".";
		string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(path);
		string text = fileNameWithoutExtension + "_photo" + Path.GetExtension(textureSource).ToLowerInvariant();
		File.Copy(textureSource, Path.Combine(path2, text), overwrite: true);
		File.WriteAllText(Path.Combine(path2, fileNameWithoutExtension + ".mtl"), "newmtl terrain_photo\nKa 1 1 1\nKd 1 1 1\nillum 1\nmap_Kd " + text + "\n");
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		if (header.Length > 0)
		{
			string[] array = header.Split('\n');
			foreach (string text2 in array)
			{
				streamWriter.WriteLine("# " + text2);
			}
		}
		streamWriter.WriteLine("mtllib " + fileNameWithoutExtension + ".mtl");
		streamWriter.WriteLine("usemtl terrain_photo");
		for (int j = 0; j < m.Vertices.Length; j += 3)
		{
			Cancel.Poll();
			streamWriter.WriteLine($"v {D(m.Vertices[j])} {D(m.Vertices[j + 1])} {D(m.Vertices[j + 2])}");
		}
		for (int k = 0; k < uv.Length; k += 2)
		{
			Cancel.Poll();
			streamWriter.WriteLine("vt " + D(uv[k]) + " " + D(uv[k + 1]));
		}
		for (int l = 0; l < m.Triangles.Length; l += 3)
		{
			Cancel.Poll();
			int value = m.Triangles[l] + 1;
			int value2 = m.Triangles[l + 1] + 1;
			int value3 = m.Triangles[l + 2] + 1;
			streamWriter.WriteLine($"f {value}/{value} {value2}/{value2} {value3}/{value3}");
		}
	}

	public static MeshData ReadObj(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("OBJ", path2, () => ReadObjCore(path2));
	}

	private static MeshData ReadObjCore(string path)
	{
		List<double> list = new List<double>();
		List<int> list2 = new List<int>();
		foreach (string item in File.ReadLines(path))
		{
			Cancel.Poll();
			if (item.StartsWith("v "))
			{
				string[] array = item.Split(' ', StringSplitOptions.RemoveEmptyEntries);
				list.Add(double.Parse(array[1], Inv));
				list.Add(double.Parse(array[2], Inv));
				list.Add(double.Parse(array[3], Inv));
			}
			else if (item.StartsWith("f "))
			{
				int[] array2 = (from s in item.Split(' ', StringSplitOptions.RemoveEmptyEntries).Skip(1)
					select int.Parse(s.Split('/')[0], Inv) - 1).ToArray();
				for (int i = 1; i + 1 < array2.Length; i++)
				{
					list2.Add(array2[0]);
					list2.Add(array2[i]);
					list2.Add(array2[i + 1]);
				}
			}
		}
		return new MeshData(list.ToArray(), list2.ToArray());
	}

	public static void WritePly(string path, MeshData m, int[]? argb = null, string comment = "")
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
		streamWriter.WriteLine($"element vertex {num}\nproperty double x\nproperty double y\nproperty double z");
		if (argb != null)
		{
			streamWriter.WriteLine("property uchar red\nproperty uchar green\nproperty uchar blue");
		}
		streamWriter.WriteLine($"element face {m.Triangles.Length / 3}\nproperty list uchar int vertex_indices\nend_header");
		for (int j = 0; j < num; j++)
		{
			Cancel.Poll();
			streamWriter.Write($"{D(m.Vertices[3 * j])} {D(m.Vertices[3 * j + 1])} {D(m.Vertices[3 * j + 2])}");
			if (argb != null)
			{
				int num2 = argb[j];
				streamWriter.Write($" {(num2 >> 16) & 0xFF} {(num2 >> 8) & 0xFF} {num2 & 0xFF}");
			}
			streamWriter.WriteLine();
		}
		for (int k = 0; k < m.Triangles.Length; k += 3)
		{
			Cancel.Poll();
			streamWriter.WriteLine($"3 {m.Triangles[k]} {m.Triangles[k + 1]} {m.Triangles[k + 2]}");
		}
	}

	public static void WritePlyBinary(string path, MeshData m, int[]? argb = null, string comment = "")
	{
		int num = m.Vertices.Length / 3;
		using FileStream output = File.Create(path);
		using BinaryWriter binaryWriter = new BinaryWriter(output);
		StringBuilder stringBuilder = new StringBuilder("ply\nformat binary_little_endian 1.0\n");
		if (comment.Length > 0)
		{
			string[] array = comment.Split('\n');
			foreach (string value in array)
			{
				stringBuilder.Append("comment ").Append(value).Append('\n');
			}
		}
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		StringBuilder.AppendInterpolatedStringHandler handler = new StringBuilder.AppendInterpolatedStringHandler(70, 1, stringBuilder2);
		handler.AppendLiteral("element vertex ");
		handler.AppendFormatted(num);
		handler.AppendLiteral("\nproperty double x\nproperty double y\nproperty double z\n");
		stringBuilder3.Append(ref handler);
		if (argb != null)
		{
			stringBuilder.Append("property uchar red\nproperty uchar green\nproperty uchar blue\n");
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		handler = new StringBuilder.AppendInterpolatedStringHandler(64, 1, stringBuilder2);
		handler.AppendLiteral("element face ");
		handler.AppendFormatted(m.Triangles.Length / 3);
		handler.AppendLiteral("\nproperty list uchar int vertex_indices\nend_header\n");
		stringBuilder4.Append(ref handler);
		binaryWriter.Write(Encoding.ASCII.GetBytes(stringBuilder.ToString()));
		for (int j = 0; j < num; j++)
		{
			binaryWriter.Write(m.Vertices[3 * j]);
			binaryWriter.Write(m.Vertices[3 * j + 1]);
			binaryWriter.Write(m.Vertices[3 * j + 2]);
			if (argb != null)
			{
				int num2 = argb[j];
				binaryWriter.Write((byte)(num2 >> 16));
				binaryWriter.Write((byte)(num2 >> 8));
				binaryWriter.Write((byte)num2);
			}
		}
		for (int k = 0; k < m.Triangles.Length; k += 3)
		{
			binaryWriter.Write((byte)3);
			binaryWriter.Write(m.Triangles[k]);
			binaryWriter.Write(m.Triangles[k + 1]);
			binaryWriter.Write(m.Triangles[k + 2]);
		}
	}

	public static string[] ReadPlyComments(string path)
	{
		List<string> list = new List<string>();
		using FileStream fileStream = File.OpenRead(path);
		StringBuilder stringBuilder = new StringBuilder();
		int num;
		while ((num = fileStream.ReadByte()) >= 0)
		{
			if (num == 10)
			{
				string text = stringBuilder.ToString().TrimEnd('\r');
				stringBuilder.Clear();
				if (text.StartsWith("comment "))
				{
					string text2 = text;
					list.Add(text2.Substring(8, text2.Length - 8));
				}
				if (text == "end_header")
				{
					break;
				}
			}
			else
			{
				stringBuilder.Append((char)num);
			}
		}
		return list.ToArray();
	}

	public static MeshData ReadPly(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("PLY", path2, () => ReadPlyCore(path2));
	}

	private static MeshData ReadPlyCore(string path)
	{
		using (FileStream fileStream = File.OpenRead(path))
		{
			byte[] array = new byte[Math.Min(200, (int)fileStream.Length)];
			fileStream.Read(array, 0, array.Length);
			if (Encoding.ASCII.GetString(array).Contains("binary_little_endian"))
			{
				return ReadPlyBinary(path);
			}
		}
		using StreamReader streamReader = new StreamReader(path);
		int num = 0;
		int num2 = 0;
		string text;
		while ((text = streamReader.ReadLine()) != null && text != "end_header")
		{
			string[] array2 = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (array2.Length == 3 && array2[0] == "element" && array2[1] == "vertex")
			{
				num = int.Parse(array2[2], Inv);
			}
			if (array2.Length == 3 && array2[0] == "element" && array2[1] == "face")
			{
				num2 = int.Parse(array2[2], Inv);
			}
			if (array2.Length == 3 && array2[0] == "property")
			{
				_ = array2[2] == "red";
			}
		}
		long length = new FileInfo(path).Length;
		if (num < 0 || num2 < 0 || (long)num * 5L > length || (long)num2 * 7L > length)
		{
			throw new InvalidDataException($"the header declares {num:N0} vertices and {num2:N0} faces, more than a file of {length:N0} bytes can hold");
		}
		double[] array3;
		int[] array4;
		checked
		{
			array3 = new double[num * 3];
			array4 = new int[num2 * 3];
		}
		for (int i = 0; i < num; i++)
		{
			Cancel.Poll();
			string[] array5 = streamReader.ReadLine().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			for (int j = 0; j < 3; j++)
			{
				array3[3 * i + j] = double.Parse(array5[j], Inv);
			}
		}
		for (int k = 0; k < num2; k++)
		{
			Cancel.Poll();
			string[] array6 = streamReader.ReadLine().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			for (int l = 0; l < 3; l++)
			{
				int num3 = int.Parse(array6[1 + l], Inv);
				if (num3 < 0 || num3 >= num)
				{
					throw new InvalidDataException($"face {k} refers to vertex {num3}, but there are {num} vertices");
				}
				array4[3 * k + l] = num3;
			}
		}
		return new MeshData(array3, array4);
	}

	private static MeshData ReadPlyBinary(string path)
	{
		byte[] array = File.ReadAllBytes(path);
		int num = 0;
		int num2 = 0;
		int num3 = 0;
		bool flag = false;
		string text;
		do
		{
			int num4 = Array.IndexOf(array, (byte)10, num);
			text = Encoding.ASCII.GetString(array, num, num4 - num).TrimEnd('\r');
			num = num4 + 1;
			string[] array2 = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
			if (array2.Length == 3 && array2[0] == "element" && array2[1] == "vertex")
			{
				num2 = int.Parse(array2[2], Inv);
			}
			if (array2.Length == 3 && array2[0] == "element" && array2[1] == "face")
			{
				num3 = int.Parse(array2[2], Inv);
			}
			if (array2.Length == 3 && array2[0] == "property" && array2[2] == "red")
			{
				flag = true;
			}
		}
		while (!(text == "end_header"));
		long num5 = (long)num2 * (long)(flag ? 27 : 24) + (long)num3 * 13L;
		if (num2 < 0 || num3 < 0 || num5 > array.Length - num)
		{
			throw new InvalidDataException($"the header declares {num2:N0} vertices and {num3:N0} faces, which need {num5:N0} bytes; {array.Length - num:N0} follow the header");
		}
		double[] array3;
		int[] array4;
		checked
		{
			array3 = new double[num2 * 3];
			array4 = new int[num3 * 3];
		}
		for (int i = 0; i < num2; i++)
		{
			for (int j = 0; j < 3; j++)
			{
				array3[3 * i + j] = BitConverter.ToDouble(array, num);
				num += 8;
			}
			if (flag)
			{
				num += 3;
			}
		}
		for (int k = 0; k < num3; k++)
		{
			num++;
			for (int l = 0; l < 3; l++)
			{
				int num6 = BitConverter.ToInt32(array, num);
				num += 4;
				if (num6 < 0 || num6 >= num2)
				{
					throw new InvalidDataException($"face {k} refers to vertex {num6}, but there are {num2} vertices");
				}
				array4[3 * k + l] = num6;
			}
		}
		return new MeshData(array3, array4);
	}

	public static void WriteStlBinary(string path, MeshData m, string header = "Terrain Builder")
	{
		using BinaryWriter binaryWriter = new BinaryWriter(File.Create(path));
		byte[] array = new byte[80];
		Encoding.ASCII.GetBytes((header.Length > 80) ? header.Substring(0, 80) : header).CopyTo(array, 0);
		binaryWriter.Write(array);
		binaryWriter.Write((uint)(m.Triangles.Length / 3));
		for (int i = 0; i < m.Triangles.Length; i += 3)
		{
			Cancel.Poll();
			int num = m.Triangles[i];
			int num2 = m.Triangles[i + 1];
			int num3 = m.Triangles[i + 2];
			double num4 = m.Vertices[3 * num2] - m.Vertices[3 * num];
			double num5 = m.Vertices[3 * num2 + 1] - m.Vertices[3 * num + 1];
			double num6 = m.Vertices[3 * num2 + 2] - m.Vertices[3 * num + 2];
			double num7 = m.Vertices[3 * num3] - m.Vertices[3 * num];
			double num8 = m.Vertices[3 * num3 + 1] - m.Vertices[3 * num + 1];
			double num9 = m.Vertices[3 * num3 + 2] - m.Vertices[3 * num + 2];
			double num10 = num5 * num9 - num6 * num8;
			double num11 = num6 * num7 - num4 * num9;
			double num12 = num4 * num8 - num5 * num7;
			double num13 = Math.Sqrt(num10 * num10 + num11 * num11 + num12 * num12);
			if (num13 > 0.0)
			{
				num10 /= num13;
				num11 /= num13;
				num12 /= num13;
			}
			binaryWriter.Write((float)num10);
			binaryWriter.Write((float)num11);
			binaryWriter.Write((float)num12);
			int[] array2 = new int[3] { num, num2, num3 };
			foreach (int num14 in array2)
			{
				binaryWriter.Write((float)m.Vertices[3 * num14]);
				binaryWriter.Write((float)m.Vertices[3 * num14 + 1]);
				binaryWriter.Write((float)m.Vertices[3 * num14 + 2]);
			}
			binaryWriter.Write((ushort)0);
		}
	}

	public static void WriteStlAscii(string path, MeshData m, string name = "terrain")
	{
		using StreamWriter streamWriter = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		streamWriter.WriteLine("solid " + name);
		for (int i = 0; i < m.Triangles.Length; i += 3)
		{
			Cancel.Poll();
			streamWriter.WriteLine("facet normal 0 0 0\n outer loop");
			for (int j = 0; j < 3; j++)
			{
				int num = m.Triangles[i + j];
				streamWriter.WriteLine($"  vertex {D(m.Vertices[3 * num])} {D(m.Vertices[3 * num + 1])} {D(m.Vertices[3 * num + 2])}");
			}
			streamWriter.WriteLine(" endloop\nendfacet");
		}
		streamWriter.WriteLine("endsolid " + name);
	}

	public static MeshData ReadStl(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("STL", path2, () => ReadStlCore(path2));
	}

	private static MeshData ReadStlCore(string path)
	{
		byte[] array = File.ReadAllBytes(path);
		List<double> verts = new List<double>();
		List<int> list = new List<int>();
		Dictionary<(double, double, double), int> map = new Dictionary<(double, double, double), int>();
		int num;
		if (array.Length >= 84)
		{
			num = ((84 + 50L * (long)BitConverter.ToUInt32(array, 80) == array.Length) ? 1 : 0);
			if (num != 0)
			{
				goto IL_0179;
			}
		}
		else
		{
			num = 0;
		}
		if (!Encoding.ASCII.GetString(array, 0, Math.Min(array.Length, 512)).TrimStart().StartsWith("solid", StringComparison.OrdinalIgnoreCase) || (!Encoding.ASCII.GetString(array).Contains("endsolid") && !Encoding.ASCII.GetString(array).Contains("facet")))
		{
			throw new InvalidDataException((array.Length >= 84) ? $"not an STL file: the binary header declares {BitConverter.ToUInt32(array, 80):N0} triangles ({84 + 50L * (long)BitConverter.ToUInt32(array, 80):N0} bytes) but the file has {array.Length:N0} bytes" : $"not an STL file: {array.Length:N0} bytes is neither a binary nor an ASCII STL");
		}
		goto IL_0179;
		IL_0179:
		if (num != 0)
		{
			uint num2 = BitConverter.ToUInt32(array, 80);
			for (uint num3 = 0u; num3 < num2; num3++)
			{
				if ((num3 & 0x3FFF) == 0)
				{
					Cancel.Poll();
				}
				int num4 = (int)(84 + num3 * 50 + 12);
				for (int i = 0; i < 3; i++)
				{
					list.Add(Idx(BitConverter.ToSingle(array, num4 + 12 * i), BitConverter.ToSingle(array, num4 + 12 * i + 4), BitConverter.ToSingle(array, num4 + 12 * i + 8)));
				}
			}
		}
		else
		{
			string[] array2 = Encoding.ASCII.GetString(array).Split('\n');
			foreach (string obj in array2)
			{
				Cancel.Poll();
				string[] array3 = obj.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
				if (array3.Length == 4 && array3[0] == "vertex")
				{
					list.Add(Idx(double.Parse(array3[1], Inv), double.Parse(array3[2], Inv), double.Parse(array3[3], Inv)));
				}
			}
		}
		return new MeshData(verts.ToArray(), list.ToArray());
		int Idx(double x, double y, double z)
		{
			if (!map.TryGetValue((x, y, z), out var value))
			{
				value = verts.Count / 3;
				map[(x, y, z)] = value;
				verts.Add(x);
				verts.Add(y);
				verts.Add(z);
			}
			return value;
		}
	}

	public static void WriteDxf(string path, MeshData m, string layer = "TERRAIN", int insUnits = 0)
	{
		StreamWriter w = new StreamWriter(path, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false))
		{
			NewLine = "\n"
		};
		try
		{
			G(0, "SECTION");
			G(2, "HEADER");
			G(9, "$ACADVER");
			G(1, "AC1015");
			G(9, "$INSUNITS");
			G(70, insUnits.ToString(Inv));
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "TABLES");
			G(0, "TABLE");
			G(2, "LAYER");
			G(70, "1");
			G(0, "LAYER");
			G(2, layer);
			G(70, "0");
			G(62, "7");
			G(6, "CONTINUOUS");
			G(0, "ENDTAB");
			G(0, "ENDSEC");
			G(0, "SECTION");
			G(2, "ENTITIES");
			for (int i = 0; i < m.Triangles.Length; i += 3)
			{
				Cancel.Poll();
				G(0, "3DFACE");
				G(8, layer);
				for (int j = 0; j < 4; j++)
				{
					int num = m.Triangles[i + Math.Min(j, 2)];
					G(10 + j, D(m.Vertices[3 * num]));
					G(20 + j, D(m.Vertices[3 * num + 1]));
					G(30 + j, D(m.Vertices[3 * num + 2]));
				}
			}
			G(0, "ENDSEC");
			G(0, "EOF");
		}
		finally
		{
			if (w != null)
			{
				((IDisposable)w).Dispose();
			}
		}
		void G(int code, string v)
		{
			w.WriteLine(code.ToString(Inv).PadLeft(3));
			w.WriteLine(v);
		}
	}

	public static MeshData ReadDxf(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("DXF", path2, () => ReadDxfCore(path2));
	}

	private static MeshData ReadDxfCore(string path)
	{
		string[] array = File.ReadAllLines(path);
		List<double> verts = new List<double>();
		List<int> list = new List<int>();
		Dictionary<(double, double, double), int> map = new Dictionary<(double, double, double), int>();
		for (int i = 0; i + 1 < array.Length; i += 2)
		{
			if (array[i].Trim() != "0" || array[i + 1].Trim() != "3DFACE")
			{
				continue;
			}
			double[] array2 = new double[12];
			for (int j = i + 2; j + 1 < array.Length && array[j].Trim() != "0"; j += 2)
			{
				int num = int.Parse(array[j].Trim(), Inv);
				if (num >= 10 && num <= 13)
				{
					array2[(num - 10) * 3] = double.Parse(array[j + 1].Trim(), Inv);
				}
				else if (num >= 20 && num <= 23)
				{
					array2[(num - 20) * 3 + 1] = double.Parse(array[j + 1].Trim(), Inv);
				}
				else if (num >= 30 && num <= 33)
				{
					array2[(num - 30) * 3 + 2] = double.Parse(array[j + 1].Trim(), Inv);
				}
			}
			int item = Idx(array2[0], array2[1], array2[2]);
			int item2 = Idx(array2[3], array2[4], array2[5]);
			int item3 = Idx(array2[6], array2[7], array2[8]);
			list.Add(item);
			list.Add(item2);
			list.Add(item3);
		}
		return new MeshData(verts.ToArray(), list.ToArray());
		int Idx(double x, double y, double z)
		{
			if (!map.TryGetValue((x, y, z), out var value))
			{
				value = verts.Count / 3;
				map[(x, y, z)] = value;
				verts.Add(x);
				verts.Add(y);
				verts.Add(z);
			}
			return value;
		}
	}

	public static MeshData ReadDxfAny(string path)
	{
		MeshData meshData = ReadDxf(path);
		if (meshData.Triangles.Length != 0)
		{
			return meshData;
		}
		DxfAcis.DxfInfo info;
		SatReport report;
		return DxfAcis.Read(path, out info, out report);
	}

	public static MeshData Read(string path)
	{
		string text = Path.GetExtension(path).ToLowerInvariant();
		if (text != null)
		{
			int length = text.Length;
			if (length != 4)
			{
				if (length == 5)
				{
					char c = text[1];
					if (c != 'i')
					{
						if (c == 's' && text == ".step")
						{
							goto IL_0189;
						}
					}
					else if (text == ".iges")
					{
						goto IL_0197;
					}
				}
			}
			else
			{
				switch (text[1])
				{
				case 'o':
					if (!(text == ".obj"))
					{
						goto IL_01a5;
					}
					return ReadObj(path);
				case 'p':
					if (!(text == ".ply"))
					{
						goto IL_01a5;
					}
					return ReadPly(path);
				case 's':
					break;
				case 'd':
					if (!(text == ".dxf"))
					{
						goto IL_01a5;
					}
					return ReadDxfAny(path);
				case '3':
					if (!(text == ".3mf"))
					{
						goto IL_01a5;
					}
					return ThreeMfFormat.Read(path).Mesh;
				case 'f':
					if (!(text == ".fbx"))
					{
						goto IL_01a5;
					}
					return FbxFormat.Read(path).Mesh;
				case 'i':
					goto IL_011c;
				default:
					goto IL_01a5;
				}
				if (text == ".stl")
				{
					return ReadStl(path);
				}
				if (text == ".stp")
				{
					goto IL_0189;
				}
			}
		}
		goto IL_01a5;
		IL_011c:
		if (text == ".igs")
		{
			goto IL_0197;
		}
		goto IL_01a5;
		IL_0197:
		return IgesFormat.Read(path).Mesh;
		IL_01a5:
		throw new TerraException(Messages.E101(path));
		IL_0189:
		return StepFormat.Read(path).Mesh;
	}
}
