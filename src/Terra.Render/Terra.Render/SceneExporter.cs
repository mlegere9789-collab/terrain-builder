using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.Render;

/// <summary>Writes a scene to one of the supported formats, with the level-of-detail proxies when asked, and reports what was written.</summary>
public static class SceneExporter
{
	public static readonly string[] Formats = { "gltf", "glb", "usda", "usdz" };

	public sealed class Result
	{
		public List<string> Files { get; } = new List<string>();

		public List<Msg> Messages { get; } = new List<Msg>();

		public bool Ok { get; set; }

		public long Triangles { get; set; }

		public int Materials { get; set; }
	}

	public static string ExtensionOf(string format)
	{
		switch (format)
		{
			case "gltf": return ".gltf";
			case "glb": return ".glb";
			case "usda": return ".usda";
			case "usdz": return ".usdz";
			default: return null;
		}
	}

	/// <summary>The format the file name asks for (".glb" gives "glb"), or null when the extension is not one of <see cref="Formats"/>.</summary>
	public static string FormatOfPath(string path)
	{
		string ext = (Path.GetExtension(path ?? "") ?? "").ToLowerInvariant();
		foreach (string f in Formats)
		{
			if (ExtensionOf(f) == ext)
			{
				return f;
			}
		}
		return null;
	}

	/// <summary>An explicit --format always wins; without it the extension of the file name decides, and glTF is the last resort. <paramref name="fromExtension"/> is true when the extension decided.</summary>
	public static string ChooseFormat(string explicitFormat, string path, out bool fromExtension)
	{
		fromExtension = false;
		if (!string.IsNullOrEmpty(explicitFormat))
		{
			return explicitFormat.ToLowerInvariant();
		}
		string byPath = FormatOfPath(path);
		if (byPath != null)
		{
			fromExtension = true;
			return byPath;
		}
		return "gltf";
	}

	/// <summary>Exports to the path (the extension is added or corrected from the format). With simplify the scene is first reduced to the triangle budget by the level-of-detail planner.</summary>
	public static Result Export(RenderScene scene, string format, string path, bool simplify, long triangleBudget, GltfOptions gltf = null, UsdOptions usd = null)
	{
		Result r = new Result();
		string ext = ExtensionOf((format ?? "").ToLowerInvariant());
		if (ext == null)
		{
			r.Messages.Add(RenderMessages.E1082(format ?? "", "format", string.Join(", ", Formats)));
			return r;
		}
		if (scene.TriangleCount == 0)
		{
			r.Messages.Add(RenderMessages.E1080());
			return r;
		}
		if (!path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
		{
			path = Path.ChangeExtension(path, ext);
		}
		RenderScene s = scene;
		if (simplify)
		{
			LodResult lod = LodPlanner.Plan(scene, triangleBudget);
			s = lod.Scene;
			if (lod.BudgetForced)
			{
				r.Messages.Add(RenderMessages.W1085(lod.TrianglesBefore, lod.TrianglesAfter));
			}
		}
		try
		{
			IReadOnlyList<string> files;
			if (ext == ".gltf" || ext == ".glb")
			{
				GltfOptions o = gltf ?? new GltfOptions();
				files = GltfWriter.Write(s, path, o);
			}
			else
			{
				files = UsdWriter.Write(s, path, usd ?? new UsdOptions());
			}
			r.Files.AddRange(files);
			r.Triangles = s.TriangleCount;
			r.Materials = s.Materials.Count;
			r.Ok = true;
			r.Messages.Add(RenderMessages.I1090(files.Count, s.TriangleCount, s.Materials.Count));
		}
		catch (TerraException ex)
		{
			r.Messages.Add(ex.Msg);
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
		{
			r.Messages.Add(RenderMessages.E1094(ex.Message));
		}
		return r;
	}
}
