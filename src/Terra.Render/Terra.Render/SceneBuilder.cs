using System;
using System.Collections.Generic;
using System.Globalization;
using Cy = Terra.City;
using Fl = Terra.Flora;
using Fg = Terra.Figures;
using Mat = Terra.Materials;

namespace Terra.Render;

/// <summary>What the buildings of a city model look like.</summary>
public sealed class CityLook
{
	/// <summary>Library id of the wall material, or empty to pick one per building from its id.</summary>
	public string Walls { get; set; } = "";

	public string Roofs { get; set; } = "";

	/// <summary>Add glass panes to the walls of buildings.</summary>
	public bool Windows { get; set; } = true;

	/// <summary>Drop the floor faces (they are never seen).</summary>
	public bool SkipFloors { get; set; } = true;

	public static readonly string[] WallChoices = { "plaster-white", "brick-red", "brick-yellow", "plaster-ochre", "concrete-smooth", "brick-brown", "stone-ashlar", "plaster-grey" };

	public static readonly string[] SlopedRoofChoices = { "roof-clay-tiles", "roof-slate", "roof-concrete-tiles", "roof-shingle", "roof-clay-plain", "roof-metal-seam" };

	public static readonly string[] FlatRoofChoices = { "roof-membrane", "roof-gravel", "roof-green" };
}

/// <summary>Builds scene meshes from the other modules: plain meshes with library materials, city models, trees, lawns, people and animals. Everything is in metres, Z up.</summary>
public sealed class SceneBuilder
{
	private readonly Dictionary<string, int> _treeMeshes = new Dictionary<string, int>(StringComparer.Ordinal);

	public RenderScene Scene { get; }

	public MaterialBank Bank { get; }

	public SceneBuilder(RenderScene scene, int textureSize = 512, bool textures = true)
	{
		Scene = scene;
		Bank = new MaterialBank(scene) { TextureSize = textureSize, UseTextures = textures };
	}

	/// <summary>Adds a triangle mesh (packed x, y, z in metres and index triples) with one library material mapped by the material planner (planar, box or wrap, with the real tile size).</summary>
	public SceneInstance AddMesh(string name, SceneKind kind, double[] xyz, int[] tri, string materialId, Mat.MaterialStyle style = null, Mat4 xf = null, string source = "")
	{
		if (xyz == null || tri == null || tri.Length < 3)
		{
			throw new ArgumentException("A mesh needs vertices and triangles.");
		}
		Mat.MaterialPlacement place = Mat.MaterialService.Prepare(xyz, tri, new Mat.MaterialRequest { MaterialId = materialId, Style = style ?? new Mat.MaterialStyle(), ObjectKey = name, UnitsPerMetre = 1.0 });
		int mi = Bank.FromLibrary(place.Material.Id, place.Style);
		SceneMesh m = new SceneMesh { Name = name, Kind = kind };
		m.Pos = new float[xyz.Length];
		for (int i = 0; i < xyz.Length; i++)
		{
			m.Pos[i] = (float)xyz[i];
		}
		m.Indices = (int[])tri.Clone();
		m.TriMaterial = new int[tri.Length / 3];
		for (int i = 0; i < m.TriMaterial.Length; i++)
		{
			m.TriMaterial[i] = mi;
		}
		double[] nrm = ToDoubleNormals(m.ComputeNormals());
		double[] uv = place.Plan.VertexUvs(xyz, nrm);
		m.Uv = new float[uv.Length];
		for (int i = 0; i < uv.Length; i++)
		{
			m.Uv[i] = (float)uv[i];
		}
		return Scene.AddInstance(Scene.AddMesh(m), xf ?? Mat4.Identity, name, source);
	}

	private static double[] ToDoubleNormals(float[] n)
	{
		double[] d = new double[n.Length];
		for (int i = 0; i < n.Length; i++)
		{
			d[i] = n[i];
		}
		return d;
	}

