using System;
using System.Globalization;

namespace Terra.Materials;

/// <summary>An sRGB colour with components in 0..1.</summary>
public readonly struct Rgb : IEquatable<Rgb>
{
	public Rgb(double r, double g, double b)
	{
		R = Mx.Sat(r);
		G = Mx.Sat(g);
		B = Mx.Sat(b);
	}

	public double R { get; }

	public double G { get; }

	public double B { get; }

	public static Rgb FromBytes(int r, int g, int b)
	{
		return new Rgb(r / 255.0, g / 255.0, b / 255.0);
	}

	/// <summary>Parses "#RRGGBB" (or "RRGGBB"); returns false for anything else.</summary>
	public static bool TryParse(string text, out Rgb colour)
	{
		colour = default(Rgb);
		if (text == null)
		{
			return false;
		}
		string t = text.Trim();
		if (t.StartsWith("#", StringComparison.Ordinal))
		{
			t = t.Substring(1);
		}
		if (t.Length != 6)
		{
			return false;
		}
		int v;
		if (!int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v))
		{
			return false;
		}
		colour = FromBytes((v >> 16) & 0xFF, (v >> 8) & 0xFF, v & 0xFF);
		return true;
	}

	public static Rgb Hex(string text)
	{
		Rgb c;
		if (!TryParse(text, out c))
		{
			throw new FormatException("Not a #RRGGBB colour: " + text);
		}
		return c;
	}

	public int Argb
	{
		get
		{
			return unchecked((int)0xFF000000U) | (Mx.ToByte(R) << 16) | (Mx.ToByte(G) << 8) | Mx.ToByte(B);
		}
	}

	public string ToHex()
	{
		return "#" + Mx.ToByte(R).ToString("X2", CultureInfo.InvariantCulture) + Mx.ToByte(G).ToString("X2", CultureInfo.InvariantCulture) + Mx.ToByte(B).ToString("X2", CultureInfo.InvariantCulture);
	}

	/// <summary>Perceptual lightness on the linear-light scale, 0..1.</summary>
	public double Luma
	{
		get
		{
			return 0.2126 * Mx.SrgbToLinear(R) + 0.7152 * Mx.SrgbToLinear(G) + 0.0722 * Mx.SrgbToLinear(B);
		}
	}

	public static Rgb Mix(Rgb a, Rgb b, double t)
	{
		t = Mx.Sat(t);
		return new Rgb(Mx.Lerp(a.R, b.R, t), Mx.Lerp(a.G, b.G, t), Mx.Lerp(a.B, b.B, t));
	}

	public Rgb Scale(double k)
	{
		return new Rgb(R * k, G * k, B * k);
	}

	public bool Equals(Rgb other)
	{
		return R == other.R && G == other.G && B == other.B;
	}

	public override bool Equals(object obj)
	{
		return obj is Rgb other && Equals(other);
	}

	public override int GetHashCode()
	{
		return Argb;
	}

	public override string ToString()
	{
		return ToHex();
	}
}
