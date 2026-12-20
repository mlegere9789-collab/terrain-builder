using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Terra.Core;

namespace Terra.City;

/// <summary>M1.5 export: OBJ (with MTL), glTF 2.0 (.gltf and .glb), DXF (3DFACE), IFC4 and CityJSON 1.1. Every file is checked before it is kept.</summary>
public static class CityExporter
{
	public static readonly string[] Formats = new string[6] { "obj", "gltf", "glb", "ifc", "dxf", "cityjson" };

	/// <summary>The file extension of a format.</summary>
	public static string Extension(string format)
	{
		switch (format.ToLowerInvariant())
		{
		case "obj":
			return ".obj";
		case "gltf":
			return ".gltf";
		case "glb":
			return ".glb";
		case "ifc":
			return ".ifc";
		case "dxf":
			return ".dxf";
		case "cityjson":
			return ".city.json";
		default:
			throw new TerraException(CityMessages.UnsupportedFormat(format));
		}
	}

	/// <summary>Writes the model in a format and returns the files written. The content is checked first; a failing check writes nothing.</summary>
	public static List<string> Write(CityModel m, string format, string path)
	{
		string f = format.ToLowerInvariant();
		if (!Formats.Contains(f))
		{
			throw new TerraException(CityMessages.UnsupportedFormat(format));
		}
		List<string> files = new List<string>();
		string dir = Path.GetDirectoryName(Path.GetFullPath(path));
		if (!string.IsNullOrEmpty(dir))
		{
			Directory.CreateDirectory(dir);
		}
		switch (f)
		{
		case "obj":
		{
			string mtlName = Path.GetFileNameWithoutExtension(path) + ".mtl";
			string obj = ToObj(m, mtlName, out string mtl);
			string why = ExportChecks.Obj(obj);
			Require(why);
			File.WriteAllText(path, obj, new UTF8Encoding(false));
			File.WriteAllText(Path.Combine(dir ?? "", mtlName), mtl, new UTF8Encoding(false));
			files.Add(path);
			files.Add(Path.Combine(dir ?? "", mtlName));
			break;
		}
		case "gltf":
		{
			string json = ToGltf(m);
			Require(ExportChecks.Gltf(json, null));
			File.WriteAllText(path, json, new UTF8Encoding(false));
			files.Add(path);
			break;
		}
		case "glb":
		{
			byte[] glb = ToGlb(m);
			Require(ExportChecks.Glb(glb));
			File.WriteAllBytes(path, glb);
			files.Add(path);
			break;
		}
		case "ifc":
		{
			string ifc = IfcWriter.ToIfc(m);
			Require(ExportChecks.Ifc(ifc));
			File.WriteAllText(path, ifc, new UTF8Encoding(false));
			files.Add(path);
			break;
		}
		case "dxf":
		{
			string dxf = ToDxf(m);
			Require(ExportChecks.Dxf(dxf));
			File.WriteAllText(path, dxf, new UTF8Encoding(false));
			files.Add(path);
			break;
		}
		default:
		{
			string cj = CityJsonWriter.ToCityJson(m);
			Require(ExportChecks.CityJson(cj));
			File.WriteAllText(path, cj, new UTF8Encoding(false));
			files.Add(path);
			break;
		}
		}
		return files;
	}

	private static void Require(string why)
	{
		if (why.Length > 0)
		{
			throw new TerraException(CityMessages.ExportInvalid(why));
		}
	}

	// ------------------------------------------------------------------ OBJ

