using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

public enum SlotType
{
	Number,
	Integer,
	Choice,
	Text,
	Bool,
	Date,
	Time
}

/// <summary>One value an operation understands. Numbers are metres, degrees or years; a number slot may be relative (key.add, key.scale).</summary>
public sealed class SlotSpec
{
	public string Key = "";

	public SlotType Type;

	public double Min = double.NegativeInfinity;

	public double Max = double.PositiveInfinity;

	public string[] Choices = new string[0];

	public string Unit = "";

	/// <summary>The slot also accepts Key.add and Key.scale.</summary>
	public bool Relative;

	public SlotSpec(string key, SlotType type)
	{
		Key = key;
		Type = type;
	}

	public SlotSpec Range(double min, double max)
	{
		Min = min;
		Max = max;
		return this;
	}

	public SlotSpec Of(params string[] choices)
	{
		Choices = choices;
		return this;
	}

	public SlotSpec In(string unit)
	{
		Unit = unit;
		return this;
	}

	public SlotSpec Rel()
	{
		Relative = true;
		return this;
	}
}

public enum Availability
{
	Available,
	/// <summary>The module is not built yet; the operation answers that honestly instead of doing something.</summary>
	NotYet
}

/// <summary>What an operation made of a clause.</summary>
public sealed class OpMatch
{
	public IntentOperation Op;

	/// <summary>How sure the operation is that the clause is meant for it (0 to 1), before the confidence model looks at the details.</summary>
	public double Score;

	public IntentCall Call;

	public Question Question;

	public List<string> Flags = new List<string>();

	/// <summary>The clause was understood but the operation is not available yet.</summary>
	public bool Unavailable;
}

public sealed class ParseEnv
{
	public IntentContext Context;

	public Lang Lang;

	public OperationRegistry Registry;

	public DateTime Today => Context.Today;
}

/// <summary>An operation of the language layer: it knows how to recognise a clause and how to turn the resulting call into a plan.</summary>
public abstract class IntentOperation
{
	public abstract string Id { get; }

	/// <summary>The module that owns the operation (Materials, Figures, Flora, Sun, City, AnyPlace, Geometry, Env, Plants, Render, Intent).</summary>
	public abstract string Module { get; }

	public abstract Bilingual Name { get; }

	public abstract string[] ExamplesEn { get; }

	public abstract string[] ExamplesFr { get; }

	public virtual Availability Availability => Availability.Available;

	public virtual IReadOnlyList<SlotSpec> Slots => new SlotSpec[0];

	/// <summary>Reads a clause. Returns null when the clause is not for this operation.</summary>
	public abstract OpMatch Match(Clause c, ParseEnv env);

	/// <summary>Turns a validated call into steps. The default is a plan with one step that says the operation cannot be planned.</summary>
	public virtual PlanPart Plan(IntentCall call, IntentContext ctx)
	{
		return PlanPart.Fail(new Bilingual("This operation has no plan.", "Cette opération n'a pas de plan."));
	}

	/// <summary>Several calls of this operation from one sentence become one (an edit with two changes).</summary>
	public virtual bool CanMerge => false;

	public virtual void Merge(IntentCall into, IntentCall other)
	{
		foreach (KeyValuePair<string, string> kv in other.Slots)
		{
			into.Slots[kv.Key] = kv.Value;
		}
		into.Assumptions.AddRange(other.Assumptions);
	}

	/// <summary>Checks a call that did not come from the parser (a saved plan, the optional LLM). Returns null when valid.</summary>
	public virtual string Validate(IntentCall call)
	{
		return SlotValidator.Validate(this, call);
	}

	protected OpMatch Make(double score, IntentCall call = null, Question q = null)
	{
		return new OpMatch { Op = this, Score = score, Call = call ?? new IntentCall { Operation = Id }, Question = q };
	}
}

