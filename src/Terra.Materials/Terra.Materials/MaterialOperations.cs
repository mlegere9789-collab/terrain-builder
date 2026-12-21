using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Materials;

/// <summary>What a host (the Rhino command, a test, the Intent module) must be able to do for the natural-language operations.</summary>
public interface IMaterialHost
{
	/// <summary>Put the material on the objects of the scope; returns how many objects changed.</summary>
	int Apply(MaterialScope scope, PbrMaterial material, MaterialStyle style);

	/// <summary>Change the style of the objects of the scope that already carry a material (tint, size, rotation, roughness, relief); returns how many changed.</summary>
	int Adjust(MaterialScope scope, Func<MaterialStyle, MaterialStyle> change);

	/// <summary>Bring back the previous materials; returns how many objects were restored.</summary>
	int Undo();

	void SetSky(SkySpec sky);

	void Show(IReadOnlyList<PbrMaterial> materials);
}

public sealed class MaterialOperation
{
	public MaterialOperation(string id, string nameEn, string nameFr, string[] examplesEn, string[] examplesFr)
	{
		Id = id;
		NameEn = nameEn;
		NameFr = nameFr;
		ExamplesEn = examplesEn;
		ExamplesFr = examplesFr;
	}

	public string Id { get; }

	public string NameEn { get; }

	public string NameFr { get; }

	public string[] ExamplesEn { get; }

	public string[] ExamplesFr { get; }
}

/// <summary>The natural-language operations of the material module, with examples in both languages, and their execution against a host.</summary>
public static class MaterialOperations
{
	public static readonly IReadOnlyList<MaterialOperation> All = new[]
	{
		new MaterialOperation("material.apply", "Put a material on surfaces", "Mettre un matériau sur des surfaces", new[] { "make the selected wall red brick", "put slate on the roof", "all the ground grass" }, new[] { "mets le mur sélectionné en brique rouge", "mets de l'ardoise sur le toit", "tout le sol en gazon" }),
		new MaterialOperation("material.adjust", "Change size, rotation, shine, relief or colour", "Changer la taille, la rotation, la brillance, le relief ou la couleur", new[] { "make the pattern 20 percent smaller", "rotate the pattern 45 degrees", "make it shinier", "make the wall green" }, new[] { "motif 20 pour cent plus petit", "pivote le motif de 45 degrés", "plus brillant", "mets le mur en vert" }),
		new MaterialOperation("material.undo", "Undo the last material change", "Annuler le dernier changement de matériau", new[] { "undo the last material change", "restore the previous material" }, new[] { "annule le dernier changement de matériau", "rétablis le matériau précédent" }),
		new MaterialOperation("material.list", "List the materials", "Lister les matériaux", new[] { "what brick options are there", "list the materials" }, new[] { "quelles options de brique existent", "liste les matériaux" }),
		new MaterialOperation("sky.set", "Set the sky", "Choisir le ciel", new[] { "overcast sky", "set the sky to sunset", "golden hour" }, new[] { "ciel couvert", "mets le ciel au coucher du soleil", "heure dorée" })
	};

	public sealed class Outcome
	{
		public bool Done { get; set; }

		public int Changed { get; set; }

		public string Text { get; set; } = "";

		public MaterialIntent Intent { get; set; }
	}

	/// <summary>Understands and carries out a request. Unclear requests are never executed: the outcome then holds the question to ask.</summary>
	public static Outcome Run(string request, IMaterialHost host, MaterialStyle current, bool french)
	{
		MaterialIntent it = MaterialNl.Parse(request, french);
		return Execute(it, host, current);
	}

	public static Outcome Execute(MaterialIntent it, IMaterialHost host, MaterialStyle current)
	{
		if (host == null)
		{
			throw new ArgumentNullException("host");
		}
		Outcome o = new Outcome { Intent = it };
		bool fr = it.FrenchReply;
		MaterialStyle st = (current ?? new MaterialStyle()).Sanitised();
		if (it.Confidence < 0.6 || it.Op == MaterialOp.Clarify || it.Op == MaterialOp.None)
		{
			o.Text = !string.IsNullOrEmpty(it.Question) ? it.Question : (fr ? "Je n'ai pas compris la demande ; rien n'a été modifié." : "I did not understand the request; nothing was changed.");
			return o;
		}
		switch (it.Op)
		{
		case MaterialOp.Undo:
			o.Changed = host.Undo();
			o.Done = o.Changed > 0;
			o.Text = o.Done ? (fr ? o.Changed + " objet(s) restauré(s)." : "Restored " + o.Changed + " object(s).") : (fr ? "Rien à annuler." : "Nothing to undo.");
			return o;
		case MaterialOp.List:
			{
				IReadOnlyList<PbrMaterial> list = it.Candidates.Count > 0 ? it.Candidates.Select(MaterialLibrary.Find).Where(x => x != null).ToList() : (IReadOnlyList<PbrMaterial>)MaterialLibrary.All;
				host.Show(list);
				o.Done = true;
				o.Changed = 0;
				o.Text = (fr ? list.Count + " matériau(x) : " : list.Count + " material(s): ") + string.Join(", ", list.Take(12).Select(m => m.Name(fr)));
				return o;
			}
		case MaterialOp.Sky:
			{
				SkySpec sky = SkyLibrary.Find(it.SkyId);
				if (sky == null)
				{
					o.Text = fr ? "Ciel inconnu." : "Unknown sky.";
					return o;
				}
				host.SetSky(sky);
				o.Done = true;
				o.Text = (fr ? "Ciel : " : "Sky: ") + sky.Name(fr);
				return o;
			}
		case MaterialOp.Adjust:
			{
				MaterialIntent i2 = it;
				o.Changed = host.Adjust(it.Scope, s => ApplyAdjustment(s, i2));
				o.Done = o.Changed > 0;
				o.Text = o.Done ? (fr ? o.Changed + " objet(s) modifié(s)." : "Changed " + o.Changed + " object(s).") : (fr ? "Aucun objet sélectionné ne porte de matériau." : "None of the objects has a material to adjust.");
				return o;
			}
		default:
			{
				PbrMaterial m = MaterialLibrary.Find(it.MaterialId);
				if (m == null)
				{
					o.Text = fr ? "Matériau inconnu." : "Unknown material.";
					return o;
				}
				MaterialStyle s = ApplyAdjustment(st, it);
				o.Changed = host.Apply(it.Scope, m, s);
				o.Done = o.Changed > 0;
				o.Text = o.Done ? (fr ? m.NameFr + " appliqué à " + o.Changed + " objet(s)." : m.NameEn + " applied to " + o.Changed + " object(s).") : (fr ? "Aucun objet n'a été modifié." : "No object was changed.");
				return o;
			}
		}
	}

	public static MaterialStyle ApplyAdjustment(MaterialStyle s, MaterialIntent it)
	{
		MaterialStyle r = (s ?? new MaterialStyle()).Sanitised();
		r.Scale = r.Scale * it.ScaleFactor;
		r.RotationDeg = r.RotationDeg + it.RotationDeg;
		r.RoughnessShift = r.RoughnessShift + it.RoughnessShift;
		r.Relief = it.ReliefOff ? 0.0 : r.Relief * it.ReliefFactor;
		if (!string.IsNullOrEmpty(it.Tint))
		{
			r.Tint = it.Tint;
			r.TintStrength = Math.Max(r.TintStrength, 0.6);
		}
		return r.Sanitised();
	}
}
