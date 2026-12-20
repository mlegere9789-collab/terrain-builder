using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Materials;

/// <summary>The rules behind the controls of the material window (slider positions, colour list, texture sizes, window size), kept apart from Eto so they can be tested.</summary>
public static class DialogModel
{
	/// <summary>Scale slider 0..100: logarithmic, 50 = true size, 0 = 1/20, 100 = 20 times.</summary>
	public static double ScaleFromSlider(int pos)
	{
		int p = Mx.Clamp(pos, 0, 100);
		return Math.Pow(20.0, (p - 50) / 50.0);
	}

	public static int SliderFromScale(double scale)
	{
		double s = Mx.Clamp(scale, 0.05, 20.0);
		return Mx.Clamp((int)Math.Round(50.0 + 50.0 * Math.Log(s) / Math.Log(20.0)), 0, 100);
	}

	/// <summary>Roughness slider -50..50 gives a shift of -0.5..0.5.</summary>
	public static double RoughnessFromSlider(int pos)
	{
		return Mx.Clamp(pos, -50, 50) / 100.0;
	}

	public static int SliderFromRoughness(double shift)
	{
		return Mx.Clamp((int)Math.Round(Mx.Clamp(shift, -0.5, 0.5) * 100.0), -50, 50);
	}

	/// <summary>Relief slider 0..300 gives 0..3.</summary>
	public static double ReliefFromSlider(int pos)
	{
		return Mx.Clamp(pos, 0, 300) / 100.0;
	}

	public static int SliderFromRelief(double relief)
	{
		return Mx.Clamp((int)Math.Round(Mx.Clamp(relief, 0.0, 3.0) * 100.0), 0, 300);
	}

	/// <summary>Exposure slider 0..100: 50 = 1, each 25 steps is one stop; range 1/4 to 4.</summary>
	public static double ExposureFromSlider(int pos)
	{
		return Math.Pow(2.0, (Mx.Clamp(pos, 0, 100) - 50) / 25.0);
	}

	public static int SliderFromExposure(double e)
	{
		double v = Mx.Clamp(e, 0.25, 4.0);
		return Mx.Clamp((int)Math.Round(50.0 + 25.0 * Math.Log(v, 2.0)), 0, 100);
	}

	public sealed class TintChoice
	{
		public TintChoice(string id, string en, string fr, string hex)
		{
			Id = id;
			NameEn = en;
			NameFr = fr;
			Hex = hex;
		}

		public string Id { get; }

		public string NameEn { get; }

		public string NameFr { get; }

		/// <summary>#RRGGBB, or empty for "no tint".</summary>
		public string Hex { get; }

		public string Name(bool french)
		{
			return french ? NameFr : NameEn;
		}
	}

	public static readonly IReadOnlyList<TintChoice> Tints = new[]
	{
		new TintChoice("none", "No tint", "Aucune teinte", ""),
		new TintChoice("red", "Red", "Rouge", "#B03A2E"),
		new TintChoice("orange", "Orange", "Orange", "#E07B20"),
		new TintChoice("yellow", "Yellow", "Jaune", "#E0C341"),
		new TintChoice("green", "Green", "Vert", "#3E8E41"),
		new TintChoice("turquoise", "Turquoise", "Turquoise", "#30B7B0"),
		new TintChoice("blue", "Blue", "Bleu", "#2E5E9E"),
		new TintChoice("purple", "Purple", "Violet", "#7D4C9E"),
		new TintChoice("pink", "Pink", "Rose", "#E58FA8"),
		new TintChoice("brown", "Brown", "Brun", "#7B4B2A"),
		new TintChoice("beige", "Beige", "Beige", "#D8C7A0"),
		new TintChoice("white", "White", "Blanc", "#F2F2F2"),
		new TintChoice("grey", "Grey", "Gris", "#808080"),
		new TintChoice("black", "Black", "Noir", "#1E1E1E")
	};

	/// <summary>The index of the tint in the list for a #RRGGBB text, or -1 when it is a custom colour.</summary>
	public static int TintIndex(string hex)
	{
		string h = (hex ?? "").Trim().ToUpperInvariant();
		for (int i = 0; i < Tints.Count; i++)
		{
			if (Tints[i].Hex.ToUpperInvariant() == h)
			{
				return i;
			}
		}
		return -1;
	}

	public static readonly int[] TextureSizes = { 256, 512, 1024, 2048 };

	public static readonly int[] SkyWidths = { 512, 1024, 2048, 4096 };

	/// <summary>Size of the window for a screen (in logical pixels, i.e. after display scaling): never larger than 90 percent of the screen, never smaller than what still shows the controls with scroll bars.</summary>
	public static void WindowSize(double screenWidth, double screenHeight, out int width, out int height, out int minWidth, out int minHeight)
	{
		int maxW = Math.Max(300, (int)Math.Floor(screenWidth * 0.9));
		int maxH = Math.Max(240, (int)Math.Floor(screenHeight * 0.9));
		width = Math.Min(980, maxW);
		height = Math.Min(700, maxH);
		minWidth = Math.Min(560, width);
		minHeight = Math.Min(380, height);
	}

	/// <summary>The language independent part of the summary line under the preview.</summary>
	public static string Describe(PbrMaterial m, bool french)
	{
		string fmt = french ? "Motif : {0} × {1} m · rugosité {2} · {3}" : "Tile: {0} × {1} m · roughness {2} · {3}";
		string kind = m.Metallic > 0.5 ? (french ? "métal" : "metal") : (m.Transparency > 0.01 ? (french ? "transparent" : "transparent") : (french ? "opaque" : "opaque"));
		return string.Format(System.Globalization.CultureInfo.InvariantCulture, fmt, Mx.Inv(m.TileWidthM, "0.##"), Mx.Inv(m.TileHeightM, "0.##"), Mx.Inv(m.Roughness, "0.00"), kind);
	}
}