public static class SlotValidator
{
	/// <summary>Every slot must be known, of the right type and inside its range. Returns an English reason or null.</summary>
	public static string Validate(IntentOperation op, IntentCall call)
	{
		foreach (KeyValuePair<string, string> kv in call.Slots)
		{
			string key = kv.Key;
			string baseKey = key;
			bool add = false, scale = false;
			if (key.EndsWith(".add", StringComparison.Ordinal))
			{
				baseKey = key.Substring(0, key.Length - 4);
				add = true;
			}
			else if (key.EndsWith(".scale", StringComparison.Ordinal))
			{
				baseKey = key.Substring(0, key.Length - 6);
				scale = true;
			}
			SlotSpec spec = op.Slots.FirstOrDefault(s => s.Key == baseKey);
			if (spec == null)
			{
				return "unknown value '" + key + "' for " + op.Id;
			}
			if ((add || scale) && !spec.Relative)
			{
				return "'" + baseKey + "' cannot be changed relatively";
			}
			string v = kv.Value ?? "";
			switch (spec.Type)
			{
			case SlotType.Number:
			case SlotType.Integer:
				{
					if (!double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || double.IsNaN(d) || double.IsInfinity(d))
					{
						return "'" + key + "' is not a number";
					}
					if (spec.Type == SlotType.Integer && Math.Abs(d - Math.Round(d)) > 1e-9)
					{
						return "'" + key + "' must be a whole number";
					}
					if (scale)
					{
						if (d <= 0 || d > 100)
						{
							return "'" + key + "' must be above 0 and at most 100";
						}
					}
					else if (!add && (d < spec.Min || d > spec.Max))
					{
						return "'" + key + "' must be between " + TextTools.Num(spec.Min) + " and " + TextTools.Num(spec.Max);
					}
					break;
				}
			case SlotType.Choice:
				if (spec.Choices.Length > 0 && !spec.Choices.Contains(v, StringComparer.OrdinalIgnoreCase))
				{
					return "'" + key + "' must be one of " + string.Join(", ", spec.Choices);
				}
				break;
			case SlotType.Bool:
				if (v != "true" && v != "false")
				{
					return "'" + key + "' must be true or false";
				}
				break;
			case SlotType.Date:
				if (!DateTime.TryParseExact(v, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime _))
				{
					return "'" + key + "' must be a date yyyy-MM-dd";
				}
				break;
			case SlotType.Time:
				if (!DateTime.TryParseExact(v, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime _))
				{
					return "'" + key + "' must be a time HH:mm";
				}
				break;
			}
		}
		return null;
	}
}

/// <summary>A module that brings operations to the language layer. Env, Plants and Render implement this in their own library; the plug-in finds them.</summary>
public interface IIntentModule
{
	string Name { get; }

	IEnumerable<IntentOperation> Operations { get; }
}

/// <summary>All the operations the language layer can understand. Modules add theirs; an operation that is "not available yet" is replaced when the module registers the real one.</summary>
public sealed class OperationRegistry
{
	private readonly Dictionary<string, IntentOperation> _ops = new Dictionary<string, IntentOperation>(StringComparer.Ordinal);

	private readonly List<string> _order = new List<string>();

	public IReadOnlyList<IntentOperation> All
	{
		get
		{
			lock (_ops)
			{
				return _order.Select(id => _ops[id]).ToList();
			}
		}
	}

	public IntentOperation Find(string id)
	{
		lock (_ops)
		{
			return id != null && _ops.TryGetValue(id, out IntentOperation op) ? op : null;
		}
	}

	/// <summary>Adds an operation. An operation with the same id replaces the old one only when the old one is a "not available yet" stand-in.</summary>
	public bool Register(IntentOperation op)
	{
		if (op == null)
		{
			throw new ArgumentNullException("op");
		}
		lock (_ops)
		{
			if (_ops.TryGetValue(op.Id, out IntentOperation old))
			{
				if (old.Availability == Availability.NotYet && op.Availability == Availability.Available)
				{
					_ops[op.Id] = op;
					return true;
				}
				return false;
			}
			_ops[op.Id] = op;
			_order.Add(op.Id);
			return true;
		}
	}

	public int RegisterModule(IIntentModule module)
	{
		int n = 0;
		foreach (IntentOperation op in module.Operations)
		{
			if (Register(op))
			{
				n++;
			}
		}
		return n;
	}

	/// <summary>The operations of the built-in modules, with stand-ins for the modules that are still being built.</summary>
	public static OperationRegistry CreateDefault()
	{
		OperationRegistry r = new OperationRegistry();
		foreach (IntentOperation op in BuiltinOperations.Create())
		{
			r.Register(op);
		}
		return r;
	}

	/// <summary>
	/// The registry of a session that has the tools of every module: the operations of <see cref="CreateDefault"/> with the site data, plant and render operations wired to their windows (the stand-ins are replaced).
	/// The command <c>TerrainDo</c> and <c>terra do</c> both use it, so that the two agree.
	/// </summary>
	public static OperationRegistry CreateFull()
	{
		OperationRegistry r = CreateDefault();
		r.RegisterModule(new EnvironmentCommandModule());
		r.RegisterModule(new RenderCommandModule());
		r.RegisterModule(new PlantsCommandModule());
		return r;
	}

	public IEnumerable<IntentOperation> Available => All.Where(o => o.Availability == Availability.Available);

	public IEnumerable<string> Modules => All.Select(o => o.Module).Distinct();
}
