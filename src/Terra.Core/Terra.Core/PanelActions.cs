using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class PanelActions
{
	/// <summary>The groups of tools, in the order a person works: the guided path, data, building, inspecting, the city, materials, plants, people, the sun, the site, pictures, output, words, tools.</summary>
	public static readonly string[] Groups = new string[14] { "wizard", "data", "build", "inspect", "city", "materials", "plants", "people", "sun", "site", "render", "output", "words", "tools" };

	public static readonly IReadOnlyList<PanelAction> All = new PanelAction[]
	{
		new PanelAction("wizard", "Terrain", "wizard", Primary: true, Front: true),
		new PanelAction("build", "TerrainBuild", "build"),
		new PanelAction("update", "TerrainUpdate", "build", Primary: false, Front: true),
		new PanelAction("verify", "TerrainVerify", "build", Primary: false, Front: true),
		new PanelAction("redetail", "TerrainRedetail", "build"),
		new PanelAction("contours", "TerrainContours", "inspect"),
		new PanelAction("section", "TerrainSection", "inspect"),
		new PanelAction("probe", "TerrainProbe", "inspect"),
		new PanelAction("city", "TerrainCity", "city"),
		new PanelAction("cityupdate", "TerrainCityUpdate", "city"),
		new PanelAction("cityedit", "TerrainCityEdit", "city"),
		new PanelAction("cityexport", "TerrainCityExport", "city"),
		new PanelAction("cityreport", "TerrainCityReport", "city"),
		new PanelAction("material", "TerrainMaterial", "materials"),
		new PanelAction("sky", "TerrainSky", "materials"),
		new PanelAction("tree", "TerrainTree", "plants"),
		new PanelAction("lawn", "TerrainLawn", "plants"),
		new PanelAction("garden", "TerrainGarden", "plants"),
		new PanelAction("floraedit", "TerrainFloraEdit", "plants"),
		new PanelAction("gardenschedule", "TerrainGardenSchedule", "plants"),
		new PanelAction("figure", "TerrainFigure", "people"),
		new PanelAction("crowd", "TerrainCrowd", "people"),
		new PanelAction("figureedit", "TerrainFigureEdit", "people"),
		new PanelAction("sun", "TerrainSun", "sun"),
		new PanelAction("sunstudy", "TerrainSunStudy", "sun"),
		new PanelAction("sunseries", "TerrainSunSeries", "sun"),
		new PanelAction("report", "TerrainReport", "site", Primary: false, Front: true),
		new PanelAction("envcache", "TerrainEnvCache", "site"),
		new PanelAction("renderimage", "TerrainRenderImage", "render"),
		new PanelAction("renderanimation", "TerrainRenderAnimation", "render"),
		new PanelAction("exportscene", "TerrainExportScene", "render"),
		new PanelAction("look", "TerrainLook", "render"),
		new PanelAction("lodview", "TerrainLodView", "render"),
		new PanelAction("export", "TerrainExport", "output", Primary: false, Front: true),
		new PanelAction("do", "TerrainDo", "words", Primary: false, Front: true),
		new PanelAction("download", "TerrainDownload", "data"),
		new PanelAction("locate", "TerrainLocate", "data"),
		new PanelAction("providers", "TerrainProviders", "data"),
		new PanelAction("settings", "TerrainSettings", "tools"),
		new PanelAction("selftest", "TerrainSelfTest", "tools"),
		new PanelAction("help", "TerrainHelp", "tools", Primary: false, Front: true)
	};

	public static readonly string[] QuickSettings = new string[6] { "Surface.MaxError", "Solid.Enabled", "Solid.Base", "Origin.Exaggeration", "Style.ContourInterval", "Solid.Output" };

	public const string ApplyKey = "panel.apply";

	public static IReadOnlyList<PanelAction> Front => All.Where((PanelAction a) => a.Front).ToList();

	public static IReadOnlyList<PanelAction> More => All.Where((PanelAction a) => !a.Front).ToList();

	public static char MnemonicOf(string label)
	{
		for (int i = 0; i + 1 < label.Length; i++)
		{
			if (label[i] == '&')
			{
				if (label[i + 1] != '&')
				{
					return label[i + 1];
				}
				i++;
			}
		}
		return '\0';
	}

	public static string Plain(string label)
	{
		return label.Replace("&&", "\u0001").Replace("&", "").Replace("\u0001", "&");
	}
}
