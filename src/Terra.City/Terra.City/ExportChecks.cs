using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Terra.City;

/// <summary>
/// Independent checks of the written files. Each returns "" when the file is sound or a sentence that says what is wrong.
/// They read the text back (they do not share code with the writers), so a writer defect cannot hide itself.
/// </summary>
public static class ExportChecks
{
	public static string Obj(string text)
	{
		int v = 0;
		int faces = 0;
		int objects = 0;
		int line = 0;
		foreach (string raw in text.Split('\n'))
		{
			line++;
			string l = raw.TrimEnd('\r');
			if (l.StartsWith("v ", StringComparison.Ordinal))
			{
				string[] p = l.Split(' ');
				if (p.Length != 4)
				{
					return "line " + line.ToString(CultureInfo.InvariantCulture) + ": a vertex needs three numbers";
				}
				for (int i = 1; i < 4; i++)
				{
					if (!double.TryParse(p[i], NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || double.IsNaN(d) || double.IsInfinity(d))
					{
						return "line " + line.ToString(CultureInfo.InvariantCulture) + ": '" + p[i] + "' is not a number";
					}
				}
				v++;
			}
			else if (l.StartsWith("f ", StringComparison.Ordinal))
			{
				string[] p = l.Split(' ');
				if (p.Length != 4)
				{
					return "line " + line.ToString(CultureInfo.InvariantCulture) + ": a face needs three vertices";
				}
				for (int i = 1; i < 4; i++)
				{
					if (!int.TryParse(p[i], NumberStyles.Integer, CultureInfo.InvariantCulture, out int ix) || ix < 1 || ix > v)
					{
						return "line " + line.ToString(CultureInfo.InvariantCulture) + ": face index '" + p[i] + "' is outside 1 to " + v.ToString(CultureInfo.InvariantCulture);
					}
				}
				faces++;
			}
			else if (l.StartsWith("o ", StringComparison.Ordinal))
			{
				objects++;
			}
		}
		if (objects > 0 && faces == 0)
		{
			return "the file has objects but no faces";
		}
		return "";
	}

	private static int ComponentSize(int componentType)
	{
		switch (componentType)
		{
		case 5120:
		case 5121:
			return 1;
		case 5122:
		case 5123:
			return 2;
		default:
			return 4;
		}
	}

	private static int TypeCount(string t)
	{
		switch (t)
		{
		case "SCALAR":
			return 1;
		case "VEC2":
			return 2;
		case "VEC3":
			return 3;
		case "VEC4":
			return 4;
		case "MAT4":
			return 16;
		default:
			return 1;
		}
	}

	public static string Gltf(string json, byte[] bin)
	{
		try
		{
			using (JsonDocument doc = JsonDocument.Parse(json))
			{
				JsonElement r = doc.RootElement;
				if (r.GetProperty("asset").GetProperty("version").GetString() != "2.0")
				{
					return "the glTF version is not 2.0";
				}
				JsonElement buffers = r.GetProperty("buffers");
				byte[] data = bin;
				if (data == null)
				{
					string uri = buffers[0].GetProperty("uri").GetString();
					const string prefix = "data:application/octet-stream;base64,";
					if (!uri.StartsWith(prefix, StringComparison.Ordinal))
					{
						return "the buffer is not an embedded base64 data uri";
					}
					data = Convert.FromBase64String(uri.Substring(prefix.Length));
				}
				if (buffers[0].GetProperty("byteLength").GetInt32() != data.Length)
				{
					return "the buffer length does not match its data";
				}
				JsonElement views = r.GetProperty("bufferViews");
				foreach (JsonElement bv in views.EnumerateArray())
				{
					long off = bv.TryGetProperty("byteOffset", out JsonElement o) ? o.GetInt64() : 0L;
					if (off + bv.GetProperty("byteLength").GetInt64() > data.Length)
					{
						return "a buffer view reaches past the end of the buffer";
					}
				}
				JsonElement accessors = r.GetProperty("accessors");
				foreach (JsonElement acc in accessors.EnumerateArray())
				{
					JsonElement bv = views[acc.GetProperty("bufferView").GetInt32()];
					int need = acc.GetProperty("count").GetInt32() * ComponentSize(acc.GetProperty("componentType").GetInt32()) * TypeCount(acc.GetProperty("type").GetString());
					if (need > bv.GetProperty("byteLength").GetInt32())
					{
						return "an accessor is larger than its buffer view";
					}
					if (acc.TryGetProperty("min", out JsonElement mn) && acc.TryGetProperty("max", out JsonElement mx) && acc.GetProperty("type").GetString() == "VEC3" && acc.GetProperty("componentType").GetInt32() == 5126)
					{
						long off = bv.TryGetProperty("byteOffset", out JsonElement o2) ? o2.GetInt64() : 0L;
						int n = acc.GetProperty("count").GetInt32();
						double[] lo = new double[3] { double.MaxValue, double.MaxValue, double.MaxValue };
						double[] hi = new double[3] { double.MinValue, double.MinValue, double.MinValue };
						for (int i = 0; i < n; i++)
						{
							for (int k = 0; k < 3; k++)
							{
								float f = BitConverter.ToSingle(data, (int)off + (i * 3 + k) * 4);
								lo[k] = Math.Min(lo[k], f);
								hi[k] = Math.Max(hi[k], f);
							}
						}
						for (int k = 0; k < 3; k++)
						{
							if (Math.Abs(lo[k] - mn[k].GetDouble()) > 1E-4 || Math.Abs(hi[k] - mx[k].GetDouble()) > 1E-4)
							{
								return "an accessor's min and max do not match its data";
							}
						}
					}
				}
				JsonElement meshes = r.GetProperty("meshes");
				int materials = r.GetProperty("materials").GetArrayLength();
				foreach (JsonElement mesh in meshes.EnumerateArray())
				{
					foreach (JsonElement prim in mesh.GetProperty("primitives").EnumerateArray())
					{
						JsonElement pa = accessors[prim.GetProperty("attributes").GetProperty("POSITION").GetInt32()];
						JsonElement ia = accessors[prim.GetProperty("indices").GetInt32()];
						int count = pa.GetProperty("count").GetInt32();
						int icount = ia.GetProperty("count").GetInt32();
						if (icount % 3 != 0)
						{
							return "an index list is not a multiple of three";
						}
						JsonElement ibv = views[ia.GetProperty("bufferView").GetInt32()];
						long ioff = ibv.TryGetProperty("byteOffset", out JsonElement o3) ? o3.GetInt64() : 0L;
						for (int i = 0; i < icount; i++)
						{
							uint ix = BitConverter.ToUInt32(data, (int)ioff + i * 4);
							if (ix >= count)
							{
								return "an index points past the vertices";
							}
						}
						if (prim.GetProperty("material").GetInt32() >= materials)
						{
							return "a primitive uses a missing material";
						}
					}
				}
				int nodes = r.GetProperty("nodes").GetArrayLength();
				foreach (JsonElement s in r.GetProperty("scenes").EnumerateArray())
				{
					foreach (JsonElement n in s.GetProperty("nodes").EnumerateArray())
					{
						if (n.GetInt32() >= nodes)
						{
							return "a scene lists a missing node";
						}
					}
				}
			}
			return "";
		}
		catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is FormatException || ex is ArgumentException)
		{
			return "the glTF could not be read back: " + ex.Message;
		}
	}

