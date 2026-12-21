using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using Terra.Core;

namespace Terra.Env;

/// <summary>Everything one site report run needs. Rhino and the command line both fill this in; nothing here knows about either.</summary>
public sealed class EnvRunRequest
{
	public EnvSiteInputs Site { get; set; } = new EnvSiteInputs();

	public EnvOptions Options { get; set; } = new EnvOptions();

	/// <summary>The network layer; null uses the real one.</summary>
	public IEnvTransport Transport { get; set; }

	/// <summary>The saved copies; null uses the folder of the options (or the default folder).</summary>
	public EnvCache Cache { get; set; }

	public Func<DateTime> UtcNow { get; set; } = () => DateTime.UtcNow;

	public Action<int> Sleep { get; set; }

	public bool French { get; set; }

	/// <summary>Where the report files go; empty writes nothing.</summary>
	public string OutputFolder { get; set; } = "";

	public Action<string, int, int> Progress { get; set; }
}

public sealed class EnvRunResult
{
	public SiteData Data { get; set; }

	public List<string> Files { get; set; } = new List<string>();

	/// <summary>The message that stopped the run (no usable place), or null.</summary>
	public Msg Error { get; set; }

	/// <summary>0 = a report was made, 3 = no place or nothing could be loaded although something was asked of the online services.</summary>
	public int ExitCode { get; set; }

	public bool Ok => Error == null && Data != null;
}

public static class EnvRunner
{
	/// <summary>The saved-copy folder of the options.</summary>
	public static EnvCache CacheOf(EnvOptions o)
	{
		return new EnvCache(o.CacheFolder);
	}

	public static EnvClient ClientFor(EnvRunRequest r)
	{
		EnvClientOptions co = EnvClientOptions.From(r.Options, r.Cache ?? CacheOf(r.Options), r.Transport ?? new HttpEnvTransport());
		co.UtcNow = r.UtcNow;
		if (r.Sleep != null)
		{
			co.Sleep = r.Sleep;
		}
		return new EnvClient(co);
	}

	public static EnvRunResult Run(EnvRunRequest r, CancellationToken ct)
	{
		EnvRunResult res = new EnvRunResult();
		r.Site.Options = r.Options;
		EnvPlaceResult pr = EnvPlaceResolver.Resolve(r.Site);
		if (pr.Error != null)
		{
			res.Error = pr.Error;
			res.ExitCode = 3;
			return res;
		}
		EnvClient client = ClientFor(r);
		EnvPlace place = pr.Place;
		if (pr.NeedsSearch)
		{
			try
			{
				place = SiteDataService.FindPlace(client, pr.SearchText, r.French, ct);
			}
			catch (TerraException ex)
			{
				res.Error = ex.Msg;
				res.ExitCode = 3;
				return res;
			}
			if (r.Options.ElevationMode == EnvElevationMode.Manual)
			{
				place.ElevationM = r.Options.ElevationM;
			}
		}
		if (!place.Valid)
		{
			res.Error = EnvMessages.BadPlace(place.Latitude.ToString("0.#####", CultureInfo.InvariantCulture) + ", " + place.Longitude.ToString("0.#####", CultureInfo.InvariantCulture));
			res.ExitCode = 3;
			return res;
		}
		if (string.IsNullOrWhiteSpace(place.Name) && !string.IsNullOrWhiteSpace(r.Site.DocumentName))
		{
			place.Name = r.Site.DocumentName;
		}
		try
		{
			res.Data = SiteDataService.Load(place, r.Options, client, r.Site.DocumentTimeZone, r.UtcNow(), ct, r.Progress);
		}
		catch (TerraException ex)
		{
			res.Error = ex.Msg;
			res.ExitCode = 3;
			return res;
		}
		if (r.OutputFolder.Length > 0)
		{
			res.Files = EnvReportFiles.Write(res.Data, r.French, r.Options.ReportFormat, r.OutputFolder);
		}
		try
		{
			(r.Cache ?? CacheOf(r.Options)).Prune((long)r.Options.CacheMaxMb * 1024L * 1024L);
		}
		catch (IOException)
		{
		}
		res.ExitCode = res.Data.NothingOnline ? 3 : 0;
		return res;
	}
}

/// <summary>The short summary of a site that is kept in the Rhino file so that other tools (sun, trees and lawns) can use the place, zone and climate without asking again.</summary>
public sealed class EnvDocSummary
{
	public const string Key = "Terra.Env.Summary";

	/// <summary>The document text key that the sun module reads for the time zone.</summary>
	public const string ZoneKey = "Terra.Site.TimeZone";

	public int Format { get; set; } = 1;

	public string Name { get; set; } = "";

	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public double ElevationM { get; set; } = double.NaN;

	public string TimeZone { get; set; } = "";

	public string Koppen { get; set; } = "";

	public string HardinessZone { get; set; } = "";

