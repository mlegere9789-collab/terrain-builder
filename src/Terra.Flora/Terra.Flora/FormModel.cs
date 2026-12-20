using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Flora;

public enum FloraMode
{
	Tree,
	Lawn
}

public enum ControlKind
{
	SpeciesPicker,
	MixEditor,
	Slider,
	Stepper,
	Check,
	Dropdown,
	Text
}

/// <summary>A row of the tree/lawn dialogs, described without any UI toolkit so its rules can be tested.</summary>
public sealed class FormRow
{
	public FloraOption Option;

	public ControlKind Control;

	public string Label;

	public string Tip;

	public double Min;

	public double Max;

	public double Step;

	public int Decimals;

	/// <summary>Dropdown items: stored value and displayed label in the current language.</summary>
	public List<KeyValuePair<string, string>> Items = new List<KeyValuePair<string, string>>();

	public bool Common => Option.Common;
}

public static class FloraForm
{
	public static string ChoiceKey(string path, string value)
	{
		return "flora.choice." + path + "." + value;
	}

	private static bool InMode(FloraOption o, FloraMode mode)
	{
		if (mode == FloraMode.Tree)
		{
			return o.Path.StartsWith("Tree.", StringComparison.Ordinal);
		}
		// a lawn has its own settings plus the season and the place (the date decides how green it is)
		return o.Path.StartsWith("Lawn.", StringComparison.Ordinal) || o.Path == "Tree.Season" || o.Path == "Tree.Date" || o.Path == "Tree.Latitude";
	}

	public static double StepFor(FloraOption o)
	{
		double r = o.Max - o.Min;
		if (o.Type == OptionType.Integer)
		{
			return 1;
		}
		if (r <= 2.01)
		{
			return 0.05;
		}
		if (r <= 25)
		{
			return 0.1;
		}
		if (r <= 200)
		{
			return 0.5;
		}
		return 1;
	}

	public static FormRow Row(FloraOption o, bool french)
	{
		FormRow r = new FormRow();
		r.Option = o;
		FloraSettingsCatalog.Entry e = FloraSettingsCatalog.Find(o.Path);
		r.Label = french ? e.LabelFr : e.LabelEn;
		r.Tip = french ? e.TipFr : e.TipEn;
		r.Min = o.Min;
		r.Max = o.Max;
		r.Step = StepFor(o);
		r.Decimals = (o.Type == OptionType.Integer) ? 0 : (r.Step < 0.1 ? 2 : (r.Step < 1 ? 1 : 0));
		switch (o.Type)
		{
			case OptionType.Bool:
				r.Control = ControlKind.Check;
				break;
			case OptionType.Choice:
				if (o.Path == "Tree.Species")
				{
					r.Control = ControlKind.SpeciesPicker;
				}
				else
				{
					r.Control = ControlKind.Dropdown;
					foreach (string c in o.Choices)
					{
						string key = ChoiceKey(o.Path, c);
						string text = french ? FrenchOf(key) : EnglishOf(key);
						r.Items.Add(new KeyValuePair<string, string>(c, text));
					}
				}
				break;
			case OptionType.Integer:
				r.Control = ControlKind.Stepper;
				break;
			case OptionType.Number:
				r.Control = (o.Max - o.Min) <= 1000 ? ControlKind.Slider : ControlKind.Stepper;
				break;
			default:
				r.Control = (o.Path == "Lawn.Mix") ? ControlKind.MixEditor : ControlKind.Text;
				break;
		}
		return r;
	}

	private static string EnglishOf(string key)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table("en");
		string v;
		return t.TryGetValue(key, out v) ? v : key;
	}

	private static string FrenchOf(string key)
	{
		IReadOnlyDictionary<string, string> t = Localization.Table("fr");
		string v;
		return t.TryGetValue(key, out v) && v.Length > 0 ? v : EnglishOf(key);
	}

	/// <summary>Rows to show for a mode: the common ones always, the others only through "More settings" and filtered by the search text.</summary>
	public static List<FormRow> Rows(FloraMode mode, bool french, bool commonOnly, string query = null)
	{
		IEnumerable<FloraOption> opts = FloraSettings.Options.Where((FloraOption o) => InMode(o, mode));
		if (commonOnly)
		{
			opts = opts.Where((FloraOption o) => o.Common);
		}
		else
		{
			opts = opts.Where((FloraOption o) => !o.Common);
			if (!string.IsNullOrWhiteSpace(query))
			{
				HashSet<string> hits = new HashSet<string>(FloraSettingsCatalog.Search(query).Select((FloraSettingsCatalog.Entry h) => h.Path), StringComparer.OrdinalIgnoreCase);
				opts = opts.Where((FloraOption o) => hits.Contains(o.Path));
			}
		}
		return opts.Select((FloraOption o) => Row(o, french)).ToList();
	}

	/// <summary>Species list entries for the picker: display name in the language, Latin name and suitability for the zone.</summary>
	public static List<KeyValuePair<TreeSpecies, string>> SpeciesItems(string query, string zone, bool french)
	{
		List<TreeSpecies> hits = SpeciesLibrary.Search(query);
		if (!string.IsNullOrEmpty(zone) && string.IsNullOrWhiteSpace(query))
		{
			hits = hits.OrderByDescending((TreeSpecies s) => (int)SpeciesAdvisor.Rate(s, zone)).ThenBy((TreeSpecies s) => s.Name(french), StringComparer.CurrentCulture).ToList();
		}
		return hits.Select((TreeSpecies s) => new KeyValuePair<TreeSpecies, string>(s, s.Name(french) + " \u2014 " + s.Latin)).ToList();
	}
}
