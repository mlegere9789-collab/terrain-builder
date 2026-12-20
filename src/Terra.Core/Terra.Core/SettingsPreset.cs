using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Terra.Core;

public sealed class SettingsPreset
{
	public sealed record ImportResult(SettingsPreset Preset, IReadOnlyList<string> UnknownSettings)
	{
		public Msg? Warning
		{
			get
			{
				if (UnknownSettings.Count != 0)
				{
					return W710(string.Join(", ", UnknownSettings));
				}
				return null;
			}
		}
	}

	public const string FormatId = "terra-settings-preset";

	public const int SchemaVersion = 1;

	public const int MaxBytes = 262144;

	public const string Extension = ".terrapreset";

	private static readonly JsonSerializerOptions Opts = new JsonSerializerOptions
	{
		WriteIndented = true,
		PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
		PropertyNameCaseInsensitive = true,
		MaxDepth = 8
	};

	public string Format { get; set; } = "terra-settings-preset";


	public int Schema { get; set; } = 1;


	public string Name { get; set; } = "Preset";


	public string Description { get; set; } = "";


	public string Author { get; set; } = "";


	public SortedDictionary<string, string> Values { get; set; } = new SortedDictionary<string, string>(StringComparer.Ordinal);


	public static IEnumerable<JobOption> Options => JobOptions.All.Where((JobOption o) => !IsProjectSpecific(o.Path));

	public static bool IsProjectSpecific(string path)
	{
		bool flag;
		switch (path)
		{
		case "AcknowledgeAllWarnings":
		case "Extras.Context.Sources":
		case "Origin.OriginX":
		case "Origin.OriginY":
		case "Extras.CutFill.DesignFile":
		case "Acknowledged":
		case "OverlapRule":
		case "Derived.Footprints":
		case "Document.AoiCurveId":
		case "DataOps.PartName":
		case "Env.OnlineConsent":
		case "City.OnlineConsent":
		case "Texture.IgnImagery":
		case "Texture.ImageryService":
		case "Env.OfflineMode":
		case "Env.PlaceMode":
		case "Env.Latitude":
		case "Env.Longitude":
		case "Env.PlaceName":
		case "Env.ElevationMode":
		case "Env.ElevationM":
		case "Env.TimeZone":
		case "Env.CacheFolder":
		case "Env.ReportFolder":
		case "Sun.PlaceMode":
		case "Sun.Latitude":
		case "Sun.Longitude":
		case "Sun.ElevationM":
		case "Sun.TimeZone":
		case "Sun.NorthMode":
		case "Sun.NorthAngleDeg":
		case "Sun.Date":
		case "Sun.FirstDate":
		case "Sun.LastDate":
		case "Render.OutputFolder":
		case "Intent.LlmEnabled":
		case "Intent.LlmConsentVersion":
		case "Intent.LlmEndpoint":
		case "Intent.LlmModel":
		case "Intent.LlmKeyVariable":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag && !path.StartsWith("DataOps.AoiFrom.", StringComparison.Ordinal))
		{
			return path.StartsWith("DataOps.Fill.OtherSource", StringComparison.Ordinal);
		}
		return true;
	}