	/// <summary>The average annual extreme minimum temperature of the record in degrees Celsius (what the hardiness zone comes from); NaN when the summary is from an older version or the climate was not loaded. The plant tools use it as the measured value (QC-8 M7).</summary>
	public double ExtremeMinC { get; set; } = double.NaN;

	public double MeanTempC { get; set; } = double.NaN;

	public double PrecipAnnualMm { get; set; } = double.NaN;

	public string SoilTexture { get; set; } = "";

	/// <summary>Monthly normals (January to December) for the tools that need the climate without asking the services again (the trees and lawns tool takes them as measured normals); empty when the climate was not loaded.</summary>
	public double[] TminC { get; set; } = new double[0];

	public double[] TmaxC { get; set; } = new double[0];

	public double[] PrecipMm { get; set; } = new double[0];

	public string GeneratedUtc { get; set; } = "";

	/// <summary>The monthly normals in the form the trees and lawns module uses, or null when the summary has no complete climate.</summary>
	public Terra.Flora.MonthlyClimate ToMonthlyClimate()
	{
		if (TminC.Length != 12 || TmaxC.Length != 12 || PrecipMm.Length != 12)
		{
			return null;
		}
		Terra.Flora.MonthlyClimate c = new Terra.Flora.MonthlyClimate { TminC = (double[])TminC.Clone(), TmaxC = (double[])TmaxC.Clone(), PrecipMm = (double[])PrecipMm.Clone(), Latitude = Latitude, Zone = Koppen };
		return c.Validate() == null ? c : null;
	}

	/// <summary>
	/// The measured climate of this summary for a site: its monthly normals and its average annual minimum, when the summary has them and its place is within <paramref name="radiusKm"/> of the site (QC-8 M7: the plant tools used the estimate from the
	/// climate class although the site report of the same file held the measured record). False (and null / NaN) otherwise.
	/// </summary>
	public bool TryMeasuredAt(double latitude, double longitude, double radiusKm, out Terra.Flora.MonthlyClimate monthly, out double extremeMinC)
	{
		monthly = null;
		extremeMinC = double.NaN;
		if (double.IsNaN(latitude) || double.IsNaN(longitude) || double.IsNaN(Latitude) || double.IsNaN(Longitude) || double.IsNaN(ExtremeMinC))
		{
			return false;
		}
		if (HazardAnalysis.DistanceKm(latitude, longitude, Latitude, Longitude) > radiusKm)
		{
			return false;
		}
		monthly = ToMonthlyClimate();
		if (monthly == null)
		{
			return false;
		}
		extremeMinC = ExtremeMinC;
		return true;
	}

