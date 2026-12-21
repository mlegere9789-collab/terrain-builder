using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Terra.Core;

/// <summary>
/// What the heights of the source files mean and what is done with them. The names say what happens, whatever the country: <c>AsSupplied</c> (no conversion), <c>EllipsoidalToGeoid</c> (ellipsoidal heights
/// become heights above the geoid or quasi-geoid of the height system) and <c>GeoidToEllipsoidal</c> (the reverse). Until 1.2 they were named after one country's system (Ign69AsSupplied, EllipsoidalToIgn69,
/// Ign69ToEllipsoidal); job files and settings that use the old names are still read and are written with the new ones (<see cref="HeightModeNames"/>).
/// </summary>
public enum HeightMode
{
	AsSupplied,
	EllipsoidalToGeoid,
	GeoidToEllipsoidal
}

/// <summary>The names of <see cref="HeightMode"/> as people and old files write them.</summary>
public static class HeightModeNames
{
	/// <summary>The names used before 1.2, still accepted when a job or a setting is read (compatibility for one release).</summary>
	public static readonly string[] LegacyNames = { "Ign69AsSupplied", "EllipsoidalToIgn69", "Ign69ToEllipsoidal" };

	/// <summary>True when <paramref name="text"/> names a mode: the current names, the names before 1.2 and the command-line spellings (ellipsoidal-to-orthometric, orthometric-to-ellipsoidal ...), in any letter case.</summary>
	public static bool TryParse(string? text, out HeightMode mode)
	{
		mode = HeightMode.AsSupplied;
		string k = (text ?? "").Trim().Replace("-", "").Replace("_", "").ToLowerInvariant();
		switch (k)
		{
		case "assupplied":
		case "ign69assupplied":
		case "supplied":
			mode = HeightMode.AsSupplied;
			return true;
		case "ellipsoidaltogeoid":
		case "ellipsoidaltoign69":
		case "ellipsoidaltoorthometric":
			mode = HeightMode.EllipsoidalToGeoid;
			return true;
		case "geoidtoellipsoidal":
		case "ign69toellipsoidal":
		case "orthometrictoellipsoidal":
			mode = HeightMode.GeoidToEllipsoidal;
			return true;
		default:
			return false;
		}
	}
}

/// <summary>Reads the current and the old names of a <see cref="HeightMode"/>, writes the current one.</summary>
public sealed class HeightModeJsonConverter : JsonConverter<HeightMode>
{
	public override HeightMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
	{
		if (reader.TokenType == JsonTokenType.String)
		{
			string text = reader.GetString();
			if (HeightModeNames.TryParse(text, out HeightMode mode))
			{
				return mode;
			}
			throw new JsonException("'" + text + "' is not a height mode (AsSupplied, EllipsoidalToGeoid or GeoidToEllipsoidal).");
		}
		if (reader.TokenType == JsonTokenType.Number && reader.TryGetInt32(out int n) && Enum.IsDefined(typeof(HeightMode), n))
		{
			return (HeightMode)n;
		}
		throw new JsonException("A height mode is written as its name.");
	}

	public override void Write(Utf8JsonWriter writer, HeightMode value, JsonSerializerOptions options)
	{
		writer.WriteStringValue(value.ToString());
	}
}
