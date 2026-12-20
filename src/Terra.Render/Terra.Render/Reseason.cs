using System;
using System.Collections.Generic;
using Fl = Terra.Flora;

namespace Terra.Render;

/// <summary>A tree of a scene that was rebuilt from its settings: where it stands and what it is, so that it can be built again for another date.</summary>
public sealed class TreeSlot
{
	public int InstanceIndex { get; set; }

	public Fl.TreeSpec Spec { get; set; }

	/// <summary>Position and rotation of the tree in metres, without the scale that brings the shared mesh to the exact height.</summary>
	public Mat4 Transform { get; set; }

	public string Source { get; set; } = "";
}

/// <summary>Changes the season of a finished scene without touching the document: the sun for the new date, the leaves of the trees, the colour of the grass, the snow. Works on copies, so it can run on a worker thread while the original stays valid.</summary>
public static class SceneSeasons
{
	/// <summary>A scene that shares the vertex data of the original but owns its materials, meshes and instances list.</summary>
	public static RenderScene Copy(RenderScene s)
	{
		RenderScene c = s.ShallowCopy();
		for (int i = 0; i < c.Meshes.Count; i++)
		{
			c.Meshes[i] = s.Meshes[i].ShallowCopy();
		}
		for (int i = 0; i < c.Materials.Count; i++)
		{
			c.Materials[i] = s.Materials[i].Clone();
		}
		for (int i = 0; i < c.Instances.Count; i++)
		{
			SceneInstance o = s.Instances[i];
			c.Instances[i] = new SceneInstance { Mesh = o.Mesh, Transform = o.Transform, Name = o.Name, Source = o.Source };
		}
		return c;
	}

	/// <summary>The scene on another date and time of the same place: sun and sky, trees (leaves, flowers, fruit), grass tint and snow.</summary>
	public static RenderScene At(RenderScene basis, IList<TreeSlot> trees, PlaceRequest place, bool snow, bool grass, int textureSize, bool textures)
	{
		RenderScene c = Copy(basis);
		SunPlacing.Apply(c, place);
		if (trees != null && trees.Count > 0)
		{
			SceneBuilder b = new SceneBuilder(c, Math.Max(16, textureSize), textures);
			foreach (TreeSlot t in trees)
			{
				Fl.TreeSpec spec = t.Spec.Clone();
				spec.Date = place.Local.Date;
				spec.Latitude = place.Latitude;
				int mesh = b.TreeMeshQuantised(spec, out double scale);
				c.Instances[t.InstanceIndex] = new SceneInstance { Mesh = mesh, Transform = t.Transform * Mat4.Scale(scale, scale, scale), Name = spec.SpeciesId, Source = t.Source };
			}
		}
		if (grass)
		{
			SeasonLook.ApplyGrassTint(c);
		}
		SeasonLook.MatchGround(c);
		SeasonLook.ApplySnow(c, snow);
		return c;
	}
}

/// <summary>Where the results go and what they are called.</summary>
public static class RenderOutput
{
	/// <summary>The results folder: the typed folder, else TerrainBuilder-render next to the document, else under the temporary folder.</summary>
	public static string Folder(string typed, string documentFolder, string tempFolder)
	{
		if (!string.IsNullOrWhiteSpace(typed))
		{
			return typed.Trim();
		}
		string baseDir = !string.IsNullOrWhiteSpace(documentFolder) ? documentFolder : System.IO.Path.Combine(tempFolder, "TerrainBuilder");
		return System.IO.Path.Combine(baseDir, "TerrainBuilder-render");
	}

	/// <summary>A readable, sortable name: kind, place, local date and time. No characters a file system refuses.</summary>
	public static string FileName(string kind, PlaceRequest p, string extension)
	{
		string lat = p.Latitude.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('-', 'm');
		string lon = p.Longitude.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('-', 'm');
		return kind + "_" + lat + "_" + lon + "_" + p.Local.ToString("yyyyMMdd-HHmm", System.Globalization.CultureInfo.InvariantCulture) + extension;
	}

	/// <summary>A path that does not exist yet: the name, or the name with -2, -3 ... added.</summary>
	public static string Unique(string folder, string name)
	{
		string path = System.IO.Path.Combine(folder, name);
		if (!System.IO.File.Exists(path) && !System.IO.Directory.Exists(path))
		{
			return path;
		}
		string stem = System.IO.Path.GetFileNameWithoutExtension(name), ext = System.IO.Path.GetExtension(name);
		for (int i = 2; i < 10000; i++)
		{
			string p = System.IO.Path.Combine(folder, stem + "-" + i.ToString(System.Globalization.CultureInfo.InvariantCulture) + ext);
			if (!System.IO.File.Exists(p) && !System.IO.Directory.Exists(p))
			{
				return p;
			}
		}
		return path;
	}
}
