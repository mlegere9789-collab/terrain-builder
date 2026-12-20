using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Rhino;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Figures;
using Terra.RhinoBuild;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Glue between the figure commands, the Terra.Figures library and the Rhino shell. Every decision is taken in the library; this class only moves data.</summary>
internal static class FigureWork
{
	public static void Report(IEnumerable<Msg> messages)
	{
		foreach (Msg m in messages)
		{
			if (m.Severity != Severity.Info)
			{
				RhinoApp.WriteLine(m.ToString());
			}
		}
	}

	public static string TextureFolder(RhinoDoc doc)
	{
		string dir = string.IsNullOrEmpty(doc.Path) ? Path.GetTempPath() : Path.GetDirectoryName(doc.Path);
		return Path.Combine(dir ?? Path.GetTempPath(), "TerrainFigureTextures");
	}

	/// <summary>Builds meshes on a worker thread (the library is pure computation on standalone copies) while Rhino keeps pumping messages; Escape cancels.</summary>
	public static T Background<T>(Func<CancellationToken, T> work)
	{
		using (CancellationTokenSource cts = new CancellationTokenSource())
		{
			EventHandler esc = (s, e) => cts.Cancel();
			RhinoApp.EscapeKeyPressed += esc;
			try
			{
				Task<T> task = Task.Run(() => work(cts.Token), cts.Token);
				while (!task.IsCompleted)
				{
					RhinoApp.Wait();
					Thread.Sleep(30);
				}
				return task.GetAwaiter().GetResult();
			}
			finally
			{
				RhinoApp.EscapeKeyPressed -= esc;
			}
		}
	}

	public static Func<double, double, double?> TerrainLookup(RhinoDoc doc, FigureJobOptions fo)
	{
		if (!fo.SnapToGround)
		{
			return null;
		}
		List<Mesh> meshes = RhinoFigures.TerrainMeshes(doc);
		if (meshes.Count == 0)
		{
			return null;
		}
		return (x, y) => RhinoFigures.TerrainHeight(meshes, x, y);
	}

	public static Guid PlacePerson(RhinoDoc doc, FigurePersonOptions spec, FigureJobOptions fo, Point3d at, double? zOverride, List<Msg> messages)
	{
		PersonFigure fig = PersonBuilder.Build(spec, fo.Detail);
		messages.AddRange(fig.Messages);
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		double z = zOverride ?? at.Z;
		if (!zOverride.HasValue)
		{
			Func<double, double, double?> look = TerrainLookup(doc, fo);
			if (look != null)
			{
				double? tz = look(at.X, at.Y);
				if (tz.HasValue)
				{
					z = tz.Value;
				}
				else
				{
					messages.Add(FigureMessages.W1334(1));
				}
			}
		}
		string key = PersonSpecs.Key(fig.Spec, fo.Detail);
		string name = fo.ReuseBlocks ? FigureStamp.BlockName(key) : FigureStamp.BlockName(key + "|" + Guid.NewGuid());
		int block = RhinoFigures.EnsureBlock(doc, name, fig.Mesh, Loc.T("fig.cmd.stamp.note"), fo.UseTexture, TextureFolder(doc));
		int layer = RhinoFigures.EnsureLayer(doc, fo.LayerName);
		Transform xf = RhinoFigures.InstanceTransform(doc, at.X, at.Y, z, fig.Spec.FacingDeg, 1.0);
		Guid id = RhinoFigures.AddInstance(doc, block, xf, FigureStamp.ForPerson(fig.Spec, fo.Detail, fig.Measures.Stature), layer);
		RhinoApp.WriteLine(Loc.F("fig.cmd.placed", FigureLabels.Activity(fig.Spec.Activity), fig.Measures.Stature, fig.Mesh.TriangleCount));
		return id;
	}

