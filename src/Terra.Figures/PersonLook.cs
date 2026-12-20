using System;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Colours of one person resolved from the settings (skin, hair with greying, eyes, clothes).</summary>
public sealed class PersonLook
{
	public int Skin;
	public int SkinShadow;
	public int Hair;
	public int Eye;
	public int Top;
	public int Bottom;
	public int Shoes;
	public int Sole;
	public int Hat;
	public int Underwear;
	public double HairGrey;

	private static readonly double[] SkinStops = { 0.0, 0.2, 0.4, 0.6, 0.8, 1.0 };

	private static readonly int[] SkinColours = { 0xF6DCC8, 0xEBC6A4, 0xD7A57F, 0xB57F58, 0x8A5A3B, 0x5A3A28 };

	/// <summary>Fitzpatrick types I to VI as shade values.</summary>
	public static double ShadeOfType(int type)
	{
		return M.Clamp((type - 1) / 5.0, 0, 1);
	}

	public static int SkinColour(double shade)
	{
		shade = M.Clamp(shade, 0, 1);
		for (int i = 1; i < SkinStops.Length; i++)
		{
			if (shade <= SkinStops[i])
			{
				double t = (shade - SkinStops[i - 1]) / (SkinStops[i] - SkinStops[i - 1]);
				return Mix(SkinColours[i - 1], SkinColours[i], t);
			}
		}
		return SkinColours[SkinColours.Length - 1];
	}

	public static int Mix(int a, int b, double t)
	{
		int r = (int)Math.Round(((a >> 16) & 255) * (1 - t) + ((b >> 16) & 255) * t);
		int g = (int)Math.Round(((a >> 8) & 255) * (1 - t) + ((b >> 8) & 255) * t);
		int bl = (int)Math.Round((a & 255) * (1 - t) + (b & 255) * t);
		return (r << 16) | (g << 8) | bl;
	}

	public static double AutoGrey(double age)
	{
		if (age <= 35)
		{
			return 0;
		}
		return M.Clamp(Math.Pow((age - 35.0) / 45.0, 1.3), 0, 1);
	}

	public static PersonLook From(FigurePersonOptions s)
	{
		PersonLook l = new PersonLook();
		l.Skin = SkinColour(s.SkinShade);
		l.SkinShadow = Mix(l.Skin, 0x3A1F18, 0.35);
		double grey = s.AutoGrey ? AutoGrey(s.Age) : s.HairGrey;
		l.HairGrey = grey;
		int hair = FigureColours.Resolve(s.HairColour, 0x3A261A);
		l.Hair = Mix(hair, 0xD2D4D6, M.Clamp(grey, 0, 1));
		l.Eye = FigureColours.Resolve(s.EyeColour, 0x6B4528);
		l.Top = FigureColours.Resolve(s.TopColour, 0x2F62B5);
		l.Bottom = FigureColours.Resolve(s.BottomColour, 0x1F2D5A);
		l.Shoes = FigureColours.Resolve(s.ShoeColour, 0x6B4528);
		l.Sole = Mix(l.Shoes, 0x202020, 0.7);
		l.Hat = FigureColours.Resolve(s.HatColour, 0x8A8D91);
		l.Underwear = 0xE8E4DC;
		return l;
	}
}
