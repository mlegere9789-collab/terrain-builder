using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Terra.Core;
using Terra.Env;

/// <summary>
/// terra env [--lat N --lon N | --place TEXT] [--elevation M] [--zone ZONE] [--online | --offline] [--refresh] [--cache DIR] [--topics all|elevation,weather,climate,soil,hazards]
/// [--years N] [--forecast-days N] [--base-temp C] [--decimals N] [--units metric|imperial] [--format html|text|json|all] [--out DIR] [--french]
/// terra env providers [--french]   the services that may be contacted, with licences, and the consent text
/// terra env cache [--clear] [--cache DIR]   what is saved on this computer
/// terra report --site ...   the same as terra env
/// Makes the site report of any place on Earth without Rhino. Nothing goes on the network unless --online is given (the same permission as the
/// Env.OnlineConsent setting); --offline uses only saved copies. Exit code 0, 2 for a bad option, 3 when no place was usable or nothing could be loaded.
/// </summary>
internal static class EnvCli
{
	public static int Run(string[] a)
	{
		EnvOptions o = new EnvOptions { PlaceMode = EnvPlaceMode.Manual };
		bool french = false;
		bool havePlace = false;
		bool wantList = false;
		bool wantCache = false;
		bool clear = false;
		string outDir = "";
		bool formatGiven = false;
		bool haveLat = false;
		bool haveLon = false;
		for (int i = 1; i < a.Length; i++)
		{
			string opt = a[i];
			Func<string> next = delegate
			{
				if (i + 1 >= a.Length)
				{
					throw new ArgumentException("option " + opt + " needs a value");
				}
				return a[++i];
			};
			try
			{
				switch (opt)
				{
				case "providers":
					wantList = true;
					break;
				case "cache":
					wantCache = true;
					break;
				case "--site":
				case "site":
					break;
				case "--clear":
					clear = true;
					break;
				case "--lat":
					o.Latitude = double.Parse(next(), CultureInfo.InvariantCulture);
					haveLat = true;
					break;
				case "--lon":
					o.Longitude = double.Parse(next(), CultureInfo.InvariantCulture);
					haveLon = true;
					break;
				case "--place":
					o.PlaceMode = EnvPlaceMode.ByName;
					o.PlaceName = next();
					havePlace = true;
					break;
				case "--elevation":
					o.ElevationMode = EnvElevationMode.Manual;
					o.ElevationM = double.Parse(next(), CultureInfo.InvariantCulture);
					break;
				case "--zone":
					o.TimeZone = next();
					break;
				case "--online":
					o.OnlineConsent = true;
					break;
				case "--offline":
					o.OfflineMode = true;
					break;
				case "--refresh":
					o.RefreshData = true;
					break;
				case "--cache":
					o.CacheFolder = next();
					break;
				case "--topics":
					SetTopics(o, next());
					break;
				case "--years":
					o.NormalsYears = Ranged("Env.NormalsYears", int.Parse(next(), CultureInfo.InvariantCulture));
					break;
				case "--forecast-days":
					o.ForecastDays = Ranged("Env.ForecastDays", int.Parse(next(), CultureInfo.InvariantCulture));
					break;
				case "--base-temp":
					o.BaseTempC = RangedD("Env.BaseTempC", double.Parse(next(), CultureInfo.InvariantCulture));
					break;
				case "--decimals":
					o.PrivacyDecimals = Ranged("Env.PrivacyDecimals", int.Parse(next(), CultureInfo.InvariantCulture));
					break;
				case "--units":
					string u = next().ToLowerInvariant();
					if (u != "metric" && u != "imperial")
					{
						throw new ArgumentException("--units is metric or imperial");
					}
					o.Units = u == "imperial" ? EnvUnits.Imperial : EnvUnits.Metric;
					break;
				case "--format":
					string f = next().ToLowerInvariant();
					o.ReportFormat = f == "html" ? EnvReportFormat.Html : (f == "text" ? EnvReportFormat.Text : (f == "json" ? EnvReportFormat.Json : (f == "all" ? EnvReportFormat.All : throw new ArgumentException("--format is html, text, json or all"))));
					formatGiven = true;
					break;
				case "--out":
					outDir = next();
					break;
				case "--french":
					french = true;
					break;
				default:
					Console.Error.WriteLine("unknown option " + opt);
					return 2;
				}
			}
			catch (Exception ex) when (ex is ArgumentException || ex is FormatException || ex is OverflowException)
			{
				Console.Error.WriteLine(ex.Message);
				return 2;
			}
		}
		Localization.French = french;
		if (wantList)
		{
			return Providers(o, french);
		}
		if (wantCache)
		{
			return CacheCommand(o, clear);
		}
		if (!havePlace && !(haveLat && haveLon))
		{
			Console.Error.WriteLine(CliHelp.UsagePrefix + "terra env --lat N --lon N | --place \"Valparaiso, Chile\"  [--elevation M] [--zone ZONE] [--online | --offline] [--cache DIR] [--topics all|weather,climate,soil,hazards,elevation] [--units metric|imperial] [--format html|text|json|all] [--out DIR] [--french]   (terra env providers lists the services)");
			return 2;
		}
		if (haveLat != haveLon && !havePlace)
		{
			Console.Error.WriteLine("give both --lat and --lon");
			return 2;
		}
		if (outDir.Length > 0 && !formatGiven)
		{
			o.ReportFormat = EnvReportFormat.All;
		}
		EnvRunRequest req = new EnvRunRequest { Options = o, French = french, OutputFolder = outDir };
		req.Progress = (step, done, total) => Console.Error.WriteLine(Localization.T(step));
		EnvRunResult res;
		try
		{
			res = EnvRunner.Run(req, CancellationToken.None);
		}
		catch (OperationCanceledException)
		{
			return 3;
		}
		if (res.Error != null)
		{
			Console.Error.WriteLine(EnvMessages.Format(res.Error, french));
			return res.ExitCode;
		}
		foreach (Msg m in res.Data.Messages)
		{
			Console.Error.WriteLine(EnvMessages.Format(m, french));
		}
		if (res.Files.Count > 0)
		{
			foreach (string f in res.Files)
			{
				Console.WriteLine(f);
			}
		}
		else
		{
			Console.Write(EnvReportWriter.ToText(EnvReport.Build(res.Data, french)));
		}
		return res.ExitCode;
	}

