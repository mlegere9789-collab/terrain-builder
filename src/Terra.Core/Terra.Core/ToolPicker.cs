using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

/// <summary>
/// The two drop-down lists of the panel and of the finish card of the wizard: first the kind of work ("City", "Trees, lawns and garden", "People and animals", "Sun and shadows", "Site data and report", "Pictures and 3D scenes",
/// "Materials and sky", "In words" ...), then the tool of that kind, in plain words. The lists are made from <see cref="PanelActions"/>, so the panel, the picker and the manual cannot disagree; the decisions live here, not in the Rhino shell.
/// </summary>
public static class ToolPicker
{
	/// <summary>The kinds of work the finish card of the wizard offers after a build (what to add to the terrain), in this order.</summary>
	public static readonly string[] AfterBuildAreas = { "city", "materials", "plants", "people", "sun", "site", "render", "output", "words" };

	/// <summary>The kinds of work the panel offers: every group except the wizard itself.</summary>
	public static IReadOnlyList<string> PanelAreas => PanelActions.Groups.Where(g => g != "wizard").ToList();

	public static IReadOnlyList<string> AreasFor(bool afterBuild)
	{
		return afterBuild ? AfterBuildAreas.ToList() : PanelAreas;
	}

	/// <summary>The tools of a kind of work, in the order of the panel. Empty for a name that is not a kind of work.</summary>
	public static IReadOnlyList<PanelAction> ToolsOf(string area)
	{
		return PanelActions.All.Where(a => string.Equals(a.Group, area, StringComparison.Ordinal)).ToList();
	}

	/// <summary>The name of a kind of work in the language of the interface.</summary>
	public static string AreaLabel(string area)
	{
		return Localization.T("panel.group." + area);
	}

	/// <summary>The name of a tool without its keyboard mark ("&amp;Materials..." gives "Materials...").</summary>
	public static string ToolLabel(PanelAction a)
	{
		return PanelActions.Plain(a.Label);
	}

	/// <summary>The tool at the chosen positions of the two lists; null when a position is outside its list (nothing is started by a stray click).</summary>
	public static PanelAction Pick(IReadOnlyList<string> areas, int areaIndex, int toolIndex)
	{
		if (areas == null || areaIndex < 0 || areaIndex >= areas.Count)
		{
			return null;
		}
		IReadOnlyList<PanelAction> tools = ToolsOf(areas[areaIndex]);
		return toolIndex < 0 || toolIndex >= tools.Count ? null : tools[toolIndex];
	}

	/// <summary>The line under the lists: what the chosen tool does, and the command that starts it.</summary>
	public static string Describe(PanelAction a)
	{
		return a == null ? Localization.T("tools.pickFirst") : a.Tip;
	}

	/// <summary>Every command that the picker can start, for the guards (each must be a registered command).</summary>
	public static IEnumerable<string> Commands => PanelActions.All.Select(a => a.Command).Distinct();
}