	public static string Glb(byte[] b)
	{
		if (b.Length < 28)
		{
			return "the file is too short for a glb";
		}
		if (BitConverter.ToUInt32(b, 0) != 0x46546C67u)
		{
			return "the glb magic is wrong";
		}
		if (BitConverter.ToUInt32(b, 4) != 2u)
		{
			return "the glb version is not 2";
		}
		if (BitConverter.ToUInt32(b, 8) != (uint)b.Length)
		{
			return "the glb length field does not match the file";
		}
		uint jl = BitConverter.ToUInt32(b, 12);
		if (BitConverter.ToUInt32(b, 16) != 0x4E4F534Au || jl % 4 != 0)
		{
			return "the first glb chunk is not aligned JSON";
		}
		int jo = 20;
		int bo = jo + (int)jl;
		if (bo + 8 > b.Length || BitConverter.ToUInt32(b, bo + 4) != 0x004E4942u)
		{
			return "the second glb chunk is not BIN";
		}
		uint bl = BitConverter.ToUInt32(b, bo);
		if (bo + 8 + bl != (uint)b.Length || bl % 4 != 0)
		{
			return "the BIN chunk length is wrong";
		}
		string json = Encoding.UTF8.GetString(b, jo, (int)jl).TrimEnd(' ');
		byte[] bin = new byte[bl];
		Array.Copy(b, bo + 8, bin, 0, (int)bl);
		return Gltf(json, bin);
	}

