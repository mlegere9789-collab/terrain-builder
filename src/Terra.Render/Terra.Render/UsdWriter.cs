using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Terra.Sun;

namespace Terra.Render;

public sealed class UsdOptions
{
	public bool IncludeSun { get; set; } = true;

	public bool IncludeCamera { get; set; } = true;

	public List<CameraKey> CameraPath { get; } = new List<CameraKey>();

	public List<SunKey> SunPath { get; } = new List<SunKey>();

	/// <summary>Frames per second of the animation time codes.</summary>
	public double FramesPerSecond { get; set; } = 24.0;

	/// <summary>Folder of the images next to a .usda; <see cref="UsdWriter.Write"/> names it after the file (QC-8 M3). Inside a .usdz the images are always in "textures".</summary>
	public string TextureFolder { get; set; } = "textures";
}

public sealed class UsdResult
{
	public string Usda { get; set; }

	public SortedDictionary<string, byte[]> Images { get; set; }

	public long Triangles { get; set; }

	public int Materials { get; set; }
}

/// <summary>
/// Writes USD in its text form (.usda) and as a USDZ package (zip of the .usda and its PNG images, each file on a 64 byte boundary): meshes with material subsets, UsdPreviewSurface materials,
/// instances that reference shared prototypes, a distant light for the sun, a camera and time-sampled camera and sun paths. The stage is Z-up in metres, like the scene.
/// </summary>
public static class UsdWriter
{
	private static string F(double v)
	{
		if (Math.Abs(v) < 1e-12)
		{
			v = 0.0;
		}
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	private static string Id(string name, int index)
	{
		StringBuilder sb = new StringBuilder("m" + index.ToString(CultureInfo.InvariantCulture) + "_");
		foreach (char c in name ?? "")
		{
			sb.Append(char.IsLetterOrDigit(c) && c < 128 ? c : '_');
		}
		return sb.ToString();
	}

	private static string Str(string s)
	{
		return "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "'").Replace("\n", " ") + "\"";
	}

	private static string MatrixOf(Mat4 m)
	{
		return "( (" + F(m.M[0]) + ", " + F(m.M[4]) + ", " + F(m.M[8]) + ", 0), (" + F(m.M[1]) + ", " + F(m.M[5]) + ", " + F(m.M[9]) + ", 0), (" + F(m.M[2]) + ", " + F(m.M[6]) + ", " + F(m.M[10]) + ", 0), (" + F(m.M[3]) + ", " + F(m.M[7]) + ", " + F(m.M[11]) + ", 1) )";
	}

	/// <summary>USD matrix of a camera: columns right, up, back as rows, then the eye (row-vector convention).</summary>
	public static string CameraMatrix(RenderCamera c)
	{
		V3 eye = c.Eye;
		V3 fwd = (c.Target - c.Eye).Unit();
		if (c.Kind == CameraKind.Panorama && (c.Target - c.Eye).Length < 1e-9)
		{
			fwd = new V3(0, 1, 0);
		}
		V3 right = V3.Cross(fwd, c.Up.Unit());
		if (right.Length < 1e-9)
		{
			right = new V3(1, 0, 0);
		}
		right = right.Unit();
		V3 up = V3.Cross(right, fwd).Unit();
		V3 back = -fwd;
		return "( (" + F(right.X) + ", " + F(right.Y) + ", " + F(right.Z) + ", 0), (" + F(up.X) + ", " + F(up.Y) + ", " + F(up.Z) + ", 0), (" + F(back.X) + ", " + F(back.Y) + ", " + F(back.Z) + ", 0), (" + F(eye.X) + ", " + F(eye.Y) + ", " + F(eye.Z) + ", 1) )";
	}

	public static string SunMatrix(V3 toSun)
	{
		V3 back = toSun.Unit();
		V3 upRef = Math.Abs(back.Z) > 0.99 ? new V3(1, 0, 0) : new V3(0, 0, 1);
		V3 right = V3.Cross(upRef, back).Unit();
		V3 up = V3.Cross(back, right).Unit();
		return "( (" + F(right.X) + ", " + F(right.Y) + ", " + F(right.Z) + ", 0), (" + F(up.X) + ", " + F(up.Y) + ", " + F(up.Z) + ", 0), (" + F(back.X) + ", " + F(back.Y) + ", " + F(back.Z) + ", 0), (0, 0, 0, 1) )";
	}

	public static UsdResult Build(RenderScene scene, UsdOptions opt, bool imagesInFolder)
	{
		ExportPlan plan = ExportPlan.Build(scene, imagesInFolder ? opt.TextureFolder : "textures");
		ExportAssets assets = plan.Assets;
		string prefix = imagesInFolder ? "./" : "";
		SkyModel sky = scene.BuildSky();
		StringBuilder s = new StringBuilder();
		bool animated = opt.CameraPath.Count >= 2 || opt.SunPath.Count >= 2;
		double fps = opt.FramesPerSecond;
		s.Append("#usda 1.0\n(\n    defaultPrim = \"World\"\n    metersPerUnit = 1\n    upAxis = \"Z\"\n    doc = ").Append(Str("Terrain Builder scene " + scene.Name)).Append('\n');
		if (animated)
		{
			double last = 0;
			foreach (CameraKey k in opt.CameraPath)
			{
				last = Math.Max(last, k.Seconds);
			}
			foreach (SunKey k in opt.SunPath)
			{
				last = Math.Max(last, k.Seconds);
			}
			s.Append("    startTimeCode = 0\n    endTimeCode = ").Append(F(Math.Round(last * fps))).Append("\n    timeCodesPerSecond = ").Append(F(fps)).Append('\n');
		}
		s.Append("    customLayerData = {\n        string generator = \"Terrain Builder render\"\n        string place = ").Append(Str(F(Math.Round(scene.Place.Latitude, 6)) + "," + F(Math.Round(scene.Place.Longitude, 6)))).Append("\n        string localTime = ").Append(Str(scene.Place.Local.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture))).Append("\n        string timeZone = ").Append(Str(scene.Place.TimeZone)).Append("\n        double sunAzimuthDeg = ").Append(F(Math.Round(scene.Place.SunAzimuthDeg, 4))).Append("\n        double sunElevationDeg = ").Append(F(Math.Round(scene.Place.SunElevationDeg, 4))).Append("\n    }\n)\n\n");
		s.Append("def Xform \"World\"\n{\n");
		// materials
		s.Append("    def Scope \"Materials\"\n    {\n");
		for (int mi = 0; mi < assets.Materials.Count; mi++)
		{
			ExportMaterial em = assets.Materials[mi];
			SceneMaterial m = em.Material;
			string mid = Id(em.Name, mi);
			string mp = "/World/Materials/" + mid;
			s.Append("        def Material \"").Append(mid).Append("\"\n        {\n");
			s.Append("            token outputs:surface.connect = <").Append(mp).Append("/Surface.outputs:surface>\n");
			s.Append("            def Shader \"stReader\"\n            {\n                uniform token info:id = \"UsdPrimvarReader_float2\"\n                string inputs:varname = \"st\"\n                float2 outputs:result\n            }\n");
			string colourFile = em.CutoutFile != null ? em.CutoutFile : em.AlbedoFile;
			bool tex = colourFile != null;
			if (tex)
			{
				AddTexture(s, "albedo", prefix + colourFile, mp, true, "sRGB");
			}
			if (em.RoughnessFile != null)
			{
				AddTexture(s, "mr", prefix + em.RoughnessFile, mp, false, "raw");
			}
			if (em.NormalFile != null)
			{
				AddTexture(s, "normal", prefix + em.NormalFile, mp, false, "raw", true);
			}
			s.Append("            def Shader \"Surface\"\n            {\n                uniform token info:id = \"UsdPreviewSurface\"\n");
			if (tex && em.CutoutFile == null)
			{
				s.Append("                color3f inputs:diffuseColor.connect = <").Append(mp).Append("/albedo.outputs:rgb>\n");
			}
			else if (em.CutoutFile != null)
			{
				s.Append("                color3f inputs:diffuseColor = (").Append(F(Math.Round(m.BaseColor.R, 4))).Append(", ").Append(F(Math.Round(m.BaseColor.G, 4))).Append(", ").Append(F(Math.Round(m.BaseColor.B, 4))).Append(")\n");
				s.Append("                float inputs:opacity.connect = <").Append(mp).Append("/albedo.outputs:a>\n                float inputs:opacityThreshold = 0.5\n");
			}
			else
			{
				s.Append("                color3f inputs:diffuseColor = (").Append(F(Math.Round(SrgbEnc(m.BaseColor.R), 4))).Append(", ").Append(F(Math.Round(SrgbEnc(m.BaseColor.G), 4))).Append(", ").Append(F(Math.Round(SrgbEnc(m.BaseColor.B), 4))).Append(")\n");
			}
			if (em.RoughnessFile != null)
			{
				s.Append("                float inputs:roughness.connect = <").Append(mp).Append("/mr.outputs:g>\n                float inputs:metallic.connect = <").Append(mp).Append("/mr.outputs:b>\n");
			}
			else
			{
				s.Append("                float inputs:roughness = ").Append(F(Math.Round(m.Roughness, 4))).Append("\n                float inputs:metallic = ").Append(F(Math.Round(m.Metallic, 4))).Append('\n');
			}
			if (em.NormalFile != null)
			{
				s.Append("                normal3f inputs:normal.connect = <").Append(mp).Append("/normal.outputs:rgb>\n");
			}
			if (em.CutoutFile == null && m.Transmission > 0.001)
			{
				s.Append("                float inputs:opacity = ").Append(F(Math.Round(1.0 - 0.85 * m.Transmission, 4))).Append('\n');
			}
			s.Append("                float inputs:ior = ").Append(F(Math.Round(Math.Max(1.0, m.Ior), 4))).Append('\n');
			if (!m.Emission.IsBlack)
			{
				double mx = Math.Max(1.0, m.Emission.Max);
				s.Append("                color3f inputs:emissiveColor = (").Append(F(Math.Round(m.Emission.R / mx, 4))).Append(", ").Append(F(Math.Round(m.Emission.G / mx, 4))).Append(", ").Append(F(Math.Round(m.Emission.B / mx, 4))).Append(")\n");
			}
			s.Append("                int inputs:useSpecularWorkflow = 0\n                token outputs:surface\n            }\n        }\n");
		}
		s.Append("    }\n");
		// prototypes
		s.Append("    def Scope \"Prototypes\"\n    {\n        token visibility = \"invisible\"\n");
		for (int k = 0; k < plan.Meshes.Count; k++)
		{
			ExportMeshPlan mp = plan.Meshes[k];
			SceneMesh m = mp.Mesh;
			int nv = m.VertexCount;
			float[] nrm = m.EnsureNormals();
			s.Append("        def Xform \"mesh_").Append(k.ToString(CultureInfo.InvariantCulture)).Append("\"\n        {\n            def Mesh \"geo\" (\n                prepend apiSchemas = [\"MaterialBindingAPI\"]\n            )\n            {\n");
			s.Append("                uniform bool doubleSided = true\n                uniform token subdivisionScheme = \"none\"\n");
			s.Append("                int[] faceVertexCounts = [");
			for (int t = 0; t < m.TriangleCount; t++)
			{
				s.Append(t > 0 ? ", 3" : "3");
			}
			s.Append("]\n                int[] faceVertexIndices = [");
			for (int i = 0; i < m.Indices.Length; i++)
			{
				s.Append(i > 0 ? ", " : "").Append(m.Indices[i].ToString(CultureInfo.InvariantCulture));
			}
			s.Append("]\n                point3f[] points = [");
			for (int i = 0; i < nv; i++)
			{
				s.Append(i > 0 ? ", (" : "(").Append(F(m.Pos[3 * i])).Append(", ").Append(F(m.Pos[3 * i + 1])).Append(", ").Append(F(m.Pos[3 * i + 2])).Append(')');
			}
			s.Append("]\n                normal3f[] normals = [");
			for (int i = 0; i < nv; i++)
			{
				s.Append(i > 0 ? ", (" : "(").Append(F(Math.Round(nrm[3 * i], 5))).Append(", ").Append(F(Math.Round(nrm[3 * i + 1], 5))).Append(", ").Append(F(Math.Round(nrm[3 * i + 2], 5))).Append(')');
			}
			s.Append("] (\n                    interpolation = \"vertex\"\n                )\n");
			if (m.Uv != null)
			{
				s.Append("                texCoord2f[] primvars:st = [");
				for (int i = 0; i < nv; i++)
				{
					s.Append(i > 0 ? ", (" : "(").Append(F(m.Uv[2 * i])).Append(", ").Append(F(m.Uv[2 * i + 1])).Append(')');
				}
				s.Append("] (\n                    interpolation = \"vertex\"\n                )\n");
			}
			if (mp.Primitives.Count == 1)
			{
				s.Append("                rel material:binding = </World/Materials/").Append(Id(assets.Materials[mp.Primitives[0].Material].Name, mp.Primitives[0].Material)).Append(">\n");
			}
			else
			{
				// the faces of each primitive are listed by their position in the triangle list
				for (int pi = 0; pi < mp.Primitives.Count; pi++)
				{
					ExportPrimitive prim = mp.Primitives[pi];
					s.Append("                def GeomSubset \"sub").Append(pi.ToString(CultureInfo.InvariantCulture)).Append("\" (\n                    prepend apiSchemas = [\"MaterialBindingAPI\"]\n                )\n                {\n                    uniform token elementType = \"face\"\n                    uniform token familyName = \"materialBind\"\n                    int[] indices = [");
					for (int i = 0; i < prim.Triangles.Count; i++)
					{
						s.Append(i > 0 ? ", " : "").Append(prim.Triangles[i].ToString(CultureInfo.InvariantCulture));
					}
					s.Append("]\n                    rel material:binding = </World/Materials/").Append(Id(assets.Materials[prim.Material].Name, prim.Material)).Append(">\n                }\n");
				}
			}
			s.Append("            }\n        }\n");
		}
		s.Append("    }\n");
		// instances
		s.Append("    def Scope \"Scene\"\n    {\n");
		int n = 0;
		foreach (SceneInstance inst in scene.Instances)
		{
			if (inst.Mesh < 0 || inst.Mesh >= plan.MeshSlot.Length || plan.MeshSlot[inst.Mesh] < 0)
			{
				continue;
			}
			s.Append("        def Xform \"i").Append(n.ToString(CultureInfo.InvariantCulture)).Append("\" (\n            instanceable = true\n            prepend references = </World/Prototypes/mesh_").Append(plan.MeshSlot[inst.Mesh].ToString(CultureInfo.InvariantCulture)).Append(">\n            customData = { string name = ").Append(Str(string.IsNullOrEmpty(inst.Name) ? scene.Meshes[inst.Mesh].Name : inst.Name)).Append(" }\n        )\n        {\n");
			if (!inst.Transform.IsIdentity)
			{
				s.Append("            matrix4d xformOp:transform = ").Append(MatrixOf(inst.Transform)).Append("\n            uniform token[] xformOpOrder = [\"xformOp:transform\"]\n");
			}
			s.Append("        }\n");
			n++;
		}
		s.Append("    }\n");
		if (opt.IncludeSun && !sky.IsUniform)
		{
			Col c = sky.HasSun ? sky.SunIrradiance / Math.Max(1e-9, sky.SunIrradiance.Max) : Col.White;
			s.Append("    def DistantLight \"Sun\"\n    {\n        float inputs:intensity = ").Append(F(Math.Round(sky.SunIrradiance.Luma / 100.0, 3))).Append("\n        color3f inputs:color = (").Append(F(Math.Round(c.R, 4))).Append(", ").Append(F(Math.Round(c.G, 4))).Append(", ").Append(F(Math.Round(c.B, 4))).Append(")\n        float inputs:angle = 0.5333\n");
			if (opt.SunPath.Count >= 2)
			{
				s.Append("        matrix4d xformOp:transform.timeSamples = {\n");
				foreach (SunKey k in opt.SunPath)
				{
					s.Append("            ").Append(F(Math.Round(k.Seconds * fps))).Append(": ").Append(SunMatrix(k.Direction)).Append(",\n");
				}
				s.Append("        }\n");
			}
			else
			{
				s.Append("        matrix4d xformOp:transform = ").Append(SunMatrix(scene.SunDirection)).Append('\n');
			}
			s.Append("        uniform token[] xformOpOrder = [\"xformOp:transform\"]\n    }\n");
		}
		if (opt.IncludeCamera && scene.Camera.Problem() == null)
		{
			RenderCamera cam = scene.Camera;
			double vap = 20.25;
			double focal = vap * 0.5 / Math.Tan(cam.FovDeg * Rm.DegToRad * 0.5);
			s.Append("    def Camera \"Camera\"\n    {\n        token projection = \"").Append(cam.Kind == CameraKind.Orthographic ? "orthographic" : "perspective").Append("\"\n        float focalLength = ").Append(F(Math.Round(focal, 4))).Append("\n        float horizontalAperture = 36\n        float verticalAperture = ").Append(F(vap)).Append("\n        float2 clippingRange = (0.1, ").Append(F(Math.Max(1000.0, (cam.Eye - cam.Target).Length * 40.0))).Append(")\n");
			if (opt.CameraPath.Count >= 2)
			{
				s.Append("        matrix4d xformOp:transform.timeSamples = {\n");
				foreach (CameraKey k in opt.CameraPath)
				{
					s.Append("            ").Append(F(Math.Round(k.Seconds * fps))).Append(": ").Append(CameraMatrix(k.Camera)).Append(",\n");
				}
				s.Append("        }\n");
			}
			else
			{
				s.Append("        matrix4d xformOp:transform = ").Append(CameraMatrix(cam)).Append('\n');
			}
			s.Append("        uniform token[] xformOpOrder = [\"xformOp:transform\"]\n    }\n");
		}
		s.Append("}\n");
		return new UsdResult { Usda = s.ToString(), Images = assets.Images, Triangles = plan.InstancedTriangles, Materials = assets.Materials.Count };
	}

