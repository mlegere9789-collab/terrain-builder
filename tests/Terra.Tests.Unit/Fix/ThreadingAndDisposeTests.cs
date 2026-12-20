using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace Terra.Tests.Fix;

/// <summary>AUD-2 m-1 (the sun and render scenes mesh on a worker thread from standalone copies) and m-9 (native objects are disposed).</summary>
public class ThreadingAndDisposeTests
{
	private static string Code(string rel) => SourceTree.Code(SourceTree.Path_(rel));

	[Fact]
	public void BackgroundWork_theSunSceneCopiesOnTheUiThreadAndMeshesOnAWorker()
	{
		string t = Code("src/Terra.Rhino/Terra.RhinoSun/RhinoSunGeometry.cs");
		int snapshot = t.IndexOf("public static Snapshot TakeSnapshot(", StringComparison.Ordinal);
		int mesh = t.IndexOf("public static List<TriMesh> MeshSnapshot(", StringComparison.Ordinal);
		int collect = t.IndexOf("public static List<TriMesh> Collect(", StringComparison.Ordinal);
		Assert.True(snapshot > 0 && mesh > snapshot && collect > mesh);
		string copyPart = t.Substring(snapshot, mesh - snapshot);
		Assert.DoesNotContain("CreateFromBrep", copyPart);
		Assert.DoesNotContain("ToBrep", copyPart);
		Assert.DoesNotContain("CreateFromSubD", copyPart);
		Assert.Contains(".Duplicate()", copyPart);
		Assert.Contains("NativeStage.Run(", t.Substring(collect));
		Assert.Contains("ctx.Check(", t.Substring(collect));
		// the worker disposes the meshes it made and the caller disposes the copies
		Assert.Contains("m.Dispose()", t.Substring(mesh, collect - mesh));
		Assert.Contains("using (Snapshot snap = TakeSnapshot(objects))", t.Substring(collect));
	}

	[Fact]
	public void BackgroundWork_theRenderSceneMeshesInAPreStepOnAWorker_andAddGeometryNoLongerMeshes()
	{
		string t = Code("src/Terra.Rhino/Terra.RhinoRender/RhinoRenderScene.cs");
		int add = t.IndexOf("private static void AddGeometry(", StringComparison.Ordinal);
		int toScene = t.IndexOf("private static SceneMesh ToSceneMesh(", StringComparison.Ordinal);
		Assert.True(add > 0 && toScene > add);
		string addBody = t.Substring(add, toScene - add);
		Assert.DoesNotContain("CreateFromBrep", addBody);
		Assert.DoesNotContain("CreateFromSubD", addBody);
		Assert.DoesNotContain(".ToBrep(", addBody);
		Assert.Contains("PreMeshed.TryGetValue(", addBody);
		int pre = t.IndexOf("private static void PreMesh(", StringComparison.Ordinal);
		string preBody = t.Substring(pre, add - pre);
		Assert.Contains("NativeStage.Run(", preBody);
		Assert.Contains(".Duplicate()", preBody);
		Assert.Contains("seen.Add(obj.Id)", preBody); // a block definition's object is meshed once however many instances use it
		Assert.Contains("DisposeAll(c.PreMeshed)", t);
		Assert.Contains("ReferenceEquals(m, m0)", t);
	}

	[Fact]
	public void BackgroundWork_heavyMeshingOfBrepsIsOnlyDoneInTheFilesThatRunItOnAWorkerOrOnASmallSelection()
	{
		var allowed = new[] { "RhinoSunGeometry.cs", "RhinoRenderScene.cs", "NativeStage.cs", "FloraGround.cs", "RhinoMaterials.cs" };
		var found = new List<string>();
		foreach (string f in SourceTree.RhinoLayer())
		{
			string c = SourceTree.Code(f);
			if (Regex.IsMatch(c, @"Mesh\.CreateFromBrep\(|Mesh\.CreateFromSubD\(")) found.Add(SourceTree.Name(f));
		}
		Assert.Equal(allowed.OrderBy(x => x, StringComparer.Ordinal), found.Distinct().OrderBy(x => x, StringComparer.Ordinal));
	}

	[Fact]
	public void NativeObjectsMadeAndDroppedAreDisposed()
	{
		Assert.Contains("copy).Dispose()", Code("src/Terra.Rhino/Terra.RhinoBuild/NativeStage.cs"));
		string builders = Code("src/Terra.Rhino/Terra.RhinoBuild/RhinoBuilders.cs");
		Assert.Contains("the Brep replaces the mesh", File.ReadAllText(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/RhinoBuilders.cs")));
		Assert.Contains("the rejected Brep", File.ReadAllText(SourceTree.Path_("src/Terra.Rhino/Terra.RhinoBuild/RhinoBuilders.cs")));
		Assert.Contains("g.Dispose()", Code("src/Terra.Rhino/Terra.RhinoBuild/RhinoFigures.cs"));
		string fw = Code("src/Terra.Plugin/Terra.Plugin/FigureWork.cs");
		Assert.Contains("public static void DisposePreview(", fw);
		Assert.Contains("FigureWork.DisposePreview(preview)", Code("src/Terra.Plugin/Terra.Plugin/FigureCommands.cs"));
		string aoi = Code("src/Terra.Rhino/Terra.RhinoBuild/RhinoAoi.cs");
		Assert.Contains("val?.Dispose()", aoi);
		Assert.Contains("c?.Dispose()", aoi);
		Assert.Contains("using (Brep made = val3.ToBrep())", aoi);
		string ws = Code("src/Terra.Plugin/Terra.Plugin/WizardSession.cs");
		Assert.Contains("mesh.Dispose()", ws);
		Assert.Contains("replaced?.Dispose()", ws);
	}
}
