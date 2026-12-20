using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.Install;

/// <summary>One finding of the package checks.</summary>
public sealed class PackageFinding
{
	public bool Error { get; }

	public string Code { get; }

	public string Text { get; }

	public PackageFinding(bool error, string code, string text)
	{
		Error = error;
		Code = code;
		Text = text;
	}

	public override string ToString()
	{
		return (Error ? "ERROR " : "warning ") + Code + ": " + Text;
	}
}

/// <summary>The manifest.yml of a Rhino package (Yak): the subset of YAML Yak uses, written and read without a YAML library.</summary>
public sealed class YakManifest
{
	public string Name { get; set; } = "";

	public string Version { get; set; } = "";

	public List<string> Authors { get; set; } = new List<string>();

	public string Description { get; set; } = "";

	public string Url { get; set; } = "";

	public List<string> Keywords { get; set; } = new List<string>();

	public string Icon { get; set; } = "";

	public string License { get; set; } = "";

	public const string PlaceholderHost = "example.invalid";

	public static readonly Regex NamePattern = new Regex("^[a-z0-9]+([-_][a-z0-9]+)*$", RegexOptions.CultureInvariant);

	public static readonly Regex VersionPattern = new Regex(@"^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)(-[0-9A-Za-z.-]+)?$", RegexOptions.CultureInvariant);

