using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>A command-line menu over chosen SunOptions: every option is a Rhino option whose English name is letters and digits only and whose label is localised; numbers, yes/no and lists are edited in place, text is asked for. Enter accepts. Used by the scripted forms of the sun commands (the dialog is the interactive way).</summary>
internal static class SunOptionMenu
{
	public static LocalizeStringPair Pair(string name)
	{
		return OptionPair.Of(name, Loc.T("sun.opt." + name));
	}

	/// <summary>Shows the menu until Enter. Returns false when cancelled.</summary>
	public static bool Run(string promptKey, SunOptions o, IReadOnlyList<string> names)
	{
		var toggles = new Dictionary<string, OptionToggle>();
		var doubles = new Dictionary<string, OptionDouble>();
		var ints = new Dictionary<string, OptionInteger>();
		var listIndex = new Dictionary<string, int>();
		var texts = new Dictionary<string, int>();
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
			foreach (string name in names)
			{
				PropertyInfo p = typeof(SunOptions).GetProperty(name);
				Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
				object v = p.GetValue(o);
				if (t == typeof(bool))
				{
					var tg = new OptionToggle((bool)v, Loc.T("sun.no"), Loc.T("sun.yes"));
					OptionPair.Added(go.AddOptionToggle(Pair(name), ref tg), name);
					toggles[name] = tg;
				}
				else if (t == typeof(double))
				{
					var d = new OptionDouble((double)v);
					OptionPair.Added(go.AddOptionDouble(Pair(name), ref d, Loc.T("sun.opt." + name)), name);
					doubles[name] = d;
				}
				else if (t == typeof(int))
				{
					var i = new OptionInteger((int)v);
					OptionPair.Added(go.AddOptionInteger(Pair(name), ref i, Loc.T("sun.opt." + name)), name);
					ints[name] = i;
				}
				else if (t.IsEnum)
				{
					string[] values = Enum.GetNames(t);
					var items = values.Select(n => OptionPair.Of(n, Loc.T("sun.enum." + t.Name + "." + n))).ToList();
					int idx = OptionPair.Added(go.AddOptionList(Pair(name), items, Array.IndexOf(values, v.ToString())), name);
					listIndex[name] = idx;
				}
				else
				{
					texts[name] = OptionPair.Added(go.AddOption(Pair(name), OptionPair.Value(string.IsNullOrEmpty((string)v) ? "none" : (string)v, string.IsNullOrEmpty((string)v) ? Loc.T("sun.auto") : (string)v)), name);
				}
			}
			GetResult r = go.Get();
			foreach (var kv in toggles)
			{
				typeof(SunOptions).GetProperty(kv.Key).SetValue(o, kv.Value.CurrentValue);
			}
			foreach (var kv in doubles)
			{
				typeof(SunOptions).GetProperty(kv.Key).SetValue(o, kv.Value.CurrentValue);
			}
			foreach (var kv in ints)
			{
				typeof(SunOptions).GetProperty(kv.Key).SetValue(o, kv.Value.CurrentValue);
			}
			foreach (var kv in listIndex)
			{
				PropertyInfo p = typeof(SunOptions).GetProperty(kv.Key);
				string[] values = Enum.GetNames(p.PropertyType);
				if (r == GetResult.Option && go.OptionIndex() == kv.Value)
				{
					int sel = go.Option().CurrentListOptionIndex;
					if (sel >= 0 && sel < values.Length)
					{
						p.SetValue(o, Enum.Parse(p.PropertyType, values[sel]));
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
					var gs = new GetString();
					gs.SetCommandPrompt(Loc.T("sun.opt." + kv.Key));
					gs.AcceptNothing(true);
					gs.SetDefaultString((string)typeof(SunOptions).GetProperty(kv.Key).GetValue(o) ?? "");
					GetResult sr = gs.GetLiteralString();
					if (sr == GetResult.String)
					{
						string text = gs.StringResult().Trim();
						typeof(SunOptions).GetProperty(kv.Key).SetValue(o, text.Equals("none", StringComparison.OrdinalIgnoreCase) ? "" : text);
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
