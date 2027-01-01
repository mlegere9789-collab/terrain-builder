using System;
using System.Collections.Generic;

namespace Terra.Render;

/// <summary>What a mesh of the scene stands for; the level-of-detail planner and the look use it.</summary>
public enum SceneKind
{
	Terrain,
	Building,
	Tree,
	Lawn,
	Water,
	Figure,
	Other,
}

/// <summary>A leaf-shaped cut-out: where the mask is below one half the surface is not there.</summary>
public enum CutoutKind
{
	None,
	BroadLeaf,
	Needle,
	Frond,
}

/// <summary>A texture of the scene: 8-bit grey (1), RGB (3) or RGBA (4) rows from the top, not mip-mapped.</summary>
public sealed class SceneTexture
{
	public string Name { get; set; } = "";

	public int Width { get; set; }

	public int Height { get; set; }

	public int Channels { get; set; }

	public byte[] Data { get; set; }

	/// <summary>True when the bytes are sRGB colour, false for data such as normals and roughness.</summary>
	public bool Srgb { get; set; }

	public long Bytes => Data == null ? 0L : Data.LongLength;
}

/// <summary>A physically based material: the metallic-roughness model of glTF with transmission, sheen and diffuse transmission added.</summary>
public sealed class SceneMaterial
{
	public string Name { get; set; } = "material";

	/// <summary>The id of the Terrain Builder material (library id) this was made from; empty for plain colours.</summary>
	public string TerraId { get; set; } = "";

	/// <summary>Base colour in linear light; multiplies the albedo texture.</summary>
	public Col BaseColor { get; set; } = new Col(0.5);

	public double Metallic { get; set; }

	public double Roughness { get; set; } = 0.7;

	/// <summary>Share of the light that goes through (0 opaque, 1 clear glass).</summary>
	public double Transmission { get; set; }

	public double Ior { get; set; } = 1.5;

	/// <summary>A single sheet of glass or water (the ray passes straight through) rather than a solid.</summary>
	public bool Thin { get; set; } = true;

	/// <summary>Light emitted by the surface in W/(m2 sr).</summary>
	public Col Emission { get; set; } = Col.Black;

	/// <summary>Strength of the soft grazing-angle sheen of cloth, grass and leaves (0 to 1).</summary>
	public double Sheen { get; set; }

	public Col SheenColor { get; set; } = Col.White;

	public double SheenRoughness { get; set; } = 0.5;

	/// <summary>Share of the light that shines through a thin leaf or blade (0 to 1); the colour is the base colour.</summary>
	public double DiffuseTransmission { get; set; }

	/// <summary>How strongly the normal map bends the surface (1 as designed).</summary>
	public double NormalScale { get; set; } = 1.0;

	public int AlbedoTexture { get; set; } = -1;

	public int NormalTexture { get; set; } = -1;

	public int RoughnessTexture { get; set; } = -1;

	public CutoutKind Cutout { get; set; }

	/// <summary>Real-world size in metres of one repeat of the textures (informational).</summary>
	public double TileMetres { get; set; } = 1.0;

	/// <summary>False for materials that never carry snow (water, glass, tree bark under cover ...).</summary>
	public bool CanSnow { get; set; } = true;

	/// <summary>Role in the seasonal look: ground cover changes colour with the season.</summary>
	public bool SeasonalGround { get; set; }

	/// <summary>The colour before any seasonal tint, kept so that a tint can be applied again for another date.</summary>
	public Col? Untinted { get; set; }

	public SceneMaterial Clone()
	{
		return (SceneMaterial)MemberwiseClone();
	}

	public bool IsTransmissive => Transmission > 0.001;
}

/// <summary>An indexed triangle mesh with a material per triangle. Positions are in metres in the local frame of the mesh.</summary>
public sealed class SceneMesh
{
	public string Name { get; set; } = "mesh";

	public SceneKind Kind { get; set; } = SceneKind.Other;

	public float[] Pos { get; set; } = new float[0];

	/// <summary>Unit vertex normals, or null to compute them.</summary>
	public float[] Normals { get; set; }

	/// <summary>Texture coordinates (u, v) per vertex, or null.</summary>
	public float[] Uv { get; set; }

	public int[] Indices { get; set; } = new int[0];

	/// <summary>Material index per triangle.</summary>
	public int[] TriMaterial { get; set; } = new int[0];

	/// <summary>Snow cover 0..1 per vertex, or null for none.</summary>
	public float[] Snow { get; set; }

