using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;

namespace Terra.Render;

/// <summary>
/// An independent reader of the glTF files this module writes: parses the json and checks what a strict viewer would check (references in range, accessors inside their views,
/// positions inside their min and max, indices inside the vertex count, acyclic node tree, binary container sizes). Returns null when the file is sound, else the first problem.
/// </summary>
public static class GltfCheck
{
	private static readonly Dictionary<string, int> ComponentSize = new Dictionary<string, int> { { "5120", 1 }, { "5121", 1 }, { "5122", 2 }, { "5123", 2 }, { "5125", 4 }, { "5126", 4 } };

	private static int Components(string type)
	{
		switch (type)
		{
			case "SCALAR": return 1;
			case "VEC2": return 2;
			case "VEC3": return 3;
			case "VEC4": return 4;
			case "MAT4": return 16;
			default: return 0;
		}
	}

	public static string Check(GltfResult r, bool binary)
	{
		if (binary)
		{
			string p = CheckGlb(r.Glb, out string json, out byte[] bin);
			if (p != null)
			{
				return p;
			}
			return Check(json, bin, null, true);
		}
		return Check(r.Json, r.Buffer, r.Images, false);
	}

	public static string CheckGlb(byte[] glb, out string json, out byte[] bin)
	{
		json = null;
		bin = null;
		if (glb == null || glb.Length < 28)
		{
			return "the binary file is too short";
		}
		if (BitConverter.ToUInt32(glb, 0) != 0x46546C67u || BitConverter.ToUInt32(glb, 4) != 2u)
		{
			return "the binary header is not glTF version 2";
		}
		if (BitConverter.ToUInt32(glb, 8) != (uint)glb.Length)
		{
			return "the length in the binary header is wrong";
		}
		int jl = (int)BitConverter.ToUInt32(glb, 12);
		if (BitConverter.ToUInt32(glb, 16) != 0x4E4F534Au || jl % 4 != 0 || 20 + jl + 8 > glb.Length)
		{
			return "the json chunk is damaged";
		}
		json = Encoding.UTF8.GetString(glb, 20, jl).TrimEnd(' ');
		int bo = 20 + jl;
		int bl = (int)BitConverter.ToUInt32(glb, bo);
		if (BitConverter.ToUInt32(glb, bo + 4) != 0x004E4942u || bl % 4 != 0 || bo + 8 + bl != glb.Length)
		{
			return "the binary chunk is damaged";
		}
		bin = new byte[bl];
		Buffer.BlockCopy(glb, bo + 8, bin, 0, bl);
		return null;
	}

	private static string Need(JsonElement e, string name, JsonValueKind kind, string where)
	{
		if (e.ValueKind != JsonValueKind.Object || !e.TryGetProperty(name, out JsonElement v) || v.ValueKind != kind)
		{
			return where + " lacks \"" + name + "\"";
		}
		return null;
	}

	public static string Check(string json, byte[] bin, IDictionary<string, byte[]> images, bool binary)
	{
		try
		{
			return CheckCore(json, bin, images, binary);
		}
		catch (Exception ex) when (ex is IndexOutOfRangeException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException || ex is ArgumentException || ex is OverflowException)
		{
			return "the file structure is damaged (" + ex.GetType().Name + ")";
		}
	}

