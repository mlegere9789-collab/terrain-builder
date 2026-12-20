using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class WizardModel
{
	private static readonly string[] None = Array.Empty<string>();

	private static readonly Lazy<IReadOnlyList<StepInfo>> Table = new Lazy<IReadOnlyList<StepInfo>>(Build);

	public static IReadOnlyList<StepInfo> Steps => Table.Value;

	public static StepInfo Quick => Steps[0];

	public static IEnumerable<StepInfo> NumberedSteps => Steps.Skip(1);

	public static StepInfo Step(StepId id)
	{
		return Steps[(int)id];
	}

	public static (StepInfo step, StepSection section)? Placement(string controlId)
	{
		string controlId2 = controlId;
		foreach (StepInfo step in Steps)
		{
			foreach (StepSection section in step.Sections)
			{
				if (section.Controls.Any((string c) => c.Equals(controlId2, StringComparison.OrdinalIgnoreCase)))
				{
					return (step, section);
				}
			}
		}
		return null;
	}

	public static StepSection SectionOf(SettingEntry e)
	{
		return Placement(e.Path).Value.section;
	}

	private static string SectionId(SettingEntry e)
	{
		string path = e.Path;
		string group = e.Group;
		switch (e.Step)
		{
		case WizardStep.Data:
		{
			if (IsAreaSetting(path))
			{
				return "Area";
			}
			if (path.StartsWith("Texture.", StringComparison.Ordinal))
			{
				return "Photos";
			}
			bool flag = group.StartsWith("Audit", StringComparison.Ordinal);
			if (!flag)
			{
				bool flag2 = ((path == "Acknowledged" || path == "AcknowledgeAllWarnings") ? true : false);
				flag = flag2;
			}
			if (flag || path.StartsWith("Surface.", StringComparison.Ordinal) || path.StartsWith("DataOps.Fill.", StringComparison.Ordinal) || path.StartsWith("DataOps.SeaLevel.", StringComparison.Ordinal) || path.StartsWith("DataOps.Smoothing.", StringComparison.Ordinal))
			{
				return "Check";
			}
			return "Files";
		}
		case WizardStep.Model:
			return e.Section.ToString();
		default:
			if (path.StartsWith("Limits.", StringComparison.Ordinal) || path == "DataOps.MemoryBudgetMB")
			{
				return "Performance";
			}
			return "Output";
		}
	}

	public static bool IsAreaSetting(string p)
	{
		bool flag;
		switch (p)
		{
		case "SnapToNodes":
		case "Document.AoiCurveId":
		case "DataOps.BufferMeters":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			return p.StartsWith("DataOps.AoiFrom.", StringComparison.Ordinal);
		}
		return true;
	}

	private static IReadOnlyList<SettingEntry> Settings(StepId step, string section, SettingTier tier)
	{
		string section2 = section;
		return SettingsCatalog.All.Where((SettingEntry e) => e.Step == (WizardStep)step && SectionId(e) == section2 && e.Tier == tier).ToList();
	}

	private static StepSection Sec(StepId step, string id, string en, string fr, params string[] widgets)
	{
		return new StepSection(id, en, fr, widgets, Settings(step, id, SettingTier.Common), Settings(step, id, SettingTier.More));
	}

	private static IReadOnlyList<StepInfo> Build()
	{
		return new StepInfo[4]
		{
			new StepInfo(StepId.Quick, 0, "Quick start", "Démarrage rapide", "Three choices and one button: your data, your area, and what you want.", "Trois choix et un bouton : vos données, votre zone et ce que vous voulez.", new StepSection[1]
			{
				new StepSection("Quick", "Quick start", "Démarrage rapide", new string[6] { "quick-data", "quick-area", "quick-goal", "quick-detail", "quick-estimate", "quick-build" }, Array.Empty<SettingEntry>(), Array.Empty<SettingEntry>())
			}),
			new StepInfo(StepId.Data, 1, "Data and area", "Données et zone", "Add your elevation files and photos, then choose on the map which part to build. The check of the files is one line that opens only when you must decide something.", "Ajoutez vos fichiers d'altitude et vos photos, puis choisissez sur la carte la partie à construire. Le contrôle des fichiers tient en une ligne qui ne s'ouvre que si vous devez décider quelque chose.", new StepSection[4]
			{
				Sec(StepId.Data, "Files", "Files", "Fichiers", "files", "audit-summary"),
				Sec(StepId.Data, "Area", "Area", "Zone", "map", "shapes", "saved-areas", "areas", "zones", "redetail", "sections", "breaklines"),
				Sec(StepId.Data, "Photos", "Photos", "Photos", "photos"),
				Sec(StepId.Data, "Check", "Check and repair", "Contrôle et réparation")
			}),
			new StepInfo(StepId.Model, 2, "Model", "Modèle", "How the model is made: its surface, the solid block under it, and its colours and contour lines.", "Comment le modèle est fait : sa surface, le bloc solide dessous, ses couleurs et ses courbes de niveau.", new StepSection[3]
			{
				Sec(StepId.Model, "Surface", "Surface (level of detail)", "Surface (niveau de détail)"),
				Sec(StepId.Model, "Solid", "Solid (base, shell, tiles)", "Solide (base, coque, dalles)"),
				Sec(StepId.Model, "Style", "Style (colours, contours)", "Style (couleurs, courbes de niveau)")
			}),
			new StepInfo(StepId.Build, 3, "Build", "Construire", "Check the summary and the estimate, build, then read the verification result and export.", "Vérifiez le résumé et l'estimation, construisez, puis lisez le résultat de la vérification et exportez.", new StepSection[3]
			{
				Sec(StepId.Build, "Summary", "Summary and build", "Résumé et construction", "summary", "estimate", "build", "verification"),
				Sec(StepId.Build, "Output", "Export and report", "Export et rapport", "export", "report"),
				Sec(StepId.Build, "Performance", "Speed and memory", "Vitesse et mémoire")
			})
		};
	}

	public static IReadOnlyList<ChangedSetting> ChangedSettings(Job job)
	{
		Job job2 = new Job();
		List<ChangedSetting> list = new List<ChangedSetting>();
		foreach (SettingEntry item in SettingsCatalog.All)
		{
			if (!(item.Path == "Document.AoiCurveId"))
			{
				string text = item.Option.GetText(job);
				string text2 = item.Option.GetText(job2);
				if (!string.Equals(text, text2, StringComparison.Ordinal))
				{
					list.Add(new ChangedSetting(item, text, text2));
				}
			}
		}
		return (from x in list.Select((ChangedSetting c, int i) => (c: c, i: i))
			orderby Order(x.c), x.i
			select x.c).ToList();
		static int Order(ChangedSetting c)
		{
			(StepInfo step, StepSection section) p = Placement(c.Path).Value;
			return (int)p.step.Id * 100 + Array.FindIndex(p.step.Sections.ToArray(), (StepSection s) => s.Id == p.section.Id);
		}
	}

	public static string DifferSentence(int n, bool french)
	{
		if (n != 0)
		{
			if (french)
			{
				return $"{n} réglage{((n > 1) ? "s" : "")} diffère{((n > 1) ? "nt" : "")} de ceux recommandés";
			}
			return $"{n} setting{((n > 1) ? "s" : "")} differ{((n > 1) ? "" : "s")} from the recommended ones";
		}
		if (!french)
		{
			return "All settings are the recommended ones";
		}
		return "Tous les réglages sont ceux recommandés";
	}

	public static int ResetToDefaults(Job job)
	{
		int num = 0;
		foreach (ChangedSetting item in ChangedSettings(job))
		{
			if (JobOptions.TrySet(job, item.Path, item.Default, out string _))
			{
				num++;
			}
		}
		return num;
	}

	public static string PlainValue(SettingEntry e, string text, bool french)
	{
		Type type = Nullable.GetUnderlyingType(e.Type) ?? e.Type;
		if (type == typeof(bool))
		{
			if (!(text == "true"))
			{
				if (!french)
				{
					return "no";
				}
				return "non";
			}
			if (!french)
			{
				return "yes";
			}
			return "oui";
		}
		if (text == "auto")
		{
			if (!french)
			{
				return "automatic";
			}
			return "automatique";
		}
		if (text.Length == 0)
		{
			if (!french)
			{
				return "(empty)";
			}
			return "(vide)";
		}
		if (type.IsEnum)
		{
			return OptionNames.Humanize(text).ToLowerInvariant();
		}
		return text;
	}
}
