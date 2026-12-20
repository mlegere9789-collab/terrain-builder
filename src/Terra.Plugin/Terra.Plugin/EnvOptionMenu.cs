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

/// <summary>A command-line menu over chosen EnvOptions: every option is a Rhino option whose English name is letters and digits only and whose label is localised; numbers, yes/no and lists are edited in place, text is asked for. Enter accepts. Used by the scripted form of TerrainReport (the dialog is the interactive way).</summary>
internal static class EnvOptionMenu
{
	public static LocalizeStringPair Pair(string name)
	{
		return OptionPair.Of(name, Loc.T("env.opt." + name));
	}

	/// <summary>Shows the menu until Enter. Returns false when cancelled.</summary>
	public static bool Run(string promptKey, EnvOptions o, IReadOnlyList<string> names)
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
				PropertyInfo p = typeof(EnvOptions).GetProperty(name);
				Type t = Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType;
				object v = p.GetValue(o);
				if (t == typeof(bool))
				{
					var tg = new OptionToggle((bool)v, Loc.T("env.no"), Loc.T("env.yes"));
					OptionPair.Added(go.AddOptionToggle(Pair(name), ref tg), name);
					toggles[name] = tg;
				}
				else if (t == typeof(double))
				{
					var d = new OptionDouble((double)v);
					OptionPair.Added(go.AddOptionDouble(Pair(name), ref d, Loc.T("env.opt." + name)), name);
					doubles[name] = d;
				}
				else if (t == typeof(int))
				{
					var i = new OptionInteger((int)v);
					OptionPair.Added(go.AddOptionInteger(Pair(name), ref i, Loc.T("env.opt." + name)), name);
					ints[name] = i;
				}
				else if (t.IsEnum)
				{
					string[] values = Enum.GetNames(t);
					var items = values.Select(n => OptionPair.Of(n, Loc.T("env.enum." + t.Name + "." + n))).ToList();
					int idx = OptionPair.Added(go.AddOptionList(Pair(name), items, Array.IndexOf(values, v.ToString())), name);
					listIndex[name] = idx;
				}
				else
				{
					texts[name] = OptionPair.Added(go.AddOption(Pair(name), OptionPair.Value(string.IsNullOrEmpty((string)v) ? "none" : (string)v, string.IsNullOrEmpty((string)v) ? Loc.T("env.auto") : (string)v)), name);
				}
			}
			GetResult r = go.Get();
			foreach (var kv in toggles)
			{
				typeof(EnvOptions).GetProperty(kv.Key).SetValue(o, kv.Value.CurrentValue);
			}
			foreach (var kv in doubles)
			{
				typeof(EnvOptions).GetProperty(kv.Key).SetValue(o, kv.Value.CurrentValue);
			}
			foreach (var kv in ints)
			{
				typeof(EnvOptions).GetProperty(kv.Key).SetValue(o, kv.Value.CurrentValue);
			}
			foreach (var kv in listIndex)
			{
				PropertyInfo p = typeof(EnvOptions).GetProperty(kv.Key);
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
					gs.SetCommandPrompt(Loc.T("env.opt." + kv.Key));
					gs.AcceptNothing(true);
					gs.SetDefaultString((string)typeof(EnvOptions).GetProperty(kv.Key).GetValue(o) ?? "");
					GetResult sr = gs.GetLiteralString();
					if (sr == GetResult.String)
					{
						string text = gs.StringResult().Trim();
						typeof(EnvOptions).GetProperty(kv.Key).SetValue(o, text.Equals("none", StringComparison.OrdinalIgnoreCase) ? "" : text);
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
