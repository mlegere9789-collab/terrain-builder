using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>A command-line menu over chosen settings of the render commands (the render settings and the place and time settings): every option is a Rhino option whose English name is letters and digits only and whose label is localised; numbers, yes/no and lists are edited in place, text is asked for. Enter accepts. The dialog is the interactive way; this is for scripts.</summary>
internal static class RenderOptionMenu
{
	/// <summary>One setting: the object that holds it, its name and the prefix of its strings.</summary>
	public sealed class Entry
	{
		public object Target;
		public string Name;
		public string Prefix;
	}

	public static LocalizeStringPair Pair(Entry e)
	{
		return OptionPair.Of(e.Name, Loc.T(e.Prefix + ".opt." + e.Name));
	}

	public static List<Entry> Entries(object target, string prefix, IEnumerable<string> names)
	{
		return names.Select(n => new Entry { Target = target, Name = n, Prefix = prefix }).ToList();
	}

	/// <summary>Shows the menu until Enter. Returns false when cancelled.</summary>
	public static bool Run(string promptKey, IReadOnlyList<Entry> entries)
	{
		var toggles = new Dictionary<Entry, OptionToggle>();
		var doubles = new Dictionary<Entry, OptionDouble>();
		var ints = new Dictionary<Entry, OptionInteger>();
		var listIndex = new Dictionary<Entry, int>();
		var texts = new Dictionary<Entry, int>();
		while (true)
		{
			var go = new GetOption();
			go.SetCommandPrompt(Loc.T(promptKey));
			go.AcceptNothing(true);
			toggles.Clear();
			doubles.Clear();
			ints.Clear();
			listIndex.Clear();
			texts.Clear();
			foreach (Entry e in entries)
			{
				PropertyInfo p = e.Target.GetType().GetProperty(e.Name);
				Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
				object v = p.GetValue(e.Target);
				if (t == typeof(bool))
				{
					var tg = new OptionToggle((bool)v, Loc.T("render.no"), Loc.T("render.yes"));
					OptionPair.Added(go.AddOptionToggle(Pair(e), ref tg), e.Name);
					toggles[e] = tg;
				}
				else if (t == typeof(double))
				{
					var d = new OptionDouble((double)v);
					OptionPair.Added(go.AddOptionDouble(Pair(e), ref d, Loc.T(e.Prefix + ".opt." + e.Name)), e.Name);
					doubles[e] = d;
				}
				else if (t == typeof(int))
				{
					var i = new OptionInteger((int)v);
					OptionPair.Added(go.AddOptionInteger(Pair(e), ref i, Loc.T(e.Prefix + ".opt." + e.Name)), e.Name);
					ints[e] = i;
				}
				else if (t.IsEnum)
				{
					string[] values = Enum.GetNames(t);
					var items = values.Select(n => OptionPair.Of(n, Loc.T(e.Prefix + ".enum." + t.Name + "." + n))).ToList();
					listIndex[e] = OptionPair.Added(go.AddOptionList(Pair(e), items, Array.IndexOf(values, v.ToString())), e.Name);
				}
				else
				{
					texts[e] = OptionPair.Added(go.AddOption(Pair(e), OptionPair.Value(string.IsNullOrEmpty((string)v) ? "none" : "text", string.IsNullOrEmpty((string)v) ? Loc.T("render.auto") : (string)v)), e.Name);
				}
			}
			GetResult r = go.Get();
			foreach (var kv in toggles)
			{
				kv.Key.Target.GetType().GetProperty(kv.Key.Name).SetValue(kv.Key.Target, kv.Value.CurrentValue);
			}
			foreach (var kv in doubles)
			{
				kv.Key.Target.GetType().GetProperty(kv.Key.Name).SetValue(kv.Key.Target, kv.Value.CurrentValue);
			}
			foreach (var kv in ints)
			{
				kv.Key.Target.GetType().GetProperty(kv.Key.Name).SetValue(kv.Key.Target, kv.Value.CurrentValue);
			}
			foreach (var kv in listIndex)
			{
				PropertyInfo p = kv.Key.Target.GetType().GetProperty(kv.Key.Name);
				string[] values = Enum.GetNames(p.PropertyType);
				if (r == GetResult.Option && go.OptionIndex() == kv.Value)
				{
					int sel = go.Option().CurrentListOptionIndex;
					if (sel >= 0 && sel < values.Length)
					{
						p.SetValue(kv.Key.Target, Enum.Parse(p.PropertyType, values[sel]));
					}
				}
			}
			if (r == GetResult.Nothing)
			{
				return true;
			}
			if (r != GetResult.Option)
			{
				return false;
			}
			int chosen = go.OptionIndex();
			foreach (var kv in texts)
			{
				if (kv.Value == chosen)
				{
					PropertyInfo p = kv.Key.Target.GetType().GetProperty(kv.Key.Name);
					var gs = new GetString();
					gs.SetCommandPrompt(Loc.T(kv.Key.Prefix + ".opt." + kv.Key.Name));
					gs.AcceptNothing(true);
					gs.SetDefaultString((string)p.GetValue(kv.Key.Target) ?? "");
					GetResult sr = gs.GetLiteralString();
					if (sr == GetResult.String)
					{
						string text = gs.StringResult().Trim();
						p.SetValue(kv.Key.Target, text.Equals("none", StringComparison.OrdinalIgnoreCase) ? "" : text);
					}
					else if (sr == GetResult.Cancel)
					{
						return false;
					}
				}
			}
		}
	}
}
