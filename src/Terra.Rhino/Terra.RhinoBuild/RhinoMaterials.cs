using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Render;
using Terra.Core;
using Terra.Materials;

namespace Terra.RhinoBuild;

/// <summary>
/// The Rhino side of the material module: gets surfaces as triangles, creates physically based materials with their
/// textures embedded in the document, sets the texture mapping, stamps the object, restores the previous state, and sets the sky.
/// Every decision (which material, which mapping, what to stamp) comes from the Rhino-independent Terra.Materials library.
/// </summary>
public static class RhinoMaterials
{
	/// <summary>The mapping channel the textures read.</summary>
	public const int MappingChannel = 1;

	public const string NamePrefix = "Terra ";

	/// <summary>
	/// Turns the sky about the vertical axis so that the sun appears in the compass direction the sky says. Rhino's environment
	/// mapping has not been run by the builder, so this starts at 0 and is the one number to adjust if the verification step
	/// "sun direction" shows the sun in the wrong place.
	/// </summary>
	public const double SkyAzimuthOffsetDeg = 0.0;

	private static readonly object Gate = new object();

	private static readonly List<KeyValuePair<string, BakedMaterial>> Cache = new List<KeyValuePair<string, BakedMaterial>>();

	/// <summary>Bakes (or takes from a small in-memory cache) the textures of a material in a style. Safe to call on a worker thread.</summary>
	public static BakedMaterial Bake(PbrMaterial m, MaterialStyle st, Func<bool> cancel = null)
	{
		string key = m.Id + "|" + st.PixelKey();
		lock (Gate)
		{
			foreach (KeyValuePair<string, BakedMaterial> kv in Cache)
			{
				if (kv.Key == key)
				{
					return kv.Value;
				}
			}
		}
		BakedMaterial b = TextureBaker.Bake(m, st, cancel);
		lock (Gate)
		{
			Cache.Add(new KeyValuePair<string, BakedMaterial>(key, b));
			// keep at most 6 bakes and about 128 MB of pixels
			while (Cache.Count > 6 || (Cache.Count > 1 && Cache.Sum(c => c.Value.MemoryBytes) > 134217728L))
			{
				Cache.RemoveAt(0);
			}
		}
		return b;
	}

	/// <summary>Triangles of the render geometry of an object, in model units; false when the object has no surface.</summary>
	public static bool TryGetSurface(RhinoObject o, out double[] xyz, out int[] tri)
	{
		xyz = null;
		tri = null;
		GeometryBase g = o.Geometry;
		List<Mesh> meshes = new List<Mesh>();
		Mesh own = g as Mesh;
		if (own != null)
		{
			meshes.Add(own);
		}
		else
		{
			Brep brep = g as Brep;
			Extrusion ext = g as Extrusion;
			Rhino.Geometry.Surface srf = g as Rhino.Geometry.Surface;
			SubD sd = g as SubD;
			Brep b2 = brep;
			if (b2 == null && ext != null)
			{
				b2 = ext.ToBrep(false);
			}
			if (b2 == null && srf != null)
			{
				b2 = Brep.CreateFromSurface(srf);
			}
			if (b2 != null)
			{
				Mesh[] ms = Mesh.CreateFromBrep(b2, MeshingParameters.FastRenderMesh);
				if (ms != null)
				{
					meshes.AddRange(ms);
				}
			}
			else if (sd != null)
			{
				Mesh m = Mesh.CreateFromSubD(sd, 2);
				if (m != null)
				{
					meshes.Add(m);
				}
			}
		}
		if (meshes.Count == 0)
		{
			return false;
		}
		int nv = meshes.Sum(m => m.Vertices.Count);
		List<int> t = new List<int>();
		double[] p = new double[nv * 3];
		int off = 0;
		foreach (Mesh m in meshes)
		{
			for (int i = 0; i < m.Vertices.Count; i++)
			{
				Point3d v = m.Vertices.Point3dAt(i);
				p[3 * (off + i)] = v.X;
				p[3 * (off + i) + 1] = v.Y;
				p[3 * (off + i) + 2] = v.Z;
			}
			foreach (MeshFace f in m.Faces)
			{
				t.Add(off + f.A);
				t.Add(off + f.B);
				t.Add(off + f.C);
				if (f.IsQuad)
				{
					t.Add(off + f.A);
					t.Add(off + f.C);
					t.Add(off + f.D);
				}
			}
			off += m.Vertices.Count;
		}
		xyz = p;
		tri = t.ToArray();
		return tri.Length >= 3;
	}