	private static int Ranged(string path, int v)
	{
		OptionRange r = OptionRanges.For(path);
		if (r != null && (v < r.Min || v > r.Max))
		{
			throw new ArgumentException(path + " must be between " + r.Min.ToString("0.##", CultureInfo.InvariantCulture) + " and " + r.Max.ToString("0.##", CultureInfo.InvariantCulture));
		}
		return v;
	}

	private static double RangedD(string path, double v)
	{
		OptionRange r = OptionRanges.For(path);
		if (r != null && (v < r.Min || v > r.Max))
		{
			throw new ArgumentException(path + " must be between " + r.Min.ToString("0.##", CultureInfo.InvariantCulture) + " and " + r.Max.ToString("0.##", CultureInfo.InvariantCulture));
		}
		return v;
	}

	private static void SetTopics(EnvOptions o, string list)
	{
		HashSet<string> t = new HashSet<string>(list.ToLowerInvariant().Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()));
		if (t.Contains("all"))
		{
			t = new HashSet<string> { "elevation", "weather", "climate", "soil", "hazards" };
		}
		foreach (string x in t)
		{
			if (!new[] { "elevation", "weather", "climate", "soil", "hazards" }.Contains(x))
			{
				throw new ArgumentException("--topics takes all or a list of elevation, weather, climate, soil, hazards");
			}
		}
		o.IncludeElevation = t.Contains("elevation");
		o.IncludeWeather = t.Contains("weather");
		o.IncludeClimate = t.Contains("climate");
		o.IncludeSoil = t.Contains("soil");
		o.IncludeHazards = t.Contains("hazards");
	}

	private static int Providers(EnvOptions o, bool french)
	{
		StringBuilder sb = new StringBuilder();
		foreach (EnvProvider p in EnvProviderRegistry.All())
		{
			sb.Append(p.Id).Append('\t').Append(p.Host).Append(p.PathPrefix).Append('\t').Append(p.Licence).Append('\t').Append(p.Credit).Append('\n');
		}
		sb.Append('\n').Append(EnvNetworkStatement.Build(Enum.GetValues(typeof(EnvTopic)).Cast<EnvTopic>(), o.PrivacyDecimals, o.CacheFolder, french)).Append('\n');
		Console.Write(sb.ToString());
		return 0;
	}

	private static int CacheCommand(EnvOptions o, bool clear)
	{
		EnvCache c = new EnvCache(o.CacheFolder);
		if (clear)
		{
			Console.WriteLine(Localization.F("env.cache.cleared", c.Clear()));
			return 0;
		}
		Console.WriteLine(c.Count() == 0 ? Localization.T("env.cache.empty") : Localization.F("env.cache.show", c.Count(), (c.SizeBytes() / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture), c.Folder));
		return 0;
	}
}
