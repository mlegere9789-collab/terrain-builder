using System;
using Terra.Core;

namespace Terra.Materials;

/// <summary>The user's adjustments of a library material: tint, size of the pattern, roughness, relief, seed.</summary>
public sealed class MaterialStyle
{
	public string Tint { get; set; } = "";

	public double TintStrength { get; set; } = 0.5;

	/// <summary>Size of the pattern relative to real life (1 = true size).</summary>
	public double Scale { get; set; } = 1.0;

	public double RotationDeg { get; set; }

	public double RoughnessShift { get; set; }

	public double Relief { get; set; } = 1.0;

	public int Size { get; set; } = 1024;

	public int Seed { get; set; } = 1;

	public bool VaryPerObject { get; set; } = true;

	public static int PixelsOf(MaterialTextureSize s)
	{
		switch (s)
		{
		case MaterialTextureSize.Px256:
			return 256;
		case MaterialTextureSize.Px512:
			return 512;
		case MaterialTextureSize.Px2048:
			return 2048;
		default:
			return 1024;
		}
	}

	public static MaterialStyle From(MaterialOptions o)
	{
		if (o == null)
		{
			return new MaterialStyle();
		}
		return new MaterialStyle
		{
			Tint = o.Tint ?? "",
			TintStrength = o.TintStrength,
			Scale = o.PatternScale,
			RotationDeg = o.Rotation,
			RoughnessShift = o.RoughnessShift,
			Relief = o.Relief,
			Size = PixelsOf(o.TextureSize),
			Seed = o.Seed,
			VaryPerObject = o.VaryPerObject
		}.Sanitised();
	}

	/// <summary>A copy with every number inside its safe range, so a bad value can never produce a broken texture.</summary>
	public MaterialStyle Sanitised()
	{
		MaterialStyle s = (MaterialStyle)MemberwiseClone();
		s.Scale = Mx.Finite(Scale) ? Mx.Clamp(Scale, 0.05, 20.0) : 1.0;
		s.RotationDeg = Mx.Finite(RotationDeg) ? Mx.Clamp(RotationDeg, -360.0, 360.0) : 0.0;
		s.TintStrength = Mx.Finite(TintStrength) ? Mx.Sat(TintStrength) : 0.5;
		s.RoughnessShift = Mx.Finite(RoughnessShift) ? Mx.Clamp(RoughnessShift, -0.5, 0.5) : 0.0;
		s.Relief = Mx.Finite(Relief) ? Mx.Clamp(Relief, 0.0, 3.0) : 1.0;
		s.Size = Size <= 256 ? 256 : (Size <= 512 ? 512 : (Size <= 1024 ? 1024 : 2048));
		s.Seed = Seed < 0 ? 0 : Seed;
		Rgb ignored;
		s.Tint = !string.IsNullOrEmpty(Tint) && Rgb.TryParse(Tint, out ignored) ? Tint.Trim() : "";
		return s;
	}

	/// <summary>The parts of the style that change the pixels (not the placement); used as a cache key.</summary>
	public string PixelKey()
	{
		MaterialStyle s = Sanitised();
		return string.Join("|", s.Tint.ToUpperInvariant(), Mx.Inv(s.TintStrength), Mx.Inv(s.RoughnessShift), Mx.Inv(s.Relief), s.Size.ToString(System.Globalization.CultureInfo.InvariantCulture), s.Seed.ToString(System.Globalization.CultureInfo.InvariantCulture));
	}
}