	public static string MaterialName(BakedMaterial b)
	{
		using (SHA256 sha = SHA256.Create())
		{
			byte[] h = sha.ComputeHash(Encoding.UTF8.GetBytes(b.Material.Id + "|" + b.Style.PixelKey()));
			return NamePrefix + b.Material.Id + " " + Compat.ToHexString(h).Substring(0, 8).ToLowerInvariant();
		}
	}

	private static Bitmap ToBitmap(byte[] png)
	{
		using (MemoryStream ms = new MemoryStream(png))
		{
			using (Bitmap raw = new Bitmap(ms))
			{
				return new Bitmap(raw);
			}
		}
	}

	private static void AddTexture(RenderMaterial rm, RhinoDoc doc, RenderMaterial.StandardChildSlots slot, byte[] png, double amount)
	{
		using (Bitmap bmp = ToBitmap(png))
		{
			RenderTexture tex = RenderTexture.NewBitmapTexture(bmp, doc);
			tex.BeginChange(RenderContent.ChangeContexts.Program);
			tex.SetWrapType(TextureWrapType.Repeating, RenderContent.ChangeContexts.Program);
			tex.SetProjectionMode(TextureProjectionMode.MappingChannel, RenderContent.ChangeContexts.Program);
			tex.SetMappingChannel(MappingChannel, RenderContent.ChangeContexts.Program);
			tex.EndChange();
			string name = rm.TextureChildSlotName(slot);
			rm.SetChild(tex, name);
			rm.SetChildSlotOn(name, true, RenderContent.ChangeContexts.Program);
			rm.SetChildSlotAmount(name, amount, RenderContent.ChangeContexts.Program);
		}
	}

	/// <summary>The render material of a baked material in the document: found by name, or created with its textures embedded.</summary>
	public static RenderMaterial FindOrCreate(RhinoDoc doc, BakedMaterial b, out bool created)
	{
		string name = MaterialName(b);
		foreach (RenderMaterial existing in doc.RenderMaterials)
		{
			if (existing.Name == name)
			{
				created = false;
				return existing;
			}
		}
		PbrMaterial pm = b.Material;
		Material m = new Material { Name = name };
		m.ToPhysicallyBased();
		Rhino.DocObjects.PhysicallyBasedMaterial pbr = m.PhysicallyBased;
		double r = 0, g = 0, bl = 0;
		long n = (long)b.Size * b.Size;
		int step = Math.Max(1, (int)(n / 4096));
		long cnt = 0;
		for (long i = 0; i < n; i += step)
		{
			r += b.Albedo[i * 3];
			g += b.Albedo[i * 3 + 1];
			bl += b.Albedo[i * 3 + 2];
			cnt++;
		}
		pbr.BaseColor = new Color4f((float)(r / cnt / 255.0), (float)(g / cnt / 255.0), (float)(bl / cnt / 255.0), 1f);
		pbr.Roughness = pm.Roughness;
		pbr.Metallic = pm.Metallic;
		pbr.Specular = 0.5;
		pbr.Opacity = 1.0 - pm.Transparency;
		pbr.OpacityIOR = pm.Ior;
		pbr.SynchronizeLegacyMaterial();
		RenderMaterial rm = RenderMaterial.CreateBasicMaterial(m, doc);
		rm.BeginChange(RenderContent.ChangeContexts.Program);
		AddTexture(rm, doc, RenderMaterial.StandardChildSlots.PbrBaseColor, b.AlbedoPng(), 100.0);
		AddTexture(rm, doc, RenderMaterial.StandardChildSlots.PbrRoughness, b.RoughnessPng(), 100.0);
		if (pm.Relief > 0.001)
		{
			AddTexture(rm, doc, RenderMaterial.StandardChildSlots.Bump, b.HeightPng(), Math.Min(100.0, 30.0 * pm.Relief));
		}
		rm.EndChange();
		doc.RenderMaterials.Add(rm);
		created = true;
		return rm;
	}

