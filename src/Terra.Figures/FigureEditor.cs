using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Figures;

public enum EditMode
{
	Set,
	Add,
	Scale
}

/// <summary>One change to a person ("two years older" is Age, Add, 2; "20 percent taller" is HeightCm, Scale, 1.2). Used by the natural-language layer and by the dialog.</summary>
public sealed class FigureEdit
{
	public string Property;

	public EditMode Mode;

	public double Number;

	public string Text;
}

public static class FigureEditor
{
	/// <summary>Names of the numeric properties that accept Set, Add and Scale.</summary>
	public static readonly string[] NumericProperties = { "Age", "HeightCm", "HeightPercentile", "BuildPercentile", "SkinShade", "Posture", "Phase", "Intensity", "FacingDeg", "HairGrey" };

	public static readonly string[] TextProperties = { "Sex", "HairStyle", "Top", "Bottom", "Shoes", "Hat", "Activity", "HairColour", "EyeColour", "TopColour", "BottomColour", "ShoeColour", "HatColour" };

	public static readonly string[] FlagProperties = { "Backpack", "Glasses", "AutoGrey" };

	/// <summary>Applies an edit to a copy of the person. Relative edits of the height start from the figure's present height.</summary>
	public static FigurePersonOptions Apply(FigurePersonOptions spec, FigureEdit e)
	{
		FigurePersonOptions s = PersonSpecs.Clone(spec);
		string p = e.Property;
		if (Array.IndexOf(NumericProperties, p) >= 0)
		{
			double cur = Get(s, p);
			if (p == "HeightCm" && cur <= 0)
			{
				cur = Anthropometry.Measure(s.Age, s.Sex, 0, s.HeightPercentile, s.BuildPercentile, s.PopulationScale).Stature * 100.0;
			}
			double v = e.Mode == EditMode.Set ? e.Number : (e.Mode == EditMode.Add ? cur + e.Number : cur * e.Number);
			if (!M.Finite(v))
			{
				throw new TerraException(FigureMessages.E1320("Figures.Person." + p, v.ToString("R", CultureInfo.InvariantCulture)));
			}
			Set(s, p, v);
			return s;
		}
		if (Array.IndexOf(FlagProperties, p) >= 0)
		{
			bool b = e.Mode == EditMode.Set ? e.Number != 0 : !(Get(s, p) != 0);
			if (p == "Backpack") { s.Backpack = b; }
			else if (p == "Glasses") { s.Glasses = b; }
			else { s.AutoGrey = b; }
			return s;
		}
		if (Array.IndexOf(TextProperties, p) >= 0)
		{
			SetText(s, p, e.Text);
			return s;
		}
		throw new TerraException(FigureMessages.E1321(p, "setting"));
	}

	private static double Get(FigurePersonOptions s, string p)
	{
		switch (p)
		{
		case "Age": return s.Age;
		case "HeightCm": return s.HeightCm;
		case "HeightPercentile": return s.HeightPercentile;
		case "BuildPercentile": return s.BuildPercentile;
		case "SkinShade": return s.SkinShade;
		case "Posture": return s.Posture;
		case "Phase": return s.Phase;
		case "Intensity": return s.Intensity;
		case "FacingDeg": return s.FacingDeg;
		case "HairGrey": return s.HairGrey;
		case "Backpack": return s.Backpack ? 1 : 0;
		case "Glasses": return s.Glasses ? 1 : 0;
		case "AutoGrey": return s.AutoGrey ? 1 : 0;
		}
		return 0;
	}

	private static void Set(FigurePersonOptions s, string p, double v)
	{
		switch (p)
		{
		case "Age": s.Age = v; break;
		case "HeightCm": s.HeightCm = v; break;
		case "HeightPercentile": s.HeightPercentile = v; break;
		case "BuildPercentile": s.BuildPercentile = v; break;
		case "SkinShade": s.SkinShade = v; break;
		case "Posture": s.Posture = v; break;
		case "Phase": s.Phase = v; break;
		case "Intensity": s.Intensity = v; break;
		case "FacingDeg": s.FacingDeg = v; break;
		case "HairGrey": s.HairGrey = v; s.AutoGrey = false; break;
		}
	}

	private static T ParseEnum<T>(string text, string what) where T : struct
	{
		if (Enum.TryParse(text, true, out T v) && Enum.IsDefined(typeof(T), v))
		{
			return v;
		}
		throw new TerraException(FigureMessages.E1321(text ?? "", what));
	}

	private static void SetText(FigurePersonOptions s, string p, string t)
	{
		switch (p)
		{
		case "Sex": s.Sex = ParseEnum<FigureSex>(t, "sex"); break;
		case "HairStyle": s.HairStyle = ParseEnum<FigureHairStyle>(t, "hair style"); break;
		case "Top": s.Top = ParseEnum<FigureTop>(t, "top"); break;
		case "Bottom": s.Bottom = ParseEnum<FigureBottom>(t, "bottom"); break;
		case "Shoes": s.Shoes = ParseEnum<FigureShoes>(t, "shoes"); break;
		case "Hat": s.Hat = ParseEnum<FigureHat>(t, "hat"); break;
		case "Activity": s.Activity = ParseEnum<FigureActivity>(t, "activity"); break;
		default:
			if (!FigureColours.TryParse(t, out int _))
			{
				throw new TerraException(FigureMessages.E1321(t ?? "", "colour"));
			}
			switch (p)
			{
			case "HairColour": s.HairColour = t; break;
			case "EyeColour": s.EyeColour = t; break;
			case "TopColour": s.TopColour = t; break;
			case "BottomColour": s.BottomColour = t; break;
			case "ShoeColour": s.ShoeColour = t; break;
			case "HatColour": s.HatColour = t; break;
			}
			break;
		}
	}
}