	private static double SrgbEnc(double lin)
	{
		return Rm.LinearToSrgb(lin);
	}

	private static void AddTexture(StringBuilder s, string name, string file, string materialPath, bool colour, string space, bool normalMap = false)
	{
		s.Append("            def Shader \"").Append(name).Append("\"\n            {\n                uniform token info:id = \"UsdUVTexture\"\n                asset inputs:file = @").Append(file).Append("@\n                float2 inputs:st.connect = <").Append(materialPath).Append("/stReader.outputs:result>\n                token inputs:wrapS = \"repeat\"\n                token inputs:wrapT = \"repeat\"\n                token inputs:sourceColorSpace = \"").Append(space).Append("\"\n");
		if (normalMap)
		{
			s.Append("                float4 inputs:scale = (2, 2, 2, 1)\n                float4 inputs:bias = (-1, -1, -1, 0)\n");
		}
		s.Append("                float3 outputs:rgb\n                float outputs:r\n                float outputs:g\n                float outputs:b\n                float outputs:a\n            }\n");
	}

	/// <summary>The USDZ package of a scene: scene.usda first, then the images (textures/...), stored and aligned.</summary>
	public static byte[] BuildPackage(RenderScene scene, UsdOptions opt, out UsdResult result)
	{
		result = Build(scene, opt, false);
		List<KeyValuePair<string, byte[]>> files = new List<KeyValuePair<string, byte[]>>();
		files.Add(new KeyValuePair<string, byte[]>("scene.usda", Encoding.UTF8.GetBytes(result.Usda)));
		foreach (KeyValuePair<string, byte[]> img in result.Images)
		{
			files.Add(img);
		}
		return ZipStore.Write(files, true);
	}