	public static SettingsPreset FromJob(Job job, string name, string description = "", string author = "")
	{
		SettingsPreset settingsPreset = new SettingsPreset
		{
			Name = name,
			Description = description,
			Author = author
		};
		foreach (JobOption option in Options)
		{
			if (option.Get(job) == null && !(Nullable.GetUnderlyingType(option.Type) != null))
			{
				settingsPreset.Values[option.Path] = "";
			}
			else
			{
				settingsPreset.Values[option.Path] = option.GetText(job);
			}
		}
		return settingsPreset;
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, Opts);
	}

	public static Msg E707(string why)
	{
		return new Msg("E707", Severity.Block, "The settings preset file cannot be used.", why, "Export the preset again, or fix the value named.");
	}

	public static Msg W710(string what)
	{
		return new Msg("W710", Severity.Warn, "The preset contains settings this version does not have.", what, "They were left out; the rest was applied.");
	}

	public static ImportResult Import(string json)
	{
		if (json == null || Encoding.UTF8.GetByteCount(json) > 262144)
		{
			throw new TerraException(E707($"larger than {256} KB"));
		}
		SettingsPreset settingsPreset;
		try
		{
			using (JsonDocument jsonDocument = JsonDocument.Parse(json, new JsonDocumentOptions
			{
				MaxDepth = 8,
				CommentHandling = JsonCommentHandling.Disallow
			}))
			{
				if (jsonDocument.RootElement.ValueKind != JsonValueKind.Object)
				{
					throw new TerraException(E707("the file is not a JSON object"));
				}
			}
			settingsPreset = JsonSerializer.Deserialize<SettingsPreset>(json, Opts);
		}
		catch (JsonException ex)
		{
			throw new TerraException(E707("not valid JSON: " + ex.Message));
		}
		catch (Exception ex2) when (((ex2 is NotSupportedException || ex2 is InvalidOperationException) ? 1 : 0) != 0)
		{
			throw new TerraException(E707(ex2.Message));
		}
		if (settingsPreset == null)
		{
			throw new TerraException(E707("empty document"));
		}
		List<string> list = new List<string>();
		if (settingsPreset.Format != "terra-settings-preset")
		{
			list.Add($"format is '{settingsPreset.Format}', expected '{"terra-settings-preset"}'");
		}
		if (settingsPreset.Schema < 1 || settingsPreset.Schema > 1)
		{
			list.Add($"schema {settingsPreset.Schema} is not supported (this version reads {1})");
		}
		if (string.IsNullOrWhiteSpace(settingsPreset.Name) || settingsPreset.Name.Length > 80 || settingsPreset.Name.Any(char.IsControl))
		{
			list.Add("name must be 1 to 80 printable characters");
		}
		if ((settingsPreset.Description?.Length ?? 0) > 500 || (settingsPreset.Author?.Length ?? 0) > 80)
		{
			list.Add("description or author too long");
		}
		SettingsPreset settingsPreset2 = settingsPreset;
		if (settingsPreset2.Values == null)
		{
			SortedDictionary<string, string> sortedDictionary2 = (settingsPreset2.Values = new SortedDictionary<string, string>(StringComparer.Ordinal));
		}
		List<string> list2 = new List<string>();
		Job job = new Job();
		foreach (KeyValuePair<string, string> item in settingsPreset.Values.ToList())
		{
			JobOption jobOption = JobOptions.Find(item.Key);
			string error;
			if (jobOption == null || !string.Equals(jobOption.Path, item.Key, StringComparison.OrdinalIgnoreCase) || IsProjectSpecific(jobOption.Path))
			{
				list2.Add(item.Key);
				settingsPreset.Values.Remove(item.Key);
			}
			else if (item.Value == null)
			{
				list.Add(item.Key + ": no value");
			}
			else if (item.Value.Length > 65536)
			{
				list.Add(item.Key + ": value too long");
			}
			else if (!JobOptions.TrySet(job, jobOption.Path, item.Value, out error))
			{
				list.Add(error);
			}
		}
		if (list.Count > 0)
		{
			throw new TerraException(E707(string.Join("; ", list)));
		}
		return new ImportResult(settingsPreset, list2.OrderBy<string, string>((string x) => x, StringComparer.Ordinal).ToList());
	}

	public void ApplyTo(Job job)
	{
		foreach (KeyValuePair<string, string> value in Values)
		{
			if (IsProjectSpecific(value.Key))
			{
				continue; // a preset never carries a network switch, an endpoint or a place, whatever object it was built from
			}
			if (!JobOptions.TrySet(job, value.Key, value.Value, out string error))
			{
				throw new TerraException(E707(error));
			}
		}
	}

	public void Save(string path)
	{
		File.WriteAllText(path, ToJson(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
	}

	public static ImportResult Load(string path)
	{
		FileInfo fileInfo = new FileInfo(path);
		if (!fileInfo.Exists)
		{
			throw new TerraException(E707(path + " does not exist"));
		}
		if (fileInfo.Length > 262144)
		{
			throw new TerraException(E707($"larger than {256} KB"));
		}
		return Import(File.ReadAllText(path, Encoding.UTF8));
	}
}
