using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using Terra.Sun;

namespace Terra.Render;

/// <summary>A moment on an animation track: seconds from the start.</summary>
public sealed class CameraKey
{
	public double Seconds { get; set; }

	public RenderCamera Camera { get; set; }
}

public sealed class SunKey
{
	public double Seconds { get; set; }

	public V3 Direction { get; set; }
}

/// <summary>What goes into a glTF file besides the geometry.</summary>
public sealed class GltfOptions
{
	/// <summary>Write one .glb file (everything inside) instead of .gltf with a .bin and a textures folder.</summary>
	public bool Binary { get; set; }

	public bool IncludeSun { get; set; } = true;

	public bool IncludeCamera { get; set; } = true;

	/// <summary>Camera path of an animation (turntable, flight); empty for none.</summary>
	public List<CameraKey> CameraPath { get; } = new List<CameraKey>();

	/// <summary>Sun path of an animation (a day or a year); empty for none.</summary>
	public List<SunKey> SunPath { get; } = new List<SunKey>();

	public string AnimationName { get; set; } = "Terrain animation";

	/// <summary>File name of the binary buffer that the .gltf points to (QC-8 M3: it is named after the .gltf by <see cref="GltfWriter.Write"/> so that two exports into one folder never share a buffer).</summary>
	public string BufferName { get; set; } = "scene.bin";

	/// <summary>Folder (next to the .gltf) that holds the images; named after the .gltf by <see cref="GltfWriter.Write"/>.</summary>
	public string TextureFolder { get; set; } = "textures";
}

/// <summary>The files of a glTF export: the json text, the binary buffer, the images and, for the binary form, the finished .glb.</summary>
public sealed class GltfResult
{
	public string Json { get; set; }

	public byte[] Buffer { get; set; }

	public SortedDictionary<string, byte[]> Images { get; set; }

	public byte[] Glb { get; set; }

	public int Nodes { get; set; }

	public int Primitives { get; set; }

	public long Triangles { get; set; }
}

/// <summary>
/// glTF 2.0 writer: instanced meshes (trees and figures repeat one mesh), PBR materials (metallic-roughness, normal maps, KHR transmission, ior, sheen, emissive strength), cut-out leaves,
/// snow as white material variants, the sun as a KHR_lights_punctual directional light, cameras, and animations of the camera and the sun. Z-up scene coordinates become glTF's Y-up by (x, y, z) to (x, z, -y).
/// </summary>
public static class GltfWriter
{
	private const int ArrayBuffer = 34962;

	private const int ElementArrayBuffer = 34963;

	private sealed class Bin
	{
		public readonly List<byte> Data = new List<byte>();

		public int Align()
		{
			while (Data.Count % 4 != 0)
			{
				Data.Add(0);
			}
			return Data.Count;
		}
	}

	private static void PutFloat(List<byte> d, float v)
	{
		byte[] b = BitConverter.GetBytes(v);
		if (!BitConverter.IsLittleEndian)
		{
			Array.Reverse(b);
		}
		d.AddRange(b);
	}

	private static void PutUInt(List<byte> d, uint v)
	{
		d.Add((byte)v);
		d.Add((byte)(v >> 8));
		d.Add((byte)(v >> 16));
		d.Add((byte)(v >> 24));
	}

	private static void PutUShort(List<byte> d, ushort v)
	{
		d.Add((byte)v);
		d.Add((byte)(v >> 8));
	}

