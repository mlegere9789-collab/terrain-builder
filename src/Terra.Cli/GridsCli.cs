using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using Terra.Core;
using Terra.Geodesy;


/// <summary>`terra grids`: which height methods apply at a place, where the grid folder is, and the consent-gated download of a national grid (G-03).</summary>
public static class GridsCli
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string Opt(string[] a, string name, string def)
	{
		for (int i = 0; i < a.Length - 1; i++)
		{
			if (a[i] == name)
			{
				return a[i + 1];
			}
		}
		return def;
	}

	private static bool Flag(string[] a, string name)
	{
		return a.Contains(name);
	}

	private static bool French(string[] a)
	{
		return Localization.French || Opt(a, "--lang", "en").StartsWith("fr", StringComparison.OrdinalIgnoreCase);
	}

	public static string StatusText(HeightMethod m, bool fr)
	{
		return HeightMethods.StatusText(m, fr);
	}

	/// <summary>The name of a country of the catalogue in the language asked (the catalogue gives English names; a name that is not an ISO name is kept as it is).</summary>
	private static string CountryName(string english, bool fr)
	{
		if (!fr)
		{
			return english;
		}
		Terra.AnyPlace.Country c = Terra.AnyPlace.Countries.All.FirstOrDefault(x => string.Equals(x.NameEn, english, StringComparison.OrdinalIgnoreCase));
		return c != null ? c.NameFr : english;
	}

	/// <summary>The lines of the list of methods for a place, in the language asked.</summary>
	public static IReadOnlyList<string> ListLines(double lon, double lat, bool fr)
	{
		var t = Localization.Table(fr ? "fr" : "en");
		var lines = new List<string>();
		string lonText = lon.ToString("0.####", Inv);
		string latText = lat.ToString("0.####", Inv);
		lines.Add(string.Format(Inv, t["cli.grids.list.header"], fr ? lonText.Replace('.', ',') : lonText, fr ? latText.Replace('.', ',') : latText));
		foreach (HeightMethod m in HeightMethods.ForPlace(lon, lat))
		{
			string scope = t[m.Scope == "world" ? "cli.grids.scope.world" : "cli.grids.scope.national"];
			lines.Add(m.Id + " | " + m.VerticalCrs + " " + m.VerticalNameIn(fr) + " | " + scope + (m.Country.Length > 0 ? " (" + CountryName(m.Country, fr) + ")" : "") + " | " + m.AccuracyIn(fr) + " | " + StatusText(m, fr));
		}
		lines.Add(t["cli.grids.list.footer"]);
		return lines;
	}

	public static int Run(string[] a)
	{
		bool fr = French(a);
		var t = Localization.Table(fr ? "fr" : "en");
		string sub = a.Length > 1 ? a[1] : "";
		if (sub == "path")
		{
			Console.WriteLine(GeoidStore.Folder);
			return 0;
		}
		if (sub == "list")
		{
			string lon = Opt(a, "--lon", "");
			string lat = Opt(a, "--lat", "");
			if (lon.Length == 0 || lat.Length == 0)
			{
				Console.WriteLine(t["cli.grids.usage"]);
				Console.WriteLine(string.Format(Inv, t["cli.grids.catalogue"], GeoidCatalog.All.Count, GeoidCatalog.All.Select(g => g.Country).Distinct().Count()));
				return lon.Length == 0 && lat.Length == 0 ? 0 : 2;
			}
			foreach (string line in ListLines(double.Parse(lon, Inv), double.Parse(lat, Inv), fr))
			{
				Console.WriteLine(line);
			}
			return 0;
		}
		if (sub == "get")
		{
			string file = a.Length > 2 ? a[2] : "";
			GeoidGrid g = GeoidCatalog.ByFile(file);
			if (g == null)
			{
				Console.Error.WriteLine(string.Format(Inv, t["cli.grids.unknown"], file));
				return 2;
			}
			if (GeoidStore.IsCached(g) && GeoidStore.TryLoad(g) != null)
			{
				Console.WriteLine(string.Format(Inv, t["cli.grids.have"], GeoidStore.PathOf(g)));
				return 0;
			}
			if (!Flag(a, "--online"))
			{
				Console.Error.WriteLine(string.Format(Inv, t["cli.grids.consent"], g.File, (g.Bytes / 1048576.0).ToString("0.0", Inv), GeoidStore.Host));
				return 2;
			}
			NetworkGate.SetOnlineDataSource(() => true);
			try
			{
				using (var fetch = new HttpGridFetch())
				{
					HeightGrid hg = GeoidStore.DownloadAsync(g, true, fetch, CancellationToken.None).GetAwaiter().GetResult();
					Console.WriteLine(string.Format(Inv, t["cli.grids.done"], GeoidStore.PathOf(g), g.Sha256.Substring(0, 16)));
					return 0;
				}
			}
			catch (Exception ex) when (ex is CrsException || ex is System.Net.Http.HttpRequestException || ex is System.Threading.Tasks.TaskCanceledException || ex is System.IO.IOException || ex is TerraException)
			{
				Console.Error.WriteLine(string.Format(Inv, t["cli.grids.failed"], g.File, ex.Message));
				return 2;
			}
		}
		Console.WriteLine(t["cli.grids.usage"]);
		return sub.Length == 0 ? 0 : 2;
	}
}