	/// <summary>Writes a .usda (with a textures folder next to it) or a .usdz; checks the text first. Returns the files written.</summary>
	public static IReadOnlyList<string> Write(RenderScene scene, string path, UsdOptions opt)
	{
		bool pack = path.EndsWith(".usdz", StringComparison.OrdinalIgnoreCase);
		List<string> files = new List<string>();
		string dir = Path.GetDirectoryName(Path.GetFullPath(path));
		Directory.CreateDirectory(dir);
		if (pack)
		{
			byte[] zip = BuildPackage(scene, opt, out UsdResult r);
			string problem = UsdCheck.CheckPackage(zip);
			if (problem != null)
			{
				throw new Terra.Core.TerraException(RenderMessages.E1083(Path.GetFileName(path), problem));
			}
			File.WriteAllBytes(path, zip);
			files.Add(path);
			return files;
		}
		UsdOptions o = opt;
		string folder = Path.GetFileNameWithoutExtension(path) + "_usd_textures";
		if (o.TextureFolder != folder)
		{
			o = new UsdOptions { IncludeSun = opt.IncludeSun, IncludeCamera = opt.IncludeCamera, FramesPerSecond = opt.FramesPerSecond, TextureFolder = folder };
			o.CameraPath.AddRange(opt.CameraPath);
			o.SunPath.AddRange(opt.SunPath);
		}
		UsdResult res = Build(scene, o, true);
		string bad = UsdCheck.Check(res.Usda, res.Images.Keys);
		if (bad != null)
		{
			throw new Terra.Core.TerraException(RenderMessages.E1083(Path.GetFileName(path), bad));
		}
		File.WriteAllText(path, res.Usda, new UTF8Encoding(false));
		files.Add(path);
		foreach (KeyValuePair<string, byte[]> img in res.Images)
		{
			string p = Path.Combine(dir, img.Key.Replace('/', Path.DirectorySeparatorChar));
			Directory.CreateDirectory(Path.GetDirectoryName(p));
			File.WriteAllBytes(p, img.Value);
			files.Add(p);
		}
		return files;
	}
}
