using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Geodesy;

public enum HeightMethodStatus
{
	/// <summary>Inside the program: nothing to fetch.</summary>
	Bundled,
	/// <summary>A grid the person registered, or one downloaded earlier and still intact.</summary>
	Ready,
	/// <summary>Known and listed by place; a consent-gated download (size shown) makes it ready.</summary>
	DownloadNeeded
}

/// <summary>One way to convert between ellipsoidal heights and heights above a height system at a place, with what it needs and how accurate it is, as stated.</summary>
public sealed class HeightMethod
{
	/// <summary>The name to give to the Height settings and to `terra height --method`: "EGM96", "RAF20", "RAC23" or the file name of a catalogue grid.</summary>
	public string Id { get; init; } = "";
	public string Name { get; init; } = "";
	public string VerticalCrs { get; init; } = "";
	public string VerticalName { get; init; } = "";
	/// <summary>"world", "national" or "regional".</summary>
	public string Scope { get; init; } = "";
	public string Country { get; init; } = "";
	public double? AccuracyM { get; init; }
	/// <summary>"stated" (EPSG states AccuracyM), "unstated", "egm96", "egm2008" or "national-bundled".</summary>
	public string AccuracyKind { get; init; } = "unstated";

	/// <summary>The accuracy in words, as stated by the source and never better than it (English or French).</summary>
	public string AccuracyIn(bool french)
	{
		string m = AccuracyM.HasValue ? AccuracyM.Value.ToString("0.###", CultureInfo.InvariantCulture) : "";
		switch (AccuracyKind)
		{
		case "stated":
			return french ? "environ " + m.Replace('.', ',') + " m (valeur donnée par EPSG pour cette grille)" : "about " + m + " m (stated by EPSG for this grid)";
		case "egm96":
			return french ? "environ 0,5 à 1 m dans le monde entier (grille de 15 minutes d'arc, NGA)" : "about 0.5 to 1 m worldwide (15 arc-minute grid, NGA)";
		case "egm2008":
			return french ? "non donnée par EPSG ; un modèle plus fin qu'EGM96 (grille de 2,5 minutes d'arc)" : "not stated by EPSG; a finer model than EGM96 (2.5 arc-minute grid)";
		case "approximate":
			return french ? "approximation : le géoïde mondial remplace ce système (erreur de quelques décimètres à plus d'un mètre)" : "approximation: the world geoid stands in for this system (an error of some decimetres to more than a metre)";
		case "national-bundled":
			return french ? "de l'ordre du centimètre (quasi-géoïde national ; IGN)" : "centimetre class (national quasi-geoid; IGN)";
		default:
			return french ? "non donnée par la source" : "not stated by the source";
		}
	}

	public string AccuracyText => AccuracyIn(false);

	/// <summary>The name of the height system in the language asked: the registry names end in "height" ("NAP height", "EGM96 height"), which French writes in front ("altitude NAP"); any other name is kept as the registry gives it.</summary>
	public string VerticalNameIn(bool french)
	{
		if (!french || VerticalName.Length == 0)
		{
			return VerticalName;
		}
		const string h = " height";
		if (VerticalName.EndsWith(h, StringComparison.Ordinal) && VerticalName.Length > h.Length)
		{
			return "altitude " + VerticalName.Substring(0, VerticalName.Length - h.Length);
		}
		const string d = " depth";
		if (VerticalName.EndsWith(d, StringComparison.Ordinal) && VerticalName.Length > d.Length)
		{
			return "profondeur " + VerticalName.Substring(0, VerticalName.Length - d.Length);
		}
		return VerticalName;
	}
	public HeightMethodStatus Status { get; init; }
	public long Bytes { get; init; }
	public GeoidGrid Grid { get; init; }

	/// <summary>True when this is not the height system asked for but the world geoid offered in its place (decimetres to metres of error; chosen only by name).</summary>
	public bool Approximation { get; init; }
}