	/// <summary>The Rhino texture mapping for a plan (plane or box), in model units, so one tile of the texture covers the planned size.</summary>
	public static Rhino.Render.TextureMapping MappingOf(MappingPlan plan)
	{
		Point3d o = new Point3d(plan.Origin.X, plan.Origin.Y, plan.Origin.Z);
		Vector3d u = new Vector3d(plan.U.X, plan.U.Y, plan.U.Z);
		Vector3d v = new Vector3d(plan.V.X, plan.V.Y, plan.V.Z);
		Plane pl = new Plane(o, u, v);
		if (plan.Kind == MappingKind.Planar)
		{
			return Rhino.Render.TextureMapping.CreatePlaneMapping(pl, new Interval(0.0, plan.WidthUnits), new Interval(0.0, plan.HeightUnits), new Interval(0.0, 1.0));
		}
		return Rhino.Render.TextureMapping.CreateBoxMapping(pl, new Interval(0.0, plan.WidthUnits), new Interval(0.0, plan.WidthUnits), new Interval(0.0, plan.HeightUnits), true);
	}

	public static bool CarriesTerraMaterial(RhinoObject o)
	{
		return !string.IsNullOrEmpty(o.Attributes.GetUserString(MaterialStamp.KeyId));
	}

	public static PreviousMaterial Capture(RhinoDoc doc, RhinoObject o)
	{
		PreviousMaterial p = new PreviousMaterial
		{
			MaterialIndex = o.Attributes.MaterialIndex,
			MaterialSource = (int)o.Attributes.MaterialSource,
			HadMapping = o.HasTextureMapping()
		};
		string id = o.Attributes.GetUserString(MaterialStamp.KeyId);
		if (!string.IsNullOrEmpty(id))
		{
			p.HadTerraMaterial = true;
			p.TerraId = id;
			p.TerraStyle = o.Attributes.GetUserString(MaterialStamp.KeyStyle) ?? "";
			p.TerraPlan = o.Attributes.GetUserString(MaterialStamp.KeyPlan) ?? "";
		}
		try
		{
			p.Name = o.GetMaterial(true) != null ? o.GetMaterial(true).Name : "";
		}
		catch (Exception)
		{
			p.Name = "";
		}
		return p;
	}

	/// <summary>Carries out a placement on one object (inside the caller's undo record). Returns the state it replaced.</summary>
	public static PreviousMaterial Apply(RhinoDoc doc, RhinoObject o, MaterialPlacement p, BakedMaterial baked, RenderMaterial rm)
	{
		PreviousMaterial prev = o.Attributes.GetUserString(MaterialStamp.KeyPrevious) != null && CarriesTerraMaterial(o) ? KeepOriginal(o) : Capture(doc, o);
		ObjectAttributes a = o.Attributes.Duplicate();
		a.MaterialSource = ObjectMaterialSource.MaterialFromObject;
		a.RenderMaterial = rm;
		foreach (KeyValuePair<string, string> kv in p.Stamp)
		{
			a.SetUserString(kv.Key, kv.Value);
		}
		a.SetUserString(MaterialStamp.KeyPrevious, prev.Serialize());
		doc.Objects.ModifyAttributes(o, a, true);
		Rhino.Render.TextureMapping tm = MappingOf(p.Plan);
		o.SetTextureMapping(MappingChannel, tm);
		o.CommitChanges();
		return prev;
	}

	private static PreviousMaterial KeepOriginal(RhinoObject o)
	{
		PreviousMaterial p;
		if (PreviousMaterial.TryParse(o.Attributes.GetUserString(MaterialStamp.KeyPrevious), out p))
		{
			return p;
		}
		return new PreviousMaterial { MaterialIndex = -1 };
	}