	private static string CheckCore(string json, byte[] bin, IDictionary<string, byte[]> images, bool binary)
	{
		JsonDocument doc;
		try
		{
			doc = JsonDocument.Parse(json);
		}
		catch (JsonException ex)
		{
			return "the json cannot be read (" + ex.Message + ")";
		}
		using (doc)
		{
			JsonElement root = doc.RootElement;
			if (!root.TryGetProperty("asset", out JsonElement asset) || !asset.TryGetProperty("version", out JsonElement ver) || ver.GetString() != "2.0")
			{
				return "the asset version is not 2.0";
			}
			JsonElement Arr(string name)
			{
				return root.TryGetProperty(name, out JsonElement a) && a.ValueKind == JsonValueKind.Array ? a : default(JsonElement);
			}
			int Len(JsonElement a) => a.ValueKind == JsonValueKind.Array ? a.GetArrayLength() : 0;
			JsonElement buffers = Arr("buffers"), views = Arr("bufferViews"), accessors = Arr("accessors"), meshes = Arr("meshes"), materials = Arr("materials"), nodes = Arr("nodes"), textures = Arr("textures"), imgs = Arr("images"), scenes = Arr("scenes"), cameras = Arr("cameras"), anims = Arr("animations");
			if (Len(buffers) != 1)
			{
				return "exactly one buffer is expected";
			}
			long bufLen = buffers[0].GetProperty("byteLength").GetInt64();
			if (bufLen != bin.Length)
			{
				return "the buffer length " + bufLen.ToString(CultureInfo.InvariantCulture) + " differs from the data " + bin.Length.ToString(CultureInfo.InvariantCulture);
			}
			bool hasUri = buffers[0].TryGetProperty("uri", out _);
			if (binary == hasUri)
			{
				return binary ? "a binary file must not name an external buffer" : "a .gltf file must name its buffer";
			}
			for (int i = 0; i < Len(views); i++)
			{
				JsonElement v = views[i];
				long off = v.TryGetProperty("byteOffset", out JsonElement o) ? o.GetInt64() : 0;
				long len = v.GetProperty("byteLength").GetInt64();
				if (v.GetProperty("buffer").GetInt32() != 0 || off < 0 || len < 0 || off + len > bufLen)
				{
					return "buffer view " + i.ToString(CultureInfo.InvariantCulture) + " lies outside the buffer";
				}
				if (off % 4 != 0)
				{
					return "buffer view " + i.ToString(CultureInfo.InvariantCulture) + " is not aligned to 4 bytes";
				}
			}
			for (int i = 0; i < Len(accessors); i++)
			{
				JsonElement a = accessors[i];
				int vi = a.GetProperty("bufferView").GetInt32();
				if (vi < 0 || vi >= Len(views))
				{
					return "accessor " + i.ToString(CultureInfo.InvariantCulture) + " names a missing buffer view";
				}
				string ct = a.GetProperty("componentType").GetInt32().ToString(CultureInfo.InvariantCulture);
				if (!ComponentSize.TryGetValue(ct, out int cs))
				{
					return "accessor " + i.ToString(CultureInfo.InvariantCulture) + " has an unknown component type";
				}
				int comps = Components(a.GetProperty("type").GetString());
				if (comps == 0)
				{
					return "accessor " + i.ToString(CultureInfo.InvariantCulture) + " has an unknown type";
				}
				long count = a.GetProperty("count").GetInt64();
				long need = count * cs * comps + (a.TryGetProperty("byteOffset", out JsonElement ao) ? ao.GetInt64() : 0);
				if (need > views[vi].GetProperty("byteLength").GetInt64())
				{
					return "accessor " + i.ToString(CultureInfo.InvariantCulture) + " is longer than its buffer view";
				}
			}
			int AccessorCount(int ai) => (int)accessors[ai].GetProperty("count").GetInt64();
			float ReadFloat(int ai, int element, int comp)
			{
				JsonElement a = accessors[ai];
				JsonElement v = views[a.GetProperty("bufferView").GetInt32()];
				long off = (v.TryGetProperty("byteOffset", out JsonElement o) ? o.GetInt64() : 0) + (a.TryGetProperty("byteOffset", out JsonElement ao) ? ao.GetInt64() : 0);
				int comps = Components(a.GetProperty("type").GetString());
				return BitConverter.ToSingle(bin, (int)(off + (element * comps + comp) * 4));
			}
			long ReadIndex(int ai, int element)
			{
				JsonElement a = accessors[ai];
				JsonElement v = views[a.GetProperty("bufferView").GetInt32()];
				long off = (v.TryGetProperty("byteOffset", out JsonElement o) ? o.GetInt64() : 0) + (a.TryGetProperty("byteOffset", out JsonElement ao) ? ao.GetInt64() : 0);
				return a.GetProperty("componentType").GetInt32() == 5125 ? BitConverter.ToUInt32(bin, (int)(off + element * 4)) : BitConverter.ToUInt16(bin, (int)(off + element * 2));
			}
			for (int mi = 0; mi < Len(meshes); mi++)
			{
				JsonElement prims = meshes[mi].GetProperty("primitives");
				if (prims.GetArrayLength() == 0)
				{
					return "mesh " + mi.ToString(CultureInfo.InvariantCulture) + " has no primitives";
				}
				foreach (JsonElement p in prims.EnumerateArray())
				{
					JsonElement at = p.GetProperty("attributes");
					int pos = at.GetProperty("POSITION").GetInt32();
					int nv = AccessorCount(pos);
					JsonElement pa = accessors[pos];
					if (pa.GetProperty("type").GetString() != "VEC3" || pa.GetProperty("componentType").GetInt32() != 5126)
					{
						return "POSITION of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " must be float VEC3";
					}
					double[] mn = new double[3], mx = new double[3];
					JsonElement amin = pa.GetProperty("min"), amax = pa.GetProperty("max");
					for (int k = 0; k < 3; k++)
					{
						mn[k] = double.MaxValue;
						mx[k] = double.MinValue;
					}
					for (int e = 0; e < nv; e++)
					{
						for (int k = 0; k < 3; k++)
						{
							float f = ReadFloat(pos, e, k);
							if (float.IsNaN(f) || float.IsInfinity(f))
							{
								return "a position of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " is not a number";
							}
							mn[k] = Math.Min(mn[k], f);
							mx[k] = Math.Max(mx[k], f);
						}
					}
					for (int k = 0; k < 3; k++)
					{
						if (Math.Abs(amin[k].GetDouble() - mn[k]) > 1e-4 * (1 + Math.Abs(mn[k])) || Math.Abs(amax[k].GetDouble() - mx[k]) > 1e-4 * (1 + Math.Abs(mx[k])))
						{
							return "the min and max of the positions of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " do not match the data";
						}
					}
					foreach (JsonProperty ap in at.EnumerateObject())
					{
						if (AccessorCount(ap.Value.GetInt32()) != nv)
						{
							return "attribute " + ap.Name + " of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " has another count than the positions";
						}
					}
					if (p.TryGetProperty("indices", out JsonElement ix))
					{
						int ia = ix.GetInt32();
						int ic = AccessorCount(ia);
						if (ic % 3 != 0)
						{
							return "the index count of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " is not a multiple of 3";
						}
						for (int e = 0; e < ic; e++)
						{
							if (ReadIndex(ia, e) >= nv)
							{
								return "an index of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " is outside the vertices";
							}
						}
					}
					if (p.TryGetProperty("material", out JsonElement mat) && (mat.GetInt32() < 0 || mat.GetInt32() >= Len(materials)))
					{
						return "a primitive of mesh " + mi.ToString(CultureInfo.InvariantCulture) + " names a missing material";
					}
				}
			}
			for (int i = 0; i < Len(textures); i++)
			{
				int src = textures[i].GetProperty("source").GetInt32();
				if (src < 0 || src >= Len(imgs))
				{
					return "texture " + i.ToString(CultureInfo.InvariantCulture) + " names a missing image";
				}
			}
			for (int i = 0; i < Len(imgs); i++)
			{
				JsonElement im = imgs[i];
				if (im.TryGetProperty("uri", out JsonElement uri))
				{
					// the uri is percent-encoded ("site%201_textures/x.png"); the files are listed by their real names
					string imageKey = Uri.UnescapeDataString(uri.GetString());
					if (images == null || !images.ContainsKey(imageKey))
					{
						return "image " + i.ToString(CultureInfo.InvariantCulture) + " names a file that is not written";
					}
					if (!IsPng(images[imageKey]))
					{
						return "image " + imageKey + " is not a PNG";
					}
				}
				else
				{
					int bv = im.GetProperty("bufferView").GetInt32();
					if (bv < 0 || bv >= Len(views))
					{
						return "image " + i.ToString(CultureInfo.InvariantCulture) + " names a missing buffer view";
					}
					JsonElement v = views[bv];
					long off = v.TryGetProperty("byteOffset", out JsonElement o) ? o.GetInt64() : 0;
					if (bin[off] != 0x89 || bin[off + 1] != 0x50 || bin[off + 2] != 0x4E || bin[off + 3] != 0x47)
					{
						return "embedded image " + i.ToString(CultureInfo.InvariantCulture) + " is not a PNG";
					}
				}
			}
			for (int i = 0; i < Len(materials); i++)
			{
				JsonElement m = materials[i];
				foreach (string slot in new[] { "baseColorTexture", "metallicRoughnessTexture" })
				{
					if (m.TryGetProperty("pbrMetallicRoughness", out JsonElement pbr) && pbr.TryGetProperty(slot, out JsonElement ti) && ti.GetProperty("index").GetInt32() >= Len(textures))
					{
						return "material " + i.ToString(CultureInfo.InvariantCulture) + " names a missing texture";
					}
				}
				if (m.TryGetProperty("normalTexture", out JsonElement nt) && nt.GetProperty("index").GetInt32() >= Len(textures))
				{
					return "material " + i.ToString(CultureInfo.InvariantCulture) + " names a missing normal texture";
				}
			}
			int nn = Len(nodes);
			int[] parent = new int[nn];
			for (int i = 0; i < nn; i++)
			{
				parent[i] = -1;
			}
			for (int i = 0; i < nn; i++)
			{
				JsonElement n = nodes[i];
				if (n.TryGetProperty("mesh", out JsonElement m) && (m.GetInt32() < 0 || m.GetInt32() >= Len(meshes)))
				{
					return "node " + i.ToString(CultureInfo.InvariantCulture) + " names a missing mesh";
				}
				if (n.TryGetProperty("camera", out JsonElement c) && (c.GetInt32() < 0 || c.GetInt32() >= Len(cameras)))
				{
					return "node " + i.ToString(CultureInfo.InvariantCulture) + " names a missing camera";
				}
				if (n.TryGetProperty("children", out JsonElement ch))
				{
					foreach (JsonElement c2 in ch.EnumerateArray())
					{
						int ci = c2.GetInt32();
						if (ci < 0 || ci >= nn || parent[ci] >= 0 || ci == i)
						{
							return "node " + i.ToString(CultureInfo.InvariantCulture) + " has an invalid or shared child";
						}
						parent[ci] = i;
					}
				}
				if (n.TryGetProperty("matrix", out JsonElement mt))
				{
					if (mt.GetArrayLength() != 16)
					{
						return "a node matrix does not have 16 numbers";
					}
					foreach (JsonElement x in mt.EnumerateArray())
					{
						if (Math.Abs(x.GetDouble()) > 1e12)
						{
							return "a node matrix holds an unreasonable number";
						}
					}
				}
			}
			for (int i = 0; i < nn; i++)
			{
				int k = i, guard = 0;
				while (parent[k] >= 0)
				{
					k = parent[k];
					if (++guard > nn)
					{
						return "the node tree has a cycle";
					}
				}
			}
			if (Len(scenes) == 0 || !root.TryGetProperty("scene", out _))
			{
				return "the file has no default scene";
			}
			foreach (JsonElement sc in scenes.EnumerateArray())
			{
				foreach (JsonElement n in sc.GetProperty("nodes").EnumerateArray())
				{
					if (n.GetInt32() < 0 || n.GetInt32() >= nn)
					{
						return "a scene names a missing node";
					}
				}
			}
			for (int i = 0; i < Len(anims); i++)
			{
				JsonElement an = anims[i];
				JsonElement sm = an.GetProperty("samplers");
				foreach (JsonElement ch in an.GetProperty("channels").EnumerateArray())
				{
					int si = ch.GetProperty("sampler").GetInt32();
					if (si < 0 || si >= sm.GetArrayLength() || ch.GetProperty("target").GetProperty("node").GetInt32() >= nn)
					{
						return "an animation channel names something missing";
					}
				}
				foreach (JsonElement s in sm.EnumerateArray())
				{
					int inA = s.GetProperty("input").GetInt32(), outA = s.GetProperty("output").GetInt32();
					if (AccessorCount(inA) != AccessorCount(outA))
					{
						return "an animation sampler has different input and output counts";
					}
					float last = float.MinValue;
					for (int e = 0; e < AccessorCount(inA); e++)
					{
						float t = ReadFloat(inA, e, 0);
						if (t <= last && e > 0)
						{
							return "animation times do not increase";
						}
						last = t;
					}
				}
			}
		}
		return null;
	}

	private static bool IsPng(byte[] b)
	{
		return b != null && b.Length > 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47;
	}
}