	/// <summary>The mean linear colour of a material as it looks: the base colour times the average of its colour texture, if it has one.</summary>
	public static Col AverageColour(RenderScene scene, SceneMaterial m)
	{
		Col c = m.BaseColor;
		if (m.AlbedoTexture >= 0 && m.AlbedoTexture < scene.Textures.Count)
		{
			SceneTexture t = scene.Textures[m.AlbedoTexture];
			double r = 0, g = 0, bl = 0;
			int pixels = t.Width * t.Height;
			int n = Math.Max(1, pixels / 64);
			for (int i = 0; i < n; i++)
			{
				int p = (i * 64 % pixels) * t.Channels;
				r += Rm.SrgbToLinear(t.Data[p] / 255.0);
				g += Rm.SrgbToLinear(t.Data[p + 1] / 255.0);
				bl += Rm.SrgbToLinear(t.Data[p + 2] / 255.0);
			}
			c = new Col(c.R * r / n, c.G * g / n, c.B * bl / n);
		}
		return c;
	}

	/// <summary>A very large flat ground (a few kilometres across) just below z, so that the land seems to go on to the horizon. It has the average colour of the library material and carries snow and the seasonal tint like the terrain.</summary>
	public SceneInstance AddGroundPlane(double z, double halfSizeMetres, string materialId = "grass-lawn")
	{
		int tm = Bank.FromLibrary(materialId);
		Mat.PbrMaterial pm = Mat.MaterialLibrary.Get(materialId);
		Col average = AverageColour(Scene, Scene.Materials[tm]);
		string key = "ground-plane:" + pm.Id + ":" + (Bank.UseTextures ? "t" : "f");
		int mi = Bank.Custom(key, () => new SceneMaterial { Name = "far-ground", TerraId = pm.Id, BaseColor = average, Roughness = Scene.Materials[tm].Roughness, Sheen = Scene.Materials[tm].Sheen, SheenColor = Scene.Materials[tm].SheenColor, SheenRoughness = Scene.Materials[tm].SheenRoughness, SeasonalGround = materialId.StartsWith("grass-", StringComparison.Ordinal) });
		SceneMesh m = Prims.Quad("far-ground", -halfSizeMetres, -halfSizeMetres, halfSizeMetres, halfSizeMetres, z, mi, SceneKind.Terrain);
		m.Uv = null;
		m.Backdrop = true;
		return Scene.AddObject(m, "far ground");
	}

	/// <summary>A terrain grid (nx by ny cells) from a height function, mapped with the given ground material.</summary>
	public SceneInstance AddTerrain(string name, double x0, double y0, double cell, int nx, int ny, Func<double, double, double> height, string materialId = "grass-lawn", Mat.MaterialStyle style = null)
	{
		int mi = Bank.FromLibrary(materialId, style);
		SceneMesh m = Prims.HeightField(name, x0, y0, cell, nx, ny, height, mi, SceneKind.Terrain);
		return Scene.AddObject(m, name);
	}

	/// <summary>Adds a terrain from a regular grid of heights (row-major, row 0 at y0).</summary>
	public SceneInstance AddTerrainGrid(string name, double x0, double y0, double cell, int columns, int rows, double[] z, string materialId = "grass-lawn", Mat.MaterialStyle style = null)
	{
		if (columns < 2 || rows < 2 || z.Length < columns * rows)
		{
			throw new ArgumentException("The height grid needs at least 2 by 2 values.");
		}
		return AddTerrain(name, x0, y0, cell, columns - 1, rows - 1, (x, y) =>
		{
			int i = Math.Max(0, Math.Min(columns - 1, (int)Math.Round((x - x0) / cell)));
			int j = Math.Max(0, Math.Min(rows - 1, (int)Math.Round((y - y0) / cell)));
			return z[j * columns + i];
		}, materialId, style);
	}

	private static int Pick(string id, int n)
	{
		int h = 17;
		foreach (char c in id ?? "")
		{
			h = unchecked(h * 31 + c);
		}
		return (int)((uint)h % (uint)n);
	}