	public static string ToObj(CityModel m, string mtlName, out string mtl)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("# Terrain Builder city export\n");
		sb.Append("# ").Append(ExportCommon.Header(m)).Append('\n');
		if (!string.IsNullOrEmpty(m.Credit))
		{
			sb.Append("# credit: ").Append(m.Credit.Replace('\n', ' ')).Append('\n');
		}
		sb.Append("# z is up; coordinates in metres relative to the origin above\n");
		sb.Append("mtllib ").Append(mtlName).Append('\n');
		int baseIndex = 1;
		HashSet<string> mats = new HashSet<string>();
		foreach (ExportItem it in ExportCommon.Items(m))
		{
			CityMesh mesh = it.Mesh;
			sb.Append("o ").Append(it.Object.Id).Append('\n');
			for (int i = 0; i < mesh.VertexCount; i++)
			{
				sb.Append("v ").Append(ExportCommon.N(mesh.Pos[i * 3])).Append(' ').Append(ExportCommon.N(mesh.Pos[i * 3 + 1])).Append(' ').Append(ExportCommon.N(mesh.Pos[i * 3 + 2])).Append('\n');
			}
			for (byte s = 0; s <= 2; s++)
			{
				List<int> tris = new List<int>();
				for (int t = 0; t < mesh.TriangleCount; t++)
				{
					if (mesh.Surface[t] == s)
					{
						tris.Add(t);
					}
				}
				if (tris.Count == 0)
				{
					continue;
				}
				string mat = it.Object.Kind.ToString().ToLowerInvariant() + "_" + ExportCommon.SurfaceName(s);
				mats.Add(mat);
				sb.Append("usemtl ").Append(mat).Append('\n');
				foreach (int t in tris)
				{
					sb.Append("f ").Append(mesh.Tri[t * 3] + baseIndex).Append(' ').Append(mesh.Tri[t * 3 + 1] + baseIndex).Append(' ').Append(mesh.Tri[t * 3 + 2] + baseIndex).Append('\n');
				}
			}
			baseIndex += mesh.VertexCount;
		}
		StringBuilder mt = new StringBuilder();
		mt.Append("# Terrain Builder city materials\n");
		foreach (string name in mats.OrderBy((string q) => q, StringComparer.Ordinal))
		{
			string[] parts = name.Split('_');
			CityKind kind = (CityKind)Enum.Parse(typeof(CityKind), parts[0], true);
			byte surf = parts[1] == "roof" ? Sem.Roof : (parts[1] == "wall" ? Sem.Wall : Sem.Floor);
			int[] c = ExportCommon.Colour(kind, surf);
			mt.Append("newmtl ").Append(name).Append('\n');
			mt.Append("Kd ").Append(ExportCommon.N(c[0] / 255.0)).Append(' ').Append(ExportCommon.N(c[1] / 255.0)).Append(' ').Append(ExportCommon.N(c[2] / 255.0)).Append('\n');
			mt.Append("Ka 0 0 0\nKs 0 0 0\nd 1\nillum 1\n");
		}
		mtl = mt.ToString();
		return sb.ToString();
	}

	// ------------------------------------------------------------------ glTF

	private sealed class GltfBuild
	{
		public List<byte> Bin = new List<byte>();

		public List<string> BufferViews = new List<string>();

		public List<string> Accessors = new List<string>();

		public List<string> Meshes = new List<string>();

		public List<string> Nodes = new List<string>();

		public List<string> Materials = new List<string>();

		public Dictionary<string, int> MaterialIndex = new Dictionary<string, int>();
	}

	private static void Pad4(List<byte> bin)
	{
		while (bin.Count % 4 != 0)
		{
			bin.Add(0);
		}
	}

	private static string F(double v)
	{
		return ((float)v).ToString("R", CultureInfo.InvariantCulture);
	}

	private static GltfBuild BuildGltf(CityModel m)
	{
		GltfBuild g = new GltfBuild();
		List<ExportItem> items = ExportCommon.Items(m);
		foreach (ExportItem it in items)
		{
			CityMesh mesh = it.Mesh;
			List<string> prims = new List<string>();
			for (byte s = 0; s <= 2; s++)
			{
				List<int> tris = new List<int>();
				for (int t = 0; t < mesh.TriangleCount; t++)
				{
					if (mesh.Surface[t] == s)
					{
						tris.Add(t);
					}
				}
				if (tris.Count == 0)
				{
					continue;
				}
				// per primitive vertex list: glTF is y-up, so (x, y, z) -> (x, z, -y), a proper rotation (the winding stays)
				Dictionary<int, int> remap = new Dictionary<int, int>();
				List<int> used = new List<int>();
				foreach (int t in tris)
				{
					for (int k = 0; k < 3; k++)
					{
						int v = mesh.Tri[t * 3 + k];
						if (!remap.ContainsKey(v))
						{
							remap[v] = used.Count;
							used.Add(v);
						}
					}
				}
				double minX = double.MaxValue;
				double minY = double.MaxValue;
				double minZ = double.MaxValue;
				double maxX = double.MinValue;
				double maxY = double.MinValue;
				double maxZ = double.MinValue;
				Pad4(g.Bin);
				int posOffset = g.Bin.Count;
				foreach (int v in used)
				{
					float x = (float)mesh.Pos[v * 3];
					float y = (float)mesh.Pos[v * 3 + 2];
					float z = (float)(-mesh.Pos[v * 3 + 1]);
					g.Bin.AddRange(BitConverter.GetBytes(x));
					g.Bin.AddRange(BitConverter.GetBytes(y));
					g.Bin.AddRange(BitConverter.GetBytes(z));
					minX = Math.Min(minX, x);
					minY = Math.Min(minY, y);
					minZ = Math.Min(minZ, z);
					maxX = Math.Max(maxX, x);
					maxY = Math.Max(maxY, y);
					maxZ = Math.Max(maxZ, z);
				}
				int posLen = g.Bin.Count - posOffset;
				Pad4(g.Bin);
				int idxOffset = g.Bin.Count;
				foreach (int t in tris)
				{
					for (int k = 0; k < 3; k++)
					{
						g.Bin.AddRange(BitConverter.GetBytes((uint)remap[mesh.Tri[t * 3 + k]]));
					}
				}
				int idxLen = g.Bin.Count - idxOffset;
				int bvPos = g.BufferViews.Count;
				g.BufferViews.Add("{\"buffer\":0,\"byteOffset\":" + posOffset.ToString(CultureInfo.InvariantCulture) + ",\"byteLength\":" + posLen.ToString(CultureInfo.InvariantCulture) + ",\"target\":34962}");
				int bvIdx = g.BufferViews.Count;
				g.BufferViews.Add("{\"buffer\":0,\"byteOffset\":" + idxOffset.ToString(CultureInfo.InvariantCulture) + ",\"byteLength\":" + idxLen.ToString(CultureInfo.InvariantCulture) + ",\"target\":34963}");
				int accPos = g.Accessors.Count;
				g.Accessors.Add("{\"bufferView\":" + bvPos.ToString(CultureInfo.InvariantCulture) + ",\"componentType\":5126,\"count\":" + used.Count.ToString(CultureInfo.InvariantCulture) + ",\"type\":\"VEC3\",\"min\":[" + F(minX) + "," + F(minY) + "," + F(minZ) + "],\"max\":[" + F(maxX) + "," + F(maxY) + "," + F(maxZ) + "]}");
				int accIdx = g.Accessors.Count;
				g.Accessors.Add("{\"bufferView\":" + bvIdx.ToString(CultureInfo.InvariantCulture) + ",\"componentType\":5125,\"count\":" + (tris.Count * 3).ToString(CultureInfo.InvariantCulture) + ",\"type\":\"SCALAR\"}");
				string matName = it.Object.Kind.ToString().ToLowerInvariant() + "." + ExportCommon.SurfaceName(s);
				if (!g.MaterialIndex.TryGetValue(matName, out int mi))
				{
					mi = g.Materials.Count;
					g.MaterialIndex[matName] = mi;
					int[] c = ExportCommon.Colour(it.Object.Kind, s);
					g.Materials.Add("{\"name\":\"" + matName + "\",\"pbrMetallicRoughness\":{\"baseColorFactor\":[" + ExportCommon.N(c[0] / 255.0) + "," + ExportCommon.N(c[1] / 255.0) + "," + ExportCommon.N(c[2] / 255.0) + ",1],\"metallicFactor\":0,\"roughnessFactor\":0.9},\"doubleSided\":false}");
				}
				prims.Add("{\"attributes\":{\"POSITION\":" + accPos.ToString(CultureInfo.InvariantCulture) + "},\"indices\":" + accIdx.ToString(CultureInfo.InvariantCulture) + ",\"material\":" + mi.ToString(CultureInfo.InvariantCulture) + ",\"mode\":4}");
			}
			int meshIdx = g.Meshes.Count;
			g.Meshes.Add("{\"name\":\"" + it.Object.Id + "\",\"primitives\":[" + string.Join(",", prims) + "]}");
			CityObject o = it.Object;
			g.Nodes.Add("{\"name\":\"" + o.Id + "\",\"mesh\":" + meshIdx.ToString(CultureInfo.InvariantCulture) + ",\"extras\":{\"id\":\"" + o.Id + "\",\"kind\":\"" + o.Kind.ToString() + "\",\"roof\":\"" + o.Roof.Type.ToString() + "\",\"height\":" + ExportCommon.N(o.Height) + ",\"lod\":" + o.Lod.ToString(CultureInfo.InvariantCulture) + "}}");
		}
		Pad4(g.Bin);
		return g;
	}

	private static string GltfJson(CityModel m, GltfBuild g, string bufferJson)
	{
		StringBuilder sb = new StringBuilder();
		string credit = (m.Credit ?? "").Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ");
		sb.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"Terrain Builder City\",\"copyright\":\"").Append(credit).Append("\",\"extras\":{\"crs\":\"").Append((m.Crs ?? "").Replace("\"", "'")).Append("\",\"originMetres\":[").Append(ExportCommon.N(m.OriginX)).Append(',').Append(ExportCommon.N(m.OriginY)).Append(',').Append(ExportCommon.N(m.OriginZ)).Append("],\"up\":\"y (the model's z axis is glTF y; the model's y axis is glTF -z)\"}}");
		sb.Append(",\"scene\":0,\"scenes\":[{\"nodes\":[").Append(string.Join(",", Enumerable.Range(0, g.Nodes.Count))).Append("]}]");
		sb.Append(",\"nodes\":[").Append(string.Join(",", g.Nodes)).Append(']');
		sb.Append(",\"meshes\":[").Append(string.Join(",", g.Meshes)).Append(']');
		sb.Append(",\"materials\":[").Append(string.Join(",", g.Materials)).Append(']');
		sb.Append(",\"accessors\":[").Append(string.Join(",", g.Accessors)).Append(']');
		sb.Append(",\"bufferViews\":[").Append(string.Join(",", g.BufferViews)).Append(']');
		sb.Append(",\"buffers\":[").Append(bufferJson).Append("]}");
		return sb.ToString();
	}

	public static string ToGltf(CityModel m)
	{
		GltfBuild g = BuildGltf(m);
		string uri = "data:application/octet-stream;base64," + Convert.ToBase64String(g.Bin.ToArray());
		return GltfJson(m, g, "{\"byteLength\":" + g.Bin.Count.ToString(CultureInfo.InvariantCulture) + ",\"uri\":\"" + uri + "\"}");
	}

	public static byte[] ToGlb(CityModel m)
	{
		GltfBuild g = BuildGltf(m);
		string json = GltfJson(m, g, "{\"byteLength\":" + g.Bin.Count.ToString(CultureInfo.InvariantCulture) + "}");
		List<byte> jb = new List<byte>(Encoding.UTF8.GetBytes(json));
		while (jb.Count % 4 != 0)
		{
			jb.Add(0x20);
		}
		int total = 12 + 8 + jb.Count + 8 + g.Bin.Count;
		List<byte> o = new List<byte>(total);
		o.AddRange(BitConverter.GetBytes(0x46546C67u));
		o.AddRange(BitConverter.GetBytes(2u));
		o.AddRange(BitConverter.GetBytes((uint)total));
		o.AddRange(BitConverter.GetBytes((uint)jb.Count));
		o.AddRange(BitConverter.GetBytes(0x4E4F534Au));
		o.AddRange(jb);
		o.AddRange(BitConverter.GetBytes((uint)g.Bin.Count));
		o.AddRange(BitConverter.GetBytes(0x004E4942u));
		o.AddRange(g.Bin);
		return o.ToArray();
	}

	// ------------------------------------------------------------------ DXF

	public static string DxfLayer(CityKind k, byte surface)
	{
		return "CITY_" + k.ToString().ToUpperInvariant() + "_" + ExportCommon.SurfaceName(surface).ToUpperInvariant();
	}

	private static int AciColour(CityKind k, byte s)
	{
		if (s == Sem.Roof)
		{
			return k == CityKind.Bridge || k == CityKind.Tower ? 8 : (k == CityKind.Wall || k == CityKind.Fence ? 9 : 1);
		}
		return s == Sem.Wall ? 2 : 8;
	}

	public static string ToDxf(CityModel m)
	{
		List<ExportItem> items = ExportCommon.Items(m);
		StringBuilder sb = new StringBuilder();
		Action<int, string> pair = delegate(int code, string val)
		{
			sb.Append(code.ToString(CultureInfo.InvariantCulture).PadLeft(3)).Append('\n').Append(val).Append('\n');
		};
		double minX = double.MaxValue;
		double minY = double.MaxValue;
		double minZ = double.MaxValue;
		double maxX = double.MinValue;
		double maxY = double.MinValue;
		double maxZ = double.MinValue;
		foreach (ExportItem it in items)
		{
			it.Mesh.Bounds(out P3 a, out P3 b);
			minX = Math.Min(minX, a.X);
			minY = Math.Min(minY, a.Y);
			minZ = Math.Min(minZ, a.Z);
			maxX = Math.Max(maxX, b.X);
			maxY = Math.Max(maxY, b.Y);
			maxZ = Math.Max(maxZ, b.Z);
		}
		if (items.Count == 0)
		{
			minX = minY = minZ = maxX = maxY = maxZ = 0.0;
		}
		pair(999, "Terrain Builder city export; " + ExportCommon.Header(m));
		pair(0, "SECTION");
		pair(2, "HEADER");
		pair(9, "$ACADVER");
		pair(1, "AC1015");
		// the coordinates of this file are metres from the local origin named in the first comment (6 = metres)
		pair(9, "$INSUNITS");
		pair(70, "6");
		pair(9, "$EXTMIN");
		pair(10, ExportCommon.N(minX));
		pair(20, ExportCommon.N(minY));
		pair(30, ExportCommon.N(minZ));
		pair(9, "$EXTMAX");
		pair(10, ExportCommon.N(maxX));
		pair(20, ExportCommon.N(maxY));
		pair(30, ExportCommon.N(maxZ));
		pair(0, "ENDSEC");
		pair(0, "SECTION");
		pair(2, "TABLES");
		pair(0, "TABLE");
		pair(2, "LAYER");
		List<(CityKind, byte)> layers = new List<(CityKind, byte)>();
		foreach (ExportItem it in items)
		{
			for (byte s = 0; s <= 2; s++)
			{
				if (!layers.Contains((it.Object.Kind, s)) && Enumerable.Range(0, it.Mesh.TriangleCount).Any((int t) => it.Mesh.Surface[t] == s))
				{
					layers.Add((it.Object.Kind, s));
				}
			}
		}
		layers = layers.OrderBy(((CityKind k, byte s) l) => DxfLayer(l.k, l.s), StringComparer.Ordinal).ToList();
		pair(70, (layers.Count + 1).ToString(CultureInfo.InvariantCulture));
		pair(0, "LAYER");
		pair(2, "0");
		pair(70, "0");
		pair(62, "7");
		pair(6, "CONTINUOUS");
		foreach ((CityKind k, byte s) l in layers)
		{
			pair(0, "LAYER");
			pair(2, DxfLayer(l.k, l.s));
			pair(70, "0");
			pair(62, AciColour(l.k, l.s).ToString(CultureInfo.InvariantCulture));
			pair(6, "CONTINUOUS");
		}
		pair(0, "ENDTAB");
		pair(0, "ENDSEC");
		pair(0, "SECTION");
		pair(2, "ENTITIES");
		foreach (ExportItem it in items)
		{
			CityMesh mesh = it.Mesh;
			for (int t = 0; t < mesh.TriangleCount; t++)
			{
				pair(0, "3DFACE");
				pair(8, DxfLayer(it.Object.Kind, mesh.Surface[t]));
				for (int k = 0; k < 4; k++)
				{
					P3 v = mesh.Vertex(mesh.Tri[t * 3 + Math.Min(k, 2)]);
					pair(10 + k, ExportCommon.N(v.X));
					pair(20 + k, ExportCommon.N(v.Y));
					pair(30 + k, ExportCommon.N(v.Z));
				}
			}
		}
		pair(0, "ENDSEC");
		pair(0, "EOF");
		return sb.ToString();
	}
}