	// ------------------------------------------------------------------ IFC

	private static readonly Dictionary<string, int> IfcArity = new Dictionary<string, int>(StringComparer.Ordinal)
	{
		["IFCCARTESIANPOINT"] = 1,
		["IFCAXIS2PLACEMENT3D"] = 3,
		["IFCGEOMETRICREPRESENTATIONCONTEXT"] = 6,
		["IFCGEOMETRICREPRESENTATIONSUBCONTEXT"] = 10,
		["IFCSIUNIT"] = 4,
		["IFCUNITASSIGNMENT"] = 1,
		["IFCPROJECT"] = 9,
		["IFCLOCALPLACEMENT"] = 2,
		["IFCSITE"] = 14,
		["IFCBUILDING"] = 12,
		["IFCRELAGGREGATES"] = 6,
		["IFCRELCONTAINEDINSPATIALSTRUCTURE"] = 6,
		["IFCCARTESIANPOINTLIST3D"] = 1,
		["IFCTRIANGULATEDFACESET"] = 5,
		["IFCSHAPEREPRESENTATION"] = 4,
		["IFCPRODUCTDEFINITIONSHAPE"] = 3,
		["IFCROOF"] = 9,
		["IFCWALL"] = 9,
		["IFCSLAB"] = 9,
		["IFCBUILDINGELEMENTPROXY"] = 9,
		["IFCPROJECTEDCRS"] = 7,
		["IFCMAPCONVERSION"] = 8,
		["IFCCONVERSIONBASEDUNIT"] = 4,
		["IFCMEASUREWITHUNIT"] = 2,
		["IFCDIMENSIONALEXPONENTS"] = 7
	};

	/// <summary>Splits a STEP argument list at the top level.</summary>
	public static List<string> StepArgs(string body)
	{
		List<string> args = new List<string>();
		int depth = 0;
		bool str = false;
		StringBuilder cur = new StringBuilder();
		for (int i = 0; i < body.Length; i++)
		{
			char ch = body[i];
			if (str)
			{
				cur.Append(ch);
				if (ch == '\'')
				{
					if (i + 1 < body.Length && body[i + 1] == '\'')
					{
						cur.Append('\'');
						i++;
					}
					else
					{
						str = false;
					}
				}
				continue;
			}
			if (ch == '\'')
			{
				str = true;
				cur.Append(ch);
			}
			else if (ch == '(')
			{
				depth++;
				cur.Append(ch);
			}
			else if (ch == ')')
			{
				depth--;
				cur.Append(ch);
			}
			else if (ch == ',' && depth == 0)
			{
				args.Add(cur.ToString());
				cur.Clear();
			}
			else
			{
				cur.Append(ch);
			}
		}
		args.Add(cur.ToString());
		return args;
	}

