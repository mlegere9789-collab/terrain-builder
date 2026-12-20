using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Terra.Materials;

/// <summary>What was on an object before a material was applied, so it can be restored later (even in a new session).</summary>
public sealed class PreviousMaterial
{
	public bool HadTerraMaterial { get; set; }

	public string TerraId { get; set; } = "";

	public string TerraStyle { get; set; } = "";

	public string TerraPlan { get; set; } = "";

	public int MaterialIndex { get; set; } = -1;

	/// <summary>The Rhino ObjectMaterialSource value (0 layer, 1 object, 2 parent).</summary>
	public int MaterialSource { get; set; }

	public bool HadMapping { get; set; }

	public string Name { get; set; } = "";

	public string Serialize()
	{
		return JsonSerializer.Serialize(this);
	}

	public static bool TryParse(string text, out PreviousMaterial p)
	{
		p = null;
		if (string.IsNullOrEmpty(text) || text.Length > 8192)
		{
			return false;
		}
		try
		{
			p = JsonSerializer.Deserialize<PreviousMaterial>(text);
			return p != null;
		}
		catch (JsonException)
		{
			return false;
		}
	}
}

/// <summary>The text stored on an object (as user strings) to record that it carries a Terrain Builder material, so it can be re-sized, re-tinted or undone later.</summary>
public static class MaterialStamp
{
	public const string KeyId = "Terra.Material.Id";

	public const string KeyStyle = "Terra.Material.Style";

	public const string KeyPlan = "Terra.Material.Plan";

	public const string KeyPrevious = "Terra.Material.Previous";

	public const string KeyVersion = "Terra.Material.Version";

	public static readonly string[] AllKeys = { KeyId, KeyStyle, KeyPlan, KeyPrevious, KeyVersion };

	public static Dictionary<string, string> Write(PbrMaterial m, MaterialStyle style, MappingPlan plan)
	{
		MaterialStyle st = (style ?? new MaterialStyle()).Sanitised();
		Dictionary<string, string> d = new Dictionary<string, string>(StringComparer.Ordinal);
		d[KeyVersion] = "1";
		d[KeyId] = m.Id;
		d[KeyStyle] = JsonSerializer.Serialize(st);
		if (plan != null)
		{
			d[KeyPlan] = string.Join(";", plan.Kind.ToString(), V(plan.Origin), V(plan.U), V(plan.V), V(plan.Normal), Mx.Inv(plan.WidthUnits, "R"), Mx.Inv(plan.HeightUnits, "R"), plan.Orientation.ToString());
		}
		return d;
	}

	private static string V(Vec3 v)
	{
		return Mx.Inv(v.X, "R") + "," + Mx.Inv(v.Y, "R") + "," + Mx.Inv(v.Z, "R");
	}

	private static bool TryV(string s, out Vec3 v)
	{
		v = default(Vec3);
		string[] p = s.Split(',');
		double x, y, z;
		if (p.Length != 3 || !double.TryParse(p[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !double.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) || !double.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
		{
			return false;
		}
		v = new Vec3(x, y, z);
		return Mx.Finite(x) && Mx.Finite(y) && Mx.Finite(z);
	}

	public static bool TryRead(Func<string, string> get, out PbrMaterial material, out MaterialStyle style, out MappingPlan plan)
	{
		material = null;
		style = null;
		plan = null;
		string id = get(KeyId);
		if (string.IsNullOrEmpty(id))
		{
			return false;
		}
		material = MaterialLibrary.Find(id);
		if (material == null)
		{
			return false;
		}
		style = new MaterialStyle();
		string js = get(KeyStyle);
		if (!string.IsNullOrEmpty(js) && js.Length <= 4096)
		{
			try
			{
				MaterialStyle s = JsonSerializer.Deserialize<MaterialStyle>(js);
				if (s != null)
				{
					style = s.Sanitised();
				}
			}
			catch (JsonException)
			{
				style = new MaterialStyle();
			}
		}
		string pl = get(KeyPlan);
		if (!string.IsNullOrEmpty(pl))
		{
			string[] p = pl.Split(';');
			MappingKind kind;
			SurfaceOrientation orient;
			Vec3 o, u, v, n;
			double w, h;
			if (p.Length == 8 && Enum.TryParse(p[0], out kind) && TryV(p[1], out o) && TryV(p[2], out u) && TryV(p[3], out v) && TryV(p[4], out n) && double.TryParse(p[5], NumberStyles.Float, CultureInfo.InvariantCulture, out w) && double.TryParse(p[6], NumberStyles.Float, CultureInfo.InvariantCulture, out h) && Enum.TryParse(p[7], out orient) && w > 0 && h > 0 && Mx.Finite(w) && Mx.Finite(h))
			{
				plan = new MappingPlan { Kind = kind, Origin = o, U = u, V = v, Normal = n, WidthUnits = w, HeightUnits = h, Orientation = orient };
			}
		}
		return true;
	}
}

/// <summary>Undo and redo of material changes within a session. Each entry is one command; an entry holds the before and after state of every object it touched.</summary>
public sealed class MaterialHistory
{
	public sealed class Change
	{
		public Change(string key, string before, string after)
		{
			Key = key;
			Before = before;
			After = after;
		}

		public string Key { get; }

		public string Before { get; }

		public string After { get; }
	}

	public sealed class Entry
	{
		public Entry(string label, IReadOnlyList<Change> changes)
		{
			Label = label;
			Changes = changes;
		}

		public string Label { get; }

		public IReadOnlyList<Change> Changes { get; }
	}

	private readonly List<Entry> _undo = new List<Entry>();

	private readonly List<Entry> _redo = new List<Entry>();

	public MaterialHistory(int capacity = 50)
	{
		Capacity = Math.Max(1, capacity);
	}

	public int Capacity { get; }

	public bool CanUndo
	{
		get
		{
			return _undo.Count > 0;
		}
	}

	public bool CanRedo
	{
		get
		{
			return _redo.Count > 0;
		}
	}

	public int UndoCount
	{
		get
		{
			return _undo.Count;
		}
	}

	public void Push(Entry e)
	{
		if (e == null || e.Changes.Count == 0)
		{
			return;
		}
		_undo.Add(e);
		_redo.Clear();
		while (_undo.Count > Capacity)
		{
			_undo.RemoveAt(0);
		}
	}

	public Entry Undo()
	{
		if (_undo.Count == 0)
		{
			return null;
		}
		Entry e = _undo[_undo.Count - 1];
		_undo.RemoveAt(_undo.Count - 1);
		_redo.Add(e);
		return e;
	}

	public Entry Redo()
	{
		if (_redo.Count == 0)
		{
			return null;
		}
		Entry e = _redo[_redo.Count - 1];
		_redo.RemoveAt(_redo.Count - 1);
		_undo.Add(e);
		return e;
	}

	public void Clear()
	{
		_undo.Clear();
		_redo.Clear();
	}
}
