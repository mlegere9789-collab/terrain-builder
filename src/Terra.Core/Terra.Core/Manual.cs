using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Core;

public static class Manual
{
	public static readonly IReadOnlyDictionary<string, string> Topics = new Dictionary<string, string>
	{
		["start-here"] = "start-here",
		["TerrainHelp"] = "start-here",
		["TerrainManual"] = "start-here",
		["tab.data"] = "data",
		["tab.audit"] = "audit",
		["tab.area"] = "area",
		["tab.surface"] = "surface",
		["tab.solid"] = "solid",
		["tab.style"] = "style",
		["tab.build"] = "build",
		["wizard"] = "quick-start",
		["Terrain"] = "quick-start",
		["TerrainAudit"] = "audit",
		["TerrainBuild"] = "build",
		["TerrainUpdate"] = "update",
		["TerrainVerify"] = "verify",
		["TerrainExport"] = "export",
		["TerrainContours"] = "contours",
		["TerrainSection"] = "sections",
		["TerrainSectionProbe"] = "sections",
		["TerrainProbe"] = "probe",
		["TerrainLocate"] = "any-place",
		["TerrainProviders"] = "any-place",
		["TerrainPanel"] = "panel",
		["TerrainReport"] = "panel",
		["TerrainCity"] = "city-build",
		["TerrainCityEdit"] = "city-edit",
		["TerrainCityUpdate"] = "city-update",
		["TerrainCityExport"] = "city-export",
		["TerrainCityReport"] = "city-report",
		["TerrainFigure"] = "figures",
		["TerrainCrowd"] = "figures",
		["TerrainFigureEdit"] = "figures",
		["TerrainMaterial"] = "materials",
		["TerrainSky"] = "materials",
		["TerrainTree"] = "flora",
		["TerrainLawn"] = "flora",
		["TerrainFloraEdit"] = "flora",
		["TerrainGarden"] = "plants",
		["TerrainGardenSchedule"] = "plants",
		["TerrainSun"] = "sun",
		["TerrainSunStudy"] = "sun",
		["TerrainSunSeries"] = "sun",
		["TerrainReport"] = "env-report",
		["TerrainEnvCache"] = "env-cache",
		["TerrainRenderImage"] = "render",
		["TerrainRenderAnimation"] = "render",
		["TerrainExportScene"] = "render",
		["TerrainLook"] = "render",
		["TerrainLodView"] = "render",
		["TerrainRenderLive"] = "render",
		["TerrainRealistic"] = "render",
		["TerrainDo"] = "natural-language"
	};

	public static string Markdown(string lang)
	{
		Assembly assembly = typeof(Manual).Assembly;
		string l = (lang == "fr") ? "fr" : "en";
		using Stream stream = assembly.GetManifestResourceStream("Terra.Manual.Manual." + l + ".md") ?? assembly.GetManifestResourceStream("Terra.Manual.Manual.en.md") ?? throw new InvalidOperationException("Manual resource missing");
		using StreamReader streamReader = new StreamReader(stream, Encoding.UTF8);
		StringBuilder sb = new StringBuilder(streamReader.ReadToEnd());
		foreach (string chapter in ModuleChapters(l))
		{
			sb.Append("\n\n").Append(chapter.Trim()).Append('\n');
		}
		return Labels(Counts(sb.Replace(StatementToken, NetworkStatementText(l == "fr")).ToString()), l);
	}

	private static readonly Regex LabelToken = new Regex(@"\{\{(label|text):([A-Za-z0-9_.]+)\}\}", RegexOptions.CultureInvariant);