	public string ToYaml()
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("name: ").Append(Scalar(Name)).Append('\n');
		sb.Append("version: ").Append(Scalar(Version)).Append('\n');
		sb.Append("authors:\n");
		foreach (string a in Authors)
		{
			sb.Append("- ").Append(Scalar(a)).Append('\n');
		}
		sb.Append("description: >-\n");
		foreach (string line in Fold(Description, 118))
		{
			sb.Append("  ").Append(line).Append('\n');
		}
		sb.Append("url: ").Append(Scalar(Url)).Append('\n');
		if (Keywords.Count > 0)
		{
			sb.Append("keywords:\n");
			foreach (string k in Keywords)
			{
				sb.Append("- ").Append(Scalar(k)).Append('\n');
			}
		}
		if (Icon.Length > 0)
		{
			sb.Append("icon: ").Append(Scalar(Icon)).Append('\n');
		}
		if (License.Length > 0)
		{
			sb.Append("license: ").Append(Scalar(License)).Append('\n');
		}
		return sb.ToString();
	}

	private static string Scalar(string v)
	{
		if (v.Length == 0)
		{
			return "''";
		}
		bool plain = Regex.IsMatch(v, @"^[A-Za-z0-9][A-Za-z0-9 ._/@+~-]*$", RegexOptions.CultureInvariant) && !v.EndsWith(" ", StringComparison.Ordinal)
			&& !Regex.IsMatch(v, @"^(true|false|yes|no|null|on|off|~)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) && !Regex.IsMatch(v, @"^[0-9.+-]+$", RegexOptions.CultureInvariant);
		if (plain || Regex.IsMatch(v, @"^https?://[A-Za-z0-9._~:/?#@!$&()*+,;=%-]+$", RegexOptions.CultureInvariant))
		{
			return v;
		}
		return "'" + v.Replace("'", "''") + "'";
	}

	private static IEnumerable<string> Fold(string text, int width)
	{
		foreach (string para in (text ?? "").Replace("\r", "").Split('\n'))
		{
			StringBuilder line = new StringBuilder();
			foreach (string w in para.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries))
			{
				if (line.Length > 0 && line.Length + 1 + w.Length > width)
				{
					yield return line.ToString();
					line.Clear();
				}
				if (line.Length > 0)
				{
					line.Append(' ');
				}
				line.Append(w);
			}
			if (line.Length > 0)
			{
				yield return line.ToString();
			}
		}
	}

	/// <summary>Reads the YAML subset Yak writes: scalars, quoted scalars, '>-' and '|' blocks, '- ' lists, comments.</summary>
	public static YakManifest Parse(string yaml)
	{
		YakManifest m = new YakManifest();
		string[] lines = (yaml ?? "").Replace("\r", "").Split('\n');
		string key = null;
		string block = null;
		StringBuilder blockText = new StringBuilder();
		bool folded = true;
		Action flush = () =>
		{
			if (block != null)
			{
				Set(m, block, folded ? Regex.Replace(blockText.ToString().Trim(), @"\s*\n\s*", " ", RegexOptions.CultureInvariant) : blockText.ToString().Trim());
				block = null;
				blockText.Clear();
			}
		};
		foreach (string raw in lines)
		{
			if (block != null && (raw.StartsWith("  ", StringComparison.Ordinal) || raw.Trim().Length == 0))
			{
				blockText.Append(raw.Trim()).Append('\n');
				continue;
			}
			flush();
			string line = raw;
			int hash = line.IndexOf(" #", StringComparison.Ordinal);
			if (line.TrimStart().StartsWith("#", StringComparison.Ordinal) || line.Trim().Length == 0)
			{
				continue;
			}
			if (hash > 0 && !line.Contains("'") && !line.Contains("\""))
			{
				line = line.Substring(0, hash);
			}
			if (line.StartsWith("- ", StringComparison.Ordinal) && key != null)
			{
				AddList(m, key, Unquote(line.Substring(2).Trim()));
				continue;
			}
			int colon = line.IndexOf(':');
			if (colon <= 0)
			{
				throw new FormatException("manifest line not understood: " + raw);
			}
			key = line.Substring(0, colon).Trim();
			string val = line.Substring(colon + 1).Trim();
			if (val == ">-" || val == ">" || val == "|" || val == "|-")
			{
				block = key;
				folded = val.StartsWith(">", StringComparison.Ordinal);
			}
			else if (val.Length > 0)
			{
				Set(m, key, Unquote(val));
			}
		}
		flush();
		return m;
	}

	private static string Unquote(string v)
	{
		if (v.Length >= 2 && v[0] == '\'' && v[v.Length - 1] == '\'')
		{
			return v.Substring(1, v.Length - 2).Replace("''", "'");
		}
		if (v.Length >= 2 && v[0] == '"' && v[v.Length - 1] == '"')
		{
			return v.Substring(1, v.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
		}
		return v;
	}

	private static void Set(YakManifest m, string key, string value)
	{
		switch (key)
		{
		case "name":
			m.Name = value;
			break;
		case "version":
			m.Version = value;
			break;
		case "description":
			m.Description = value;
			break;
		case "url":
			m.Url = value;
			break;
		case "icon":
			m.Icon = value;
			break;
		case "license":
			m.License = value;
			break;
		}
	}

	private static void AddList(YakManifest m, string key, string value)
	{
		if (key == "authors")
		{
			m.Authors.Add(value);
		}
		else if (key == "keywords")
		{
			m.Keywords.Add(value);
		}
	}

	/// <summary>Checks against the Yak rules as documented by McNeel. <paramref name="forPublishing"/> makes a placeholder address an error.</summary>
	public IReadOnlyList<PackageFinding> Validate(bool forPublishing)
	{
		List<PackageFinding> f = new List<PackageFinding>();
		if (!NamePattern.IsMatch(Name) || Name.Length > 100)
		{
			f.Add(new PackageFinding(true, "Y01", "name must be lower-case letters, digits, '-' or '_' (got '" + Name + "')"));
		}
		if (!VersionPattern.IsMatch(Version))
		{
			f.Add(new PackageFinding(true, "Y02", "version must be major.minor.patch with an optional -pre-release (got '" + Version + "')"));
		}
		if (Authors.Count == 0 || Authors.Any(a => a.Trim().Length == 0))
		{
			f.Add(new PackageFinding(true, "Y03", "at least one author is required"));
		}
		if (Description.Trim().Length < 10)
		{
			f.Add(new PackageFinding(true, "Y04", "a description is required"));
		}
		Uri u;
		if (Url.Length == 0 || !Uri.TryCreate(Url, UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps)
		{
			f.Add(new PackageFinding(true, "Y05", "url must be an https address"));
		}
		else if (u.Host.EndsWith(PlaceholderHost, StringComparison.OrdinalIgnoreCase))
		{
			f.Add(new PackageFinding(forPublishing, "Y06", "url is a placeholder (" + u.Host + "); replace it before publishing"));
		}
		if (Keywords.Count == 0)
		{
			f.Add(new PackageFinding(false, "Y07", "no keywords: the package is hard to find"));
		}
		if (Keywords.Any(k => k.Contains(" ") || k.Length > 40))
		{
			f.Add(new PackageFinding(false, "Y08", "keywords should be single words"));
		}
		if (Icon.Length > 0 && !Icon.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
		{
			f.Add(new PackageFinding(true, "Y09", "icon must be a .png file"));
		}
		return f;
	}
}
