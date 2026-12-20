using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Terra.AnyPlace;

/// <summary>
/// Which hosts a provider may be talked to on, derived from the provider registry. One list used by the redirect rule of the downloader,
/// the check of every address a server hands back (STAC links, tile hrefs), and the network statements of the manual, About and consent texts.
/// </summary>
public static class ProviderHosts
{
	/// <summary>Cloud storage domains where public open-data files are commonly served from; https only, no credentials are ever sent to them.</summary>
	public static readonly string[] CommonAssetSuffixes =
	{
		".amazonaws.com", ".blob.core.windows.net", ".storage.googleapis.com", ".cloudfront.net"
	};

	private static readonly Regex Braces = new Regex("\\{[^}]*\\}", RegexOptions.CultureInvariant);

	private static readonly Lazy<SortedSet<string>> AllHosts = new Lazy<SortedSet<string>>(() => BuildAll(ProviderRegistry.All));

	/// <summary>The host of an address that may contain {templates}; "" when there is none.</summary>
	public static string HostOfTemplate(string url)
	{
		if (string.IsNullOrWhiteSpace(url))
		{
			return "";
		}
		Uri u;
		return Uri.TryCreate(Braces.Replace(url, "x"), UriKind.Absolute, out u) ? u.Host.ToLowerInvariant() : "";
	}

	/// <summary>The hosts the provider record itself names: its endpoint, address parameters, and "assetHosts" (comma separated) when declared.</summary>
	public static IReadOnlyList<string> Of(Provider p)
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		if (p == null)
		{
			return new string[0];
		}
		Add(set, HostOfTemplate(p.Endpoint));
		if (p.Params != null)
		{
			foreach (KeyValuePair<string, string> kv in p.Params)
			{
				if (kv.Value != null && kv.Value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) && !string.Equals(kv.Key, "subsetCrs", StringComparison.OrdinalIgnoreCase))
				{
					Add(set, HostOfTemplate(kv.Value));
				}
			}
			string extra;
			if (p.Params.TryGetValue("assetHosts", out extra) && extra != null)
			{
				foreach (string h in extra.Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
				{
					Add(set, h.Trim().ToLowerInvariant());
				}
			}
		}
		return set.ToList();
	}

	/// <summary>Every host named by any provider of the registry, sorted.</summary>
	public static IReadOnlyList<string> All(IReadOnlyList<Provider> source = null)
	{
		return source == null ? AllHosts.Value.ToList() : BuildAll(source).ToList();
	}

	private static SortedSet<string> BuildAll(IReadOnlyList<Provider> source)
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (Provider p in source)
		{
			foreach (string h in Of(p))
			{
				set.Add(h);
			}
		}
		return set;
	}

	private static void Add(SortedSet<string> set, string h)
	{
		if (!string.IsNullOrEmpty(h))
		{
			set.Add(h);
		}
	}

	public static string SiteOf(string host)
	{
		return Terra.Core.SafeHttp.SiteOf(host);
	}

	/// <summary>True when the host is one the provider names, on the same site as one of those, or a common open-data cloud storage host.</summary>
	public static bool IsAllowedFor(Provider p, string host)
	{
		if (string.IsNullOrEmpty(host))
		{
			return false;
		}
		host = host.ToLowerInvariant();
		foreach (string h in Of(p))
		{
			if (host == h || SiteOf(host) == SiteOf(h))
			{
				return true;
			}
		}
		return IsCommonAssetHost(host);
	}

	public static bool IsCommonAssetHost(string host)
	{
		host = (host ?? "").ToLowerInvariant();
		foreach (string s in CommonAssetSuffixes)
		{
			if (host.EndsWith(s, StringComparison.Ordinal))
			{
				return true;
			}
		}
		return false;
	}

	/// <summary>Redirect rule for downloads: https, and to the same site, a host of any registered provider, or common cloud storage.</summary>
	public static bool RedirectAllowed(Uri from, Uri to)
	{
		if (from == null || to == null || to.Scheme != Uri.UriSchemeHttps)
		{
			return false;
		}
		string f = from.Host.ToLowerInvariant();
		string t = to.Host.ToLowerInvariant();
		return t == f || SiteOf(t) == SiteOf(f) || AllHosts.Value.Contains(t) || IsCommonAssetHost(t);
	}

	/// <summary>The distinct hosts of a set of addresses, sorted; for the confirmation shown before anything is downloaded.</summary>
	public static IReadOnlyList<string> HostsOfUrls(IEnumerable<string> urls)
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string u in urls)
		{
			Uri x;
			if (Uri.TryCreate(u, UriKind.Absolute, out x))
			{
				set.Add(x.Host.ToLowerInvariant());
			}
		}
		return set.ToList();
	}
}
