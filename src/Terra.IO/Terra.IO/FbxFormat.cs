using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

public static class FbxFormat
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private const long GeometryId = 1000001L;

	private const long ModelId = 1000002L;

	private const long MaterialId = 1000003L;

	private static readonly byte[] Magic = Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0").Concat(new byte[2] { 26, 0 }).ToArray();

	private static readonly byte[] FooterId = new byte[16]
	{
		250, 188, 171, 9, 208, 200, 212, 102, 177, 118,
		251, 131, 28, 247, 38, 126
	};

	private static readonly byte[] FooterTail = new byte[16]
	{
		248, 90, 140, 106, 222, 245, 217, 126, 236, 233,
		12, 227, 117, 143, 41, 11
	};

	private static FbxNode P(string name, string type, string label, string flags, params object[] vals)
	{
		FbxNode fbxNode = new FbxNode("P", name, type, label, flags);
		fbxNode.Props.AddRange(vals);
		return fbxNode;
	}

	public static FbxNode BuildScene(MeshData mesh, FbxOptions o)
	{
		int num = mesh.Vertices.Length / 3;
		int num2 = mesh.Triangles.Length / 3;
		(double volume, bool closedOriented, int edges) tuple = MeshWeld.VolumeAndClosure(mesh);
		double item = tuple.volume;
		bool item2 = tuple.closedOriented;
		int[] array = mesh.Triangles;
		if (item2 && item < 0.0)
		{
			array = (int[])array.Clone();
			for (int i = 0; i < array.Length; i += 3)
			{
				ref int reference = ref array[i + 1];
				ref int reference2 = ref array[i + 2];
				int num3 = array[i + 2];
				int num4 = array[i + 1];
				reference = num3;
				reference2 = num4;
			}
		}
		int[] array2 = new int[array.Length];
		for (int j = 0; j < num2; j++)
		{
			array2[3 * j] = array[3 * j];
			array2[3 * j + 1] = array[3 * j + 1];
			array2[3 * j + 2] = -array[3 * j + 2] - 1;
		}
		bool flag = o.VertexColorsArgb != null && o.VertexColorsArgb.Length >= num;
		List<FbxNode> list = new List<FbxNode>();
		list.Add(new FbxNode("FBXHeaderExtension").Add(new FbxNode("FBXHeaderVersion", 1003)).Add(new FbxNode("FBXVersion", o.Version)).Add(new FbxNode("EncryptionType", 0))
			.Add(new FbxNode("CreationTimeStamp").Add(new FbxNode("Version", 1000)).Add(new FbxNode("Year", 2000)).Add(new FbxNode("Month", 1))
				.Add(new FbxNode("Day", 1))
				.Add(new FbxNode("Hour", 0))
				.Add(new FbxNode("Minute", 0))
				.Add(new FbxNode("Second", 0))
				.Add(new FbxNode("Millisecond", 0)))
			.Add(new FbxNode("Creator", o.Creator)));
		list.Add(new FbxNode("GlobalSettings").Add(new FbxNode("Version", 1000)).Add(new FbxNode("Properties70").Add(P("UpAxis", "int", "Integer", "", 2)).Add(P("UpAxisSign", "int", "Integer", "", 1)).Add(P("FrontAxis", "int", "Integer", "", 1))
			.Add(P("FrontAxisSign", "int", "Integer", "", -1))
			.Add(P("CoordAxis", "int", "Integer", "", 0))
			.Add(P("CoordAxisSign", "int", "Integer", "", 1))
			.Add(P("OriginalUpAxis", "int", "Integer", "", 2))
			.Add(P("OriginalUpAxisSign", "int", "Integer", "", 1))
			.Add(P("UnitScaleFactor", "double", "Number", "", o.Units.FbxUnitScaleFactor))
			.Add(P("OriginalUnitScaleFactor", "double", "Number", "", o.Units.FbxUnitScaleFactor))));
		list.Add(new FbxNode("Documents").Add(new FbxNode("Count", 1)).Add(new FbxNode("Document", 2000000L, "Scene", "Scene").Add(new FbxNode("Properties70").Add(P("SourceObject", "object", "", ""))).Add(new FbxNode("RootNode", 0L))));
		list.Add(new FbxNode("References"));
		list.Add(new FbxNode("Definitions").Add(new FbxNode("Version", 100)).Add(new FbxNode("Count", 4)).Add(new FbxNode("ObjectType", "GlobalSettings").Add(new FbxNode("Count", 1)))
			.Add(new FbxNode("ObjectType", "Model").Add(new FbxNode("Count", 1)))
			.Add(new FbxNode("ObjectType", "Geometry").Add(new FbxNode("Count", 1)))
			.Add(new FbxNode("ObjectType", "Material").Add(new FbxNode("Count", 1))));
		FbxNode fbxNode = new FbxNode("Geometry", 1000001L, o.Name + "\0\u0001Geometry", "Mesh");
		fbxNode.Add(new FbxNode("Properties70"));
		fbxNode.Add(new FbxNode("GeometryVersion", 124));
		fbxNode.Add(new FbxNode("Vertices", mesh.Vertices.ToArray()));
		fbxNode.Add(new FbxNode("PolygonVertexIndex", array2));
		if (flag)
		{
			double[] array3 = new double[4 * num];
			for (int k = 0; k < num; k++)
			{
				uint num5 = (uint)o.VertexColorsArgb[k];
				array3[4 * k] = (double)((num5 >> 16) & 0xFFu) / 255.0;
				array3[4 * k + 1] = (double)((num5 >> 8) & 0xFFu) / 255.0;
				array3[4 * k + 2] = (double)(num5 & 0xFFu) / 255.0;
				array3[4 * k + 3] = (double)((num5 >> 24) & 0xFFu) / 255.0;
			}
			int[] array4 = new int[array.Length];
			Array.Copy(array, array4, array.Length);
			fbxNode.Add(new FbxNode("LayerElementColor", 0).Add(new FbxNode("Version", 101)).Add(new FbxNode("Name", "Col")).Add(new FbxNode("MappingInformationType", "ByPolygonVertex"))
				.Add(new FbxNode("ReferenceInformationType", "IndexToDirect"))
				.Add(new FbxNode("Colors", array3))
				.Add(new FbxNode("ColorIndex", array4)));
		}
		fbxNode.Add(new FbxNode("LayerElementMaterial", 0).Add(new FbxNode("Version", 101)).Add(new FbxNode("Name", "")).Add(new FbxNode("MappingInformationType", "AllSame"))
			.Add(new FbxNode("ReferenceInformationType", "IndexToDirect"))
			.Add(new FbxNode("Materials", new int[1])));
		FbxNode fbxNode2 = new FbxNode("Layer", 0).Add(new FbxNode("Version", 100)).Add(new FbxNode("LayerElement").Add(new FbxNode("Type", "LayerElementMaterial")).Add(new FbxNode("TypedIndex", 0)));
		if (flag)
		{
			fbxNode2.Add(new FbxNode("LayerElement").Add(new FbxNode("Type", "LayerElementColor")).Add(new FbxNode("TypedIndex", 0)));
		}
		fbxNode.Add(fbxNode2);
		FbxNode k2 = new FbxNode("Model", 1000002L, o.Name + "\0\u0001Model", "Mesh").Add(new FbxNode("Version", 232)).Add(new FbxNode("Properties70").Add(P("DefaultAttributeIndex", "int", "Integer", "", 0)).Add(P("Lcl Translation", "Lcl Translation", "", "A", 0.0, 0.0, 0.0)).Add(P("Lcl Rotation", "Lcl Rotation", "", "A", 0.0, 0.0, 0.0))
			.Add(P("Lcl Scaling", "Lcl Scaling", "", "A", 1.0, 1.0, 1.0))).Add(new FbxNode("Shading", true))
			.Add(new FbxNode("Culling", "CullingOff"));
		FbxNode k3 = new FbxNode("Material", 1000003L, o.Name + "\0\u0001Material", "").Add(new FbxNode("Version", 102)).Add(new FbxNode("ShadingModel", "lambert")).Add(new FbxNode("MultiLayer", 0))
			.Add(new FbxNode("Properties70").Add(P("DiffuseColor", "Color", "", "A", 0.7, 0.7, 0.7)).Add(P("Emissive", "Vector3D", "Vector", "", 0.0, 0.0, 0.0)));
		list.Add(new FbxNode("Objects").Add(fbxNode).Add(k2).Add(k3));
		list.Add(new FbxNode("Connections").Add(new FbxNode("C", "OO", 1000002L, 0L)).Add(new FbxNode("C", "OO", 1000001L, 1000002L)).Add(new FbxNode("C", "OO", 1000003L, 1000002L)));
		list.Add(new FbxNode("Takes").Add(new FbxNode("Current", "")));
		FbxNode fbxNode3 = new FbxNode("(root)");
		foreach (FbxNode item3 in list)
		{
			fbxNode3.Add(item3);
		}
		return fbxNode3;
	}

	public static void WriteBinary(string path, MeshData mesh, FbxOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new FbxOptions();
		}
		FbxNode fbxNode = BuildScene(mesh, opt);
		using FileStream fileStream = File.Create(path);
		using BinaryWriter binaryWriter = new BinaryWriter(fileStream);
		binaryWriter.Write(Magic);
		binaryWriter.Write((uint)opt.Version);
		foreach (FbxNode kid in fbxNode.Kids)
		{
			WriteNode(binaryWriter, kid);
		}
		binaryWriter.Write(new byte[13]);
		binaryWriter.Write(FooterId);
		binaryWriter.Write(new byte[4]);
		long position = fileStream.Position;
		int num = (int)(((position + 15) & -16) - position);
		if (num == 0)
		{
			num = 16;
		}
		binaryWriter.Write(new byte[num]);
		binaryWriter.Write((uint)opt.Version);
		binaryWriter.Write(new byte[120]);
		binaryWriter.Write(FooterTail);
	}

	private static void WriteNode(BinaryWriter w, FbxNode n)
	{
		long position = w.BaseStream.Position;
		w.Write(0u);
		w.Write((uint)n.Props.Count);
		w.Write(0u);
		byte[] bytes = Encoding.ASCII.GetBytes(n.Name);
		w.Write((byte)bytes.Length);
		w.Write(bytes);
		long position2 = w.BaseStream.Position;
		foreach (object prop in n.Props)
		{
			WriteProp(w, prop);
		}
		long position3 = w.BaseStream.Position;
		if (n.Kids.Count > 0)
		{
			foreach (FbxNode kid in n.Kids)
			{
				WriteNode(w, kid);
			}
			w.Write(new byte[13]);
		}
		long position4 = w.BaseStream.Position;
		w.BaseStream.Position = position;
		w.Write((uint)position4);
		w.Write((uint)n.Props.Count);
		w.Write((uint)(position3 - position2));
		w.BaseStream.Position = position4;
	}

	private static void WriteProp(BinaryWriter w, object p)
	{
		if (!(p is bool flag))
		{
			if (!(p is int value))
			{
				if (!(p is long value2))
				{
					if (!(p is double value3))
					{
						if (!(p is float value4))
						{
							if (!(p is string s))
							{
								if (!(p is double[] array))
								{
									if (!(p is int[] array2))
									{
										if (!(p is long[] array3))
										{
											throw new ArgumentException("FBX property type " + p.GetType().Name);
										}
										w.Write((byte)108);
										w.Write((uint)array3.Length);
										w.Write(0u);
										w.Write((uint)(array3.Length * 8));
										long[] array4 = array3;
										foreach (long value5 in array4)
										{
											w.Write(value5);
										}
									}
									else
									{
										w.Write((byte)105);
										w.Write((uint)array2.Length);
										w.Write(0u);
										w.Write((uint)(array2.Length * 4));
										int[] array5 = array2;
										foreach (int value6 in array5)
										{
											w.Write(value6);
										}
									}
								}
								else
								{
									w.Write((byte)100);
									w.Write((uint)array.Length);
									w.Write(0u);
									w.Write((uint)(array.Length * 8));
									double[] array6 = array;
									foreach (double value7 in array6)
									{
										w.Write(value7);
									}
								}
							}
							else
							{
								byte[] bytes = Encoding.UTF8.GetBytes(s);
								w.Write((byte)83);
								w.Write((uint)bytes.Length);
								w.Write(bytes);
							}
						}
						else
						{
							w.Write((byte)70);
							w.Write(value4);
						}
					}
					else
					{
						w.Write((byte)68);
						w.Write(value3);
					}
				}
				else
				{
					w.Write((byte)76);
					w.Write(value2);
				}
			}
			else
			{
				w.Write((byte)73);
				w.Write(value);
			}
		}
		else
		{
			w.Write((byte)67);
			w.Write(flag ? ((byte)1) : ((byte)0));
		}
	}

	public static void WriteAscii(string path, MeshData mesh, FbxOptions? opt = null)
	{
		if (opt == null)
		{
			opt = new FbxOptions();
		}
		FbxNode fbxNode = BuildScene(mesh, opt);
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		stringBuilder2.Append($"; FBX {opt.Version / 1000}.{opt.Version / 100 % 10}.{opt.Version % 100 / 10} project file\n; Created by Terrain Builder\n; {opt.Units.Stamp}\n");
		if (opt.Comment.Length > 0)
		{
			string[] array = opt.Comment.Split('\n');
			foreach (string value in array)
			{
				stringBuilder.Append("; ").Append(value).Append('\n');
			}
		}
		stringBuilder.Append("; ------------------------------------------------------------------\n\n");
		foreach (FbxNode kid in fbxNode.Kids)
		{
			WriteAsciiNode(stringBuilder, kid, 0);
		}
		File.WriteAllText(path, stringBuilder.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	private static string AsciiProp(object p)
	{
		if (!(p is bool))
		{
			if (!(p is int num))
			{
				if (!(p is long num2))
				{
					if (!(p is double num3))
					{
						if (!(p is float num4))
						{
							if (p is string text)
							{
								return "\"" + text.Replace("\0\u0001", "::").Replace("\"", "&quot;") + "\"";
							}
							throw new ArgumentException();
						}
						return num4.ToString("R", Inv);
					}
					return num3.ToString("R", Inv);
				}
				return num2.ToString(Inv);
			}
			return num.ToString(Inv);
		}
		return ((bool)p) ? "1" : "0";
	}

	private static void WriteAsciiNode(StringBuilder sb, FbxNode n, int depth)
	{
		string value = new string('\t', depth);
		sb.Append(value).Append(n.Name).Append(':');
		if (n.Props.Count == 1 && n.Props[0] is Array array)
		{
			IEnumerable<string> values = from object x in array
				select AsciiProp(x);
			sb.Append(" *").Append(array.Length).Append(" {\n")
				.Append(value)
				.Append("\ta: ")
				.Append(string.Join(",", values))
				.Append('\n')
				.Append(value)
				.Append("}\n");
			return;
		}
		if (n.Props.Count > 0)
		{
			sb.Append(' ').Append(string.Join(", ", n.Props.Select(AsciiProp)));
		}
		if (n.Kids.Count > 0)
		{
			sb.Append(" {\n");
			foreach (FbxNode kid in n.Kids)
			{
				WriteAsciiNode(sb, kid, depth + 1);
			}
			sb.Append(value).Append("}\n");
		}
		else
		{
			sb.Append('\n');
		}
	}

	public static FbxModel Read(string path)
	{
		string path2 = path;
		return ReaderGuard.Run("FBX", path2, () => ReadCore(path2));
	}

	private static FbxModel ReadCore(string path)
	{
		byte[] array = File.ReadAllBytes(path);
		_budget = new InflateBudget(array.Length, Path.GetFileName(path));
		try
		{
			return ReadCore(path, array);
		}
		finally
		{
			_budget = null;
		}
	}

	private static FbxModel ReadCore(string path, byte[] array)
	{
		List<string> list = new List<string>();
		bool flag = array.Length > Magic.Length && array.AsSpan(0, 20).SequenceEqual(Magic.AsSpan(0, 20));
		int num = 0;
		FbxNode fbxNode = new FbxNode("(root)");
		if (flag)
		{
			num = (int)BitConverter.ToUInt32(array, 23);
			int pos = 27;
			while (true)
			{
				if (pos + 13 > array.Length)
				{
					list.Add("file ends inside the node list");
					break;
				}
				if (num >= 7500)
				{
					list.Add("only FBX 7.4 and older (32-bit offsets) are read");
					break;
				}
				FbxNode fbxNode2 = ReadNode(array, ref pos, list);
				if (fbxNode2 == null)
				{
					break;
				}
				fbxNode.Add(fbxNode2);
			}
			int num2 = pos;
			if (num2 + 16 > array.Length || !array.AsSpan(num2, 16).SequenceEqual(FooterId))
			{
				list.Add("footer id missing or misplaced");
			}
			else if (array.Length < num2 + 16 + 4 + 4 + 120 + 16)
			{
				list.Add("footer is truncated");
			}
			else
			{
				int num3 = num2 + 20;
				long num4 = (long)((ulong)(num3 + 15) & 0xFFFFFFFFFFFFFFF0uL) - (long)num3;
				if (num4 == 0L)
				{
					num4 = 16L;
				}
				int num5 = (int)(num3 + num4);
				if (num5 + 4 > array.Length || BitConverter.ToUInt32(array, num5) != num)
				{
					list.Add("footer version differs from the header version");
				}
				if (!array.AsSpan(array.Length - 16, 16).SequenceEqual(FooterTail))
				{
					list.Add("footer end marker missing");
				}
				if (num5 + 4 + 120 + 16 != array.Length)
				{
					list.Add("unexpected bytes after the footer");
				}
			}
		}
		else
		{
			string @string = Encoding.UTF8.GetString(array);
			Match match = Regex.Match(@string, "^;\\s*FBX\\s+(\\d+)\\.(\\d+)\\.(\\d+)", RegexOptions.CultureInvariant);
			if (!match.Success)
			{
				list.Add("not an FBX file (no binary magic and no ASCII header comment)");
			}
			else
			{
				num = int.Parse(match.Groups[1].Value, Inv) * 1000 + int.Parse(match.Groups[2].Value, Inv) * 100 + int.Parse(match.Groups[3].Value, Inv) * 10;
			}
			fbxNode = ParseAscii(@string, list);
		}
		FbxNode? fbxNode3 = fbxNode.Child("FBXHeaderExtension");
		int num6 = Convert.ToInt32(fbxNode3?.Child("FBXVersion")?.Props.FirstOrDefault() ?? ((object)0), Inv);
		if (fbxNode3 == null)
		{
			list.Add("no FBXHeaderExtension");
		}
		else if (num6 != num)
		{
			list.Add($"header says FBX {num} but FBXVersion is {num6}");
		}
		double num7 = 1.0;
		int upAxis = -1;
		FbxNode fbxNode4 = fbxNode.Child("GlobalSettings")?.Child("Properties70");
		if (fbxNode4 == null)
		{
			list.Add("no GlobalSettings");
		}
		else
		{
			foreach (FbxNode item in fbxNode4.Children("P"))
			{
				string obj = (string)item.Props[0];
				if (obj == "UnitScaleFactor")
				{
					num7 = Convert.ToDouble(item.Props[4], Inv);
				}
				if (obj == "UpAxis")
				{
					upAxis = Convert.ToInt32(item.Props[4], Inv);
				}
			}
		}
		FbxNode fbxNode5 = fbxNode.Child("Objects");
		int num8 = 0;
		int num9 = 0;
		int num10 = 0;
		HashSet<long> hashSet = new HashSet<long>();
		List<double> list2 = new List<double>();
		List<int> list3 = new List<int>();
		int[] array2 = null;
		bool hasColors = false;
		if (fbxNode5 == null)
		{
			list.Add("no Objects");
		}
		else
		{
			foreach (FbxNode kid in fbxNode5.Kids)
			{
				long num11 = Convert.ToInt64(kid.Props[0], Inv);
				if (!hashSet.Add(num11))
				{
					list.Add($"duplicate object id {num11}");
				}
				if (kid.Name == "Model")
				{
					num9++;
				}
				else if (kid.Name == "Material")
				{
					num10++;
				}
				else
				{
					if (!(kid.Name == "Geometry"))
					{
						continue;
					}
					num8++;
					int num12 = list2.Count / 3;
					double[] array3 = (double[])kid.Child("Vertices")?.Props[0];
					int[] array4 = (int[])kid.Child("PolygonVertexIndex")?.Props[0];
					if (array3 == null || array4 == null)
					{
						list.Add("geometry without Vertices or PolygonVertexIndex");
						continue;
					}
					if (array3.Length % 3 != 0)
					{
						list.Add("Vertices length is not a multiple of 3");
					}
					list2.AddRange(array3);
					List<int> list4 = new List<int>();
					int[] array5 = array4;
					foreach (int num13 in array5)
					{
						int num14 = ((num13 < 0) ? (-num13 - 1) : num13);
						if (num14 >= array3.Length / 3)
						{
							list.Add($"polygon vertex index {num14} out of range");
						}
						list4.Add(num12 + num14);
						if (num13 < 0)
						{
							if (list4.Count < 3)
							{
								list.Add("polygon with fewer than 3 vertices");
							}
							for (int j = 1; j + 1 < list4.Count; j++)
							{
								list3.Add(list4[0]);
								list3.Add(list4[j]);
								list3.Add(list4[j + 1]);
							}
							list4.Clear();
						}
					}
					if (list4.Count > 0)
					{
						list.Add("the last polygon is not terminated (no negative index)");
					}
					FbxNode fbxNode6 = kid.Child("LayerElementColor");
					if (fbxNode6 != null)
					{
						hasColors = true;
						double[] array6 = (double[])fbxNode6.Child("Colors").Props[0];
						int[] array7 = (int[])fbxNode6.Child("ColorIndex").Props[0];
						if (array2 == null)
						{
							array2 = new int[array3.Length / 3];
						}
						for (int k = 0; k < array4.Length; k++)
						{
							int num15 = ((array4[k] < 0) ? (-array4[k] - 1) : array4[k]);
							int num16 = array7[k];
							array2[num15] = ((int)Math.Round(array6[4 * num16 + 3] * 255.0) << 24) | ((int)Math.Round(array6[4 * num16] * 255.0) << 16) | ((int)Math.Round(array6[4 * num16 + 1] * 255.0) << 8) | (int)Math.Round(array6[4 * num16 + 2] * 255.0);
						}
					}
				}
			}
		}
		int num17 = 0;
		FbxNode fbxNode7 = fbxNode.Child("Connections");
		if (fbxNode7 == null)
		{
			list.Add("no Connections");
		}
		else
		{
			foreach (FbxNode item2 in fbxNode7.Children("C"))
			{
				num17++;
				long num18 = Convert.ToInt64(item2.Props[1], Inv);
				long num19 = Convert.ToInt64(item2.Props[2], Inv);
				if (num18 != 0L && !hashSet.Contains(num18))
				{
					list.Add($"connection from missing object {num18}");
				}
				if (num19 != 0L && !hashSet.Contains(num19))
				{
					list.Add($"connection to missing object {num19}");
				}
			}
		}
		if (num8 == 0)
		{
			list.Add("no geometry");
		}
		if (num7 <= 0.0)
		{
			list.Add("UnitScaleFactor missing");
		}
		return new FbxModel(new MeshData(list2.ToArray(), list3.ToArray()), array2, new FbxReport(num, flag, num7, upAxis, num8, num9, num10, hasColors, list2.Count / 3, list3.Count / 3, num17, list), fbxNode);
	}

	/// <summary>The deepest node nesting that is read. A scene is about 6 levels deep (Objects, Geometry, LayerElementColor ...); each level is a recursive call, so a file of nested empty nodes would otherwise overflow the stack of the host program.</summary>
	private const int MaxNodeDepth = 64;

	[ThreadStatic]
	private static int _nodeDepth;

	/// <summary>What the compressed arrays of the file being read may inflate to in all (set for the duration of one read).</summary>
	[ThreadStatic]
	private static InflateBudget? _budget;

	private static FbxNode? ReadNode(byte[] b, ref int pos, List<string> errors)
	{
		if (_nodeDepth >= MaxNodeDepth)
		{
			errors.Add($"nodes are nested more than {MaxNodeDepth} levels deep at {pos}");
			pos = b.Length;
			return null;
		}
		_nodeDepth++;
		try
		{
			return ReadNodeCore(b, ref pos, errors);
		}
		finally
		{
			_nodeDepth--;
		}
	}

	private static FbxNode? ReadNodeCore(byte[] b, ref int pos, List<string> errors)
	{
		int value = pos;
		if (pos + 13 > b.Length)
		{
			errors.Add("truncated node header");
			return null;
		}
		uint num = BitConverter.ToUInt32(b, pos);
		uint num2 = BitConverter.ToUInt32(b, pos + 4);
		uint num3 = BitConverter.ToUInt32(b, pos + 8);
		int num4 = b[pos + 12];
		if (num == 0 && num2 == 0 && num3 == 0 && num4 == 0)
		{
			pos += 13;
			return null;
		}
		if (num > b.Length || num <= pos)
		{
			errors.Add($"node at {pos} has end offset {num}");
			pos = b.Length;
			return null;
		}
		FbxNode fbxNode = new FbxNode(Encoding.ASCII.GetString(b, pos + 13, num4));
		int num5 = pos + 13 + num4;
		int num6 = num5 + (int)num3;
		bool stopProps = false;
		for (uint num7 = 0u; num7 < num2; num7++)
		{
			if (stopProps)
			{
				break;
			}
			if (num5 >= b.Length)
			{
				errors.Add("property list runs past the end");
				break;
			}
			char c = (char)b[num5++];
			switch (c)
			{
			case 'C':
				fbxNode.Props.Add(b[num5++] != 0);
				break;
			case 'Y':
				fbxNode.Props.Add((int)BitConverter.ToInt16(b, num5));
				num5 += 2;
				break;
			case 'I':
				fbxNode.Props.Add(BitConverter.ToInt32(b, num5));
				num5 += 4;
				break;
			case 'L':
				fbxNode.Props.Add(BitConverter.ToInt64(b, num5));
				num5 += 8;
				break;
			case 'F':
				fbxNode.Props.Add((double)BitConverter.ToSingle(b, num5));
				num5 += 4;
				break;
			case 'D':
				fbxNode.Props.Add(BitConverter.ToDouble(b, num5));
				num5 += 8;
				break;
			case 'S':
			{
				int num12 = (int)BitConverter.ToUInt32(b, num5);
				num5 += 4;
				fbxNode.Props.Add(Encoding.UTF8.GetString(b, num5, num12));
				num5 += num12;
				break;
			}
			case 'R':
			{
				int num11 = (int)BitConverter.ToUInt32(b, num5);
				num5 += 4;
				fbxNode.Props.Add(b.AsSpan(num5, num11).ToArray());
				num5 += num11;
				break;
			}
			case 'b':
			case 'd':
			case 'f':
			case 'i':
			case 'l':
			{
				int num8 = (int)BitConverter.ToUInt32(b, num5);
				uint num9 = BitConverter.ToUInt32(b, num5 + 4);
				int num10 = (int)BitConverter.ToUInt32(b, num5 + 8);
				num5 += 12;
				// the element count and the stored length come from the file: neither may ask for more memory than the data can fill (a flipped bit in the count used to allocate gigabytes)
				long elementBytes = (c == 'd' || c == 'l') ? 8L : ((c == 'f' || c == 'i') ? 4L : 1L);
				long expected = (long)num8 * elementBytes;
				if (num8 < 0 || num10 < 0 || num5 + (long)num10 > b.Length || (num9 == 1 ? expected > 1032L * num10 + 1024L : expected > num10))
				{
					errors.Add($"array property of {(uint)num8} elements does not fit its {num10} stored bytes in node {fbxNode.Name}");
					num5 = num6;
					stopProps = true;
					break;
				}
				byte[] array = b.AsSpan(num5, num10).ToArray();
				num5 += num10;
				if (num9 == 1)
				{
					if (array.Length < 2)
					{
						errors.Add("compressed array property too short in node " + fbxNode.Name);
						stopProps = true;
						break;
					}
					using MemoryStream stream = new MemoryStream(array, 2, array.Length - 2);
					using DeflateStream deflateStream = new DeflateStream(stream, CompressionMode.Decompress);
					// the declared size is counted against the budget of the whole file BEFORE anything is allocated (QC10-05: 0.5 MB of zeros declared 536 MB), then read exactly
					try
					{
						array = (_budget ?? new InflateBudget(b.Length, "the FBX file")).Read(deflateStream, expected, "array property of " + num8.ToString(System.Globalization.CultureInfo.InvariantCulture) + " elements in node " + fbxNode.Name);
					}
					catch (InflateLimitException ex)
					{
						errors.Add(ex.Message);
						stopProps = true;
						break;
					}
					catch (InvalidDataException ex)
					{
						errors.Add(ex.Message);
						stopProps = true;
						break;
					}
				}
				switch (c)
				{
				case 'd':
				{
					double[] array5 = new double[num8];
					Buffer.BlockCopy(array, 0, array5, 0, num8 * 8);
					fbxNode.Props.Add(array5);
					break;
				}
				case 'f':
				{
					double[] array4 = new double[num8];
					for (int i = 0; i < num8; i++)
					{
						array4[i] = BitConverter.ToSingle(array, 4 * i);
					}
					fbxNode.Props.Add(array4);
					break;
				}
				case 'i':
				{
					int[] array3 = new int[num8];
					Buffer.BlockCopy(array, 0, array3, 0, num8 * 4);
					fbxNode.Props.Add(array3);
					break;
				}
				case 'l':
				{
					long[] array2 = new long[num8];
					Buffer.BlockCopy(array, 0, array2, 0, num8 * 8);
					fbxNode.Props.Add(array2);
					break;
				}
				default:
					fbxNode.Props.Add(array);
					break;
				}
				break;
			}
			default:
				errors.Add($"unknown property type '{c}' in node {fbxNode.Name}");
				num5 = num6;
				stopProps = true;   // the rest of the list cannot be read (an unknown type has no length): without this stop a node that claims four billion properties loops, and logs an error for each, until memory runs out
				break;
			}
		}
		if (num5 != num6)
		{
			errors.Add($"node {fbxNode.Name}: property list length {num3} does not match its content");
		}
		num5 = num6;
		if (num5 < (int)num)
		{
			while (true)
			{
				if (num5 + 13 > b.Length)
				{
					errors.Add("node " + fbxNode.Name + ": children run past the end");
					break;
				}
				int pos2 = num5;
				FbxNode fbxNode2 = ReadNode(b, ref pos2, errors);
				num5 = pos2;
				if (fbxNode2 == null)
				{
					break;
				}
				fbxNode.Add(fbxNode2);
			}
		}
		if (num5 != (int)num)
		{
			errors.Add($"node {fbxNode.Name} at {value}: end offset {num} does not match its content end {num5}");
		}
		pos = (int)num;
		return fbxNode;
	}

	private static FbxNode ParseAscii(string text, List<string> errors)
	{
		FbxNode fbxNode = new FbxNode("(root)");
		Stack<FbxNode> stack = new Stack<FbxNode>();
		stack.Push(fbxNode);
		using StringReader stringReader = new StringReader(text);
		FbxNode fbxNode2 = null;
		StringBuilder stringBuilder = new StringBuilder();
		string text2;
		while ((text2 = stringReader.ReadLine()) != null)
		{
			string text3 = text2.Trim();
			if (text3.Length == 0 || text3.StartsWith(';'))
			{
				continue;
			}
			string text4;
			if (fbxNode2 != null)
			{
				if (text3 == "}")
				{
					string[] source = (from x in stringBuilder.ToString().Split(',', StringSplitOptions.RemoveEmptyEntries)
						select x.Trim()).ToArray();
					stringBuilder.Clear();
					int result3;
					bool flag = source.All((string v) => int.TryParse(v, NumberStyles.Integer, Inv, out result3));
					if (flag)
					{
						bool flag2;
						switch (fbxNode2.Name)
						{
						case "PolygonVertexIndex":
						case "ColorIndex":
						case "Materials":
							flag2 = true;
							break;
						default:
							flag2 = false;
							break;
						}
						flag = flag2;
					}
					if (flag)
					{
						fbxNode2.Props.Add(source.Select((string v) => int.Parse(v, Inv)).ToArray());
					}
					else
					{
						fbxNode2.Props.Add(source.Select((string v) => double.Parse(v, NumberStyles.Float, Inv)).ToArray());
					}
					fbxNode2 = null;
				}
				else
				{
					string value;
					if (!text3.StartsWith("a:"))
					{
						value = text3;
					}
					else
					{
						text4 = text3;
						value = text4.Substring(2, text4.Length - 2);
					}
					stringBuilder.Append(value);
				}
				continue;
			}
			if (text3 == "}")
			{
				if (stack.Count > 1)
				{
					stack.Pop();
				}
				else
				{
					errors.Add("unbalanced '}'");
				}
				continue;
			}
			int num = text3.IndexOf(':');
			if (num < 0)
			{
				errors.Add("cannot parse line '" + text3 + "'");
				continue;
			}
			string text5 = text3.Substring(0, num);
			text4 = text3;
			int num2 = num + 1;
			string text6 = text4.Substring(num2, text4.Length - num2).Trim();
			bool flag3 = text6.EndsWith('{');
			if (flag3)
			{
				text4 = text6;
				text6 = text4.Substring(0, text4.Length - 1).Trim();
			}
			FbxNode fbxNode3 = new FbxNode(text5);
			if (text6.StartsWith('*'))
			{
				fbxNode2 = fbxNode3;
				stack.Peek().Add(fbxNode3);
				continue;
			}
			foreach (string item in SplitProps(text6))
			{
				long result;
				double result2;
				if (item.StartsWith('"'))
				{
					fbxNode3.Props.Add(item.Trim('"').Replace("::", "\0\u0001").Replace("&quot;", "\""));
				}
				else if (long.TryParse(item, NumberStyles.Integer, Inv, out result))
				{
					fbxNode3.Props.Add((result >= int.MinValue && result <= int.MaxValue && text5 != "C" && text5 != "Model" && text5 != "Geometry" && text5 != "Material" && text5 != "Document" && text5 != "RootNode") ? ((object)(int)result) : ((object)result));
				}
				else if (double.TryParse(item, NumberStyles.Float, Inv, out result2))
				{
					fbxNode3.Props.Add(result2);
				}
				else
				{
					fbxNode3.Props.Add(item);
				}
			}
			stack.Peek().Add(fbxNode3);
			if (flag3)
			{
				stack.Push(fbxNode3);
			}
		}
		if (stack.Count != 1)
		{
			errors.Add("unbalanced braces in ASCII FBX");
		}
		return fbxNode;
	}

	private static IEnumerable<string> SplitProps(string s)
	{
		StringBuilder cur = new StringBuilder();
		bool q = false;
		foreach (char c in s)
		{
			if (c == '"')
			{
				q = !q;
			}
			if (c == ',' && !q)
			{
				if (cur.ToString().Trim().Length > 0)
				{
					yield return cur.ToString().Trim();
				}
				cur.Clear();
			}
			else
			{
				cur.Append(c);
			}
		}
		if (cur.ToString().Trim().Length > 0)
		{
			yield return cur.ToString().Trim();
		}
	}
}