	/// <summary>Adds every object of a city model as one mesh per building, with walls, roofs and (optionally) windows. The offsets move the model into the scene frame.</summary>
	public int AddCity(Cy.CityModel model, CityLook look, double dx = 0.0, double dy = 0.0, double dz = 0.0)
	{
		look = look ?? new CityLook();
		int count = 0;
		foreach (Cy.CityObject o in model.Objects)
		{
			Cy.CityMesh cm = Cy.RoofMesher.BuildSolid(o);
			if (cm.TriangleCount == 0)
			{
				continue;
			}
			string wallId, roofId;
			bool sloped = o.Roof != null && o.Roof.Type != Cy.RoofType.Flat;
			switch (o.Kind)
			{
				case Cy.CityKind.Wall:
					wallId = roofId = "concrete-rough";
					break;
				case Cy.CityKind.Fence:
					wallId = roofId = "wood-weathered";
					break;
				case Cy.CityKind.Bridge:
					wallId = roofId = "concrete-smooth";
					break;
				default:
					wallId = look.Walls.Length > 0 ? look.Walls : CityLook.WallChoices[Pick(o.Id, CityLook.WallChoices.Length)];
					roofId = look.Roofs.Length > 0 ? look.Roofs : (sloped ? CityLook.SlopedRoofChoices[Pick(o.Id + "r", CityLook.SlopedRoofChoices.Length)] : CityLook.FlatRoofChoices[Pick(o.Id + "r", CityLook.FlatRoofChoices.Length)]);
					break;
			}
			int wallM = Bank.FromLibrary(wallId);
			int roofM = Bank.FromLibrary(roofId);
			int floorM = wallM;
			double tileWall = Scene.Materials[wallM].TileMetres, tileRoof = Scene.Materials[roofM].TileMetres;
			List<float> pos = new List<float>();
			List<float> uv = new List<float>();
			List<int> idx = new List<int>();
			List<int> mats = new List<int>();
			for (int t = 0; t < cm.TriangleCount; t++)
			{
				byte surface = cm.Surface[t];
				if (surface == Cy.Sem.Floor && look.SkipFloors)
				{
					continue;
				}
				Cy.P3 a = cm.Vertex(cm.Tri[3 * t]), b = cm.Vertex(cm.Tri[3 * t + 1]), c = cm.Vertex(cm.Tri[3 * t + 2]);
				AddTri(pos, uv, idx, mats, new V3(a.X + dx, a.Y + dy, a.Z + dz), new V3(b.X + dx, b.Y + dy, b.Z + dz), new V3(c.X + dx, c.Y + dy, c.Z + dz), surface == Cy.Sem.Roof ? roofM : (surface == Cy.Sem.Wall ? wallM : floorM), surface == Cy.Sem.Roof ? tileRoof : tileWall);
			}
			if (idx.Count == 0)
			{
				continue;
			}
			if (look.Windows && (o.Kind == Cy.CityKind.Building || o.Kind == Cy.CityKind.Tower))
			{
				int glassM = Bank.Custom("window-glass", () => new SceneMaterial { Name = "window-glass", BaseColor = new Col(0.012, 0.02, 0.03), Roughness = 0.02, Ior = 1.52, CanSnow = false });
				AddWindows(o, pos, uv, idx, mats, glassM, dx, dy, dz);
			}
			SceneMesh m = new SceneMesh { Name = o.Id, Kind = SceneKind.Building, Pos = pos.ToArray(), Uv = uv.ToArray(), Indices = idx.ToArray(), TriMaterial = mats.ToArray() };
			Scene.AddObject(m, string.IsNullOrEmpty(o.Name) ? o.Id : o.Name, o.Id);
			count++;
		}
		return count;
	}

	private static void AddTri(List<float> pos, List<float> uv, List<int> idx, List<int> mats, V3 a, V3 b, V3 c, int material, double tileMetres)
	{
		V3 n = V3.Cross(b - a, c - a).Unit();
		if (n.LengthSquared < 0.5)
		{
			return;
		}
		V3 t = V3.Cross(n, V3.UnitZ);
		if (t.Length < 1e-6)
		{
			t = new V3(1, 0, 0);
		}
		t = t.Unit();
		V3 bt = V3.Cross(n, t);
		int baseIndex = pos.Count / 3;
		foreach (V3 p in new[] { a, b, c })
		{
			pos.Add((float)p.X);
			pos.Add((float)p.Y);
			pos.Add((float)p.Z);
			uv.Add((float)(V3.Dot(p, t) / tileMetres));
			uv.Add((float)(V3.Dot(p, bt) / tileMetres));
		}
		idx.Add(baseIndex);
		idx.Add(baseIndex + 1);
		idx.Add(baseIndex + 2);
		mats.Add(material);
	}

	private static void AddQuad(List<float> pos, List<float> uv, List<int> idx, List<int> mats, V3 p0, V3 p1, V3 p2, V3 p3, int material)
	{
		AddTri(pos, uv, idx, mats, p0, p1, p2, material, 1.0);
		AddTri(pos, uv, idx, mats, p0, p2, p3, material, 1.0);
	}

