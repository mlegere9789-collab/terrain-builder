using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Figures;

/// <summary>What is written on a Rhino instance so that the figure can be edited later (user-text keys and values, no Rhino types).</summary>
public static class FigureStamp
{
	public const string KeyKind = "Terra.Figure.Kind";
	public const string KeySpec = "Terra.Figure.Spec";
	public const string KeyDetail = "Terra.Figure.Detail";
	public const string KeyBlock = "Terra.Figure.Block";
	public const string KeyVersion = "Terra.Figure.Version";
	public const string KeyCrowd = "Terra.Figure.Crowd";
	public const string KeyHeight = "Terra.Figure.HeightM";
	public const string Version = "1";

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { Converters = { new JsonStringEnumConverter() } };

	public static Dictionary<string, string> ForPerson(FigurePersonOptions spec, FigureDetail detail, double heightMetres)
	{
		return new Dictionary<string, string>
		{
			[KeyKind] = "Person",
			[KeySpec] = PersonSpecs.ToJson(spec),
			[KeyDetail] = detail.ToString(),
			[KeyBlock] = BlockName(PersonSpecs.Key(spec, detail)),
			[KeyVersion] = Version,
			[KeyHeight] = heightMetres.ToString("0.###", CultureInfo.InvariantCulture)
		};
	}

	public static Dictionary<string, string> ForAnimal(FigureAnimalOptions spec, FigureDetail detail, double heightMetres)
	{
		return new Dictionary<string, string>
		{
			[KeyKind] = "Animal",
			[KeySpec] = JsonSerializer.Serialize(spec, Json),
			[KeyDetail] = detail.ToString(),
			[KeyBlock] = BlockName(AnimalBuilder.Key(spec, detail)),
			[KeyVersion] = Version,
			[KeyHeight] = heightMetres.ToString("0.###", CultureInfo.InvariantCulture)
		};
	}

	public static Dictionary<string, string> ForCrowdMember(int crowdId, FigurePersonOptions spec, FigureDetail detail)
	{
		Dictionary<string, string> d = ForPerson(spec, detail, 0);
		d[KeyCrowd] = crowdId.ToString(CultureInfo.InvariantCulture);
		return d;
	}

	/// <summary>Reads a stamp; throws E1323 when the object carries no figure and E1324 when it cannot be read.</summary>
	public static FigureKind Read(Func<string, string> get, out FigurePersonOptions person, out FigureAnimalOptions animal, out FigureDetail detail)
	{
		person = null;
		animal = null;
		detail = FigureDetail.Medium;
		string kind = get(KeyKind);
		if (string.IsNullOrEmpty(kind))
		{
			throw new TerraException(FigureMessages.E1323());
		}
		string det = get(KeyDetail);
		if (!string.IsNullOrEmpty(det) && !Enum.TryParse(det, out detail))
		{
			detail = FigureDetail.Medium;
		}
		string spec = get(KeySpec);
		if (string.IsNullOrEmpty(spec))
		{
			throw new TerraException(FigureMessages.E1324("no settings"));
		}
		try
		{
			if (kind == "Person")
			{
				person = PersonSpecs.FromJson(spec);
				return FigureKind.Person;
			}
			if (kind == "Animal")
			{
				animal = JsonSerializer.Deserialize<FigureAnimalOptions>(spec, Json);
				if (animal == null)
				{
					throw new TerraException(FigureMessages.E1324("empty"));
				}
				return FigureKind.Animal;
			}
		}
		catch (JsonException ex)
		{
			throw new TerraException(FigureMessages.E1324(ex.Message));
		}
		throw new TerraException(FigureMessages.E1323());
	}

	/// <summary>Stable name of a shared block definition: equal figures share one definition.</summary>
	public static string BlockName(string key)
	{
		ulong h = 14695981039346656037UL;
		unchecked
		{
			foreach (char c in key)
			{
				h = (h ^ c) * 1099511628211UL;
			}
		}
		return "TerrainFigure_" + h.ToString("x16", CultureInfo.InvariantCulture).Substring(0, 12);
	}
}
