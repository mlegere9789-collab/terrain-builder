using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Terra.Core;

/// <summary>
/// Settings whose value is one of a closed list (a material, a sky, a data provider, a report format): the list is looked up in the module that owns it
/// (through the small public Choices classes of Terra.Materials and Terra.AnyPlace, found next to Terra.Core), so the dialog can offer a drop-down and the settings
/// (TerrainSet, --set, presets) can refuse a typo. A module that is not installed gives no list, and the setting stays unchecked.
/// </summary>
public static class ChoiceLists
{
	private sealed record Spec(string Assembly, string Type, string Method, object[] Args, string Kind, bool AllowEmpty);

	private static readonly Dictionary<string, Spec> Specs = new Dictionary<string, Spec>(StringComparer.OrdinalIgnoreCase)
	{
		["Materials.Material"] = new Spec("Terra.Materials", "Terra.Materials.MaterialChoices", "MaterialIds", new object[0], "material", false),
		["Materials.Sky"] = new Spec("Terra.Materials", "Terra.Materials.MaterialChoices", "SkyIds", new object[0], "sky", false),
		["Place.LidarSource"] = new Spec("Terra.AnyPlace", "Terra.AnyPlace.ProviderChoices", "Ids", new object[] { "lidar" }, "provider", true),
		["Place.ElevationSource"] = new Spec("Terra.AnyPlace", "Terra.AnyPlace.ProviderChoices", "Ids", new object[] { "elevation" }, "provider", true),
		["Place.BuildingsSource"] = new Spec("Terra.AnyPlace", "Terra.AnyPlace.ProviderChoices", "Ids", new object[] { "buildings" }, "provider", true),
		["Place.ImagerySource"] = new Spec("Terra.AnyPlace", "Terra.AnyPlace.ProviderChoices", "Ids", new object[] { "imagery" }, "provider", true),
	};

	/// <summary>The report formats that can be written, and the combinations of them offered in the list (in the order they are written).</summary>
	public static readonly string[] ReportFormatSets = new string[7] { "html,pdf,json", "html", "pdf", "json", "html,pdf", "html,json", "pdf,json" };

	private static readonly Dictionary<string, IReadOnlyList<string>> Cache = new Dictionary<string, IReadOnlyList<string>>(StringComparer.OrdinalIgnoreCase);

	/// <summary>The setting paths that are closed lists.</summary>
	public static IEnumerable<string> Paths => Specs.Keys.Concat(new[] { "Verify.ReportFormat" });