	private static void AddWindows(Cy.CityObject o, List<float> pos, List<float> uv, List<int> idx, List<int> mats, int glass, double dx, double dy, double dz)
	{
		double eave = o.EaveZ;
		double floors = Math.Floor((eave - o.BaseZ) / 3.0);
		if (floors < 1.0)
		{
			return;
		}
		bool ccw = Cy.Poly.SignedArea(o.Footprint.Outer) > 0.0;
		Cy.Pt[] ring = o.Footprint.Outer;
		for (int e = 0; e < ring.Length; e++)
		{
			Cy.Pt p = ring[e], q = ring[(e + 1) % ring.Length];
			double ex = q.X - p.X, ey = q.Y - p.Y;
			double len = Math.Sqrt(ex * ex + ey * ey);
			if (len < 2.4)
			{
				continue;
			}
			V3 along = new V3(ex / len, ey / len, 0.0);
			V3 outward = ccw ? new V3(along.Y, -along.X, 0.0) : new V3(-along.Y, along.X, 0.0);
			int cols = (int)Math.Floor((len - 0.8) / 2.6);
			if (cols < 1)
			{
				continue;
			}
			double margin = (len - cols * 2.6) * 0.5 + 0.7;
			for (int f = 0; f < (int)floors; f++)
			{
				double z0 = o.BaseZ + f * 3.0 + 0.9 + (f == 0 ? 0.5 : 0.0);
				for (int cIdx = 0; cIdx < cols; cIdx++)
				{
					double s0 = margin + cIdx * 2.6, s1 = s0 + 1.2;
					V3 b0 = new V3(p.X + along.X * s0 + dx, p.Y + along.Y * s0 + dy, z0 + dz) + outward * 0.03;
					V3 b1 = new V3(p.X + along.X * s1 + dx, p.Y + along.Y * s1 + dy, z0 + dz) + outward * 0.03;
					V3 up = new V3(0, 0, 1.4);
					AddQuad(pos, uv, idx, mats, b0, b1, b1 + up, b0 + up, glass);
				}
			}
		}
	}

	/// <summary>Library material ids used by the flora slots, seasonal colours come from the leaf state.</summary>
	private int FloraMaterial(Fl.Slot slot, Fl.TreeSpecies sp, Fl.LeafState st)
	{
		string key = "flora:" + slot + ":" + sp.Id + ":" + st.Key;
		return Bank.Custom(key, () =>
		{
			SceneMaterial m = new SceneMaterial { Name = sp.Id + "-" + slot.ToString().ToLowerInvariant() };
			switch (slot)
			{
				case Fl.Slot.Bark:
					m.BaseColor = Col.FromSrgbPacked(sp.Bark.Packed);
					m.Roughness = 0.95;
					break;
				case Fl.Slot.Leaf:
				case Fl.Slot.Needle:
					m.BaseColor = Col.FromSrgbPacked(st.LeafColour.Packed);
					m.Roughness = 0.55;
					m.DiffuseTransmission = 0.4;
					m.Sheen = 0.12;
					m.SheenColor = new Col(0.8, 0.9, 0.7);
					m.Cutout = slot == Fl.Slot.Needle || sp.Leaf == Fl.LeafKind.Needle || sp.Leaf == Fl.LeafKind.Scale ? CutoutKind.Needle : (sp.Leaf == Fl.LeafKind.Frond ? CutoutKind.Frond : CutoutKind.BroadLeaf);
					break;
				case Fl.Slot.Flower:
					m.BaseColor = Col.FromSrgbPacked(sp.FlowerColour.Packed);
					m.Roughness = 0.5;
					m.DiffuseTransmission = 0.3;
					break;
				case Fl.Slot.Fruit:
					m.BaseColor = Col.FromSrgbPacked(sp.FruitColour.Packed);
					m.Roughness = 0.35;
					break;
				case Fl.Slot.Grass:
					m.BaseColor = Col.FromSrgbPacked(st.LeafColour.Packed);
					m.Roughness = 0.8;
					m.DiffuseTransmission = 0.25;
					m.Sheen = 0.3;
					break;
				default:
					m.BaseColor = Col.FromSrgbPacked(0x4A3626);
					m.Roughness = 0.97;
					break;
			}
			return m;
		});
	}

