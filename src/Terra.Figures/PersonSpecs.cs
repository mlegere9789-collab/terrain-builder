using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Helpers around <see cref="FigurePersonOptions"/>: copying, checking, storing in a file or an object, comparing.</summary>
public static class PersonSpecs
{
	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = false,
		Converters = { new JsonStringEnumConverter() }
	};

	public static FigurePersonOptions Clone(FigurePersonOptions s)
	{
		return new FigurePersonOptions
		{
			Age = s.Age, Sex = s.Sex, HeightCm = s.HeightCm, HeightPercentile = s.HeightPercentile, BuildPercentile = s.BuildPercentile, PopulationScale = s.PopulationScale,
			SkinShade = s.SkinShade, HairColour = s.HairColour, AutoGrey = s.AutoGrey, HairGrey = s.HairGrey, HairStyle = s.HairStyle, EyeColour = s.EyeColour,
			Top = s.Top, TopColour = s.TopColour, Bottom = s.Bottom, BottomColour = s.BottomColour, Shoes = s.Shoes, ShoeColour = s.ShoeColour, Hat = s.Hat, HatColour = s.HatColour,
			Backpack = s.Backpack, Glasses = s.Glasses, Posture = s.Posture, Activity = s.Activity, Phase = s.Phase, Intensity = s.Intensity, FacingDeg = s.FacingDeg
		};
	}

	public static string ToJson(FigurePersonOptions s)
	{
		return JsonSerializer.Serialize(s, Json);
	}

	public static FigurePersonOptions FromJson(string json)
	{
		try
		{
			FigurePersonOptions s = JsonSerializer.Deserialize<FigurePersonOptions>(json, Json);
			if (s == null)
			{
				throw new TerraException(FigureMessages.E1304("empty"));
			}
			return s;
		}
		catch (JsonException ex)
		{
			throw new TerraException(FigureMessages.E1304(ex.Message));
		}
	}

	/// <summary>
	/// Brings every value into its legal range (reporting each change) and replaces what the age cannot do.
	/// Returns the corrected copy; non-numbers and unknown colour names are errors.
	/// </summary>
	public static FigurePersonOptions Normalize(FigurePersonOptions input, List<Msg> messages)
	{
		FigurePersonOptions s = Clone(input);
		s.Age = Fix(messages, "Figures.Person.Age", s.Age, Anthropometry.MinAge, Anthropometry.MaxAge);
		if (s.HeightCm != 0)
		{
			s.HeightCm = Fix(messages, "Figures.Person.HeightCm", s.HeightCm, 40, 240);
		}
		s.HeightPercentile = Fix(messages, "Figures.Person.HeightPercentile", s.HeightPercentile, Anthropometry.MinPercentile, Anthropometry.MaxPercentile);
		s.BuildPercentile = Fix(messages, "Figures.Person.BuildPercentile", s.BuildPercentile, Anthropometry.MinPercentile, Anthropometry.MaxPercentile);
		s.PopulationScale = Fix(messages, "Figures.Person.PopulationScale", s.PopulationScale, 0.8, 1.2);
		s.SkinShade = Fix(messages, "Figures.Person.SkinShade", s.SkinShade, 0, 1);
		s.HairGrey = Fix(messages, "Figures.Person.HairGrey", s.HairGrey, 0, 1);
		s.Posture = Fix(messages, "Figures.Person.Posture", s.Posture, 0, 1);
		s.Phase = Fix(messages, "Figures.Person.Phase", s.Phase, 0, 1);
		s.Intensity = Fix(messages, "Figures.Person.Intensity", s.Intensity, 0, 1);
		s.FacingDeg = Fix(messages, "Figures.Person.FacingDeg", s.FacingDeg, -360, 360);
		s.HairColour = CheckColour(messages, "Figures.Person.HairColour", s.HairColour, "DarkBrown");
		s.EyeColour = CheckColour(messages, "Figures.Person.EyeColour", s.EyeColour, "Brown");
		s.TopColour = CheckColour(messages, "Figures.Person.TopColour", s.TopColour, "Blue");
		s.BottomColour = CheckColour(messages, "Figures.Person.BottomColour", s.BottomColour, "Navy");
		s.ShoeColour = CheckColour(messages, "Figures.Person.ShoeColour", s.ShoeColour, "Brown");
		s.HatColour = CheckColour(messages, "Figures.Person.HatColour", s.HatColour, "Grey");
		FigureActivity allowed = ActivityRules.Allowed(s.Age, s.Activity);
		if (allowed != s.Activity)
		{
			messages.Add(FigureMessages.W1311(ActivityRules.Label(s.Activity, false), ActivityRules.Label(allowed, false)));
			s.Activity = allowed;
		}
		if (s.HeightCm > 0)
		{
			double pct = Anthropometry.PercentileOfStature(s.Age, s.Sex, s.HeightCm, s.PopulationScale);
			if (pct < 0.05 || pct > 99.95)
			{
				messages.Add(FigureMessages.W1313(s.HeightCm, pct));
			}
		}
		return s;
	}

	private static double Fix(List<Msg> messages, string setting, double v, double lo, double hi)
	{
		if (double.IsNaN(v) || double.IsInfinity(v))
		{
			throw new TerraException(FigureMessages.E1300(setting, v.ToString("R", CultureInfo.InvariantCulture)));
		}
		double c = M.Clamp(v, lo, hi);
		if (c != v)
		{
			messages.Add(FigureMessages.W1310(setting, v, c));
		}
		return c;
	}

	private static string CheckColour(List<Msg> messages, string setting, string value, string fallback)
	{
		if (FigureColours.TryParse(value, out int _))
		{
			return value.Trim();
		}
		throw new TerraException(FigureMessages.E1300(setting, value ?? ""));
	}

	/// <summary>Canonical text of every setting that changes the geometry or colours; equal keys mean identical figures (used to share block definitions).</summary>
	public static string Key(FigurePersonOptions s, FigureDetail detail)
	{
		StringBuilder sb = new StringBuilder();
		sb.Append("P1|").Append(detail);
		Add(sb, s.Age, 3);
		sb.Append('|').Append(s.Sex);
		Add(sb, s.HeightCm, 2);
		Add(sb, s.HeightPercentile, 2);
		Add(sb, s.BuildPercentile, 2);
		Add(sb, s.PopulationScale, 3);
		Add(sb, s.SkinShade, 3);
		sb.Append('|').Append(Canon(s.HairColour)).Append('|').Append(s.AutoGrey ? "A" : "M");
		Add(sb, s.HairGrey, 3);
		sb.Append('|').Append(s.HairStyle).Append('|').Append(Canon(s.EyeColour));
		sb.Append('|').Append(s.Top).Append('|').Append(Canon(s.TopColour)).Append('|').Append(s.Bottom).Append('|').Append(Canon(s.BottomColour));
		sb.Append('|').Append(s.Shoes).Append('|').Append(Canon(s.ShoeColour)).Append('|').Append(s.Hat).Append('|').Append(Canon(s.HatColour));
		sb.Append('|').Append(s.Backpack ? 'B' : '-').Append(s.Glasses ? 'G' : '-');
		Add(sb, s.Posture, 3);
		sb.Append('|').Append(s.Activity);
		Add(sb, s.Phase, 3);
		Add(sb, s.Intensity, 3);
		return sb.ToString();
	}

	private static void Add(StringBuilder sb, double v, int d)
	{
		sb.Append('|').Append(Math.Round(v, d).ToString("0." + new string('#', d), CultureInfo.InvariantCulture));
	}

	private static string Canon(string colour)
	{
		return FigureColours.TryParse(colour, out int rgb) ? FigureColours.Hex(rgb) : (colour ?? "");
	}
}