	public static string Ifc(string text)
	{
		if (!text.StartsWith("ISO-10303-21;", StringComparison.Ordinal) || !text.TrimEnd().EndsWith("END-ISO-10303-21;", StringComparison.Ordinal))
		{
			return "the STEP envelope is missing";
		}
		int d0 = text.IndexOf("DATA;", StringComparison.Ordinal);
		int d1 = text.LastIndexOf("ENDSEC;", StringComparison.Ordinal);
		if (d0 < 0 || d1 < d0)
		{
			return "the DATA section is missing";
		}
		Dictionary<int, (string type, string body)> ents = new Dictionary<int, (string, string)>();
		Regex line = new Regex("^#(\\d+)=([A-Z0-9_]+)\\((.*)\\);$", RegexOptions.Singleline | RegexOptions.CultureInvariant);
		foreach (string raw in text.Substring(d0 + 5, d1 - d0 - 5).Split('\n'))
		{
			string l = raw.Trim();
			if (l.Length == 0)
			{
				continue;
			}
			Match mt = line.Match(l);
			if (!mt.Success)
			{
				return "an entity line is not valid STEP: " + (l.Length > 60 ? l.Substring(0, 60) : l);
			}
			int id = int.Parse(mt.Groups[1].Value, CultureInfo.InvariantCulture);
			if (ents.ContainsKey(id))
			{
				return "entity #" + id.ToString(CultureInfo.InvariantCulture) + " is defined twice";
			}
			ents[id] = (mt.Groups[2].Value, mt.Groups[3].Value);
		}
		Regex refs = new Regex("#(\\d+)", RegexOptions.CultureInvariant);
		foreach (KeyValuePair<int, (string type, string body)> kv in ents)
		{
			foreach (Match r in refs.Matches(StripStrings(kv.Value.body)))
			{
				if (!ents.ContainsKey(int.Parse(r.Groups[1].Value, CultureInfo.InvariantCulture)))
				{
					return "#" + kv.Key.ToString(CultureInfo.InvariantCulture) + " refers to the missing entity " + r.Value;
				}
			}
			if (IfcArity.TryGetValue(kv.Value.type, out int arity))
			{
				int n = StepArgs(kv.Value.body).Count;
				if (n != arity)
				{
					return kv.Value.type + " #" + kv.Key.ToString(CultureInfo.InvariantCulture) + " has " + n.ToString(CultureInfo.InvariantCulture) + " attributes instead of " + arity.ToString(CultureInfo.InvariantCulture);
				}
			}
			else
			{
				return "entity type " + kv.Value.type + " is not one the writer should produce";
			}
		}
		foreach (KeyValuePair<int, (string type, string body)> kv in ents)
		{
			if (kv.Value.type == "IFCTRIANGULATEDFACESET")
			{
				List<string> a = StepArgs(kv.Value.body);
				int pl = int.Parse(a[0].Trim().Substring(1), CultureInfo.InvariantCulture);
				string coords = ents[pl].body;
				int points = Regex.Matches(coords, "\\(-?[0-9.E+-]+,-?[0-9.E+-]+,-?[0-9.E+-]+\\)", RegexOptions.CultureInvariant).Count;
				foreach (Match ix in Regex.Matches(a[3], "\\((\\d+),(\\d+),(\\d+)\\)", RegexOptions.CultureInvariant))
				{
					for (int g = 1; g <= 3; g++)
					{
						int v = int.Parse(ix.Groups[g].Value, CultureInfo.InvariantCulture);
						if (v < 1 || v > points)
						{
							return "a face set index is outside its point list";
						}
					}
				}
			}
			if (kv.Value.type == "IFCCARTESIANPOINTLIST3D" || kv.Value.type == "IFCCARTESIANPOINT")
			{
				if (kv.Value.body.Contains("NaN") || kv.Value.body.Contains("Infinity"))
				{
					return "a coordinate is not a number";
				}
			}
		}
		Dictionary<string, int> guids = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (KeyValuePair<int, (string type, string body)> kv in ents)
		{
			Match gm = Regex.Match(kv.Value.body, "^'([0-9A-Za-z_$]{22})'", RegexOptions.CultureInvariant);
			if (gm.Success)
			{
				if (guids.ContainsKey(gm.Groups[1].Value))
				{
					return "the GlobalId " + gm.Groups[1].Value + " is used twice";
				}
				guids[gm.Groups[1].Value] = kv.Key;
			}
		}
		return "";
	}

