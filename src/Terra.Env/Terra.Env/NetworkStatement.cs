using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.Env;

/// <summary>
/// The statement of everything that can use the internet, generated from the registries that drive the code (the data providers, the site-report providers,
/// the place-search and language-model defaults, the national imagery host), so that the manual, the About box and the consent texts cannot say anything the code
/// does not do. English and French.
/// </summary>
public static class NetworkStatement
{
	/// <summary>The token that stands for the generated statement in the manuals; the manual viewer replaces it with <see cref="Full"/>.</summary>
	public const string ManualToken = "{{network-statement}}";

	private static string T(string key, bool french)
	{
		return EnvText.T(key, french);
	}

	private static string F(string key, bool french, params object[] args)
	{
		return EnvText.F(key, french, args);
	}

	public static string PlaceSearchHost()
	{
		return new Uri(new GeocoderOptions().BaseUrl).Host;
	}

	public static string LlmHost()
	{
		return new Uri(new IntentOptions().LlmEndpoint).Host;
	}

	public static string IgnHost()
	{
		return NetworkGate.IgnHost;
	}

	/// <summary>The host of the national height grids (the PROJ-data distribution), the one place the grid download goes to.</summary>
	public static string HeightGridHost()
	{
		return GeoidStore.Host;
	}

	/// <summary>
	/// The hosts that are NOT provider hosts of the data-provider registry: the ones the statement has to name one by one (place search, language model, the imagery and tile host, the national height grids, the site-report services).
	/// A new host constant in the source that is not here and not in the provider registry is a defect that the test <c>FixVNetworkStatementTests</c> finds.
	/// </summary>
	public static IReadOnlyList<string> FixedHosts()
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		set.Add(PlaceSearchHost());
		set.Add(LlmHost());
		set.Add(IgnHost());
		set.Add(HeightGridHost());
		foreach (EnvProvider p in EnvProviderRegistry.All())
		{
			set.Add(p.Host);
		}
		return set.ToList();
	}

	/// <summary>Every host any part of the plug-in can contact, sorted, with what it is for (by registry); used by tests to prove that nothing is missing.</summary>
	public static IReadOnlyList<string> AllHosts()
	{
		SortedSet<string> set = new SortedSet<string>(StringComparer.Ordinal);
		foreach (string h in FixedHosts())
		{
			set.Add(h);
		}
		foreach (string h in ProviderHosts.All())
		{
			set.Add(h);
		}
		return set.ToList();
	}

	/// <summary>The complete statement, one paragraph per use, for the manual and the consent texts.</summary>
	public static string Full(bool french)
	{
		IReadOnlyList<string> hosts = ProviderHosts.All();
		int providers = ProviderRegistry.All.Count(p => ProviderHosts.Of(p).Count > 0);
		StringBuilder sb = new StringBuilder();
		sb.Append(T("net.all.title", french)).Append("\n\n");
		sb.Append("- ").Append(F("net.all.place", french, PlaceSearchHost())).Append('\n');
		sb.Append("- ").Append(F("net.all.finder", french, providers, hosts.Count, string.Join(", ", hosts), ProviderRegistry.All.Count)).Append('\n');
		sb.Append("- ").Append(T("net.all.download", french)).Append('\n');
		sb.Append("- ").Append(F("net.all.ign", french, IgnHost())).Append('\n');
		sb.Append("- ").Append(T("net.all.env.head", french)).Append(' ');
		sb.Append(string.Join("; ", EnvProviderRegistry.All().Select(p => F("net.all.env.item", french, p.Name, p.Host, EnvNetworkStatement.What(p, 2, french).TrimEnd('.'))))).Append(".\n");
		sb.Append("- ").Append(F("net.all.heights", french, HeightGridHost(), GeoidCatalog.All.Count)).Append('\n');
		sb.Append("- ").Append(F("net.all.llm", french, LlmHost())).Append("\n\n");
		sb.Append(T("net.all.nothing", french));
		return sb.ToString();
	}

	/// <summary>One short paragraph for the About box.</summary>
	public static string Short(bool french)
	{
		IReadOnlyList<string> hosts = ProviderHosts.All();
		int providers = ProviderRegistry.All.Count(p => ProviderHosts.Of(p).Count > 0);
		string env = string.Join(", ", EnvProviderRegistry.All().Select(p => p.Host).Distinct().OrderBy(h => h, StringComparer.Ordinal));
		return F("net.all.short", french, PlaceSearchHost(), providers, hosts.Count, IgnHost(), env, LlmHost(), HeightGridHost());
	}
}