	/// <summary>The mesh index of a tree for a species, height, season and variant seed; trees with the same look share one mesh. LOD 0 is the full tree, 1 medium, 2 low, 3 a proxy.</summary>
	public int TreeMesh(Fl.TreeSpec spec)
	{
		string key = spec.SpeciesId + "|" + Rm.Inv(spec.Height, "0.00") + "|" + spec.Seed.ToString(CultureInfo.InvariantCulture) + "|" + (int)spec.Lod + "|" + spec.Date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "|" + Rm.Inv(spec.Latitude, "0.0") + "|" + Rm.Inv(spec.CrownScale, "0.00") + "|" + Rm.Inv(spec.Vigour, "0.00");
		if (_treeMeshes.TryGetValue(key, out int existing))
		{
			return existing;
		}
		Fl.TreeResult tr = Fl.TreeGenerator.Generate(spec);
		SceneMesh m = FromFlora(tr.Mesh, tr.Species, tr.State, tr.Species.Id, SceneKind.Tree);
		m.Lod = (int)spec.Lod;
		int mi = Scene.AddMesh(m);
		_treeMeshes[key] = mi;
		return mi;
	}

	/// <summary>Trees are built at heights on a ladder of steps of 10 percent and scaled the last few percent by the instance, so that a forest of trees of many heights needs only a few meshes (and builds in seconds, not minutes).</summary>
	public static double NominalHeight(double height)
	{
		double step = Math.Log(1.1);
		return Math.Round(Math.Exp(Math.Round(Math.Log(Math.Max(height, 0.05)) / step) * step), 2);
	}

	/// <summary>The shared mesh of a tree of this look at the nearest rung of the height ladder, and the scale that brings it to the exact height.</summary>
	public int TreeMeshQuantised(Fl.TreeSpec spec, out double scale)
	{
		Fl.TreeSpec q = spec.Clone();
		q.Height = NominalHeight(spec.Height);
		scale = spec.Height / q.Height;
		return TreeMesh(q);
	}

	/// <summary>Places a tree (rotated about Z by yawDeg) and returns its instance. The mesh is shared with trees of nearly the same height.</summary>
	public SceneInstance AddTree(Fl.TreeSpec spec, double x, double y, double z, double yawDeg = 0.0, string source = "")
	{
		int mesh = TreeMeshQuantised(spec, out double scale);
		Mat4 xf = Mat4.Translation(x, y, z) * Mat4.RotationZ(yawDeg * Rm.DegToRad) * Mat4.Scale(scale, scale, scale);
		return Scene.AddInstance(mesh, xf, spec.SpeciesId, source);
	}

	private SceneMesh FromFlora(Fl.FMesh f, Fl.TreeSpecies sp, Fl.LeafState st, string name, SceneKind kind)
	{
		int nv = f.VertexCount;
		float[] pos = new float[nv * 3];
		float[] uv = new float[nv * 2];
		for (int i = 0; i < nv; i++)
		{
			pos[3 * i] = (float)f.V[i].X;
			pos[3 * i + 1] = (float)f.V[i].Y;
			pos[3 * i + 2] = (float)f.V[i].Z;
			uv[2 * i] = (float)f.UV[i].X;
			uv[2 * i + 1] = (float)f.UV[i].Y;
		}
		int nt = f.TriangleCount;
		int[] idx = new int[nt * 3];
		int[] mats = new int[nt];
		Dictionary<Fl.Slot, int> byslot = new Dictionary<Fl.Slot, int>();
		for (int t = 0; t < nt; t++)
		{
			idx[3 * t] = f.T[3 * t];
			idx[3 * t + 1] = f.T[3 * t + 1];
			idx[3 * t + 2] = f.T[3 * t + 2];
			Fl.Slot slot = (Fl.Slot)f.TriSlot[t];
			if (!byslot.TryGetValue(slot, out int mi))
			{
				mi = FloraMaterial(slot, sp, st);
				byslot[slot] = mi;
			}
			mats[t] = mi;
		}
		return new SceneMesh { Name = name, Kind = kind, Pos = pos, Uv = uv, Indices = idx, TriMaterial = mats };
	}

