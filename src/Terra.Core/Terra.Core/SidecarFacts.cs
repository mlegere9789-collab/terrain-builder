using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Terra.Core;

public sealed record SidecarFacts
{
	public bool Readable { get; init; }

	public string Name { get; init; } = "";


	public string TileKey { get; init; } = "";


	public IReadOnlyList<string> Sensors { get; init; } = Array.Empty<string>();


	public string Mission { get; init; } = "";


	public string EditionDate { get; init; } = "";


	public string AcquisitionStart { get; init; } = "";


	public string AcquisitionEnd { get; init; } = "";


	public long? Points { get; init; }

	public string Acquirer { get; init; } = "";


	public string Contractor { get; init; } = "";


	public string HeightSystem { get; init; } = "";


	public string PlaneSystem { get; init; } = "";


	public string ClassificationManual { get; init; } = "";


	public string ClassificationAutomatic { get; init; } = "";


	public static SidecarFacts Unreadable { get; } = new SidecarFacts();


	public static SidecarFacts Parse(string? json)
	{
		if (string.IsNullOrWhiteSpace(json))
		{
			return Unreadable;
		}
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(json, new JsonDocumentOptions
			{
				AllowTrailingCommas = true,
				CommentHandling = JsonCommentHandling.Skip
			});
			Dictionary<string, JsonElement> bag = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
			List<JsonDocument> list = new List<JsonDocument>();
			try
			{
				Collect(jsonDocument.RootElement, bag, list, 0);
				return From(bag);
			}
			finally
			{
				foreach (JsonDocument item in list)
				{
					item.Dispose();
				}
			}
		}
		catch (JsonException)
		{
			return Unreadable;
		}
	}

	private static void Collect(JsonElement e, Dictionary<string, JsonElement> bag, List<JsonDocument> keep, int depth)
	{
		if (depth > 6)
		{
			return;
		}
		switch (e.ValueKind)
		{
		case JsonValueKind.Object:
		{
			foreach (JsonProperty item in e.EnumerateObject())
			{
				if (item.Value.ValueKind == JsonValueKind.String && LooksLikeJsonObject(item.Value.GetString()))
				{
					try
					{
						JsonDocument jsonDocument = JsonDocument.Parse(item.Value.GetString());
						keep.Add(jsonDocument);
						Collect(jsonDocument.RootElement, bag, keep, depth + 1);
					}
					catch (JsonException)
					{
						goto IL_009f;
					}
					continue;
				}
				goto IL_009f;
				IL_009f:
				JsonValueKind valueKind = item.Value.ValueKind;
				bool flag = valueKind - 1 <= JsonValueKind.Object;
				if (flag && !IsListKey(item.Name))
				{
					Collect(item.Value, bag, keep, depth + 1);
				}
				if (!bag.ContainsKey(item.Name))
				{
					bag[item.Name] = item.Value;
				}
			}
			break;
		}
		case JsonValueKind.Array:
		{
			foreach (JsonElement item2 in e.EnumerateArray())
			{
				JsonValueKind valueKind = item2.ValueKind;
				if (valueKind - 1 <= JsonValueKind.Object)
				{
					Collect(item2, bag, keep, depth + 1);
				}
			}
			break;
		}
		}
	}

	private static bool IsListKey(string key)
	{
		if (!key.Equals("capteur", StringComparison.OrdinalIgnoreCase))
		{
			return key.Equals("coordinates", StringComparison.OrdinalIgnoreCase);
		}
		return true;
	}

	private static bool LooksLikeJsonObject(string? s)
	{
		return s?.TrimStart().StartsWith("{", StringComparison.Ordinal) ?? false;
	}

	private static SidecarFacts From(Dictionary<string, JsonElement> bag)
	{
		Dictionary<string, JsonElement> bag2 = bag;
		long? points = null;
		string text = Text(new string[4] { "nombre_points", "nb_points", "points", "point_count" });
		double result2;
		if (long.TryParse(text.Replace(" ", "").Replace(",", ""), NumberStyles.Integer, CultureInfo.InvariantCulture, out var result) && result >= 0)
		{
			points = result;
		}
		else if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result2) && result2 >= 0.0 && result2 < 1000000000000000.0)
		{
			points = (long)result2;
		}
		SidecarFacts sidecarFacts = new SidecarFacts();
		sidecarFacts.Readable = true;
		sidecarFacts.Name = Text(new string[1] { "name" });
		sidecarFacts.TileKey = Text(new string[4] { "coordonnees_NW", "coordonnees_nw", "tile", "dalle" });
		sidecarFacts.Sensors = SensorList(bag2);
		sidecarFacts.Mission = Text(new string[2] { "code_mission", "mission" });
		sidecarFacts.EditionDate = Date(new string[2] { "date_edition", "edition" });
		sidecarFacts.AcquisitionStart = Date(new string[1] { "date_debut_acquisition" });
		sidecarFacts.AcquisitionEnd = Date(new string[1] { "date_fin_acquisition" });
		sidecarFacts.Points = points;
		sidecarFacts.Acquirer = Text(new string[1] { "moa_acquisition" });
		sidecarFacts.Contractor = Text(new string[1] { "moe_acquisition" });
		sidecarFacts.HeightSystem = Text(new string[1] { "systeme_altimetrique" });
		sidecarFacts.PlaneSystem = Text(new string[1] { "systeme_planimetrique" });
		sidecarFacts.ClassificationManual = Text(new string[1] { "moe_classement_manuel" });
		sidecarFacts.ClassificationAutomatic = Text(new string[1] { "moe_classement_automatique" });
		return sidecarFacts;
		string Date(string[] keys)
		{
			string text2 = Text(keys);
			if (text2.Length < 10 || !char.IsDigit(text2[0]) || text2[4] != '-' || text2[7] != '-')
			{
				return text2;
			}
			return text2.Substring(0, 10);
		}
		string Text(string[] keys)
		{
			foreach (string key in keys)
			{
				if (bag2.TryGetValue(key, out var value))
				{
					string text3;
					if (value.ValueKind == JsonValueKind.String)
					{
						text3 = value.GetString() ?? "";
					}
					else
					{
						JsonValueKind valueKind = value.ValueKind;
						bool flag = valueKind - 4 <= JsonValueKind.Array;
						text3 = (flag ? value.ToString() : "");
					}
					string text4 = text3;
					text4 = text4.Trim();
					if (text4.Length > 0)
					{
						return text4;
					}
				}
			}
			return "";
		}
	}

	private static IReadOnlyList<string> SensorList(Dictionary<string, JsonElement> bag)
	{
		List<string> list = new List<string>();
		if (bag.TryGetValue("capteur", out var value) || bag.TryGetValue("sensor", out value))
		{
			if (value.ValueKind == JsonValueKind.Array)
			{
				foreach (JsonElement item in value.EnumerateArray())
				{
					if (item.ValueKind == JsonValueKind.String)
					{
						list.Add(item.GetString() ?? "");
					}
				}
			}
			else if (value.ValueKind == JsonValueKind.String)
			{
				string text = (value.GetString() ?? "").Trim();
				if (text.StartsWith("[", StringComparison.Ordinal))
				{
					try
					{
						using JsonDocument jsonDocument = JsonDocument.Parse(text);
						foreach (JsonElement item2 in jsonDocument.RootElement.EnumerateArray())
						{
							if (item2.ValueKind == JsonValueKind.String)
							{
								list.Add(item2.GetString() ?? "");
							}
						}
					}
					catch (JsonException)
					{
						list.Add(text);
					}
				}
				else
				{
					list.AddRange(text.Split(';'));
				}
			}
		}
		List<string> list2 = new List<string>();
		foreach (string item3 in list)
		{
			string text2 = item3;
			int num = text2.LastIndexOf(':');
			if (num > 0)
			{
				text2 = text2.Substring(0, num);
			}
			text2 = text2.Trim();
			if (text2.Length > 0 && !list2.Contains(text2))
			{
				list2.Add(text2);
			}
		}
		return list2;
	}

	[CompilerGenerated]
	private SidecarFacts(SidecarFacts original)
	{
		Readable = original.Readable;
		Name = original.Name;
		TileKey = original.TileKey;
		Sensors = original.Sensors;
		Mission = original.Mission;
		EditionDate = original.EditionDate;
		AcquisitionStart = original.AcquisitionStart;
		AcquisitionEnd = original.AcquisitionEnd;
		Points = original.Points;
		Acquirer = original.Acquirer;
		Contractor = original.Contractor;
		HeightSystem = original.HeightSystem;
		PlaneSystem = original.PlaneSystem;
		ClassificationManual = original.ClassificationManual;
		ClassificationAutomatic = original.ClassificationAutomatic;
	}

	public SidecarFacts()
	{
	}
}