	/// <summary>A backdrop such as the far ground: drawn and lit, but ignored when the size of the scene is measured (views, level of detail).</summary>
	public bool Backdrop { get; set; }

	/// <summary>The level of detail this mesh stands for (0 full).</summary>
	public int Lod { get; set; }

	public int VertexCount => Pos.Length / 3;

	public int TriangleCount => Indices.Length / 3;

	/// <summary>Creates a mesh with one material for every triangle.</summary>
	public static SceneMesh Create(string name, SceneKind kind, float[] pos, int[] idx, int material)
	{
		SceneMesh m = new SceneMesh { Name = name, Kind = kind, Pos = pos, Indices = idx };
		m.TriMaterial = new int[idx.Length / 3];
		for (int i = 0; i < m.TriMaterial.Length; i++)
		{
			m.TriMaterial[i] = material;
		}
		return m;
	}

	/// <summary>Unit normals per vertex from the area-weighted face normals (used when none are given).</summary>
	public float[] ComputeNormals()
	{
		double[] acc = new double[Pos.Length];
		for (int t = 0; t < TriangleCount; t++)
		{
			int a = Indices[3 * t] * 3, b = Indices[3 * t + 1] * 3, c = Indices[3 * t + 2] * 3;
			double ux = Pos[b] - Pos[a], uy = Pos[b + 1] - Pos[a + 1], uz = Pos[b + 2] - Pos[a + 2];
			double vx = Pos[c] - Pos[a], vy = Pos[c + 1] - Pos[a + 1], vz = Pos[c + 2] - Pos[a + 2];
			double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
			acc[a] += nx;
			acc[a + 1] += ny;
			acc[a + 2] += nz;
			acc[b] += nx;
			acc[b + 1] += ny;
			acc[b + 2] += nz;
			acc[c] += nx;
			acc[c + 1] += ny;
			acc[c + 2] += nz;
		}
		float[] n = new float[Pos.Length];
		for (int i = 0; i < n.Length; i += 3)
		{
			double l = Math.Sqrt(acc[i] * acc[i] + acc[i + 1] * acc[i + 1] + acc[i + 2] * acc[i + 2]);
			if (l > 0.0)
			{
				n[i] = (float)(acc[i] / l);
				n[i + 1] = (float)(acc[i + 1] / l);
				n[i + 2] = (float)(acc[i + 2] / l);
			}
			else
			{
				n[i + 2] = 1f;
			}
		}
		return n;
	}

	public float[] EnsureNormals()
	{
		if (Normals == null || Normals.Length != Pos.Length)
		{
			Normals = ComputeNormals();
		}
		return Normals;
	}

	/// <summary>Bounding box of the vertices.</summary>
	public void Bounds(out V3 min, out V3 max)
	{
		double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
		for (int i = 0; i < Pos.Length; i += 3)
		{
			x0 = Math.Min(x0, Pos[i]);
			y0 = Math.Min(y0, Pos[i + 1]);
			z0 = Math.Min(z0, Pos[i + 2]);
			x1 = Math.Max(x1, Pos[i]);
			y1 = Math.Max(y1, Pos[i + 1]);
			z1 = Math.Max(z1, Pos[i + 2]);
		}
		if (Pos.Length == 0)
		{
			x0 = y0 = z0 = x1 = y1 = z1 = 0.0;
		}
		min = new V3(x0, y0, z0);
		max = new V3(x1, y1, z1);
	}

	public double SurfaceArea()
	{
		double s = 0;
		for (int t = 0; t < TriangleCount; t++)
		{
			int a = Indices[3 * t] * 3, b = Indices[3 * t + 1] * 3, c = Indices[3 * t + 2] * 3;
			double ux = Pos[b] - Pos[a], uy = Pos[b + 1] - Pos[a + 1], uz = Pos[b + 2] - Pos[a + 2];
			double vx = Pos[c] - Pos[a], vy = Pos[c + 1] - Pos[a + 1], vz = Pos[c + 2] - Pos[a + 2];
			double nx = uy * vz - uz * vy, ny = uz * vx - ux * vz, nz = ux * vy - uy * vx;
			s += 0.5 * Math.Sqrt(nx * nx + ny * ny + nz * nz);
		}
		return s;
	}

	/// <summary>A copy that shares the vertex data but has its own object, so that the snow array can be replaced without touching the original.</summary>
	public SceneMesh ShallowCopy()
	{
		return (SceneMesh)MemberwiseClone();
	}

