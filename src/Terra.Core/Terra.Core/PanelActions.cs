using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class PanelActions
{
	public static readonly string[] Groups = new string[7] { "wizard", "build", "inspect", "materials", "output", "data", "tools" };

	public static readonly IReadOnlyList<PanelAction> All = new PanelAction[18]
	{
		new PanelAction("wizard", "Terrain", "wizard", Primary: true, Front: true),
		new PanelAction("build", "TerrainBuild", "build"),
		new PanelAction("update", "TerrainUpdate", "build", Primary: false, Front: true),
		new PanelAction("verify", "TerrainVerify", "build", Primary: false, Front: true),
		new PanelAction("redetail", "TerrainRedetail", "build"),
		new PanelAction("contours", "TerrainContours", "inspect"),
		new PanelAction("section", "TerrainSection", "inspect"),
		new PanelAction("probe", "TerrainProbe", "inspect"),
		new PanelAction("material", "TerrainMaterial", "materials"),
		new PanelAction("sky", "TerrainSky", "materials"),
		new PanelAction("export", "TerrainExport", "output", Primary: false, Front: true),
		new PanelAction("report", "TerrainReport", "output", Primary: false, Front: true),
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