	public static Guid PlaceAnimal(RhinoDoc doc, FigureAnimalOptions spec, FigureJobOptions fo, Point3d at, double? zOverride, List<Msg> messages)
	{
		AnimalFigure fig = AnimalBuilder.Build(spec, fo.Detail);
		messages.AddRange(fig.Messages);
		double z = zOverride ?? at.Z;
		if (!zOverride.HasValue)
		{
			Func<double, double, double?> look = TerrainLookup(doc, fo);
			if (look != null)
			{
				double? tz = look(at.X, at.Y);
				if (tz.HasValue)
				{
					z = tz.Value;
				}
				else
				{
					messages.Add(FigureMessages.W1334(1));
				}
			}
		}
		string key = AnimalBuilder.Key(fig.Spec, fo.Detail);
		string name = fo.ReuseBlocks ? FigureStamp.BlockName(key) : FigureStamp.BlockName(key + "|" + Guid.NewGuid());
		int block = RhinoFigures.EnsureBlock(doc, name, fig.Mesh, Loc.T("fig.cmd.stamp.note"), fo.UseTexture, TextureFolder(doc));
		int layer = RhinoFigures.EnsureLayer(doc, fo.LayerName);
		Transform xf = RhinoFigures.InstanceTransform(doc, at.X, at.Y, z, fig.Spec.FacingDeg, 1.0);
		fig.Mesh.Bounds(out V3 mn, out V3 mx);
		Guid id = RhinoFigures.AddInstance(doc, block, xf, FigureStamp.ForAnimal(fig.Spec, fo.Detail, mx.Z - mn.Z), layer);
		RhinoApp.WriteLine(Loc.F("fig.cmd.placed", FigureLabels.Species(fig.Spec.Species), mx.Z - mn.Z, fig.Mesh.TriangleCount));
		return id;
	}

	public static void PlaceCrowd(RhinoDoc doc, IList<(double x, double y)> polygonModelUnits, FigureJobOptions fo, double baseZ, List<Msg> messages)
	{
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		List<V2> poly = polygonModelUnits.Select(p => new V2(p.x / upm, p.y / upm)).ToList();
		CrowdResult crowd = CrowdPlanner.Plan(poly, fo.Crowd);
		messages.AddRange(crowd.Messages);
		FigureDetail detail = fo.Detail;
		List<PersonFigure> figs = Background(ct =>
		{
			PersonFigure[] arr = new PersonFigure[crowd.Variants.Count];
			ParallelOptions po = new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = Math.Max(1, System.Environment.ProcessorCount - 1) };
			Parallel.For(0, arr.Length, po, i => { arr[i] = PersonBuilder.Build(crowd.Variants[i], detail); });
			return arr.ToList();
		});
		List<PlacementItem> items = FigurePlacement.FromCrowd(crowd);
		foreach (PlacementItem it in items)
		{
			it.X *= upm;
			it.Y *= upm;
		}
		int missed = FigurePlacement.Resolve(items, TerrainLookup(doc, fo), baseZ, fo.SnapToGround);
		if (missed > 0 && fo.SnapToGround)
		{
			messages.Add(FigureMessages.W1334(missed));
		}
		int layer = RhinoFigures.EnsureLayer(doc, fo.LayerName);
		int[] blocks = new int[figs.Count];
		Dictionary<string, string>[] stamps = new Dictionary<string, string>[figs.Count];
		for (int i = 0; i < figs.Count; i++)
		{
			string key = PersonSpecs.Key(figs[i].Spec, detail);
			string name = FigureStamp.BlockName(key);
			blocks[i] = RhinoFigures.EnsureBlock(doc, name, figs[i].Mesh, Loc.T("fig.cmd.stamp.note"), fo.UseTexture, TextureFolder(doc));
			stamps[i] = FigureStamp.ForCrowdMember(1, figs[i].Spec, detail);
		}
		int n = 0;
		foreach (PlacementItem it in items)
		{
			Transform xf = RhinoFigures.InstanceTransform(doc, it.X, it.Y, it.Z, it.HeadingDeg, it.Scale);
			RhinoFigures.AddInstance(doc, blocks[it.Variant], xf, stamps[it.Variant], layer);
			n++;
		}
		RhinoApp.WriteLine(Loc.F("fig.cmd.placedCrowd", n, n, figs.Count));
	}

	/// <summary>Frees the meshes and materials of <see cref="PreviewMeshes"/> when the pick is over.</summary>
	public static void DisposePreview(List<(Mesh mesh, DisplayMaterial material)> preview)
	{
		if (preview == null)
		{
			return;
		}
		foreach ((Mesh mesh, DisplayMaterial material) in preview)
		{
			mesh.Dispose();
			material.Dispose();
		}
		preview.Clear();
	}

	/// <summary>Preview meshes (model units) drawn while the point is being picked.</summary>
	public static List<(Mesh mesh, DisplayMaterial material)> PreviewMeshes(RhinoDoc doc, FigureMesh fm)
	{
		double upm = RhinoUnits.ModelUnitsPerMetre(doc);
		List<(Mesh, DisplayMaterial)> list = new List<(Mesh, DisplayMaterial)>();
		foreach ((Mesh mesh, MaterialInfo mat) in RhinoFigures.ToMeshes(fm, upm, false))
		{
			DisplayMaterial dm = new DisplayMaterial(Color.FromArgb((mat.Rgb >> 16) & 255, (mat.Rgb >> 8) & 255, mat.Rgb & 255));
			list.Add((mesh, dm));
		}
		return list;
	}
}