	public static EnvDocSummary From(SiteData d)
	{
		return new EnvDocSummary
		{
			Name = d.Place.Name,
			Latitude = Math.Round(d.Place.Latitude, 5),
			Longitude = Math.Round(d.Place.Longitude, 5),
			ElevationM = d.ElevationM,
			TimeZone = d.Clock.ZoneId,
			Koppen = d.Climate != null ? d.Climate.Koppen : "",
			HardinessZone = d.Climate != null ? d.Climate.HardinessZone : "",
			ExtremeMinC = d.Climate != null && !double.IsNaN(d.Climate.AnnualMinMeanC) ? Math.Round(d.Climate.AnnualMinMeanC, 2) : double.NaN,
			MeanTempC = d.Climate != null ? d.Climate.MeanTempC : double.NaN,
			PrecipAnnualMm = d.Climate != null ? d.Climate.PrecipAnnualMm : double.NaN,
			SoilTexture = d.Soil != null ? d.Soil.Texture : "",
			TminC = d.Climate != null && d.Climate.TminC.All((double v) => !double.IsNaN(v)) ? d.Climate.TminC.Select((double v) => Math.Round(v, 2)).ToArray() : new double[0],
			TmaxC = d.Climate != null && d.Climate.TmaxC.All((double v) => !double.IsNaN(v)) ? d.Climate.TmaxC.Select((double v) => Math.Round(v, 2)).ToArray() : new double[0],
			PrecipMm = d.Climate != null && d.Climate.PrecipMm.All((double v) => !double.IsNaN(v)) ? d.Climate.PrecipMm.Select((double v) => Math.Round(v, 1)).ToArray() : new double[0],
			GeneratedUtc = d.GeneratedUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture)
		};
	}

	public string ToJson()
	{
		using (MemoryStream ms = new MemoryStream())
		{
			using (Utf8JsonWriter w = new Utf8JsonWriter(ms))
			{
				w.WriteStartObject();
				w.WriteNumber("format", Format);
				w.WriteString("name", Name);
				w.WriteNumber("latitude", Latitude);
				w.WriteNumber("longitude", Longitude);
				if (double.IsNaN(ElevationM))
				{
					w.WriteNull("elevationM");
				}
				else
				{
					w.WriteNumber("elevationM", Math.Round(ElevationM, 1));
				}
				w.WriteString("timeZone", TimeZone);
				w.WriteString("koppen", Koppen);
				w.WriteString("hardinessZone", HardinessZone);
				if (double.IsNaN(ExtremeMinC))
				{
					w.WriteNull("extremeMinC");
				}
				else
				{
					w.WriteNumber("extremeMinC", Math.Round(ExtremeMinC, 2));
				}
				if (double.IsNaN(MeanTempC))
				{
					w.WriteNull("meanTempC");
				}
				else
				{
					w.WriteNumber("meanTempC", Math.Round(MeanTempC, 2));
				}
				if (double.IsNaN(PrecipAnnualMm))
				{
					w.WriteNull("precipAnnualMm");
				}
				else
				{
					w.WriteNumber("precipAnnualMm", Math.Round(PrecipAnnualMm, 0));
				}
				w.WriteString("soilTexture", SoilTexture);
				foreach (KeyValuePair<string, double[]> kv in new[] { new KeyValuePair<string, double[]>("tminC", TminC), new KeyValuePair<string, double[]>("tmaxC", TmaxC), new KeyValuePair<string, double[]>("precipMm", PrecipMm) })
				{
					if (kv.Value.Length == 12)
					{
						w.WriteStartArray(kv.Key);
						foreach (double v in kv.Value)
						{
							w.WriteNumberValue(v);
						}
						w.WriteEndArray();
					}
				}
				w.WriteString("generatedUtc", GeneratedUtc);
				w.WriteEndObject();
			}
			return new UTF8Encoding(false).GetString(ms.ToArray());
		}
	}

	/// <summary>Reads a summary; null when the text is not one this version understands.</summary>
	public static EnvDocSummary FromJson(string json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return null;
		}
		try
		{
			using (JsonDocument d = JsonDocument.Parse(json))
			{
				JsonElement r = d.RootElement;
				if (r.ValueKind != JsonValueKind.Object || !r.TryGetProperty("format", out JsonElement f) || f.ValueKind != JsonValueKind.Number || f.GetInt32() != 1)
				{
					return null;
				}
				Func<string, double> num = (string n) => r.TryGetProperty(n, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : double.NaN;
				Func<string, string> str = (string n) => r.TryGetProperty(n, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : "";
				Func<string, double[]> arr = (string n) =>
				{
					if (!r.TryGetProperty(n, out JsonElement v) || v.ValueKind != JsonValueKind.Array || v.GetArrayLength() != 12 || v.EnumerateArray().Any((JsonElement e) => e.ValueKind != JsonValueKind.Number))
					{
						return new double[0];
					}
					return v.EnumerateArray().Select((JsonElement e) => e.GetDouble()).ToArray();
				};
				EnvDocSummary s = new EnvDocSummary
				{
					Name = str("name"),
					Latitude = num("latitude"),
					Longitude = num("longitude"),
					ElevationM = num("elevationM"),
					TimeZone = str("timeZone"),
					Koppen = str("koppen"),
					HardinessZone = str("hardinessZone"),
					ExtremeMinC = num("extremeMinC"),
					MeanTempC = num("meanTempC"),
					PrecipAnnualMm = num("precipAnnualMm"),
					SoilTexture = str("soilTexture"),
					TminC = arr("tminC"),
					TmaxC = arr("tmaxC"),
					PrecipMm = arr("precipMm"),
					GeneratedUtc = str("generatedUtc")
				};
				return EnvPlace.IsValid(s.Latitude, s.Longitude) ? s : null;
			}
		}
		catch (JsonException)
		{
			return null;
		}
	}

	/// <summary>The few lines of text of the optional note in the model.</summary>
	public static string NoteText(SiteData d, bool french)
	{
		EnvFormat f = new EnvFormat(french, d.Options.Units);
		StringBuilder sb = new StringBuilder();
		sb.Append(string.IsNullOrWhiteSpace(d.Place.Name) ? f.Latitude(d.Place.Latitude) + ", " + f.Longitude(d.Place.Longitude) : d.Place.Name).Append('\n');
		sb.Append(f.T("env.k.zone")).Append(": ").Append(d.Clock.ZoneId).Append(" (").Append(d.Clock.OffsetText).Append(")\n");
		if (!double.IsNaN(d.ElevationM))
		{
			sb.Append(f.T("env.k.elevation")).Append(": ").Append(f.Length(d.ElevationM)).Append('\n');
		}
		if (d.Climate != null && d.Climate.Koppen.Length > 0)
		{
			sb.Append(f.T("env.k.koppen")).Append(": ").Append(d.Climate.Koppen).Append('\n');
			sb.Append(f.T("env.k.meantemp")).Append(": ").Append(f.Temp(d.Climate.MeanTempC)).Append(", ").Append(f.T("env.k.rain")).Append(": ").Append(f.Precip(d.Climate.PrecipAnnualMm)).Append('\n');
		}
		sb.Append(f.F("env.note.made", d.GeneratedUtc.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)));
		return sb.ToString();
	}
}
