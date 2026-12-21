using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Intent;

/// <summary>
/// The layers of Terrain Builder by the plain names a person uses ("the contours", "the trees", "the buildings"), and the rule that turns a group and a wish (show, hide) into the layers to change.
/// It holds no Rhino code: the shell hands it the full paths of the layers of the document and changes the layers it names.
/// </summary>
public static class LayerGroups
{
	public sealed class Group
	{
		public string Id = "";

		public string[] Prefixes = new string[0];

		public Bilingual Name = new Bilingual();
	}

	/// <summary>The group that means "every layer of the plug-in" (only showing is allowed: hiding everything would hide the terrain too).</summary>
	public const string All = "all";

	public static readonly IReadOnlyList<Group> Groups = new[]
	{
		G("terrain", new[] { "Terrain" }, "the terrain", "le terrain"),
		G("base", new[] { "Terrain::Base" }, "the base", "le socle"),
		G("contours", new[] { "Terrain::Contours" }, "the contours", "les courbes de niveau"),
		G("labels", new[] { "Terrain::Contours::Labels", "Terrain::Labels" }, "the labels", "les étiquettes"),
		G("spot-heights", new[] { "Terrain::Spot heights" }, "the spot heights", "les cotes"),
		G("grid", new[] { "Terrain::Grid" }, "the grid", "la grille"),
		G("sections", new[] { "Terrain::Sections" }, "the sections", "les coupes"),
		G("footprints", new[] { "Terrain::Footprints" }, "the footprints", "les emprises"),
		G("annotations", new[] { "Terrain::Annotations" }, "the annotations", "les annotations"),
		G("water", new[] { "Terrain::Water" }, "the water", "l'eau"),
		G("sun", new[] { "Terrain::Sun" }, "the sun and shadows", "le soleil et les ombres"),
		G("site", new[] { "Terrain::Site" }, "the site data", "les données du site"),
		G("trees", new[] { "Terrain::Trees" }, "the trees", "les arbres"),
		G("lawns", new[] { "Terrain::Lawns" }, "the lawns", "les pelouses"),
		G("plants", new[] { "Terrain::Plants", "Terrain::Garden beds" }, "the plants and garden beds", "les plantes et les massifs"),
		G("people", new[] { "Terrain Builder::Figures" }, "the people and animals", "les personnages et les animaux"),
		G("buildings", new[] { Terra.City.CityKeys.LayerRoot, Terra.City.CityKeys.LegacyLayerRoot /* the spelling of documents written before fix round V (QC12-08) */ }, "the buildings", "les bâtiments")
	};

	private static Group G(string id, string[] prefixes, string en, string fr)
	{
		return new Group { Id = id, Prefixes = prefixes, Name = new Bilingual(en, fr) };
	}

	public static Group Find(string id)
	{
		return Groups.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.Ordinal));
	}

	public static IEnumerable<string> Ids => Groups.Select(g => g.Id);

	private static bool Under(string path, string prefix)
	{
		return string.Equals(path, prefix, StringComparison.OrdinalIgnoreCase) || path.StartsWith(prefix + "::", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>Is this layer part of the group? The terrain group is every layer of the "Terrain" branch that no other group claims.</summary>
	public static bool Matches(string group, string fullPath)
	{
		if (string.IsNullOrEmpty(fullPath))
		{
			return false;
		}
		Group g = Find(group);
		if (g == null)
		{
			return false;
		}
		if (group == "terrain")
		{
			return Under(fullPath, "Terrain") && !Groups.Any(o => o.Id != "terrain" && o.Prefixes.Any(p => Under(fullPath, p)));
		}
		return g.Prefixes.Any(p => Under(fullPath, p));
	}

	/// <summary>One change of one layer.</summary>
	public sealed class Change
	{
		public string Path = "";

		public bool Visible;
	}

	/// <summary>
	/// The layers to change in a document that has these layers. Hiding never hides a layer that holds something outside the group (hiding "the terrain" must not hide the contours that sit under the same
	/// parent); showing also shows the layers above, so that what was asked for can be seen. "all" can only show.
	/// </summary>
	public static List<Change> Plan(string group, bool visible, IEnumerable<string> allPaths)
	{
		List<string> paths = (allPaths ?? new string[0]).Where(p => !string.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		List<Change> changes = new List<Change>();
		if (group == All)
		{
			if (!visible)
			{
				return changes;
			}
			foreach (string p in paths.Where(p => Groups.Any(g => g.Prefixes.Any(x => Under(p, x)))))
			{
				changes.Add(new Change { Path = p, Visible = true });
			}
			return changes;
		}
		List<string> hits = paths.Where(p => Matches(group, p)).ToList();
		foreach (string p in hits)
		{
			if (!visible && paths.Any(q => q.StartsWith(p + "::", StringComparison.OrdinalIgnoreCase) && !Matches(group, q)))
			{
				continue;
			}
			changes.Add(new Change { Path = p, Visible = visible });
		}
		if (visible)
		{
			foreach (string p in hits)
			{
				int cut = p.LastIndexOf("::", StringComparison.Ordinal);
				while (cut > 0)
				{
					string parent = p.Substring(0, cut);
					if (paths.Contains(parent, StringComparer.OrdinalIgnoreCase) && !changes.Any(c => string.Equals(c.Path, parent, StringComparison.OrdinalIgnoreCase)))
					{
						changes.Add(new Change { Path = parent, Visible = true });
					}
					cut = parent.LastIndexOf("::", StringComparison.Ordinal);
				}
			}
		}
		return changes;
	}
}
