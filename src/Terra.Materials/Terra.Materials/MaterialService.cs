using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Materials;

/// <summary>What the caller asks for when putting a material on one surface.</summary>
public sealed class MaterialRequest
{
	/// <summary>Id of the material. Ignored when AutoPick is set and the id is empty.</summary>
	public string MaterialId { get; set; } = "";

	public MaterialStyle Style { get; set; } = new MaterialStyle();

	/// <summary>Choose the material from the orientation of the surface (and the layer name) instead of using MaterialId.</summary>
	public bool AutoPick { get; set; }

	/// <summary>A stable text for the object; makes the pattern start at a different place on each object.</summary>
	public string ObjectKey { get; set; } = "";

	/// <summary>Name of the layer or the object, used as a hint ("Roof", "Murs", "Lake").</summary>
	public string NameHint { get; set; } = "";

	/// <summary>Model units in one metre.</summary>
	public double UnitsPerMetre { get; set; } = 1.0;
}

/// <summary>The complete decision for one surface: which material, how it is mapped, what to stamp on the object. The Rhino shell only carries it out.</summary>
public sealed class MaterialPlacement
{
	public PbrMaterial Material { get; set; }

	public MaterialStyle Style { get; set; }

	public MappingPlan Plan { get; set; }

	public SurfaceAnalysis Analysis { get; set; }

	public string Reason { get; set; } = "";

	public List<Msg> Messages { get; } = new List<Msg>();

	public Dictionary<string, string> Stamp { get; set; }
}

public static class MaterialService
{
	/// <summary>Decides the material and the mapping for a surface given as packed vertices and triangle indices.</summary>
	public static MaterialPlacement Prepare(double[] xyz, int[] tri, MaterialRequest r)
	{
		if (r == null)
		{
			throw new ArgumentNullException("r");
		}
		MaterialPlacement p = new MaterialPlacement();
		SurfaceAnalysis a = SurfaceAnalysis.From(xyz, tri);
		p.Analysis = a;
		if (a.Triangles == 0)
		{
			throw new TerraException(MaterialMessages.E1301("no usable triangles"));
		}
		double upm = r.UnitsPerMetre;
		if (!Mx.Finite(upm) || upm <= 0.0)
		{
			p.Messages.Add(MaterialMessages.W1307(upm.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
			upm = 1.0;
		}
		PbrMaterial m = null;
		string id = (r.MaterialId ?? "").Trim();
		if (id.Length > 0)
		{
			m = MaterialLibrary.Find(id);
			if (m == null)
			{
				throw new TerraException(MaterialMessages.E1300(id, string.Join(", ", MaterialSearch.Search(id, 3).Select(h => h.Material.Id))));
			}
			p.Reason = "chosen";
		}
		if (m == null || (r.AutoPick && id.Length == 0))
		{
			SurfaceUse hint = MaterialSearch.UseFromName(r.NameHint);
			SurfaceUse use = hint != SurfaceUse.None ? hint : a.SuggestedUse;
			m = MaterialLibrary.DefaultFor(use);
			p.Reason = hint != SurfaceUse.None ? "picked from the name '" + r.NameHint + "' (" + use + ")" : "picked from the orientation (" + a.Orientation + ")";
		}
		p.Material = m;
		p.Style = (r.Style ?? new MaterialStyle()).Sanitised();
		p.Plan = UvPlanner.Plan(a, m, upm, p.Style, r.ObjectKey);
		p.Stamp = MaterialStamp.Write(m, p.Style, p.Plan);
		return p;
	}

	/// <summary>Estimated bytes the embedded PNG textures add to a document (albedo, normal, roughness, height), a rough bound for the size warning.</summary>
	public static double EstimatedEmbeddedMegabytes(int size, int materials)
	{
		double perMap = size * size * 0.9 / 1048576.0;
		return materials * perMap * (3 + 3 + 1 + 1) * 0.7;
	}
}