/// <summary>
/// The height methods that apply to a place (G-03): what is built in, what is ready in the grid folder, what a download would add. Only methods that cover the place are listed; nothing is a default of a country.
/// </summary>
public static class HeightMethods
{
	private const string WorldId = "EPSG:5773";

	private static readonly object Sync = new object();
	private static Dictionary<string, HashSet<string>> _byDatum;
	private static Dictionary<string, string> _datumOf;

	/// <summary>The vertical CRS ids that are the same vertical datum as <paramref name="verticalCrsId"/> (itself included): NAVD88 in metres, in US survey feet and in international feet.</summary>
	public static HashSet<string> SameDatumIds(string verticalCrsId)
	{
		lock (Sync)
		{
			if (_byDatum == null)
			{
				_byDatum = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
				_datumOf = new Dictionary<string, string>(StringComparer.Ordinal);
				foreach (var e in CrsRegistry.VerticalEntries())
				{
					string dt = e.Value.TryGetProperty("dt", out var d) ? (d.GetString() ?? "") : "";
					string id = "EPSG:" + e.Key;
					_datumOf[id] = dt;
					if (dt.Length > 0)
					{
						if (!_byDatum.TryGetValue(dt, out HashSet<string> set))
						{
							_byDatum[dt] = set = new HashSet<string>(StringComparer.Ordinal);
						}
						set.Add(id);
					}
				}
			}
			var result = new HashSet<string>(StringComparer.Ordinal) { verticalCrsId };
			if (_datumOf.TryGetValue(verticalCrsId, out string datum) && datum.Length > 0)
			{
				result.UnionWith(_byDatum[datum]);
			}
			return result;
		}
	}

	private static HeightMethod FromGrid(GeoidGrid g)
	{
		bool world = g.VerticalCrs == "EPSG:3855";
		return new HeightMethod
		{
			Id = g.File,
			Name = g.File.Substring(0, g.File.Length - System.IO.Path.GetExtension(g.File).Length),
			VerticalCrs = g.VerticalCrs,
			VerticalName = g.VerticalName,
			Scope = world ? "world" : "national",
			Country = world ? "" : g.Country,
			AccuracyM = g.AccuracyM,
			AccuracyKind = world ? "egm2008" : (g.AccuracyM.HasValue ? "stated" : "unstated"),
			Status = GeoidStore.IsCached(g) ? HeightMethodStatus.Ready : HeightMethodStatus.DownloadNeeded,
			Bytes = g.Bytes,
			Grid = g
		};
	}

	private static HeightMethod Bundled(string id, string name, string vertical, string vname, string scope, string country, double? acc, string kind)
	{
		return new HeightMethod { Id = id, Name = name, VerticalCrs = vertical, VerticalName = vname, Scope = scope, Country = country, AccuracyM = acc, AccuracyKind = kind, Status = HeightMethodStatus.Bundled };
	}

	/// <summary>"built in", "ready (already downloaded)" or "needs a download of N MB (with your consent)", in the language asked.</summary>
	public static string StatusText(HeightMethod m, bool french)
	{
		IReadOnlyDictionary<string, string> t = Terra.Core.Localization.Table(french ? "fr" : "en");
		switch (m.Status)
		{
		case HeightMethodStatus.Bundled:
			return t["cli.grids.status.bundled"];
		case HeightMethodStatus.Ready:
			return t["cli.grids.status.ready"];
		default:
			return string.Format(CultureInfo.InvariantCulture, t["cli.grids.status.download"], (m.Bytes / 1048576.0).ToString("0.0", french ? Terra.Core.FrFormat.Culture : CultureInfo.InvariantCulture));
		}
	}

