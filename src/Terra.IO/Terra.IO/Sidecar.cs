using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.RegularExpressions;
using Terra.Core;

namespace Terra.IO;

public sealed record Sidecar(double[]? Bbox, IReadOnlyDictionary<string, string> Fields)
{
	private static readonly string[] Wanted = new string[17]
	{
		"mission", "sensor", "capteur", "acquisition", "date", "edition", "provider", "classification", "points", "nb_points",
		"nombre_points", "crs", "srs", "systeme", "moa", "moe", "classement"
	};

	private static readonly Regex BboxInUrl = new Regex("BBOX=(-?[\\d.]+),(-?[\\d.]+),(-?[\\d.]+),(-?[\\d.]+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

	public static Sidecar Parse(string json)
	{
		string json2 = json;
		return ReaderGuard.Run("sidecar JSON", "", () => ParseCore(json2));
	}

	private static Sidecar ParseCore(string json)
	{
		using JsonDocument jsonDocument = JsonDocument.Parse(json, new JsonDocumentOptions
		{
			AllowTrailingCommas = true,
			CommentHandling = JsonCommentHandling.Skip
		});
		double[] bbox = null;
		Dictionary<string, string> fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		Walk(jsonDocument.RootElement, "", 0);
		return new Sidecar(bbox, fields);
		void Walk(JsonElement e, string key, int depth)
		{
			string key2 = key;
			switch (e.ValueKind)
			{
			case JsonValueKind.Object:
			{
				foreach (JsonProperty item in e.EnumerateObject())
				{
					Walk(item.Value, item.Name, depth);
				}
				break;
			}
			case JsonValueKind.Array:
			{
				if (key2.Contains("bbox", StringComparison.OrdinalIgnoreCase) && bbox == null)
				{
					List<double> list = new List<double>();
					foreach (JsonElement item2 in e.EnumerateArray())
					{
						if (item2.ValueKind == JsonValueKind.Number)
						{
							list.Add(item2.GetDouble());
						}
					}
					if (list.Count == 4)
					{
						bbox = list.ToArray();
					}
					else if (list.Count == 6)
					{
						bbox = new double[4]
						{
							list[0],
							list[1],
							list[3],
							list[4]
						};
					}
				}
				List<string> list2 = new List<string>();
				foreach (JsonElement item3 in e.EnumerateArray())
				{
					if (item3.ValueKind == JsonValueKind.String)
					{
						list2.Add(item3.GetString() ?? "");
					}
					else
					{
						Walk(item3, key2, depth);
					}
				}
				if (list2.Count > 0 && Wanted.Any((string w) => key2.Contains(w, StringComparison.OrdinalIgnoreCase)) && !fields.ContainsKey(key2))
				{
					fields[key2] = string.Join("; ", list2.Distinct());
				}
				break;
			}
			case JsonValueKind.String:
			{
				string text = e.GetString() ?? "";
				if (bbox == null)
				{
					Match j = BboxInUrl.Match(text);
					if (j != null && j.Success)
					{
						double result;
						double[] array = (from i in Enumerable.Range(1, 4)
							select (!double.TryParse(j.Groups[i].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out result)) ? double.NaN : result).ToArray();
						if (array.All(Compat.IsFinite) && array[2] > array[0] && array[3] > array[1])
						{
							bbox = array;
						}
					}
				}
				if (depth < 3 && text.TrimStart().StartsWith("{"))
				{
					try
					{
						using JsonDocument jsonDocument2 = JsonDocument.Parse(text);
						Walk(jsonDocument2.RootElement, key2, depth + 1);
						break;
					}
					catch (JsonException)
					{
					}
				}
				if (Wanted.Any((string w) => key2.Contains(w, StringComparison.OrdinalIgnoreCase)) && !fields.ContainsKey(key2))
				{
					fields[key2] = text;
				}
				break;
			}
			default:
				if (Wanted.Any((string w) => key2.Contains(w, StringComparison.OrdinalIgnoreCase)) && !fields.ContainsKey(key2))
				{
					fields[key2] = e.ToString();
				}
				break;
			}
		}
	}

	public static IReadOnlyList<string> CandidatePaths(string rasterPath)
	{
		string rasterPath2 = rasterPath;
		string text = Path.GetDirectoryName(rasterPath2) ?? ".";
		List<string> list = new List<string>
		{
			rasterPath2 + ".json",
			Path.ChangeExtension(rasterPath2, ".json"),
			Path.Combine(text, "metadata.json")
		};
		try
		{
			string[] files = Directory.GetFiles(text, "*.json");
			if (files.Length == 1)
			{
				list.Add(files[0]);
			}
		}
		catch (IOException)
		{
		}
		return list.Where((string c) => !c.Equals(rasterPath2, StringComparison.OrdinalIgnoreCase)).ToList();
	}

	public static Sidecar? TryLoadFor(string rasterPath)
	{
		foreach (string item in CandidatePaths(rasterPath))
		{
			if (File.Exists(item))
			{
				try
				{
					return Parse(File.ReadAllText(item));
				}
				catch (Exception ex) when (((ex is JsonException || ex is TerraException) ? 1 : 0) != 0)
				{
				}
			}
		}
		return null;
	}

	[CompilerGenerated]
	private Sidecar(Sidecar original)
	{
		Bbox = original.Bbox;
		Fields = original.Fields;
	}
}