	private static string StripStrings(string s)
	{
		return Regex.Replace(s, "'(?:[^']|'')*'", "''", RegexOptions.CultureInvariant);
	}

	// ------------------------------------------------------------------ DXF

	public static string Dxf(string text)
	{
		string[] lines = text.Split('\n');
		if (lines.Length > 0 && lines[lines.Length - 1].Length == 0)
		{
			lines = lines.Take(lines.Length - 1).ToArray();
		}
		if (lines.Length % 2 != 0)
		{
			return "the group code and value lines do not pair up";
		}
		List<(int code, string val)> g = new List<(int, string)>();
		for (int i = 0; i < lines.Length; i += 2)
		{
			if (!int.TryParse(lines[i].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int c))
			{
				return "line " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": '" + lines[i] + "' is not a group code";
			}
			g.Add((c, lines[i + 1].TrimEnd('\r')));
		}
		if (g.Count == 0 || g[g.Count - 1].code != 0 || g[g.Count - 1].val != "EOF")
		{
			return "the file does not end with EOF";
		}
		int depth = 0;
		string section = "";
		bool sawEntities = false;
		HashSet<string> layers = new HashSet<string>(StringComparer.Ordinal) { "0" };
		for (int i = 0; i < g.Count; i++)
		{
			if (g[i].code == 0 && g[i].val == "SECTION")
			{
				depth++;
				if (depth > 1)
				{
					return "a SECTION starts inside another";
				}
				section = i + 1 < g.Count && g[i + 1].code == 2 ? g[i + 1].val : "";
				if (section == "ENTITIES")
				{
					sawEntities = true;
				}
			}
			else if (g[i].code == 0 && g[i].val == "ENDSEC")
			{
				depth--;
				if (depth < 0)
				{
					return "an ENDSEC has no SECTION";
				}
			}
			else if (section == "TABLES" && g[i].code == 0 && g[i].val == "LAYER")
			{
				if (i + 1 < g.Count && g[i + 1].code == 2)
				{
					layers.Add(g[i + 1].val);
				}
			}
			else if (section == "ENTITIES" && g[i].code == 0 && g[i].val == "3DFACE")
			{
				string layer = null;
				HashSet<int> seen = new HashSet<int>();
				int j = i + 1;
				while (j < g.Count && g[j].code != 0)
				{
					if (g[j].code == 8)
					{
						layer = g[j].val;
					}
					if (g[j].code >= 10 && g[j].code <= 13 || g[j].code >= 20 && g[j].code <= 23 || g[j].code >= 30 && g[j].code <= 33)
					{
						if (!double.TryParse(g[j].val, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || double.IsNaN(d))
						{
							return "a 3DFACE coordinate is not a number";
						}
						seen.Add(g[j].code);
					}
					j++;
				}
				if (seen.Count != 12)
				{
					return "a 3DFACE does not have its twelve coordinates";
				}
				if (layer == null || !layers.Contains(layer))
				{
					return "a 3DFACE is on a layer that was not defined";
				}
			}
		}
		if (depth != 0)
		{
			return "a SECTION is not closed";
		}
		if (!sawEntities)
		{
			return "the ENTITIES section is missing";
		}
		return "";
	}

	// ------------------------------------------------------------------ CityJSON

	public static string CityJson(string json)
	{
		try
		{
			using (JsonDocument doc = JsonDocument.Parse(json))
			{
				JsonElement r = doc.RootElement;
				if (r.GetProperty("type").GetString() != "CityJSON" || r.GetProperty("version").GetString() != "1.1")
				{
					return "the file is not CityJSON 1.1";
				}
				JsonElement verts = r.GetProperty("vertices");
				int nv = verts.GetArrayLength();
				foreach (JsonElement v in verts.EnumerateArray())
				{
					if (v.GetArrayLength() != 3)
					{
						return "a vertex does not have three integers";
					}
					foreach (JsonElement c in v.EnumerateArray())
					{
						if (c.ValueKind != JsonValueKind.Number || !c.TryGetInt64(out long _))
						{
							return "a vertex coordinate is not an integer";
						}
					}
				}
				JsonElement tr = r.GetProperty("transform");
				if (tr.GetProperty("scale").GetArrayLength() != 3 || tr.GetProperty("translate").GetArrayLength() != 3)
				{
					return "the transform needs scale and translate";
				}
				string[] allowed = new string[3] { "Building", "Bridge", "CityFurniture" };
				foreach (JsonProperty co in r.GetProperty("CityObjects").EnumerateObject())
				{
					string type = co.Value.GetProperty("type").GetString();
					if (!allowed.Contains(type))
					{
						return co.Name + " has the unsupported type " + type;
					}
					foreach (JsonElement geom in co.Value.GetProperty("geometry").EnumerateArray())
					{
						if (geom.GetProperty("type").GetString() != "Solid")
						{
							return co.Name + " has a geometry that is not a Solid";
						}
						if (geom.GetProperty("lod").ValueKind != JsonValueKind.String)
						{
							return co.Name + ": the lod must be a string in CityJSON 1.1";
						}
						JsonElement shell = geom.GetProperty("boundaries")[0];
						HashSet<(int, int)> edges = new HashSet<(int, int)>();
						foreach (JsonElement surface in shell.EnumerateArray())
						{
							foreach (JsonElement ring in surface.EnumerateArray())
							{
								int n = ring.GetArrayLength();
								if (n < 3)
								{
									return co.Name + " has a ring with fewer than three vertices";
								}
								for (int i = 0; i < n; i++)
								{
									int a = ring[i].GetInt32();
									int b = ring[(i + 1) % n].GetInt32();
									if (a < 0 || a >= nv || b < 0 || b >= nv)
									{
										return co.Name + " refers to a vertex that does not exist";
									}
									if (a == b)
									{
										return co.Name + " has a ring with the same vertex twice in a row";
									}
									if (!edges.Add((a, b)))
									{
										return co.Name + " uses an edge twice in the same direction";
									}
								}
							}
						}
						foreach ((int, int) e in edges)
						{
							if (!edges.Contains((e.Item2, e.Item1)))
							{
								return co.Name + " is not closed: an edge has no neighbour";
							}
						}
						if (geom.TryGetProperty("semantics", out JsonElement sem))
						{
							int surfaces = shell.GetArrayLength();
							JsonElement values = sem.GetProperty("values")[0];
							if (values.GetArrayLength() != surfaces)
							{
								return co.Name + ": the semantic values do not match the surfaces";
							}
							int kinds = sem.GetProperty("surfaces").GetArrayLength();
							foreach (JsonElement x in values.EnumerateArray())
							{
								if (x.GetInt32() < 0 || x.GetInt32() >= kinds)
								{
									return co.Name + ": a semantic value is out of range";
								}
							}
						}
					}
				}
			}
			return "";
		}
		catch (Exception ex) when (ex is JsonException || ex is KeyNotFoundException || ex is InvalidOperationException || ex is IndexOutOfRangeException || ex is ArgumentException)
		{
			return "the CityJSON could not be read back: " + ex.Message;
		}
	}
}