	/// <summary>Converts a scene transform (Z up) to a glTF column-major matrix (Y up): C M C^T with C mapping (x, y, z) to (x, z, -y).</summary>
	public static double[] NodeMatrix(Mat4 m)
	{
		double[,] a = new double[4, 4];
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				a[i, j] = m.M[i * 4 + j];
			}
		}
		double[,] c = { { 1, 0, 0, 0 }, { 0, 0, 1, 0 }, { 0, -1, 0, 0 }, { 0, 0, 0, 1 } };
		double[,] t = new double[4, 4];
		double[,] r = new double[4, 4];
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				double s = 0;
				for (int k = 0; k < 4; k++)
				{
					s += c[i, k] * a[k, j];
				}
				t[i, j] = s;
			}
		}
		for (int i = 0; i < 4; i++)
		{
			for (int j = 0; j < 4; j++)
			{
				double s = 0;
				for (int k = 0; k < 4; k++)
				{
					s += t[i, k] * c[j, k];
				}
				r[i, j] = s;
			}
		}
		double[] o = new double[16];
		for (int col = 0; col < 4; col++)
		{
			for (int row = 0; row < 4; row++)
			{
				o[col * 4 + row] = r[row, col];
			}
		}
		return o;
	}

	public static V3 ToY(V3 v)
	{
		return new V3(v.X, v.Z, -v.Y);
	}

	private static double[] Quat(V3 right, V3 up, V3 back)
	{
		// rotation matrix with columns right, up, back (glTF Y-up) to a quaternion
		double m00 = right.X, m10 = right.Y, m20 = right.Z, m01 = up.X, m11 = up.Y, m21 = up.Z, m02 = back.X, m12 = back.Y, m22 = back.Z;
		double tr = m00 + m11 + m22;
		double x, y, z, w;
		if (tr > 0.0)
		{
			double s = Math.Sqrt(tr + 1.0) * 2.0;
			w = 0.25 * s;
			x = (m21 - m12) / s;
			y = (m02 - m20) / s;
			z = (m10 - m01) / s;
		}
		else if (m00 > m11 && m00 > m22)
		{
			double s = Math.Sqrt(1.0 + m00 - m11 - m22) * 2.0;
			w = (m21 - m12) / s;
			x = 0.25 * s;
			y = (m01 + m10) / s;
			z = (m02 + m20) / s;
		}
		else if (m11 > m22)
		{
			double s = Math.Sqrt(1.0 + m11 - m00 - m22) * 2.0;
			w = (m02 - m20) / s;
			x = (m01 + m10) / s;
			y = 0.25 * s;
			z = (m12 + m21) / s;
		}
		else
		{
			double s = Math.Sqrt(1.0 + m22 - m00 - m11) * 2.0;
			w = (m10 - m01) / s;
			x = (m02 + m20) / s;
			y = (m12 + m21) / s;
			z = 0.25 * s;
		}
		double l = Math.Sqrt(x * x + y * y + z * z + w * w);
		return new[] { x / l, y / l, z / l, w / l };
	}

	/// <summary>Rotation (quaternion x, y, z, w) and translation of a camera node that looks from eye to target in the glTF frame; the camera looks along its own -Z.</summary>
	public static void CameraPose(RenderCamera cam, out double[] q, out V3 pos)
	{
		V3 eye = ToY(cam.Eye), tgt = ToY(cam.Target), up = ToY(cam.Up);
		V3 fwd = (tgt - eye).Unit();
		if (cam.Kind == CameraKind.Panorama && (tgt - eye).Length < 1e-9)
		{
			fwd = new V3(0, 0, -1);
		}
		V3 right = V3.Cross(fwd, up.Unit());
		if (right.Length < 1e-9)
		{
			right = new V3(1, 0, 0);
		}
		right = right.Unit();
		V3 u = V3.Cross(right, fwd).Unit();
		q = Quat(right, u, -fwd);
		pos = eye;
	}

	/// <summary>Rotation of a directional light node so that it shines from the sun towards the scene (light travels along -Z of the node).</summary>
	public static double[] SunRotation(V3 sunDirScene)
	{
		V3 toSun = ToY(sunDirScene).Unit();
		V3 back = toSun;
		V3 upRef = Math.Abs(back.Y) > 0.99 ? new V3(1, 0, 0) : new V3(0, 1, 0);
		V3 right = V3.Cross(upRef, back).Unit();
		V3 up = V3.Cross(back, right).Unit();
		return Quat(right, up, back);
	}

	private static void Num(Utf8JsonWriter w, string name, double v)
	{
		w.WriteNumber(name, v);
	}

	private static void NumArray(Utf8JsonWriter w, string name, IEnumerable<double> v)
	{
		w.WritePropertyName(name);
		w.WriteStartArray();
		foreach (double d in v)
		{
			w.WriteNumberValue(d);
		}
		w.WriteEndArray();
	}

	private static void Bounds3(float[] pos, out double[] min, out double[] max)
	{
		min = new[] { double.MaxValue, double.MaxValue, double.MaxValue };
		max = new[] { double.MinValue, double.MinValue, double.MinValue };
		for (int i = 0; i < pos.Length; i += 3)
		{
			double x = pos[i], y = pos[i + 2], z = -pos[i + 1];
			min[0] = Math.Min(min[0], x);
			min[1] = Math.Min(min[1], y);
			min[2] = Math.Min(min[2], z);
			max[0] = Math.Max(max[0], x);
			max[1] = Math.Max(max[1], y);
			max[2] = Math.Max(max[2], z);
		}
	}

	public static GltfResult Build(RenderScene scene, GltfOptions opt)
	{
		ExportPlan plan = ExportPlan.Build(scene, opt.TextureFolder);
		ExportAssets assets = plan.Assets;
		Bin bin = new Bin();
		List<string> viewJson = new List<string>();
		List<string> accessorJson = new List<string>();
		int AddView(int offset, int length, int target)
		{
			viewJson.Add("{\"buffer\":0,\"byteOffset\":" + offset.ToString(CultureInfo.InvariantCulture) + ",\"byteLength\":" + length.ToString(CultureInfo.InvariantCulture) + (target != 0 ? ",\"target\":" + target.ToString(CultureInfo.InvariantCulture) : "") + "}");
			return viewJson.Count - 1;
		}
		string F(double v) => v.ToString("R", CultureInfo.InvariantCulture);
		int AddAccessor(int view, int componentType, int count, string type, string minMax)
		{
			accessorJson.Add("{\"bufferView\":" + view.ToString(CultureInfo.InvariantCulture) + ",\"componentType\":" + componentType.ToString(CultureInfo.InvariantCulture) + ",\"count\":" + count.ToString(CultureInfo.InvariantCulture) + ",\"type\":\"" + type + "\"" + minMax + "}");
			return accessorJson.Count - 1;
		}
		// geometry of every used mesh
		List<string> meshJson = new List<string>();
		int primCount = 0;
		foreach (ExportMeshPlan mp in plan.Meshes)
		{
			SceneMesh m = mp.Mesh;
			int nv = m.VertexCount;
			float[] nrm = m.EnsureNormals();
			int start = bin.Align();
			for (int i = 0; i < nv; i++)
			{
				PutFloat(bin.Data, m.Pos[3 * i]);
				PutFloat(bin.Data, m.Pos[3 * i + 2]);
				PutFloat(bin.Data, -m.Pos[3 * i + 1]);
			}
			int posView = AddView(start, nv * 12, ArrayBuffer);
			Bounds3(m.Pos, out double[] mn, out double[] mx);
			int posAcc = AddAccessor(posView, 5126, nv, "VEC3", ",\"min\":[" + F(mn[0]) + "," + F(mn[1]) + "," + F(mn[2]) + "],\"max\":[" + F(mx[0]) + "," + F(mx[1]) + "," + F(mx[2]) + "]");
			start = bin.Align();
			for (int i = 0; i < nv; i++)
			{
				PutFloat(bin.Data, nrm[3 * i]);
				PutFloat(bin.Data, nrm[3 * i + 2]);
				PutFloat(bin.Data, -nrm[3 * i + 1]);
			}
			int nrmAcc = AddAccessor(AddView(start, nv * 12, ArrayBuffer), 5126, nv, "VEC3", "");
			int uvAcc = -1;
			if (m.Uv != null)
			{
				start = bin.Align();
				for (int i = 0; i < nv; i++)
				{
					PutFloat(bin.Data, m.Uv[2 * i]);
					PutFloat(bin.Data, 1f - m.Uv[2 * i + 1]);
				}
				uvAcc = AddAccessor(AddView(start, nv * 8, ArrayBuffer), 5126, nv, "VEC2", "");
			}
			StringBuilder prims = new StringBuilder();
			foreach (ExportPrimitive prim in mp.Primitives)
			{
				bool wide = nv > 65535;
				start = bin.Align();
				foreach (int t in prim.Triangles)
				{
					for (int k = 0; k < 3; k++)
					{
						int ix = m.Indices[3 * t + k];
						if (wide)
						{
							PutUInt(bin.Data, (uint)ix);
						}
						else
						{
							PutUShort(bin.Data, (ushort)ix);
						}
					}
				}
				int len = prim.Triangles.Count * 3 * (wide ? 4 : 2);
				int idxAcc = AddAccessor(AddView(start, len, ElementArrayBuffer), wide ? 5125 : 5123, prim.Triangles.Count * 3, "SCALAR", "");
				if (prims.Length > 0)
				{
					prims.Append(',');
				}
				prims.Append("{\"attributes\":{\"POSITION\":").Append(posAcc).Append(",\"NORMAL\":").Append(nrmAcc);
				if (uvAcc >= 0)
				{
					prims.Append(",\"TEXCOORD_0\":").Append(uvAcc);
				}
				prims.Append("},\"indices\":").Append(idxAcc).Append(",\"material\":").Append(prim.Material).Append(",\"mode\":4}");
				primCount++;
			}
			meshJson.Add("{\"name\":" + Quote(m.Name + (m.Lod > 0 ? " (LOD " + m.Lod.ToString(CultureInfo.InvariantCulture) + ")" : "")) + ",\"primitives\":[" + prims + "],\"extras\":{\"kind\":\"" + m.Kind.ToString().ToLowerInvariant() + "\",\"lod\":" + m.Lod.ToString(CultureInfo.InvariantCulture) + "}}");
		}
		// images
		List<string> imageJson = new List<string>();
		Dictionary<string, int> imageIndex = new Dictionary<string, int>(StringComparer.Ordinal);
		Dictionary<string, int> imageView = new Dictionary<string, int>(StringComparer.Ordinal);
		foreach (KeyValuePair<string, byte[]> img in assets.Images)
		{
			imageIndex[img.Key] = imageJson.Count;
			if (opt.Binary)
			{
				int start = bin.Align();
				bin.Data.AddRange(img.Value);
				int view = AddView(start, img.Value.Length, 0);
				imageJson.Add("{\"bufferView\":" + view.ToString(CultureInfo.InvariantCulture) + ",\"mimeType\":\"image/png\",\"name\":" + Quote(img.Key) + "}");
			}
			else
			{
				imageJson.Add("{\"uri\":" + Quote(UriPath(img.Key)) + ",\"mimeType\":\"image/png\"}");
			}
		}
		List<string> textureJson = new List<string>();
		Dictionary<string, int> textureIndex = new Dictionary<string, int>(StringComparer.Ordinal);
		int TextureOf(string file)
		{
			if (textureIndex.TryGetValue(file, out int t))
			{
				return t;
			}
			textureJson.Add("{\"sampler\":0,\"source\":" + imageIndex[file].ToString(CultureInfo.InvariantCulture) + "}");
			textureIndex[file] = textureJson.Count - 1;
			return textureJson.Count - 1;
		}
		// materials
		List<string> matJson = new List<string>();
		HashSet<string> extensions = new HashSet<string>(StringComparer.Ordinal);
		foreach (ExportMaterial em in assets.Materials)
		{
			SceneMaterial m = em.Material;
			StringBuilder sb = new StringBuilder();
			sb.Append("{\"name\":").Append(Quote(em.Name));
			sb.Append(",\"pbrMetallicRoughness\":{\"baseColorFactor\":[").Append(F(Math.Round(m.BaseColor.R, 5))).Append(',').Append(F(Math.Round(m.BaseColor.G, 5))).Append(',').Append(F(Math.Round(m.BaseColor.B, 5))).Append(",1]");
			string colourFile = em.AlbedoFile ?? em.CutoutFile;
			if (colourFile != null && em.Material.Cutout == CutoutKind.None)
			{
				sb.Append(",\"baseColorTexture\":{\"index\":").Append(TextureOf(colourFile)).Append('}');
			}
			else if (em.CutoutFile != null)
			{
				sb.Append(",\"baseColorTexture\":{\"index\":").Append(TextureOf(em.CutoutFile)).Append('}');
			}
			if (em.RoughnessFile != null)
			{
				sb.Append(",\"metallicFactor\":1,\"roughnessFactor\":1,\"metallicRoughnessTexture\":{\"index\":").Append(TextureOf(em.RoughnessFile)).Append('}');
			}
			else
			{
				sb.Append(",\"metallicFactor\":").Append(F(Math.Round(m.Metallic, 4))).Append(",\"roughnessFactor\":").Append(F(Math.Round(m.Roughness, 4)));
			}
			sb.Append('}');
			if (em.NormalFile != null)
			{
				sb.Append(",\"normalTexture\":{\"index\":").Append(TextureOf(em.NormalFile)).Append(",\"scale\":").Append(F(Math.Round(m.NormalScale, 3))).Append('}');
			}
			if (m.Cutout != CutoutKind.None)
			{
				sb.Append(",\"alphaMode\":\"MASK\",\"alphaCutoff\":0.5,\"doubleSided\":true");
			}
			else if (m.DiffuseTransmission > 0.0)
			{
				sb.Append(",\"doubleSided\":true");
			}
			if (!m.Emission.IsBlack)
			{
				double mx = Math.Max(m.Emission.Max, 1e-9);
				sb.Append(",\"emissiveFactor\":[").Append(F(Math.Round(m.Emission.R / mx, 4))).Append(',').Append(F(Math.Round(m.Emission.G / mx, 4))).Append(',').Append(F(Math.Round(m.Emission.B / mx, 4))).Append(']');
			}
			StringBuilder ext = new StringBuilder();
			void AddExt(string name, string body)
			{
				if (ext.Length > 0)
				{
					ext.Append(',');
				}
				ext.Append('"').Append(name).Append("\":").Append(body);
				extensions.Add(name);
			}
			if (Math.Abs(m.Ior - 1.5) > 1e-9)
			{
				AddExt("KHR_materials_ior", "{\"ior\":" + F(Math.Round(Math.Max(1.0, m.Ior), 4)) + "}");
			}
			if (m.Transmission > 0.001)
			{
				AddExt("KHR_materials_transmission", "{\"transmissionFactor\":" + F(Math.Round(m.Transmission, 4)) + "}");
			}
			if (m.Sheen > 0.001)
			{
				AddExt("KHR_materials_sheen", "{\"sheenColorFactor\":[" + F(Math.Round(m.SheenColor.R * m.Sheen, 4)) + "," + F(Math.Round(m.SheenColor.G * m.Sheen, 4)) + "," + F(Math.Round(m.SheenColor.B * m.Sheen, 4)) + "],\"sheenRoughnessFactor\":" + F(Math.Round(m.SheenRoughness, 4)) + "}");
			}
			if (!m.Emission.IsBlack)
			{
				AddExt("KHR_materials_emissive_strength", "{\"emissiveStrength\":" + F(Math.Round(Math.Max(1.0, m.Emission.Max), 4)) + "}");
			}
			if (ext.Length > 0)
			{
				sb.Append(",\"extensions\":{").Append(ext).Append('}');
			}
			sb.Append(",\"extras\":{\"terraMaterial\":").Append(Quote(m.TerraId)).Append(",\"snow\":").Append(em.IsSnow ? "true" : "false").Append(",\"diffuseTransmission\":").Append(F(Math.Round(m.DiffuseTransmission, 4))).Append(",\"tileMetres\":").Append(F(Math.Round(m.TileMetres, 4))).Append('}');
			sb.Append('}');
			matJson.Add(sb.ToString());
		}
		// nodes: the sun, the camera, then one node per instance
		List<string> nodeJson = new List<string>();
		List<int> roots = new List<int>();
		SkyModel sky = scene.BuildSky();
		int sunNode = -1, camNode = -1;
		List<string> cameraJson = new List<string>();
		if (opt.IncludeSun && !sky.IsUniform)
		{
			double lux = sky.SunIrradiance.Luma * 100.0;
			double[] q = SunRotation(scene.SunDirection);
			sunNode = nodeJson.Count;
			nodeJson.Add("{\"name\":\"Sun\",\"rotation\":[" + F(Math.Round(q[0], 7)) + "," + F(Math.Round(q[1], 7)) + "," + F(Math.Round(q[2], 7)) + "," + F(Math.Round(q[3], 7)) + "],\"extensions\":{\"KHR_lights_punctual\":{\"light\":0}}}");
			roots.Add(sunNode);
			extensions.Add("KHR_lights_punctual");
		}
		string lightColor = "[1,1,1]";
		if (sunNode >= 0 && sky.HasSun)
		{
			Col c = sky.SunIrradiance / Math.Max(1e-9, sky.SunIrradiance.Max);
			lightColor = "[" + F(Math.Round(c.R, 4)) + "," + F(Math.Round(c.G, 4)) + "," + F(Math.Round(c.B, 4)) + "]";
		}
		if (opt.IncludeCamera && scene.Camera.Problem() == null)
		{
			CameraPose(scene.Camera, out double[] q, out V3 pos);
			scene.Bounds(out V3 bmin, out V3 bmax);
			double far = Math.Max(1000.0, (bmax - bmin).Length * 20.0 + (scene.Camera.Eye - (bmin + bmax) * 0.5).Length * 2.0);
			camNode = nodeJson.Count;
			nodeJson.Add("{\"name\":\"Camera\",\"camera\":0,\"translation\":[" + F(pos.X) + "," + F(pos.Y) + "," + F(pos.Z) + "],\"rotation\":[" + F(Math.Round(q[0], 7)) + "," + F(Math.Round(q[1], 7)) + "," + F(Math.Round(q[2], 7)) + "," + F(Math.Round(q[3], 7)) + "]}");
			roots.Add(camNode);
			if (scene.Camera.Kind == CameraKind.Orthographic)
			{
				cameraJson.Add("{\"type\":\"orthographic\",\"orthographic\":{\"xmag\":" + F(scene.Camera.OrthoHeight * 0.5 * 16.0 / 9.0) + ",\"ymag\":" + F(scene.Camera.OrthoHeight * 0.5) + ",\"znear\":0.1,\"zfar\":" + F(far) + "}}");
			}
			else
			{
				cameraJson.Add("{\"type\":\"perspective\",\"perspective\":{\"yfov\":" + F(scene.Camera.FovDeg * Rm.DegToRad) + ",\"aspectRatio\":1.7777778,\"znear\":0.1,\"zfar\":" + F(far) + "}}");
			}
		}
		int instStart = nodeJson.Count;
		foreach (SceneInstance inst in scene.Instances)
		{
			if (inst.Mesh < 0 || inst.Mesh >= plan.MeshSlot.Length || plan.MeshSlot[inst.Mesh] < 0)
			{
				continue;
			}
			double[] mat = NodeMatrix(inst.Transform);
			StringBuilder sb = new StringBuilder();
			sb.Append("{\"name\":").Append(Quote(string.IsNullOrEmpty(inst.Name) ? scene.Meshes[inst.Mesh].Name : inst.Name)).Append(",\"mesh\":").Append(plan.MeshSlot[inst.Mesh]);
			if (!inst.Transform.IsIdentity)
			{
				sb.Append(",\"matrix\":[");
				for (int i = 0; i < 16; i++)
				{
					if (i > 0)
					{
						sb.Append(',');
					}
					sb.Append(F(Math.Round(mat[i], 9)));
				}
				sb.Append(']');
			}
			if (!string.IsNullOrEmpty(inst.Source))
			{
				sb.Append(",\"extras\":{\"source\":").Append(Quote(inst.Source)).Append('}');
			}
			sb.Append('}');
			roots.Add(nodeJson.Count);
			nodeJson.Add(sb.ToString());
		}
		// animations
		string animationJson = "";
		if (opt.CameraPath.Count >= 2 && camNode >= 0 || opt.SunPath.Count >= 2 && sunNode >= 0)
		{
			List<string> samplers = new List<string>();
			List<string> channels = new List<string>();
			if (opt.CameraPath.Count >= 2 && camNode >= 0)
			{
				int n = opt.CameraPath.Count;
				int start = bin.Align();
				foreach (CameraKey k in opt.CameraPath)
				{
					PutFloat(bin.Data, (float)k.Seconds);
				}
				int tAcc = AddAccessor(AddView(start, n * 4, 0), 5126, n, "SCALAR", ",\"min\":[" + F(opt.CameraPath[0].Seconds) + "],\"max\":[" + F(opt.CameraPath[n - 1].Seconds) + "]");
				start = bin.Align();
				List<double[]> quats = new List<double[]>();
				foreach (CameraKey k in opt.CameraPath)
				{
					CameraPose(k.Camera, out double[] q, out V3 pos);
					if (quats.Count > 0)
					{
						double[] prev = quats[quats.Count - 1];
						if (prev[0] * q[0] + prev[1] * q[1] + prev[2] * q[2] + prev[3] * q[3] < 0)
						{
							q = new[] { -q[0], -q[1], -q[2], -q[3] };
						}
					}
					quats.Add(q);
					PutFloat(bin.Data, (float)pos.X);
					PutFloat(bin.Data, (float)pos.Y);
					PutFloat(bin.Data, (float)pos.Z);
				}
				int pAcc = AddAccessor(AddView(start, n * 12, 0), 5126, n, "VEC3", "");
				start = bin.Align();
				foreach (double[] q in quats)
				{
					foreach (double c in q)
					{
						PutFloat(bin.Data, (float)c);
					}
				}
				int rAcc = AddAccessor(AddView(start, n * 16, 0), 5126, n, "VEC4", "");
				samplers.Add("{\"input\":" + tAcc + ",\"output\":" + pAcc + ",\"interpolation\":\"LINEAR\"}");
				channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + camNode + ",\"path\":\"translation\"}}");
				samplers.Add("{\"input\":" + tAcc + ",\"output\":" + rAcc + ",\"interpolation\":\"LINEAR\"}");
				channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + camNode + ",\"path\":\"rotation\"}}");
			}
			if (opt.SunPath.Count >= 2 && sunNode >= 0)
			{
				int n = opt.SunPath.Count;
				int start = bin.Align();
				foreach (SunKey k in opt.SunPath)
				{
					PutFloat(bin.Data, (float)k.Seconds);
				}
				int tAcc = AddAccessor(AddView(start, n * 4, 0), 5126, n, "SCALAR", ",\"min\":[" + F(opt.SunPath[0].Seconds) + "],\"max\":[" + F(opt.SunPath[n - 1].Seconds) + "]");
				start = bin.Align();
				double[] prev = null;
				foreach (SunKey k in opt.SunPath)
				{
					double[] q = SunRotation(k.Direction);
					if (prev != null && prev[0] * q[0] + prev[1] * q[1] + prev[2] * q[2] + prev[3] * q[3] < 0)
					{
						q = new[] { -q[0], -q[1], -q[2], -q[3] };
					}
					prev = q;
					foreach (double c in q)
					{
						PutFloat(bin.Data, (float)c);
					}
				}
				int rAcc = AddAccessor(AddView(start, n * 16, 0), 5126, n, "VEC4", "");
				samplers.Add("{\"input\":" + tAcc + ",\"output\":" + rAcc + ",\"interpolation\":\"LINEAR\"}");
				channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + sunNode + ",\"path\":\"rotation\"}}");
			}
			animationJson = "[{\"name\":" + Quote(opt.AnimationName) + ",\"samplers\":[" + string.Join(",", samplers) + "],\"channels\":[" + string.Join(",", channels) + "]}]";
		}
		int totalLen = bin.Align();
		StringBuilder j = new StringBuilder();
		j.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"Terrain Builder render\",\"extras\":{\"terra\":{\"scene\":").Append(Quote(scene.Name));
		j.Append(",\"units\":\"metres\",\"up\":\"y (scene z is glTF y, scene y is glTF -z)\",\"latitude\":").Append(F(Math.Round(scene.Place.Latitude, 6))).Append(",\"longitude\":").Append(F(Math.Round(scene.Place.Longitude, 6)));
		j.Append(",\"localTime\":").Append(Quote(scene.Place.Local.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture))).Append(",\"timeZone\":").Append(Quote(scene.Place.TimeZone));
		j.Append(",\"sunAzimuthDeg\":").Append(F(Math.Round(scene.Place.SunAzimuthDeg, 4))).Append(",\"sunElevationDeg\":").Append(F(Math.Round(scene.Place.SunElevationDeg, 4))).Append(",\"northAngleDeg\":").Append(F(Math.Round(scene.NorthAngleDeg, 4)));
		j.Append(",\"sunIrradianceWm2\":").Append(F(Math.Round(sky.SunIrradiance.Luma, 3))).Append("}}}");
		if (extensions.Count > 0)
		{
			List<string> used = new List<string>(extensions);
			used.Sort(StringComparer.Ordinal);
			j.Append(",\"extensionsUsed\":[");
			for (int i = 0; i < used.Count; i++)
			{
				j.Append(i > 0 ? "," : "").Append(Quote(used[i]));
			}
			j.Append(']');
		}
		if (sunNode >= 0)
		{
			j.Append(",\"extensions\":{\"KHR_lights_punctual\":{\"lights\":[{\"type\":\"directional\",\"name\":\"Sun\",\"color\":").Append(lightColor).Append(",\"intensity\":").Append(F(Math.Round(sky.SunIrradiance.Luma * 100.0, 2))).Append("}]}}");
		}
		j.Append(",\"scene\":0,\"scenes\":[{\"name\":").Append(Quote(scene.Name)).Append(",\"nodes\":[").Append(string.Join(",", roots)).Append("]}]");
		j.Append(",\"nodes\":[").Append(string.Join(",", nodeJson)).Append(']');
		j.Append(",\"meshes\":[").Append(string.Join(",", meshJson)).Append(']');
		j.Append(",\"materials\":[").Append(string.Join(",", matJson)).Append(']');
		if (cameraJson.Count > 0)
		{
			j.Append(",\"cameras\":[").Append(string.Join(",", cameraJson)).Append(']');
		}
		if (textureJson.Count > 0)
		{
			j.Append(",\"samplers\":[{\"magFilter\":9729,\"minFilter\":9987,\"wrapS\":10497,\"wrapT\":10497}],\"textures\":[").Append(string.Join(",", textureJson)).Append("],\"images\":[").Append(string.Join(",", imageJson)).Append(']');
		}
		if (animationJson.Length > 0)
		{
			j.Append(",\"animations\":").Append(animationJson);
		}
		j.Append(",\"accessors\":[").Append(string.Join(",", accessorJson)).Append(']');
		j.Append(",\"bufferViews\":[").Append(string.Join(",", viewJson)).Append(']');
		j.Append(",\"buffers\":[{\"byteLength\":").Append(totalLen.ToString(CultureInfo.InvariantCulture));
		if (!opt.Binary)
		{
			j.Append(",\"uri\":").Append(Quote(UriPath(opt.BufferName)));
		}
		j.Append("}]}");
		GltfResult res = new GltfResult { Json = j.ToString(), Buffer = bin.Data.ToArray(), Images = assets.Images, Nodes = nodeJson.Count, Primitives = primCount, Triangles = plan.InstancedTriangles };
		if (opt.Binary)
		{
			res.Glb = Pack(res.Json, res.Buffer);
		}
		return res;
	}

	/// <summary>A relative file path as a glTF uri: each segment percent-encoded (a file named "site 1.gltf" has the buffer "site%201.bin").</summary>
	internal static string UriPath(string path)
	{
		string[] parts = path.Split('/');
		for (int i = 0; i < parts.Length; i++)
		{
			parts[i] = Uri.EscapeDataString(parts[i]);
		}
		return string.Join("/", parts);
	}

	private static string Quote(string s)
	{
		StringBuilder sb = new StringBuilder("\"");
		foreach (char c in s ?? "")
		{
			switch (c)
			{
				case '"': sb.Append("\\\""); break;
				case '\\': sb.Append("\\\\"); break;
				case '\n': sb.Append("\\n"); break;
				case '\r': sb.Append("\\r"); break;
				case '\t': sb.Append("\\t"); break;
				default:
					if (c < 32)
					{
						sb.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
					}
					else
					{
						sb.Append(c);
					}
					break;
			}
		}
		return sb.Append('"').ToString();
	}

	/// <summary>The binary container: header, json chunk padded with spaces, bin chunk padded with zeros.</summary>
	public static byte[] Pack(string json, byte[] bin)
	{
		byte[] jb = Encoding.UTF8.GetBytes(json);
		int jlen = (jb.Length + 3) & ~3;
		int blen = (bin.Length + 3) & ~3;
		int total = 12 + 8 + jlen + 8 + blen;
		List<byte> o = new List<byte>(total);
		PutUInt(o, 0x46546C67u);
		PutUInt(o, 2);
		PutUInt(o, (uint)total);
		PutUInt(o, (uint)jlen);
		PutUInt(o, 0x4E4F534Au);
		o.AddRange(jb);
		for (int i = jb.Length; i < jlen; i++)
		{
			o.Add(0x20);
		}
		PutUInt(o, (uint)blen);
		PutUInt(o, 0x004E4942u);
		o.AddRange(bin);
		for (int i = bin.Length; i < blen; i++)
		{
			o.Add(0);
		}
		return o.ToArray();
	}

	/// <summary>Writes the scene to a .gltf (with &lt;name&gt;.bin and &lt;name&gt;_textures/ next to it) or a .glb; returns the files written. Checks the result before keeping it.</summary>
	public static IReadOnlyList<string> Write(RenderScene scene, string path, GltfOptions opt)
	{
		GltfOptions o = opt;
		string lower = path.ToLowerInvariant();
		bool glb = lower.EndsWith(".glb", StringComparison.Ordinal);
		string stem = Path.GetFileNameWithoutExtension(path);
		// QC-8 M3: the buffer and the images of a .gltf are named after it, so that an export never overwrites the data of an earlier one in the same folder
		string bufferName = stem + ".bin";
		string textureFolder = stem + "_textures";
		if (glb != o.Binary || (!glb && (o.BufferName != bufferName || o.TextureFolder != textureFolder)))
		{
			o = new GltfOptions { Binary = glb, IncludeSun = opt.IncludeSun, IncludeCamera = opt.IncludeCamera, AnimationName = opt.AnimationName, BufferName = bufferName, TextureFolder = textureFolder };
			o.CameraPath.AddRange(opt.CameraPath);
			o.SunPath.AddRange(opt.SunPath);
		}
		GltfResult r = Build(scene, o);
		string problem = GltfCheck.Check(r, o.Binary);
		if (problem != null)
		{
			throw new Terra.Core.TerraException(RenderMessages.E1083(Path.GetFileName(path), problem));
		}
		List<string> files = new List<string>();
		string dir = Path.GetDirectoryName(Path.GetFullPath(path));
		Directory.CreateDirectory(dir);
		if (o.Binary)
		{
			File.WriteAllBytes(path, r.Glb);
			files.Add(path);
			return files;
		}
		File.WriteAllText(path, r.Json, new UTF8Encoding(false));
		files.Add(path);
		string bin = Path.Combine(dir, o.BufferName);
		File.WriteAllBytes(bin, r.Buffer);
		files.Add(bin);
		foreach (KeyValuePair<string, byte[]> img in r.Images)
		{
			string p = Path.Combine(dir, img.Key.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(p));
			File.WriteAllBytes(p, img.Value);
			files.Add(p);
		}
		return files;
	}
}