	/// <summary>Brings back what an object had before its Terrain Builder material. Returns false when it carries none.</summary>
	public static bool Restore(RhinoDoc doc, RhinoObject o)
	{
		if (!CarriesTerraMaterial(o))
		{
			return false;
		}
		PreviousMaterial p;
		if (!PreviousMaterial.TryParse(o.Attributes.GetUserString(MaterialStamp.KeyPrevious), out p))
		{
			p = new PreviousMaterial { MaterialIndex = -1, MaterialSource = (int)ObjectMaterialSource.MaterialFromLayer };
		}
		ObjectAttributes a = o.Attributes.Duplicate();
		foreach (string k in MaterialStamp.AllKeys)
		{
			a.DeleteUserString(k);
		}
		if (p.HadTerraMaterial)
		{
			PbrMaterial pm = MaterialLibrary.Find(p.TerraId);
			if (pm != null)
			{
				MaterialStyle st = new MaterialStyle();
				PbrMaterial dummy;
				MappingPlan plan;
				Dictionary<string, string> keep = new Dictionary<string, string>
				{
					{ MaterialStamp.KeyId, p.TerraId },
					{ MaterialStamp.KeyStyle, p.TerraStyle },
					{ MaterialStamp.KeyPlan, p.TerraPlan }
				};
				if (MaterialStamp.TryRead(k => keep.ContainsKey(k) ? keep[k] : null, out dummy, out st, out plan))
				{
					BakedMaterial b = Bake(pm, st);
					bool created;
					RenderMaterial rm = FindOrCreate(doc, b, out created);
					a.MaterialSource = ObjectMaterialSource.MaterialFromObject;
					a.RenderMaterial = rm;
					foreach (KeyValuePair<string, string> kv in keep)
					{
						if (!string.IsNullOrEmpty(kv.Value))
						{
							a.SetUserString(kv.Key, kv.Value);
						}
					}
					a.SetUserString(MaterialStamp.KeyVersion, "1");
					doc.Objects.ModifyAttributes(o, a, true);
					if (plan != null)
					{
						o.SetTextureMapping(MappingChannel, MappingOf(plan));
						o.CommitChanges();
					}
					return true;
				}
			}
		}
		a.MaterialSource = (ObjectMaterialSource)p.MaterialSource;
		if (p.MaterialIndex >= 0)
		{
			a.MaterialIndex = p.MaterialIndex;
		}
		doc.Objects.ModifyAttributes(o, a, true);
		return true;
	}

	/// <summary>Direction of the model's north in degrees clockwise from the +Y axis (0 when the document has no earth anchor).</summary>
	public static double ModelNorthDegrees(RhinoDoc doc)
	{
		Vector3d n = doc.EarthAnchorPoint.ModelNorth;
		if (!(n.Length > 1e-9))
		{
			return 0.0;
		}
		return Math.Atan2(n.X, n.Y) * 180.0 / Math.PI;
	}

	/// <summary>Writes the sky as a Radiance .hdr in the cache folder and makes it the environment of the document (background, reflections, lighting).</summary>
	public static string SetSky(RhinoDoc doc, SkyImage img, string cacheFolder, bool useForLighting)
	{
		Directory.CreateDirectory(cacheFolder);
		double roll = SkyAzimuthOffsetDeg + ModelNorthDegrees(doc);
		SkyImage placed = Math.Abs(roll) > 1e-9 ? img.Rolled(roll) : img;
		string path = Path.Combine(cacheFolder, "sky-" + img.Spec.Id + "-" + img.Width.ToString(CultureInfo.InvariantCulture) + "-" + Math.Round(roll).ToString(CultureInfo.InvariantCulture) + "-" + Math.Round(img.Spec.Exposure * 100.0).ToString(CultureInfo.InvariantCulture) + ".hdr");
		File.WriteAllBytes(path, placed.ToRadianceHdr());
		SimulatedEnvironment sim = new SimulatedEnvironment();
		SimulatedTexture simTex = new SimulatedTexture(doc);
		simTex.Filename = path;
		sim.BackgroundImage = simTex;
		sim.BackgroundProjection = SimulatedEnvironment.BackgroundProjections.Spherical;
		RenderEnvironment env = RenderEnvironment.NewBasicEnvironment(sim, doc);
		env.Name = "Terra sky " + img.Spec.Id;
		doc.RenderEnvironments.Add(env);
		Rhino.Render.RenderSettings rs = doc.RenderSettings;
		rs.BackgroundStyle = BackgroundStyle.Environment;
		rs.SetRenderEnvironment(Rhino.Render.RenderSettings.EnvironmentUsage.Background, env);
		if (useForLighting)
		{
			rs.SetRenderEnvironment(Rhino.Render.RenderSettings.EnvironmentUsage.Skylighting, env);
			rs.SetRenderEnvironment(Rhino.Render.RenderSettings.EnvironmentUsage.Reflection, env);
		}
		doc.RenderSettings = rs;
		return path;
	}
}
