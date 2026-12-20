using System;
using System.Collections.Generic;

namespace Terra.Core;

public static class Accessibility
{
	public static class Palette
	{
		public static int MapBackground => L(-1315084, -14802389);

		public static int MapText => L(-16777216, -1);

		public static int HintText => L(-11908534, -3880492);

		public static int TileOutline => L(-10921639, -4867128);

		public static int AoiOutline => L(-5749760, -23460);

		public static int NodataOutline => L(-6422528, -30080);

		public static int TileFillLow => L(-4270166, -13678038);

		public static int TileFillHigh => L(-8206382, -14002848);

		public static int MissingFill => L(-2500135, -12961222);

		public static int MissingHatch => L(-9737365, -5723992);

		public static int Pass => L(-15438802, -8657771);

		public static int Warn => L(-7714048, -15770);

		public static int Block => L(-6422528, -30080);

		public static int Navy => L(-15064520, -6441744);

		public static int Teal => L(-15766684, -10559278);

		public static int PrimaryButton => -881624;

		public static int PrimaryText => -16777216;

		public static int PanelBackground => L(-1, -14275786);

		public static (string Name, int Fg, int Bg, double Min)[] Pairs => new(string, int, int, double)[17]
		{
			("tile label on low tile", MapText, TileFillLow, 4.5),
			("tile label on high tile", MapText, TileFillHigh, 4.5),
			("hint text on map", HintText, MapBackground, 4.5),
			("label on missing tile", MapText, MissingFill, 4.5),
			("tile outline on map", TileOutline, MapBackground, 3.0),
			("AOI outline on map", AoiOutline, MapBackground, 3.0),
			("AOI outline on low tile", AoiOutline, TileFillLow, 3.0),
			("AOI outline on high tile", AoiOutline, TileFillHigh, 3.0),
			("nodata outline on map", NodataOutline, MapBackground, 3.0),
			("nodata outline on low tile", NodataOutline, TileFillLow, 3.0),
			("missing hatch on missing tile", MissingHatch, MissingFill, 3.0),
			("navy header on panel", Navy, PanelBackground, 4.5),
			("teal accent on panel", Teal, PanelBackground, 4.5),
			("primary button text", PrimaryText, PrimaryButton, 4.5),
			("PASS text on panel", Pass, PanelBackground, 4.5),
			("WARN text on panel", Warn, PanelBackground, 4.5),
			("BLOCK text on panel", Block, PanelBackground, 4.5)
		};

		private static int L(int light, int dark)
		{
			if (!Dark)
			{
				return light;
			}
			return dark;
		}

		public static IEnumerable<(string Scheme, string Name, int Fg, int Bg, double Min)> AllPairs()
		{
			bool keep = Dark;
			try
			{
				bool[] array = new bool[2] { false, true };
				foreach (bool dark in array)
				{
					Dark = dark;
					(string Name, int Fg, int Bg, double Min)[] pairs = Pairs;
					for (int j = 0; j < pairs.Length; j++)
					{
						(string, int, int, double) tuple = pairs[j];
						yield return (Scheme: dark ? "dark" : "light", Name: tuple.Item1, Fg: tuple.Item2, Bg: tuple.Item3, Min: tuple.Item4);
					}
				}
			}
			finally
			{
				Dark = keep;
			}
		}
	}

	private static double _scale = 1.0;

	public static double FontScale
	{
		get
		{
			return _scale;
		}
		set
		{
			_scale = Compat.Clamp(Compat.IsFinite(value) ? value : 1.0, 0.75, 2.0);
		}
	}

	public static bool Dark { get; set; }

	public static float Scaled(float points)
	{
		return (float)((double)points * _scale);
	}

	private static double Lin(double c)
	{
		c /= 255.0;
		if (!(c <= 0.03928))
		{
			return Math.Pow((c + 0.055) / 1.055, 2.4);
		}
		return c / 12.92;
	}

	public static double Luminance(int argb)
	{
		return 0.2126 * Lin((argb >> 16) & 0xFF) + 0.7152 * Lin((argb >> 8) & 0xFF) + 0.0722 * Lin(argb & 0xFF);
	}

	public static double Contrast(int a, int b)
	{
		double val = Luminance(a);
		double val2 = Luminance(b);
		return (Math.Max(val, val2) + 0.05) / (Math.Min(val, val2) + 0.05);
	}

	public static int Over(int fgArgb, int bgArgb)
	{
		double a = (double)((fgArgb >> 24) & 0xFF) / 255.0;
		return -16777216 | (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
		int Ch(int sh)
		{
			return (int)Math.Round((double)((fgArgb >> sh) & 0xFF) * a + (double)((bgArgb >> sh) & 0xFF) * (1.0 - a));
		}
	}
}
