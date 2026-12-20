using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.City;

/// <summary>The outcome of an edit: it either changed the model or explains why not.</summary>
public sealed class EditResult
{
	public bool Ok { get; }

	public Msg Message { get; }

	public EditResult(bool ok, Msg message)
	{
		Ok = ok;
		Message = message;
	}
}

/// <summary>
/// M1.5 editable city: change the outline, height, base or roof of an object, move, lock, delete or add objects, with undo and redo.
/// An edited object keeps its edit when the city is updated from new data.
/// </summary>
public sealed class CityEditor
{
	private sealed class Step
	{
		public string Id;

		public CityObject Before;

		public CityObject After;

		public int Index = -1;
	}

	private readonly Stack<Step> _undo = new Stack<Step>();

	private readonly Stack<Step> _redo = new Stack<Step>();

	public CityModel Model { get; }

	public bool CanUndo => _undo.Count > 0;

	public bool CanRedo => _redo.Count > 0;

	public CityEditor(CityModel model)
	{
		Model = model ?? throw new ArgumentNullException("model");
	}

	private EditResult Fail(Msg m)
	{
		return new EditResult(false, m);
	}

	private EditResult Done(string id, CityObject before, CityObject after, int index = -1)
	{
		_undo.Push(new Step { Id = id, Before = before, After = after, Index = index });
		_redo.Clear();
		return new EditResult(true, CityMessages.EditApplied(id));
	}

	private bool Get(string id, bool allowLocked, out CityObject o, out EditResult err)
	{
		o = Model.Find(id);
		err = null;
		if (o == null)
		{
			err = Fail(CityMessages.NotFound(id));
			return false;
		}
		if (o.Locked && !allowLocked)
		{
			err = Fail(CityMessages.Locked(id));
			return false;
		}
		return true;
	}

	private void Replace(string id, CityObject with, int insertAt = -1)
	{
		int ix = Model.Objects.FindIndex((CityObject q) => q.Id == id);
		if (with == null)
		{
			if (ix >= 0)
			{
				Model.Objects.RemoveAt(ix);
			}
			return;
		}
		if (ix >= 0)
		{
			Model.Objects[ix] = with;
		}
		else if (insertAt >= 0 && insertAt <= Model.Objects.Count)
		{
			Model.Objects.Insert(insertAt, with);
		}
		else
		{
			Model.Objects.Add(with);
		}
	}

	/// <summary>Why an outline is not usable ("" when it is).</summary>
	public static string OutlineProblem(Polygon p)
	{
		if (p == null || p.Outer == null || p.Outer.Length < 3)
		{
			return "fewer than three corners";
		}
		Polygon q = p.Clone();
		q.Normalize();
		if (q.Outer.Length < 3)
		{
			return "fewer than three corners";
		}
		if (!Poly.IsSimple(q))
		{
			return "the outline crosses itself";
		}
		if (q.Area < 1.0)
		{
			return "the area is under 1 square metre";
		}
		return "";
	}