	/// <summary>
	/// Replaces <c>{{label:Group.Setting}}</c> by the label of that setting in the settings catalogue and <c>{{text:key}}</c> by the string-table text of a window or a button, in the language of the manual,
	/// so the manual quotes a control by the words the product shows and cannot drift from them. A token that names nothing is left as it is (a test finds it).
	/// </summary>
	public static string Labels(string text, string lang)
	{
		if (text.IndexOf("{{", StringComparison.Ordinal) < 0)
		{
			return text;
		}
		bool french = lang == "fr";
		return LabelToken.Replace(text, delegate(Match m)
		{
			string name = m.Groups[2].Value;
			if (m.Groups[1].Value == "label")
			{
				SettingEntry entry = SettingsCatalog.Find(name);
				return (entry == null) ? m.Value : (french ? entry.LabelFr : entry.LabelEn);
			}
			IReadOnlyDictionary<string, string> table = Localization.Table(french ? "fr" : "en");
			return (table.TryGetValue(name, out string value) && value.Length > 0) ? value : m.Value;
		});
	}

	/// <summary>Stands for the generated list of every online access in the manuals (see <c>Terra.Env.NetworkStatement</c>).</summary>
	public const string StatementToken = "{{network-statement}}";

	/// <summary>
	/// The generated list of everything that can use the internet. It is produced from the provider registries by Terra.Env (found next to this assembly,
	/// like the module chapters); when that library is not there the text says where the list is instead of guessing.
	/// </summary>
	public static string NetworkStatementText(bool french)
	{
		try
		{
			Assembly env = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault((Assembly a) => !a.IsDynamic && string.Equals(a.GetName().Name, "Terra.Env", StringComparison.Ordinal));
			if (env == null)
			{
				env = ShippedTerraAssemblies().FirstOrDefault((Assembly a) => string.Equals(a.GetName().Name, "Terra.Env", StringComparison.Ordinal));
			}
			Type t = env?.GetType("Terra.Env.NetworkStatement");
			MethodInfo m = t?.GetMethod("Full", new[] { typeof(bool) });
			if (m != null)
			{
				return (string)m.Invoke(null, new object[] { french });
			}
		}
		catch (Exception ex) when (ex is IOException || ex is BadImageFormatException || ex is TargetInvocationException || ex is FileLoadException)
		{
		}
		return french ? "La liste complète des accès en ligne est dans la boîte « À propos » (TerrainAbout)." : "The complete list of online accesses is in the About box (TerrainAbout).";
	}