	/// <summary>Adds a lawn built by the flora module over a polygon on the terrain height function. Returns null when the lawn has no triangles.</summary>
	public SceneInstance AddLawn(Fl.LawnSpec spec, string materialId = "grass-lawn")
	{
		Fl.LawnResult r = Fl.LawnBuilder.Build(spec);
		if (r.Mesh == null || r.Mesh.TriangleCount == 0)
		{
			return null;
		}
		double[] xyz = new double[r.Mesh.VertexCount * 3];
		for (int i = 0; i < r.Mesh.VertexCount; i++)
		{
			xyz[3 * i] = r.Mesh.V[i].X;
			xyz[3 * i + 1] = r.Mesh.V[i].Y;
			xyz[3 * i + 2] = r.Mesh.V[i].Z;
		}
		return AddMesh("lawn", SceneKind.Lawn, xyz, r.Mesh.T.ToArray(), materialId);
	}

	/// <summary>Converts a figure mesh (person or animal) to a scene mesh once; the colours come from the figure's UV atlas so that skin, cloth and hair keep their look.</summary>
	public int FigureMesh(Fg.FigureMesh fm, string name)
	{
		int nv = fm.VertexCount;
		float[] pos = new float[nv * 3];
		float[] nrm = new float[nv * 3];
		float[] uv = new float[nv * 2];
		for (int i = 0; i < nv; i++)
		{
			pos[3 * i] = (float)fm.Vertices[3 * i];
			pos[3 * i + 1] = (float)fm.Vertices[3 * i + 1];
			pos[3 * i + 2] = (float)fm.Vertices[3 * i + 2];
			nrm[3 * i] = (float)fm.Normals[3 * i];
			nrm[3 * i + 1] = (float)fm.Normals[3 * i + 1];
			nrm[3 * i + 2] = (float)fm.Normals[3 * i + 2];
			uv[2 * i] = (float)fm.Uv[2 * i];
			uv[2 * i + 1] = (float)fm.Uv[2 * i + 1];
		}
		string atlasKey = name + "|" + fm.GeometryHash();
		int tex = Bank.UseTextures ? Bank.Texture("figure:" + atlasKey, () => new SceneTexture { Name = name + "_atlas", Width = 256, Height = 256, Channels = 4, Data = Fg.FigureTexture.Atlas(fm, 256), Srgb = true }) : -1;
		int[] matIndex = new int[fm.Materials.Count];
		for (int k = 0; k < matIndex.Length; k++)
		{
			Fg.MaterialInfo info = fm.Materials[k];
			int tx = tex;
			matIndex[k] = Bank.Custom("figure:" + atlasKey + ":" + info.Key + ":" + k, () =>
			{
				bool skin = info.Key == "Skin";
				bool cloth = info.Key == "Top" || info.Key == "Bottom" || info.Key == "Underwear" || info.Key == "Hat" || info.Key == "Backpack" || info.Key.StartsWith("PropFabric", StringComparison.Ordinal);
				SceneMaterial m = new SceneMaterial
				{
					Name = "figure-" + info.Key,
					BaseColor = tx >= 0 ? Col.White : Col.FromSrgbPacked(info.Rgb),
					AlbedoTexture = tx,
					Roughness = info.Roughness,
					Metallic = info.Metallic,
					Sheen = cloth ? 0.4 : (skin ? 0.1 : 0.0),
					SheenColor = skin ? new Col(0.9, 0.7, 0.6) : Col.White,
					DiffuseTransmission = skin ? 0.08 : 0.0,
					CanSnow = false,
				};
				if (info.Opacity < 0.99)
				{
					m.Transmission = 1.0 - info.Opacity;
					m.Ior = 1.5;
					m.Thin = true;
				}
				return m;
			});
		}
		int[] idx = fm.Triangles.ToArray();
		int[] tm = new int[fm.TriangleCount];
		for (int t = 0; t < tm.Length; t++)
		{
			tm[t] = matIndex[fm.TriangleMaterial[t]];
		}
		SceneMesh sm = new SceneMesh { Name = name, Kind = SceneKind.Figure, Pos = pos, Normals = nrm, Uv = uv, Indices = idx, TriMaterial = tm };
		return Scene.AddMesh(sm);
	}

	/// <summary>Places a figure mesh (already in metres, standing on z = 0) at a point with a heading in degrees (clockwise from +Y, as the figures module counts it).</summary>
	public SceneInstance AddFigure(int meshIndex, double x, double y, double z, double headingDeg, double scale = 1.0, string name = "figure")
	{
		Mat4 xf = Mat4.Translation(x, y, z) * Mat4.RotationZ(Fg.FigurePlacement.YawRadians(headingDeg)) * Mat4.Scale(scale, scale, scale);
		return Scene.AddInstance(meshIndex, xf, name);
	}
}