	public EditResult SetFootprint(string id, Polygon outline)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		string why = OutlineProblem(outline);
		if (why.Length > 0)
		{
			return Fail(CityMessages.BadOutline(id, why));
		}
		CityObject after = o.Clone();
		after.Footprint = outline.Clone();
		after.Footprint.Normalize();
		after.EditedFootprint = true;
		if (after.Line.Length > 0)
		{
			after.Line = new Pt[0];
		}
		Replace(id, after);
		return Done(id, o, after);
	}

	/// <summary>Sets the height of the highest point of the roof above the base of the walls.</summary>
	public EditResult SetHeight(string id, double height)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		if (!Compat.IsFinite(height) || height <= 0.0)
		{
			return Fail(CityMessages.BadOutline(id, "the height must be above zero"));
		}
		CityObject after = o.Clone();
		double dz = height - o.Height;
		after.Roof.Raise(dz);
		after.Roof.Source = "edited";
		after.EditedHeight = true;
		Replace(id, after);
		return Done(id, o, after);
	}

	/// <summary>Sets the eave height (the lowest roof edge) above the base, keeping the roof's slopes.</summary>
	public EditResult SetEaveHeight(string id, double eaveHeight)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		if (!Compat.IsFinite(eaveHeight) || eaveHeight <= 0.0)
		{
			return Fail(CityMessages.BadOutline(id, "the height must be above zero"));
		}
		CityObject after = o.Clone();
		after.Roof.Raise(eaveHeight - o.EaveHeight);
		after.Roof.Source = "edited";
		after.EditedHeight = true;
		Replace(id, after);
		return Done(id, o, after);
	}

	/// <summary>Moves the wall bottoms to a new height, keeping the roof where it is.</summary>
	public EditResult SetBase(string id, double baseZ)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		if (!Compat.IsFinite(baseZ) || baseZ >= o.TopZ)
		{
			return Fail(CityMessages.BadOutline(id, "the base must be below the roof"));
		}
		CityObject after = o.Clone();
		after.BaseZ = baseZ;
		after.EditedHeight = true;
		Replace(id, after);
		return Done(id, o, after);
	}

	/// <summary>Replaces the roof by a new form over the same outline (the eave height is kept).</summary>
	public EditResult SetRoof(string id, RoofType type, double slopeDeg, double? ridgeAxisDeg = null)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		CityObject after = o.Clone();
		double eave = o.EaveZ;
		if (type == RoofType.Flat || type == RoofType.Complex)
		{
			// a flat roof keeps the height of the old highest point so that the building does not shrink
			eave = o.TopZ;
		}
		after.Roof = RoofFactory.Make(type, o.Footprint, eave, slopeDeg, ridgeAxisDeg, "edited");
		after.Lod = 2;
		after.EditedRoof = true;
		Replace(id, after);
		return Done(id, o, after);
	}

	public EditResult Move(string id, double dx, double dy, double dz)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		CityObject after = o.Clone();
		after.Footprint = o.Footprint.Translated(dx, dy);
		after.Line = o.Line.Select((Pt p) => new Pt(p.X + dx, p.Y + dy)).ToArray();
		after.Roof.Move(dx, dy);
		after.Roof.Raise(dz);
		after.BaseZ += dz;
		after.EditedFootprint = true;
		Replace(id, after);
		return Done(id, o, after);
	}

	public EditResult SetKind(string id, CityKind kind)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		CityObject after = o.Clone();
		after.Kind = kind;
		Replace(id, after);
		return Done(id, o, after);
	}

	public EditResult SetLocked(string id, bool locked)
	{
		if (!Get(id, true, out CityObject o, out EditResult err))
		{
			return err;
		}
		CityObject after = o.Clone();
		after.Locked = locked;
		Replace(id, after);
		return Done(id, o, after);
	}

	public EditResult Delete(string id)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		int index = Model.Objects.FindIndex((CityObject q) => q.Id == id);
		Replace(id, null);
		return Done(id, o, null, index);
	}

	/// <summary>Takes the edit marks off an object (the next update replaces it by the measured geometry).</summary>
	public EditResult ClearEdits(string id)
	{
		if (!Get(id, false, out CityObject o, out EditResult err))
		{
			return err;
		}
		CityObject after = o.Clone();
		after.EditedFootprint = false;
		after.EditedHeight = false;
		after.EditedRoof = false;
		after.Fingerprint = "";
		Replace(id, after);
		return Done(id, o, after);
	}

	/// <summary>Adds a building you draw: an outline, a height of the highest point above the base, a roof form.</summary>
	public EditResult Add(Polygon outline, double baseZ, double eaveHeight, RoofType roof, double slopeDeg, out string newId, CityKind kind = CityKind.Building)
	{
		newId = "";
		string why = OutlineProblem(outline);
		if (why.Length > 0)
		{
			return Fail(CityMessages.BadOutline("(new)", why));
		}
		if (!Compat.IsFinite(eaveHeight) || eaveHeight <= 0.0 || !Compat.IsFinite(baseZ))
		{
			return Fail(CityMessages.BadOutline("(new)", "the height must be above zero"));
		}
		CityObject o = new CityObject
		{
			Id = Model.NextId(kind),
			Kind = kind,
			Footprint = outline.Clone(),
			BaseZ = baseZ,
			Lod = roof == RoofType.Flat ? 1 : 2,
			EditedFootprint = true,
			EditedHeight = true,
			EditedRoof = true,
			Confidence = 1.0
		};
		o.Footprint.Normalize();
		o.Name = o.Id;
		o.Roof = RoofFactory.Make(roof, o.Footprint, baseZ + eaveHeight, slopeDeg, null, "edited");
		Model.Objects.Add(o);
		newId = o.Id;
		return Done(o.Id, null, o.Clone());
	}

	public bool Undo()
	{
		if (_undo.Count == 0)
		{
			return false;
		}
		Step s = _undo.Pop();
		Replace(s.Id, s.Before?.Clone(), s.Index);
		_redo.Push(s);
		return true;
	}

	public bool Redo()
	{
		if (_redo.Count == 0)
		{
			return false;
		}
		Step s = _redo.Pop();
		Replace(s.Id, s.After?.Clone());
		_undo.Push(s);
		return true;
	}
}