	public static bool IsClosedList(string path)
	{
		return Specs.ContainsKey(path) || string.Equals(path, "Verify.ReportFormat", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>The allowed values of the setting, or null when it is not a closed list or the module that knows the list is not available.</summary>
	public static IReadOnlyList<string> For(string path)
	{
		if (string.Equals(path, "Verify.ReportFormat", StringComparison.OrdinalIgnoreCase))
		{
			return ReportFormatSets;
		}
		if (!Specs.TryGetValue(path, out Spec spec))
		{
			return null;
		}
		lock (Cache)
		{
			if (Cache.TryGetValue(path, out IReadOnlyList<string> cached))
			{
				return cached;
			}
			IReadOnlyList<string> list = Call(spec.Assembly, spec.Type, spec.Method, spec.Args) as IReadOnlyList<string>;
			if (list != null)
			{
				Cache[path] = list;
			}
			return list;
		}
	}

	/// <summary>True when the empty value is allowed (it means "automatic").</summary>
	public static bool AllowsEmpty(string path)
	{
		return Specs.TryGetValue(path, out Spec spec) && spec.AllowEmpty;
	}

	/// <summary>The words shown for a value in a drop-down (the name of the material, sky or provider; the report formats in plain words), in the current language.</summary>
	public static string Label(string path, string value)
	{
		if (value.Length == 0)
		{
			return Localization.T("choice.automatic");
		}
		if (string.Equals(path, "Verify.ReportFormat", StringComparison.OrdinalIgnoreCase))
		{
			return Localization.T("choice.report." + value.Replace(',', '-'));
		}
		if (!Specs.TryGetValue(path, out Spec spec))
		{
			return value;
		}
		if (spec.Kind == "provider")
		{
			return Call(spec.Assembly, spec.Type, "Label", new object[] { value }) as string ?? value;
		}
		return Call(spec.Assembly, spec.Type, "Label", new object[] { spec.Kind, value, Localization.French }) as string ?? value;
	}

	/// <summary>Checks a typed value against the closed list of its setting; true when it is fine (or the setting has no list available).</summary>
	public static bool Check(string path, string value, out string error)
	{
		error = "";
		IReadOnlyList<string> list = For(path);
		if (list == null)
		{
			return true;
		}
		string text = (value ?? "").Trim();
		if (string.Equals(path, "Verify.ReportFormat", StringComparison.OrdinalIgnoreCase))
		{
			string[] parts = text.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries).Select(p => p.Trim().ToLowerInvariant()).ToArray();
			string[] known = { "html", "pdf", "json" };
			if (parts.Length == 0 || parts.Any(p => Array.IndexOf(known, p) < 0))
			{
				error = "choose one or more of html, pdf, json, separated by commas.";
				return false;
			}
			return true;
		}
		if (text.Length == 0 && AllowsEmpty(path))
		{
			return true;
		}
		if (list.Any(v => string.Equals(v, text, StringComparison.OrdinalIgnoreCase)))
		{
			return true;
		}
		string examples = string.Join(", ", list.Take(6)) + (list.Count > 6 ? ", ..." : "");
		string near = list.Where(v => v.Length > 0).OrderBy(v => Distance(v, text.ToLowerInvariant())).FirstOrDefault();
		string didYouMean = (near != null && Distance(near, text.ToLowerInvariant()) <= 3) ? " Did you mean '" + near + "'?" : "";
		error = "'" + text + "' is not one of the " + list.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " choices (for example " + examples + "); pick one from the list in the settings window or use 'terra options' to see them" + (AllowsEmpty(path) ? "; leave it empty for the automatic choice." : ".") + didYouMean;
		return false;
	}

	private static int Distance(string a, string b)
	{
		int[,] d = new int[a.Length + 1, b.Length + 1];
		for (int i = 0; i <= a.Length; i++)
		{
			d[i, 0] = i;
		}
		for (int j = 0; j <= b.Length; j++)
		{
			d[0, j] = j;
		}
		for (int i = 1; i <= a.Length; i++)
		{
			for (int j = 1; j <= b.Length; j++)
			{
				d[i, j] = Math.Min(Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1), d[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
			}
		}
		return d[a.Length, b.Length];
	}

	private static object Call(string assembly, string type, string method, object[] args)
	{
		try
		{
			Type t = FindType(assembly, type);
			if (t == null)
			{
				return null;
			}
			MethodInfo m = t.GetMethod(method, BindingFlags.Public | BindingFlags.Static);
			return m == null ? null : m.Invoke(null, args);
		}
		catch (Exception ex) when (ex is TargetInvocationException || ex is ArgumentException || ex is FileNotFoundException || ex is FileLoadException || ex is BadImageFormatException || ex is NotSupportedException)
		{
			return null;
		}
	}

	private static readonly List<Assembly> Registered = new List<Assembly>();

	/// <summary>
	/// Tells the lists where the owning modules are. The host (the plug-in, the command-line tool) passes the assemblies it already references (for example typeof(Terra.Materials.MaterialChoices).Assembly),
	/// so nothing is searched for on disk. Without a registration the lists are looked up among the loaded assemblies and then by assembly name (never by file path: App Control forbids loading files by path).
	/// </summary>
	public static void Register(Assembly assembly)
	{
		if (assembly == null)
		{
			return;
		}
		lock (Cache)
		{
			if (!Registered.Contains(assembly))
			{
				Registered.Add(assembly);
				Cache.Clear();
			}
		}
	}

	private static Type FindType(string assembly, string type)
	{
		Assembly loaded;
		lock (Cache)
		{
			loaded = Registered.FirstOrDefault(a => string.Equals(a.GetName().Name, assembly, StringComparison.Ordinal));
		}
		if (loaded == null)
		{
			loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => !a.IsDynamic && string.Equals(a.GetName().Name, assembly, StringComparison.Ordinal));
		}
		if (loaded == null)
		{
			try
			{
				loaded = Assembly.Load(new AssemblyName(assembly));
			}
			catch (Exception ex) when (ex is FileNotFoundException || ex is FileLoadException || ex is BadImageFormatException || ex is IOException)
			{
				return null;
			}
		}
		return loaded.GetType(type, false);
	}
}
