using System;
using System.Runtime.CompilerServices;

namespace Terra.Core;

public sealed record ExportUnits(string Name, double MetersPerUnit, double ModelScale = 1.0, double Exaggeration = 1.0)
{
	public double FromMeters => 1.0 / MetersPerUnit;

	public int DxfInsUnits => Name switch
	{
		"in" => 1, 
		"ft" => 2, 
		"mm" => 4, 
		"cm" => 5, 
		_ => 6, 
	};

	public string ThreeMfUnit => Name switch
	{
		"in" => "inch", 
		"ft" => "foot", 
		"mm" => "millimeter", 
		"cm" => "centimeter", 
		_ => "meter", 
	};

	public double FbxUnitScaleFactor => MetersPerUnit * 100.0;

	public int IgesUnitFlag => Name switch
	{
		"in" => 1, 
		"ft" => 4, 
		"mm" => 2, 
		"cm" => 10, 
		_ => 6, 
	};

	public string IgesUnitName => Name switch
	{
		"in" => "IN", 
		"ft" => "FT", 
		"mm" => "MM", 
		"cm" => "CM", 
		_ => "M", 
	};

	public string? StepSiPrefix => Name switch
	{
		"mm" => ".MILLI.", 
		"cm" => ".CENTI.", 
		"m" => "$", 
		_ => null, 
	};

	public string Stamp => FormattableString.Invariant($"Units: {Name} (1 unit = {MetersPerUnit:R} m); model scale {ModelScale:R}; vertical exaggeration {Exaggeration:R}");

	public static readonly ExportUnits Meters = new ExportUnits("m", 1.0);

	public static readonly ExportUnits Millimeters = new ExportUnits("mm", 0.001);

	public static readonly ExportUnits Centimeters = new ExportUnits("cm", 0.01);

	public static readonly ExportUnits Inches = new ExportUnits("in", 0.0254);

	public static readonly ExportUnits Feet = new ExportUnits("ft", 0.3048);

	public static ExportUnits FromName(string name)
	{
		switch (name.Trim().ToLowerInvariant())
		{
		case "meter":
		case "metre":
		case "meters":
		case "metres":
		case "m":
			return Meters;
		case "mm":
		case "millimeter":
		case "millimetre":
			return Millimeters;
		case "cm":
		case "centimeter":
		case "centimetre":
			return Centimeters;
		case "inches":
		case "in":
		case "inch":
			return Inches;
		case "ft":
		case "feet":
		case "foot":
			return Feet;
		default:
			throw new TerraException(new Msg("E436", Severity.Block, "Unknown unit '" + name + "'.", name, "Use m, mm, cm, in or ft."));
		}
	}

	public ExportUnits WithModel(double scale, double exaggeration)
	{
		return this with
		{
			ModelScale = scale,
			Exaggeration = exaggeration
		};
	}

	[CompilerGenerated]
	private ExportUnits(ExportUnits original)
	{
		Name = original.Name;
		MetersPerUnit = original.MetersPerUnit;
		ModelScale = original.ModelScale;
		Exaggeration = original.Exaggeration;
	}
}