	/// <summary>Every method that covers the place, the one the program picks first at the top: a national grid that comes with the program or is already downloaded, then the world geoid EGM96 (built in), then the downloadable ones (best accuracy first).</summary>
	public static IReadOnlyList<HeightMethod> ForPlace(double lonDeg, double latDeg)
	{
		var list = new List<HeightMethod>();
		string local = LocalHeightRegions.ModelIdAt(lonDeg, latDeg);
		if (local == "EPSG:5720")
		{
			list.Add(Bundled("RAF20", "RAF20", "EPSG:5720", "NGF-IGN69 height", "national", "France", 0.01, "stated"));
		}
		else if (local == "EPSG:5721")
		{
			list.Add(Bundled("RAC23", "RAC23", "EPSG:5721", "IGN78C height (Corsica)", "national", "France", 0.02, "stated"));
		}
		var catalogue = GeoidCatalog.At(lonDeg, latDeg).Where(g => g.VerticalCrs != "EPSG:5773" && g.File != "fr_ign_RAF20.tif" && g.File != "fr_ign_RAC23.tif").Select(FromGrid).ToList();
		list.AddRange(catalogue.Where(m => m.Status == HeightMethodStatus.Ready));
		list.Add(Bundled("EGM96", "EGM96", "EPSG:5773", "EGM96 height", "world", "", 1.0, "egm96"));
		list.AddRange(catalogue.Where(m => m.Status != HeightMethodStatus.Ready));
		return list;
	}

	/// <summary>The method with this id (as <see cref="HeightMethod.Id"/>) at the place, or null when it does not cover the place.</summary>
	public static HeightMethod Find(string id, double lonDeg, double latDeg)
	{
		return ForPlace(lonDeg, latDeg).FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase) || string.Equals(m.Name, id, StringComparison.OrdinalIgnoreCase));
	}

	/// <summary>
	/// What converts heights of the stated vertical CRS at the place: a registered or built-in model, a catalogue grid already downloaded, or (Status DownloadNeeded) the best grid that a download would give.
	/// Null when no method is known for that height system at that place (heights are then used as supplied, or the person gives a grid).
	/// </summary>
	public static HeightMethod Resolve(string verticalCrsId, double lonDeg, double latDeg)
	{
		IHeightModel known = HeightModels.TryFind(verticalCrsId);
		if (known != null)
		{
			bool bundled = HeightGrid.Embedded.Values.Any(v => v.VerticalCrs == verticalCrsId);
			return new HeightMethod { Id = known.Name, Name = known.Name, VerticalCrs = verticalCrsId, Scope = verticalCrsId == "EPSG:5773" ? "world" : "national", AccuracyKind = verticalCrsId == "EPSG:5773" ? "egm96" : "unstated", Status = bundled ? HeightMethodStatus.Bundled : HeightMethodStatus.Ready };
		}
		IReadOnlyList<GeoidGrid> grids = GeoidCatalog.For(verticalCrsId, lonDeg, latDeg);
		HeightMethod ready = grids.Select(FromGrid).FirstOrDefault(m => m.Status == HeightMethodStatus.Ready);
		HeightMethod best = ready ?? grids.Select(FromGrid).FirstOrDefault();
		if (best != null)
		{
			return best;
		}
		// no grid of this height system is known for the place: the world geoid is the stand-in that can be chosen by name (an approximation, said as such)
		return new HeightMethod { Id = "EGM96", Name = "EGM96", VerticalCrs = WorldId, VerticalName = "EGM96 height", Scope = "world", AccuracyKind = "approximate", Status = HeightMethodStatus.Bundled, Approximation = true };
	}

	/// <summary>The model for the vertical CRS at the place when one is available now (registered, built in, or downloaded earlier); null otherwise.</summary>
	public static IHeightModel TryModel(string verticalCrsId, double lonDeg, double latDeg)
	{
		IHeightModel known = HeightModels.TryFind(verticalCrsId);
		if (known != null)
		{
			return known;
		}
		foreach (GeoidGrid g in GeoidCatalog.For(verticalCrsId, lonDeg, latDeg))
		{
			HeightGrid hg = GeoidStore.TryLoad(g);
			if (hg != null && hg.TryGetSeparation(lonDeg, latDeg, out _))
			{
				return hg;
			}
		}
		return null;
	}
}