	public SceneMesh Clone()
	{
		SceneMesh m = (SceneMesh)MemberwiseClone();
		m.Pos = (float[])Pos.Clone();
		m.Normals = Normals == null ? null : (float[])Normals.Clone();
		m.Uv = Uv == null ? null : (float[])Uv.Clone();
		m.Indices = (int[])Indices.Clone();
		m.TriMaterial = (int[])TriMaterial.Clone();
		m.Snow = Snow == null ? null : (float[])Snow.Clone();
		return m;
	}
}

/// <summary>One placement of a mesh in the world (trees and blocks repeat one mesh many times).</summary>
public sealed class SceneInstance
{
	public int Mesh { get; set; }

	public Mat4 Transform { get; set; } = Mat4.Identity;

	public string Name { get; set; } = "";

	/// <summary>Where it came from: a Rhino object id, a city object id, a flora record id.</summary>
	public string Source { get; set; } = "";
}

/// <summary>How the picture is taken.</summary>
public enum CameraKind
{
	Perspective,
	Orthographic,
	/// <summary>A 360 by 180 degree equirectangular panorama from the eye point.</summary>
	Panorama,
}

public sealed class RenderCamera
{
	public CameraKind Kind { get; set; }

	public V3 Eye { get; set; } = new V3(0, -10, 5);

	public V3 Target { get; set; } = V3.Zero;

	public V3 Up { get; set; } = V3.UnitZ;

	/// <summary>Vertical field of view in degrees (perspective).</summary>
	public double FovDeg { get; set; } = 50.0;

	/// <summary>Height of the view in metres (orthographic).</summary>
	public double OrthoHeight { get; set; } = 100.0;

	/// <summary>Radius of the lens in metres for depth of field; 0 gives a perfectly sharp picture.</summary>
	public double LensRadius { get; set; }

	/// <summary>Distance of the sharp plane in metres; 0 uses the distance to the target.</summary>
	public double FocusDistance { get; set; }

	public RenderCamera Clone()
	{
		return (RenderCamera)MemberwiseClone();
	}

	/// <summary>Null when the camera is usable, otherwise why not.</summary>
	public string Problem()
	{
		if (!Eye.IsFinite || !Target.IsFinite || !Up.IsFinite)
		{
			return "the camera position is not a number";
		}
		V3 d = Target - Eye;
		if (Kind != CameraKind.Panorama)
		{
			if (d.Length < 1e-6)
			{
				return "the camera and its target are at the same place";
			}
			V3 c = V3.Cross(d.Unit(), Up.Unit());
			if (c.Length < 1e-6)
			{
				return "the camera looks along its up direction";
			}
		}
		if (Kind == CameraKind.Perspective && !(FovDeg > 1.0 && FovDeg < 170.0))
		{
			return "the field of view must be between 1 and 170 degrees";
		}
		if (Kind == CameraKind.Orthographic && !(OrthoHeight > 0.0))
		{
			return "the height of the orthographic view must be positive";
		}
		return null;
	}
}

/// <summary>Where and when: what the sun position was computed from, kept with the scene for the reports and the exported files.</summary>
public sealed class ScenePlace
{
	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public double ElevationM { get; set; }

	public string TimeZone { get; set; } = "";

	/// <summary>Local wall-clock date and time of the picture.</summary>
	public DateTime Local { get; set; } = new DateTime(2026, 6, 21, 12, 0, 0);

	public double SunAzimuthDeg { get; set; }

	public double SunElevationDeg { get; set; }

	/// <summary>True when the place was not given and a neutral place was used.</summary>
	public bool Assumed { get; set; }

	/// <summary>When the picture is lit by the moon: where the Moon stands (azimuth clockwise from north, geometric elevation) and the lit share of its disc; otherwise zero.</summary>
	public double MoonAzimuthDeg { get; set; }

	public double MoonElevationDeg { get; set; }

	public double MoonIlluminatedFraction { get; set; }

	/// <summary>Where the place came from: "typed" (latitude and longitude given) or "model" (found from the coordinate system of the model).</summary>
	public string Basis { get; set; } = "typed";
}

/// <summary>Everything a picture or a file needs: geometry, materials, textures, place, sky, camera.</summary>
public sealed class RenderScene
{
	public string Name { get; set; } = "Terrain scene";

	public List<SceneMaterial> Materials { get; } = new List<SceneMaterial>();

	public List<SceneTexture> Textures { get; } = new List<SceneTexture>();

	public List<SceneMesh> Meshes { get; } = new List<SceneMesh>();