	/// <summary>Replaces the count placeholders of the manual text ({{count.settings}}, {{count.style}}) by the numbers computed from the settings catalogue, so a number in the manual cannot drift from the product.</summary>
	public static string Counts(string text)
	{
		if (text.IndexOf("{{count.", StringComparison.Ordinal) < 0)
		{
			return text;
		}
		return text.Replace("{{count.settings}}", SettingsCatalog.All.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("{{count.style}}", SettingsCatalog.ForSection(ModelSection.Style).Count().ToString(System.Globalization.CultureInfo.InvariantCulture));
	}

	/// <summary>The libraries of the product that embed a chapter of the manual (Terra.&lt;Module&gt;.Manual.en.md and .fr.md): a test keeps this list equal to the projects that do.</summary>
	private static readonly string[] ChapterLibraries = new[] { "Terra.Figures", "Terra.Intent", "Terra.Render" };

	/// <summary>The library that states the network, which the manual quotes.</summary>
	private const string NetworkLibrary = "Terra.Env";

	/// <summary>
	/// The libraries of the product that the manual needs, each once, in name order: the ones already loaded, and the ones that carry chapters or the network statement, loaded BY NAME
	/// (Assembly.Load of the name of a library of the product, from the folder the program itself loads from). No file is loaded by its path: a stray file dropped into the plug-in folder is never
	/// opened by the manual, and App Control sees only the loads of the libraries the product ships. In a single-file program the libraries are inside the one file and the entry program's references are used.
	/// </summary>
	public static IReadOnlyList<Assembly> ShippedTerraAssemblies()
	{
		Dictionary<string, Assembly> found = new Dictionary<string, Assembly>(StringComparer.Ordinal);
		try
		{
			foreach (string name in ChapterLibraries.Concat(new[] { NetworkLibrary }))
			{
				Assembly loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault((Assembly a) => !a.IsDynamic && string.Equals(a.GetName().Name, name, StringComparison.Ordinal));
				try
				{
					found[name] = loaded ?? Assembly.Load(new AssemblyName(name));
				}
				catch (Exception ex) when (ex is IOException || ex is BadImageFormatException || ex is FileLoadException)
				{
				}
			}
			foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
			{
				string n = a.GetName().Name ?? "";
				if (!a.IsDynamic && n.StartsWith("Terra.", StringComparison.Ordinal) && !found.ContainsKey(n))
				{
					found[n] = a;
				}
			}
			Assembly entry = Assembly.GetEntryAssembly();
			if (entry != null)
			{
				foreach (AssemblyName reference in entry.GetReferencedAssemblies())
				{
					string n = reference.Name ?? "";
					if (!n.StartsWith("Terra.", StringComparison.Ordinal) || found.ContainsKey(n))
					{
						continue;
					}
					try
					{
						found[n] = Assembly.Load(reference);
					}
					catch (Exception ex) when (ex is IOException || ex is BadImageFormatException || ex is FileLoadException)
					{
					}
				}
			}
		}
		catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
		{
		}
		return found.OrderBy((KeyValuePair<string, Assembly> kv) => kv.Key + ".dll", StringComparer.Ordinal).Select((KeyValuePair<string, Assembly> kv) => kv.Value).ToList();
	}

	private static readonly Regex ChapterName = new Regex("^Terra\\.[A-Za-z0-9]+\\.Manual\\.(en|fr)\\.md$", RegexOptions.CultureInvariant);

	private static readonly Dictionary<string, List<string>> ChapterCache = new Dictionary<string, List<string>>();

	/// <summary>
	/// Chapters that other Terra libraries ship as embedded resources named Terra.&lt;Module&gt;.Manual.&lt;en|fr&gt;.md
	/// (found next to Terra.Core.dll, so they appear in the manual whether or not the library has been used yet), in file-name order.
	/// </summary>
	public static IReadOnlyList<string> ModuleChapters(string lang)
	{
		lock (ChapterCache)
		{
			if (ChapterCache.TryGetValue(lang, out List<string> cached))
			{
				return cached;
			}
			List<string> list = new List<string>();
			try
			{
				List<Assembly> assemblies = ShippedTerraAssemblies().Where((Assembly a) => !string.Equals(a.GetName().Name, "Terra.Core", StringComparison.Ordinal)).ToList();
				foreach (Assembly a in assemblies)
				{
					foreach (string res in a.GetManifestResourceNames().OrderBy((string r) => r, StringComparer.Ordinal))
					{
						Match m = ChapterName.Match(res);
						if (m.Success && m.Groups[1].Value == lang)
						{
							using Stream s = a.GetManifestResourceStream(res);
							using StreamReader r = new StreamReader(s, Encoding.UTF8);
							list.Add(r.ReadToEnd());
						}
					}
				}
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException)
			{
			}
			ChapterCache[lang] = list;
			return list;
		}
	}

	public static string Slug(string heading)
	{
		string input = Regex.Replace(heading.ToLowerInvariant().Normalize(NormalizationForm.FormD), "\\p{M}", "", RegexOptions.CultureInvariant);
		input = Regex.Replace(input, "[^a-z0-9]+", "-", RegexOptions.CultureInvariant).Trim('-');
		if (input.Length != 0)
		{
			return input;
		}
		return "section";
	}

	public static List<(int Level, string Text, string Slug)> Headings(string md)
	{
		List<(int, string, string)> list = new List<(int, string, string)>();
		HashSet<string> hashSet = new HashSet<string>();
		string[] array = md.Split('\n');
		for (int i = 0; i < array.Length; i++)
		{
			Match match = Regex.Match(array[i], "^(#{1,4})\\s+(.*?)\\s*(\\{#([a-z0-9-]+)\\})?\\s*$", RegexOptions.CultureInvariant);
			if (match.Success)
			{
				string text = (match.Groups[4].Success ? match.Groups[4].Value : Slug(match.Groups[2].Value));
				string text2 = text;
				int num = 2;
				while (!hashSet.Add(text2))
				{
					text2 = text + "-" + num++;
				}
				list.Add((match.Groups[1].Length, match.Groups[2].Value, text2));
			}
		}
		return list;
	}

	private static string Inline(string t)
	{
		t = WebUtility.HtmlEncode(t);
		t = Regex.Replace(t, "`([^`]+)`", "<code>$1</code>", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, "\\*\\*([^*]+)\\*\\*", "<strong>$1</strong>", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, "(?<![*\\w])\\*([^*\\s][^*]*)\\*(?![*\\w])", "<em>$1</em>", RegexOptions.CultureInvariant);
		t = Regex.Replace(t, "\\[([^\\]]+)\\]\\(#([a-z0-9-]+)\\)", "<a href=\"#$2\">$1</a>", RegexOptions.CultureInvariant);
		return t;
	}

	public static string Render(string md)
	{
		StringBuilder stringBuilder = new StringBuilder();
		string[] array = md.Replace("\r\n", "\n").Split('\n');
		HashSet<string> hashSet = new HashSet<string>();
		for (int i = 0; i < array.Length; i++)
		{
			string text = array[i];
			if (text.StartsWith("```"))
			{
				StringBuilder stringBuilder2 = new StringBuilder();
				i++;
				while (i < array.Length && !array[i].StartsWith("```"))
				{
					stringBuilder2.AppendLine(array[i++]);
				}
				stringBuilder.Append("<pre>").Append(WebUtility.HtmlEncode(stringBuilder2.ToString())).AppendLine("</pre>");
				continue;
			}
			Match match = Regex.Match(text, "^(#{1,4})\\s+(.*?)\\s*(\\{#([a-z0-9-]+)\\})?\\s*$", RegexOptions.CultureInvariant);
			if (match.Success)
			{
				string text2 = (match.Groups[4].Success ? match.Groups[4].Value : Slug(match.Groups[2].Value));
				string text3 = text2;
				int num = 2;
				while (!hashSet.Add(text3))
				{
					text3 = text2 + "-" + num++;
				}
				int length = match.Groups[1].Length;
				StringBuilder stringBuilder3 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder3.Append($"<h{length} id=\"{text3}\">").Append(Inline(match.Groups[2].Value));
				stringBuilder4.AppendLine($"</h{length}>");
			}
			else if (Regex.IsMatch(text, "^\\s*[-*]\\s+", RegexOptions.CultureInvariant))
			{
				stringBuilder.AppendLine("<ul>");
				while (i < array.Length && Regex.IsMatch(array[i], "^\\s*[-*]\\s+", RegexOptions.CultureInvariant))
				{
					stringBuilder.Append("<li>").Append(Inline(Regex.Replace(array[i++], "^\\s*[-*]\\s+", "", RegexOptions.CultureInvariant))).AppendLine("</li>");
				}
				i--;
				stringBuilder.AppendLine("</ul>");
			}
			else if (Regex.IsMatch(text, "^\\s*\\d+[.)]\\s+", RegexOptions.CultureInvariant))
			{
				stringBuilder.AppendLine("<ol>");
				while (i < array.Length && Regex.IsMatch(array[i], "^\\s*\\d+[.)]\\s+", RegexOptions.CultureInvariant))
				{
					stringBuilder.Append("<li>").Append(Inline(Regex.Replace(array[i++], "^\\s*\\d+[.)]\\s+", "", RegexOptions.CultureInvariant))).AppendLine("</li>");
				}
				i--;
				stringBuilder.AppendLine("</ol>");
			}
			else if (text.TrimStart().StartsWith("|") && i + 1 < array.Length && Regex.IsMatch(array[i + 1], "^\\s*\\|[\\s:|-]+\\|\\s*$", RegexOptions.CultureInvariant))
			{
				string[] source = text.Trim().Trim('|').Split('|');
				i += 2;
				stringBuilder.AppendLine(string.Concat("<table><thead><tr>", string.Concat(source.Select((string c) => "<th>" + Inline(c.Trim()) + "</th>")), "</tr></thead><tbody>"));
				for (; i < array.Length && array[i].TrimStart().StartsWith("|"); i++)
				{
					stringBuilder.AppendLine(string.Concat("<tr>", string.Concat(from c in array[i].Trim().Trim('|').Split('|')
						select "<td>" + Inline(c.Trim()) + "</td>"), "</tr>"));
				}
				i--;
				stringBuilder.AppendLine("</tbody></table>");
			}
			else if (!string.IsNullOrWhiteSpace(text))
			{
				StringBuilder stringBuilder5 = new StringBuilder(text.Trim());
				while (i + 1 < array.Length && !string.IsNullOrWhiteSpace(array[i + 1]) && !Regex.IsMatch(array[i + 1], "^(#{1,4}\\s|\\s*[-*]\\s|\\s*\\d+[.)]\\s|```|\\s*\\|)", RegexOptions.CultureInvariant))
				{
					stringBuilder5.Append(' ').Append(array[++i].Trim());
				}
				stringBuilder.Append("<p>").Append(Inline(stringBuilder5.ToString())).AppendLine("</p>");
			}
		}
		return stringBuilder.ToString();
	}

	public static string SettingsReference(bool french)
	{
		Job job = new Job();
		StringBuilder stringBuilder = new StringBuilder();
		StringBuilder stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder3 = stringBuilder2;
		stringBuilder3.AppendLine($"<h2 id=\"settings-reference\">{((french ? "Référence des réglages" : "Settings reference"))}</h2>");
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		stringBuilder4.AppendLine($"<p>{((french ? "Chaque réglage est une option de commande Rhino, un champ du fichier .terrajob et un argument <code>--set Réglage=valeur</code> de la ligne de commande." : "Every setting is a Rhino command option, a field of the .terrajob file, and a <code>--set Setting=value</code> argument of the command line."))}</p>");
		foreach (string g in JobOptions.Groups)
		{
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder5 = stringBuilder2;
			stringBuilder5.AppendLine($"<h3>{WebUtility.HtmlEncode(g)}</h3><table><thead><tr><th>{((french ? "Réglage" : "Setting"))}</th><th>{((french ? "Type" : "Type"))}</th><th>{((french ? "Défaut" : "Default"))}</th></tr></thead><tbody>");
			foreach (JobOption item in JobOptions.All.Where((JobOption o) => o.Group == g))
			{
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder6 = stringBuilder2;
				stringBuilder6.AppendLine($"<tr><td><code>{WebUtility.HtmlEncode(item.Path)}</code></td><td>{((WebUtility.HtmlEncode(item.TypeName + ((item.Choices != null && item.Choices.Length > 2) ? (": " + string.Join(" | ", item.Choices)) : ""))))}</td><td><code>{WebUtility.HtmlEncode(item.GetText(job))}</code></td></tr>");
			}
			stringBuilder.AppendLine("</tbody></table>");
		}
		return stringBuilder.ToString();
	}

	public static string BuildHtml(string lang, string version)
	{
		bool flag = lang == "fr";
		string md = Markdown(lang);
		string value = Render(md);
		StringBuilder stringBuilder = new StringBuilder("<nav id=\"toc\"><ul>");
		StringBuilder stringBuilder2;
		foreach (var item4 in from h in Headings(md)
			where h.Level <= 2
			select h)
		{
			int item = item4.Item1;
			string item2 = item4.Item2;
			string item3 = item4.Item3;
			stringBuilder2 = stringBuilder;
			StringBuilder stringBuilder3 = stringBuilder2;
			stringBuilder3.Append($"<li class=\"l{item}\"><a href=\"#{item3}\">{WebUtility.HtmlEncode(item2)}</a></li>");
		}
		stringBuilder2 = stringBuilder;
		StringBuilder stringBuilder4 = stringBuilder2;
		stringBuilder4.Append($"<li class=\"l2\"><a href=\"#settings-reference\">{((flag ? "Référence des réglages" : "Settings reference"))}</a></li></ul></nav>");
		return $"<!doctype html><html lang=\"{lang}\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Terrain Builder {(flag ? "— manuel" : "— manual")}</title>\n<style>\n:root{{--bg:#fff;--fg:#1a1a1a;--mut:#4a4a4a;--acc:#0b4f8a;--line:#c9ced6;--code:#f2f4f7}}\n@media (prefers-color-scheme:dark){{:root{{--bg:#16181c;--fg:#eceff3;--mut:#b4bbc6;--acc:#7db8f0;--line:#3a4049;--code:#22262c}}}}\nbody{{margin:0;background:var(--bg);color:var(--fg);font:16px/1.55 system-ui,Segoe UI,sans-serif;display:flex;flex-wrap:wrap}}\n#toc{{width:18rem;max-width:100%;padding:1rem;box-sizing:border-box;position:sticky;top:0;align-self:flex-start;max-height:100vh;overflow:auto;border-right:1px solid var(--line)}}\n#toc ul{{list-style:none;margin:0;padding:0}}#toc li.l2{{margin-left:1rem}}#toc a{{color:var(--acc)}}\nmain{{flex:1;min-width:18rem;padding:1rem 1.5rem;max-width:60rem}}\nh1,h2,h3{{line-height:1.25}}code,pre{{background:var(--code);border-radius:4px;padding:.1em .3em}}pre{{padding:.7em;overflow:auto}}\ntable{{border-collapse:collapse;margin:.8rem 0;display:block;overflow:auto}}th,td{{border:1px solid var(--line);padding:.3rem .6rem;text-align:left;vertical-align:top}}\na{{color:var(--acc)}}a:focus,input:focus{{outline:3px solid var(--acc)}}\n#q{{width:100%;box-sizing:border-box;padding:.5rem;font-size:1rem;margin-bottom:.5rem;background:var(--bg);color:var(--fg);border:1px solid var(--line)}}\nmark{{background:#ffe08a;color:#000}}.hide{{display:none}}#count{{color:var(--mut);font-size:.9rem}}\n</style></head><body>\n<nav aria-label=\"search\" style=\"width:100%;padding:.5rem 1rem;box-sizing:border-box;border-bottom:1px solid var(--line)\"><label for=\"q\">{(flag ? "Rechercher dans le manuel" : "Search the manual")}</label><input id=\"q\" type=\"search\" autocomplete=\"off\"> <span id=\"count\" aria-live=\"polite\"></span></nav>\n{stringBuilder}\n<main id=\"main\"><p style=\"color:var(--mut)\">Terrain Builder {WebUtility.HtmlEncode(version)}</p>\n{value}\n{SettingsReference(flag)}\n</main>\n<script>\n(function(){{var q=document.getElementById('q'),main=document.getElementById('main'),cnt=document.getElementById('count');\nvar blocks=[].slice.call(main.children);\nfunction clear(){{[].forEach.call(main.querySelectorAll('mark'),function(m){{m.replaceWith(document.createTextNode(m.textContent));}});main.normalize();}}\nfunction run(){{clear();var t=q.value.trim().toLowerCase();var n=0;\n // a block stays visible with the heading that introduces it\n var curHead=null,headHit=false;\n blocks.forEach(function(b){{b.classList.remove('hide');}});\n if(t.length<2){{cnt.textContent='';return;}}\n var groups=[],g=null;blocks.forEach(function(b){{if(/^H[1-4]$/.test(b.tagName)){{g={{head:b,items:[]}};groups.push(g);}}else if(g)g.items.push(b);}});\n groups.forEach(function(gr){{var hits=gr.items.filter(function(b){{return b.textContent.toLowerCase().indexOf(t)>=0;}});var hh=gr.head.textContent.toLowerCase().indexOf(t)>=0;\n  gr.items.forEach(function(b){{if(!hh&&hits.indexOf(b)<0)b.classList.add('hide');}});\n  if(!hh&&hits.length==0)gr.head.classList.add('hide');n+=hits.length+(hh?1:0);}});\n cnt.textContent=n+' {(flag ? "résultat(s)" : "result(s)")}';}}\nq.addEventListener('input',run);\nif(location.hash){{var el=document.getElementById(location.hash.slice(1));if(el)el.scrollIntoView();}}\n}})();\n</script></body></html>";
	}
}
