using System;
using System.Collections.Generic;

namespace Terra.Core;

/// <summary>What a request to the internet is for. Every place that can send a request names its purpose and asks <see cref="NetworkGate"/> first.</summary>
public enum NetPurpose
{
	/// <summary>Place-name search (Nominatim).</summary>
	PlaceSearch,
	/// <summary>Asking providers which data exist for an area.</summary>
	Finder,
	/// <summary>Downloading data files (finder tiles, IGN tiles).</summary>
	Download,
	/// <summary>Fetching orthophotographs from the imagery service.</summary>
	Imagery,
	/// <summary>The site report's weather, soil, hazard and elevation services.</summary>
	Env,
	/// <summary>The optional language model of the "say it in words" command.</summary>
	Llm,
	/// <summary>Building footprints from an online provider (City).</summary>
	City
}

/// <summary>
/// The single gate in front of every network request of the plug-in. The "Online data" switch (a plug-in setting, off by default, never read from a job or preset file)
/// opens finder, download and imagery requests; place search, the site report, the language model and City have their own switch, which is also a plug-in or run
/// option the user sets, and each is refused here when it is off. A command line run opens the gate with an explicit --online. Allowed requests are recorded
/// (purpose and host, no addresses) so a test can show that nothing else was contacted.
/// </summary>
public static class NetworkGate
{
	private static Func<bool> _onlineData = () => false;

	private static readonly List<(NetPurpose Purpose, string Host)> Seen = new List<(NetPurpose, string)>();

	private static readonly object Sync = new object();

	/// <summary>Set by the plug-in to read its stored "Online data" switch, by the command line to the value of --online. Default: closed.</summary>
	public static void SetOnlineDataSource(Func<bool> source)
	{
		_onlineData = source ?? (() => false);
	}

	/// <summary>The "Online data" switch now.</summary>
	public static bool OnlineData
	{
		get
		{
			try
			{
				return _onlineData();
			}
			catch (Exception)
			{
				return false;
			}
		}
	}

	/// <summary>True when the request may be made. For purposes with their own switch, pass its value as <paramref name="ownSwitch"/>.</summary>
	public static bool IsOpen(NetPurpose purpose, bool ownSwitch = false)
	{
		switch (purpose)
		{
		case NetPurpose.Finder:
		case NetPurpose.Download:
		case NetPurpose.Imagery:
			return OnlineData;
		default:
			return ownSwitch;
		}
	}

	/// <summary>Refuses (W1044) when the gate is closed; otherwise records the purpose and host and returns.</summary>
	public static void Require(NetPurpose purpose, string host, bool ownSwitch = false)
	{
		if (!IsOpen(purpose, ownSwitch))
		{
			throw new TerraException(Refused(host));
		}
		Record(purpose, host);
	}

	public static Msg Refused(string host)
	{
		return new Msg("W1044", Severity.Warn, "This step needs the internet and was not started because online access is off.", host ?? "", "Tick Online data (a check box in the wizard's data card or in the panel's Where? box), or load files yourself.");
	}

	public static void Record(NetPurpose purpose, string host)
	{
		lock (Sync)
		{
			Seen.Add((purpose, host ?? ""));
		}
	}

	/// <summary>The requests allowed so far (for tests and the About box).</summary>
	public static IReadOnlyList<(NetPurpose Purpose, string Host)> Allowed
	{
		get
		{
			lock (Sync)
			{
				return new List<(NetPurpose, string)>(Seen);
			}
		}
	}

	public static void ResetRecord()
	{
		lock (Sync)
		{
			Seen.Clear();
		}
	}

	/// <summary>The one host family the orthophotograph and tile-index services of the French national mapping agency live on.</summary>
	public const string IgnHostSuffix = "geopf.fr";

	/// <summary>The host the IGN tile index, tile download and orthophotograph clients are pointed at by default.</summary>
	public const string IgnHost = "data.geopf.fr";

	/// <summary>True for an https address on the IGN geoplatform; the only endpoints the imagery and tile-index clients may be pointed at.</summary>
	public static bool IsIgnEndpoint(string url)
	{
		Uri u;
		if (!Uri.TryCreate(url ?? "", UriKind.Absolute, out u) || u.Scheme != Uri.UriSchemeHttps)
		{
			return false;
		}
		string h = u.Host.ToLowerInvariant();
		return h == IgnHostSuffix || h.EndsWith("." + IgnHostSuffix, StringComparison.Ordinal);
	}
}

/// <summary>
/// Settings that turn the network on or point it somewhere. A job or preset that came from a file (somebody else's) never carries them in: they are reset
/// and listed, and the user switches them on themself in the settings.
/// </summary>
public static class JobNetworkFlags
{
	/// <summary>Resets every network switch and endpoint in the job and returns the paths that were set (and so ignored).</summary>
	public static List<string> Strip(Job job)
	{
		List<string> ignored = new List<string>();
		if (job == null)
		{
			return ignored;
		}
		if (job.Env.OnlineConsent)
		{
			job.Env.OnlineConsent = false;
			ignored.Add("Env.OnlineConsent");
		}
		if (job.City.OnlineConsent)
		{
			job.City.OnlineConsent = false;
			ignored.Add("City.OnlineConsent");
		}
		if (job.Texture.IgnImagery)
		{
			job.Texture.IgnImagery = false;
			ignored.Add("Texture.IgnImagery");
		}
		if (!string.IsNullOrEmpty(job.Texture.ImageryService))
		{
			job.Texture.ImageryService = "";
			ignored.Add("Texture.ImageryService");
		}
		IntentOptions d = new IntentOptions();
		if (job.Intent.LlmEnabled)
		{
			job.Intent.LlmEnabled = false;
			ignored.Add("Intent.LlmEnabled");
		}
		if (job.Intent.LlmConsentVersion != 0)
		{
			job.Intent.LlmConsentVersion = 0;
			ignored.Add("Intent.LlmConsentVersion");
		}
		if (!string.Equals(job.Intent.LlmEndpoint, d.LlmEndpoint, StringComparison.Ordinal))
		{
			job.Intent.LlmEndpoint = d.LlmEndpoint;
			ignored.Add("Intent.LlmEndpoint");
		}
		if (!string.Equals(job.Intent.LlmModel, d.LlmModel, StringComparison.Ordinal))
		{
			job.Intent.LlmModel = d.LlmModel;
			ignored.Add("Intent.LlmModel");
		}
		if (!string.Equals(job.Intent.LlmKeyVariable, d.LlmKeyVariable, StringComparison.Ordinal))
		{
			job.Intent.LlmKeyVariable = d.LlmKeyVariable;
			ignored.Add("Intent.LlmKeyVariable");
		}
		return ignored;
	}

	/// <summary>The message that tells the user which network settings of a loaded file were ignored; null when none.</summary>
	public static Msg Notice(IReadOnlyList<string> ignored)
	{
		if (ignored == null || ignored.Count == 0)
		{
			return null;
		}
		return new Msg("W1122", Severity.Warn, "The file asked for online access, which a file cannot switch on; it was ignored.", string.Join(", ", ignored), "Switch online access on yourself in the settings if you want it.");
	}
}