	public List<SceneInstance> Instances { get; } = new List<SceneInstance>();

	public ScenePlace Place { get; set; } = new ScenePlace();

	public SkySettings Sky { get; set; } = new SkySettings();

	/// <summary>Direction towards the sun in scene coordinates (unit).</summary>
	public V3 SunDirection { get; set; } = new V3(0, 0.5, 0.8660254037844386);

	/// <summary>Counter-clockwise angle in degrees from the scene +Y axis to true north.</summary>
	public double NorthAngleDeg { get; set; }

	public RenderCamera Camera { get; set; } = new RenderCamera();

	/// <summary>Exposure compensation in stops added to the automatic exposure.</summary>
	public double ExposureEv { get; set; }

	/// <summary>White balance, bloom and vignette of the picture.</summary>
	public PictureEffects Effects { get; set; } = new PictureEffects();

	/// <summary>A new scene object that shares the meshes, materials and textures but has its own camera, sky, sun and place (cheap; used by animations).</summary>
	public RenderScene ShallowCopy()
	{
		RenderScene c = new RenderScene { Name = Name, Place = Place, Sky = Sky.Clone(), SunDirection = SunDirection, NorthAngleDeg = NorthAngleDeg, Camera = Camera.Clone(), ExposureEv = ExposureEv, Effects = Effects.Clone() };
		c.Materials.AddRange(Materials);
		c.Textures.AddRange(Textures);
		c.Meshes.AddRange(Meshes);
		c.Instances.AddRange(Instances);
		return c;
	}

	public int AddMaterial(SceneMaterial m)
	{
		Materials.Add(m);
		return Materials.Count - 1;
	}

	public int AddTexture(SceneTexture t)
	{
		Textures.Add(t);
		return Textures.Count - 1;
	}

	public int AddMesh(SceneMesh m)
	{
		Meshes.Add(m);
		return Meshes.Count - 1;
	}

	public SceneInstance AddInstance(int mesh, Mat4 xf, string name = "", string source = "")
	{
		SceneInstance i = new SceneInstance { Mesh = mesh, Transform = xf ?? Mat4.Identity, Name = name, Source = source };
		Instances.Add(i);
		return i;
	}

	/// <summary>Adds a mesh and one instance at the identity.</summary>
	public SceneInstance AddObject(SceneMesh m, string name = "", string source = "")
	{
		return AddInstance(AddMesh(m), Mat4.Identity, string.IsNullOrEmpty(name) ? m.Name : name, source);
	}

	public long TriangleCount
	{
		get
		{
			long n = 0;
			foreach (SceneInstance i in Instances)
			{
				n += Meshes[i.Mesh].TriangleCount;
			}
			return n;
		}
	}

	public long TextureBytes
	{
		get
		{
			long n = 0;
			foreach (SceneTexture t in Textures)
			{
				n += t.Bytes;
			}
			return n;
		}
	}

	/// <summary>World bounding box of all instances; a unit box at the origin for an empty scene.</summary>
	public void Bounds(out V3 min, out V3 max)
	{
		double x0 = double.MaxValue, y0 = double.MaxValue, z0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue, z1 = double.MinValue;
		bool any = false;
		foreach (SceneInstance inst in Instances)
		{
			SceneMesh m = Meshes[inst.Mesh];
			if (m.VertexCount == 0 || m.Backdrop)
			{
				continue;
			}
			m.Bounds(out V3 a, out V3 b);
			for (int k = 0; k < 8; k++)
			{
				V3 c = new V3((k & 1) == 0 ? a.X : b.X, (k & 2) == 0 ? a.Y : b.Y, (k & 4) == 0 ? a.Z : b.Z);
				V3 w = inst.Transform.Point(c);
				x0 = Math.Min(x0, w.X);
				y0 = Math.Min(y0, w.Y);
				z0 = Math.Min(z0, w.Z);
				x1 = Math.Max(x1, w.X);
				y1 = Math.Max(y1, w.Y);
				z1 = Math.Max(z1, w.Z);
				any = true;
			}
		}
		if (!any)
		{
			min = new V3(-0.5, -0.5, -0.5);
			max = new V3(0.5, 0.5, 0.5);
			return;
		}
		min = new V3(x0, y0, z0);
		max = new V3(x1, y1, z1);
	}

	/// <summary>The sky and sun of this scene.</summary>
	public SkyModel BuildSky()
	{
		return new SkyModel(SunDirection, Sky);
	}
}
