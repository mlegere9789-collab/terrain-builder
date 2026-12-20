using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class WizardUi
{
	public const int SubGroupThreshold = 10;

	public const double MinZoneError = 0.005;

	public static readonly IReadOnlyList<PathControl> CommonPath = new PathControl[34]
	{
		new PathControl(StepId.Quick, "quick-data", ControlType.Button),
		new PathControl(StepId.Quick, "quick-add-folder", ControlType.Button),
		new PathControl(StepId.Quick, "quick-add-files", ControlType.Button),
		new PathControl(StepId.Quick, "quick-area", ControlType.Map),
		new PathControl(StepId.Quick, "quick-site-outline", ControlType.Button),
		new PathControl(StepId.Quick, "quick-whole-data", ControlType.Button),
		new PathControl(StepId.Quick, "quick-draw-area", ControlType.Button),
		new PathControl(StepId.Quick, "quick-goal", ControlType.Check),
		new PathControl(StepId.Quick, "quick-detail", ControlType.Segmented),
		new PathControl(StepId.Quick, "quick-preview", ControlType.Button),
		new PathControl(StepId.Quick, "quick-build", ControlType.Button),
		new PathControl(StepId.Quick, "quick-customize", ControlType.Button),
		new PathControl(StepId.Data, "files", ControlType.List),
		new PathControl(StepId.Data, "add-folder", ControlType.Button),
		new PathControl(StepId.Data, "add-files", ControlType.Button),
		new PathControl(StepId.Data, "audit-summary", ControlType.Label),
		new PathControl(StepId.Data, "map", ControlType.Map),
		new PathControl(StepId.Data, "area-mode", ControlType.Dropdown),
		new PathControl(StepId.Data, "area-saved", ControlType.Dropdown),
		new PathControl(StepId.Data, "extras", ControlType.Expander),
		new PathControl(StepId.Data, "extra-areas-mode", ControlType.Dropdown),
		new PathControl(StepId.Data, "zone-mode", ControlType.Dropdown),
		new PathControl(StepId.Data, "zone-detail", ControlType.Dropdown),
		new PathControl(StepId.Data, "redetail-mode", ControlType.Dropdown),
		new PathControl(StepId.Data, "redetail-detail", ControlType.Dropdown),
		new PathControl(StepId.Data, "section-mode", ControlType.Dropdown),
		new PathControl(StepId.Data, "breaklines-pick", ControlType.Button),
		new PathControl(StepId.Model, "model-surface", ControlType.Expander),
		new PathControl(StepId.Model, "model-solid", ControlType.Expander),
		new PathControl(StepId.Model, "model-style", ControlType.Expander),
		new PathControl(StepId.Build, "summary", ControlType.Label),
		new PathControl(StepId.Build, "build", ControlType.Button),
		new PathControl(StepId.Build, "preview", ControlType.Button),
		new PathControl(StepId.Build, "reset-recommended", ControlType.Button)
	};

	private static readonly Dictionary<string, (string en, string fr)> Groups = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
	{
		["Origin"] = ("Position and scale", "Position et échelle"),
		["OriginChoice"] = ("Where the model sits", "Position du modèle"),
		["Surface"] = ("Surface mesh", "Maillage de surface"),
		["Derived"] = ("Derived products", "Produits dérivés"),
		["Sun"] = ("Sun and shadow", "Soleil et ombres"),
		["Env"] = ("Site data and report", "Données du site et rapport"),
		["Render"] = ("Render and export", "Rendu et export"),
		["Intent"] = ("Natural-language commands", "Commandes en langage naturel"),
		["Derived.UnderBuilding"] = ("Ground under buildings", "Sol sous les bâtiments"),
		["Extras.Context"] = ("Context layer", "Couche de contexte"),
		["Extras.CutFill"] = ("Cut and fill", "Déblai et remblai"),
		["Extras.ControlSurface"] = ("Control-point surface", "Surface à points de contrôle"),
		["Extras.QuadMesh"] = ("Quad mesh", "Maillage quadrangulaire"),
		["DataOps.Mesh"] = ("Mesh clean-up", "Nettoyage du maillage"),
		["Tin"] = ("Adaptive mesh", "Maillage adaptatif"),
		["Tin.Lod"] = ("Levels of detail", "Niveaux de détail"),
		["Height"] = ("Heights", "Altitudes"),
		["Audit"] = ("Check of the files", "Contrôle des fichiers"),
		["Texture"] = ("Photos on the model", "Photos sur le modèle"),
		["Points"] = ("Point clouds", "Nuages de points"),
		["Input"] = ("File reading", "Lecture des fichiers"),
		["DataOps.Smoothing"] = ("Smoothing", "Lissage"),
		["DataOps.Fill"] = ("Filling gaps", "Comblement des trous"),
		["DataOps.SeaLevel"] = ("Sea level", "Niveau de la mer"),
		["DataOps.Resample"] = ("Resampling", "Rééchantillonnage"),
		["DataOps.Seams"] = ("Seams between tiles", "Raccords entre dalles"),
		["Job"] = ("General", "Général"),
		["Solid"] = ("Solid block", "Bloc solide"),
		["Solid.Extras"] = ("Layers and steps", "Couches et marches"),
		["Solid.Extras.Keys"] = ("Alignment keys", "Clés d'alignement"),
		["Solid.Extras.Labels"] = ("Labels on the block", "Étiquettes sur le bloc"),
		["Extras.Printer"] = ("Printer", "Imprimante"),
		["Style"] = ("Colours and shading", "Couleurs et ombrage"),
		["Style.Water"] = ("Water", "Eau"),
		["Style.Masks"] = ("Filled and water areas", "Zones comblées et eau"),
		["Derived.Contours"] = ("Contour lines", "Courbes de niveau"),
		["Derived.Labels"] = ("Contour labels", "Étiquettes des courbes"),
		["Derived.Spot"] = ("Spot heights", "Points cotés"),
		["Derived.Grid"] = ("Coordinate grid", "Quadrillage"),
		["Derived.Curvature"] = ("Curvature", "Courbure"),
		["Verify"] = ("Verification", "Vérification"),
		["Document"] = ("In the Rhino document", "Dans le document Rhino"),
		["Extras.Snapshot"] = ("Snapshot", "Instantané"),
		["DataOps"] = ("Data operations", "Opérations sur les données"),
		["Limits"] = ("Limits", "Limites"),
		["Limits.Chunk"] = ("Processing in blocks", "Traitement par blocs"),
		["Materials"] = ("Materials and sky", "Matériaux et ciel"),
		["DataOps.AoiFrom"] = ("Area from a file or the mosaic", "Zone depuis un fichier ou la mosaïque")
	};

	public static bool IsTyped(SettingEntry e)
	{
		Type type = Nullable.GetUnderlyingType(e.Type) ?? e.Type;
		if (type != typeof(bool))
		{
			return !type.IsEnum;
		}
		return false;
	}

	public static JumpTarget? Locate(string controlId)
	{
		(StepInfo, StepSection)? tuple = WizardModel.Placement(controlId);
		if (!tuple.HasValue)
		{
			return null;
		}
		(StepInfo, StepSection) value = tuple.Value;
		StepInfo item = value.Item1;
		StepSection item2 = value.Item2;
		SettingEntry e = SettingsCatalog.Find(controlId);
		if (e != null && item2.More.Any((SettingEntry m) => m.Path.Equals(e.Path, StringComparison.OrdinalIgnoreCase)))
		{
			MoreGroup moreGroup = MoreGroups(item2).FirstOrDefault((MoreGroup x) => x.Entries.Any((SettingEntry m) => m.Path.Equals(e.Path, StringComparison.OrdinalIgnoreCase)));
			return new JumpTarget(item.Id, item2.Id, InMore: true, (moreGroup != null && moreGroup.Id.Length > 0) ? moreGroup.Id : null, e.Path);
		}
		return new JumpTarget(item.Id, item2.Id, InMore: false, null, e?.Path ?? controlId);
	}

	public static JumpTarget? FromHit(SearchHit hit)
	{
		return Locate(hit.Path);
	}

	public static IReadOnlyList<MoreGroup> MoreGroups(StepSection sec)
	{
		if (sec.More.Count == 0)
		{
			return Array.Empty<MoreGroup>();
		}
		if (sec.More.Count <= 10)
		{
			return new MoreGroup[1]
			{
				new MoreGroup("", "", "", sec.More)
			};
		}
		List<MoreGroup> list = new List<MoreGroup>();
		foreach (IGrouping<string, SettingEntry> item in from e in sec.More
			group e by e.Group)
		{
			list.Add(new MoreGroup(item.Key, GroupTitle(item.Key, french: false), GroupTitle(item.Key, french: true), item.ToList()));
		}
		return list;
	}

	public static string GroupTitle(string group, bool french)
	{
		if (Groups.TryGetValue(group, out (string, string) value))
		{
			if (!french)
			{
				return value.Item1;
			}
			return value.Item2;
		}
		string id;
		if (!group.Contains('.'))
		{
			id = group;
		}
		else
		{
			int num = group.LastIndexOf('.') + 1;
			id = group.Substring(num, group.Length - num);
		}
		return OptionNames.Humanize(id);
	}

	public static bool HasGroupTitle(string group)
	{
		return Groups.ContainsKey(group);
	}

	public static bool StartsExpanded(StepId step, string section, WizardLevel level)
	{
		bool flag = level == WizardLevel.Expert && step != StepId.Quick;
		if (!flag)
		{
			bool flag2;
			switch (step)
			{
			case StepId.Data:
				if (section == "Files" || section == "Area")
				{
					goto IL_006e;
				}
				goto default;
			case StepId.Model:
				if (section == "Surface")
				{
					goto IL_006e;
				}
				goto default;
			case StepId.Build:
				if (section == "Summary")
				{
					goto IL_006e;
				}
				goto default;
			case StepId.Quick:
				if (section == "Quick")
				{
					goto IL_006e;
				}
				goto default;
			default:
				{
					flag2 = false;
					break;
				}
				IL_006e:
				flag2 = true;
				break;
			}
			flag = flag2;
		}
		return flag;
	}

	public static double ZoneError(DetailChoice choice, double modelError)
	{
		double num = ((modelError > 0.0 && Compat.IsFinite(modelError)) ? modelError : 0.02);
		double num2 = choice switch
		{
			DetailChoice.Fine => 2, 
			DetailChoice.Finer => 5, 
			_ => 10, 
		};
		return Math.Max(0.005, Math.Round(num / num2, 6));
	}

	public static string DetailName(DetailChoice c, bool french)
	{
		switch (c)
		{
		case DetailChoice.Fine:
			if (!french)
			{
				return "Fine";
			}
			return "Fin";
		case DetailChoice.Finer:
			if (!french)
			{
				return "Finer";
			}
			return "Plus fin";
		case DetailChoice.Finest:
			if (french)
			{
				break;
			}
			return "Finest";
		}
		return "Le plus fin";
	}

	public static DetailChoice DetailOf(double zoneError, double modelError)
	{
		DetailChoice result = DetailChoice.Fine;
		double num = double.MaxValue;
		DetailChoice[] array = new DetailChoice[3]
		{
			DetailChoice.Fine,
			DetailChoice.Finer,
			DetailChoice.Finest
		};
		foreach (DetailChoice detailChoice in array)
		{
			double num2 = Math.Abs(Math.Log(Math.Max(1E-09, zoneError) / ZoneError(detailChoice, modelError)));
			if (num2 < num - 1E-12)
			{
				num = num2;
				result = detailChoice;
			}
		}
		return result;
	}

	public static string ExtrasSummary(Job j, bool french)
	{
		List<string> parts = new List<string>();
		Add(j.DataOps.Areas.Count, "extra area", "extra areas", "zone supplémentaire", "zones supplémentaires");
		Add(j.Tin.Zones.Count, "detail zone", "detail zones", "zone de détail", "zones de détail");
		Add(j.Tin.Redetails.Count, "finer region", "finer regions", "région plus fine", "régions plus fines");
		Add(j.Derived.Sections.Count, "section", "sections", "coupe", "coupes");
		Add(j.Tin.BreakLines.Count, "break line", "break lines", "ligne de rupture", "lignes de rupture");
		if (parts.Count == 0)
		{
			if (!french)
			{
				return "No extras";
			}
			return "Aucun extra";
		}
		return string.Join(", ", parts);
		void Add(int n, string en1, string enN, string fr1, string frN)
		{
			if (n > 0)
			{
				parts.Add(n.ToString(CultureInfo.InvariantCulture) + " " + ((n != 1) ? (french ? frN : enN) : (french ? fr1 : en1)));
			}
		}
	}

	public static string AreaNumbers(Aoi? a)
	{
		if (a != null)
		{
			return string.Format(CultureInfo.InvariantCulture, "X {0:0.###} to {1:0.###}, Y {2:0.###} to {3:0.###}", a.XMin, a.XMax, a.YMin, a.YMax);
		}
		return "";
	}

	public static bool DefaultsAreBuildable(Job job, Aoi area, out string problem)
	{
		problem = "";
		Job job2 = Job.FromJson(job.ToJson());
		job2.Aoi = area;
		try
		{
			JobValidator.Check(job2);
			return true;
		}
		catch (TerraException ex)
		{
			problem = ex.Msg.ToString();
			return false;
		}
	}
}
