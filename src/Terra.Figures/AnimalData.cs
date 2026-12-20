using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

public enum AnimalFamily
{
	Quadruped,
	Bird
}

/// <summary>Typical adult size and proportions of one species (metres, kilograms). Values are rounded textbook figures for a typical adult.</summary>
public sealed class SpeciesInfo
{
	public AnimalSpecies Species;

	public AnimalFamily Family;

	/// <summary>Height at the withers (quadrupeds) or standing height to the top of the head (birds).</summary>
	public double Height;

	/// <summary>Chest to buttock (quadrupeds) or beak tip to tail tip (birds).</summary>
	public double Length;

	public double Mass;

	public double NeckLen;

	public double HeadLen;

	public double TailLen;

	/// <summary>Leg thickness as a share of the withers height.</summary>
	public double LegR;

	/// <summary>Radius of the tail root in metres for a typical adult.</summary>
	public double TailR = 0.014;

	/// <summary>Quadrupeds: half the depth of the chest as a share of the height. Birds: half the body height in metres.</summary>
	public double Depth;

	public double Width;

	public bool Hooves;

	public bool EarsLong;

	public double EarLen;

	public int CoatPattern; // 0 plain, 1 belly light, 2 patches, 3 saddle
	
	public double WingSpan;

	public string DefaultCoat;

	public string DefaultSecondary;
}

public static class AnimalCatalog
{
	private static readonly SpeciesInfo[] Table =
	{
		new SpeciesInfo { Species = AnimalSpecies.Dog, Family = AnimalFamily.Quadruped, Height = 0.56, Length = 0.62, Mass = 22, NeckLen = 0.22, HeadLen = 0.22, TailLen = 0.36, LegR = 0.040, Depth = 0.25, Width = 0.34, EarLen = 0.10, CoatPattern = 1, DefaultCoat = "Tan", DefaultSecondary = "Cream" },
		new SpeciesInfo { Species = AnimalSpecies.Cat, TailR = 0.013, Family = AnimalFamily.Quadruped, Height = 0.25, Length = 0.42, Mass = 4.2, NeckLen = 0.10, HeadLen = 0.11, TailLen = 0.30, LegR = 0.045, Depth = 0.27, Width = 0.38, EarLen = 0.055, CoatPattern = 1, DefaultCoat = "Grey", DefaultSecondary = "White" },
		new SpeciesInfo { Species = AnimalSpecies.Horse, TailR = 0.030, Family = AnimalFamily.Quadruped, Height = 1.55, Length = 1.65, Mass = 500, NeckLen = 0.80, HeadLen = 0.60, TailLen = 0.85, LegR = 0.030, Depth = 0.27, Width = 0.36, Hooves = true, EarLen = 0.16, CoatPattern = 0, DefaultCoat = "Bay", DefaultSecondary = "Black" },
		new SpeciesInfo { Species = AnimalSpecies.Cow, TailR = 0.022, Family = AnimalFamily.Quadruped, Height = 1.35, Length = 1.75, Mass = 650, NeckLen = 0.50, HeadLen = 0.55, TailLen = 0.90, LegR = 0.032, Depth = 0.30, Width = 0.42, Hooves = true, EarLen = 0.17, CoatPattern = 2, DefaultCoat = "Black", DefaultSecondary = "White" },
		new SpeciesInfo { Species = AnimalSpecies.Sheep, TailR = 0.020, Family = AnimalFamily.Quadruped, Height = 0.76, Length = 0.88, Mass = 70, NeckLen = 0.30, HeadLen = 0.27, TailLen = 0.22, LegR = 0.030, Depth = 0.25, Width = 0.36, Hooves = true, EarLen = 0.11, CoatPattern = 0, DefaultCoat = "Cream", DefaultSecondary = "DarkBrown" },
		new SpeciesInfo { Species = AnimalSpecies.Deer, TailR = 0.020, Family = AnimalFamily.Quadruped, Height = 1.10, Length = 1.15, Mass = 90, NeckLen = 0.50, HeadLen = 0.38, TailLen = 0.12, LegR = 0.026, Depth = 0.24, Width = 0.30, Hooves = true, EarLen = 0.17, CoatPattern = 1, DefaultCoat = "Tan", DefaultSecondary = "Cream" },
		new SpeciesInfo { Species = AnimalSpecies.Rabbit, TailR = 0.028, Family = AnimalFamily.Quadruped, Height = 0.22, Length = 0.38, Mass = 2.0, NeckLen = 0.05, HeadLen = 0.10, TailLen = 0.06, LegR = 0.050, Depth = 0.22, Width = 0.38, EarLen = 0.11, EarsLong = true, CoatPattern = 1, DefaultCoat = "Dun", DefaultSecondary = "White" },
		new SpeciesInfo { Species = AnimalSpecies.Pigeon, Family = AnimalFamily.Bird, Height = 0.26, Length = 0.33, Mass = 0.35, NeckLen = 0.05, HeadLen = 0.05, TailLen = 0.11, WingSpan = 0.66, LegR = 0.006, Depth = 0.060, Width = 0.100, CoatPattern = 3, DefaultCoat = "Grey", DefaultSecondary = "SilverGrey" },
		new SpeciesInfo { Species = AnimalSpecies.Sparrow, Family = AnimalFamily.Bird, Height = 0.12, Length = 0.15, Mass = 0.03, NeckLen = 0.02, HeadLen = 0.03, TailLen = 0.06, WingSpan = 0.22, LegR = 0.0035, Depth = 0.028, Width = 0.050, CoatPattern = 3, DefaultCoat = "Brown", DefaultSecondary = "Cream" },
		new SpeciesInfo { Species = AnimalSpecies.Crow, Family = AnimalFamily.Bird, Height = 0.42, Length = 0.47, Mass = 0.50, NeckLen = 0.08, HeadLen = 0.09, TailLen = 0.17, WingSpan = 0.95, LegR = 0.008, Depth = 0.075, Width = 0.120, CoatPattern = 0, DefaultCoat = "Black", DefaultSecondary = "Charcoal" },
		new SpeciesInfo { Species = AnimalSpecies.Duck, Family = AnimalFamily.Bird, Height = 0.38, Length = 0.58, Mass = 1.1, NeckLen = 0.14, HeadLen = 0.09, TailLen = 0.10, WingSpan = 0.90, LegR = 0.008, Depth = 0.085, Width = 0.140, CoatPattern = 3, DefaultCoat = "Brown", DefaultSecondary = "Green" },
		new SpeciesInfo { Species = AnimalSpecies.Gull, Family = AnimalFamily.Bird, Height = 0.45, Length = 0.60, Mass = 0.9, NeckLen = 0.11, HeadLen = 0.11, TailLen = 0.15, WingSpan = 1.40, LegR = 0.007, Depth = 0.075, Width = 0.130, CoatPattern = 3, DefaultCoat = "White", DefaultSecondary = "SilverGrey" }
	};

	public static IReadOnlyList<SpeciesInfo> All => Table;

	public static SpeciesInfo Info(AnimalSpecies s)
	{
		foreach (SpeciesInfo i in Table)
		{
			if (i.Species == s)
			{
				return i;
			}
		}
		throw new ArgumentException("unknown species");
	}

	public static bool CanFloat(AnimalSpecies s) => s == AnimalSpecies.Duck || s == AnimalSpecies.Gull;

	/// <summary>The pose this species can actually take (a dog cannot fly, a pigeon does not swim); the same pose when it is possible.</summary>
	public static AnimalPose Allowed(AnimalSpecies s, AnimalPose p)
	{
		AnimalFamily fam = Info(s).Family;
		if (fam == AnimalFamily.Quadruped)
		{
			switch (p)
			{
			case AnimalPose.Fly:
			case AnimalPose.Float:
			case AnimalPose.Peck:
				return AnimalPose.Stand;
			case AnimalPose.Graze:
				return (s == AnimalSpecies.Dog || s == AnimalSpecies.Cat) ? AnimalPose.Sniff : p;
			case AnimalPose.Sniff:
				return (s == AnimalSpecies.Horse || s == AnimalSpecies.Cow || s == AnimalSpecies.Sheep) ? AnimalPose.Graze : p;
			case AnimalPose.Trot:
			case AnimalPose.Run:
				return p;
			case AnimalPose.Sit:
				return (s == AnimalSpecies.Horse || s == AnimalSpecies.Cow || s == AnimalSpecies.Sheep || s == AnimalSpecies.Deer) ? AnimalPose.Lie : p;
			default:
				return p;
			}
		}
		switch (p)
		{
		case AnimalPose.Trot:
		case AnimalPose.Graze:
		case AnimalPose.Sniff:
			return p == AnimalPose.Trot ? AnimalPose.Walk : AnimalPose.Peck;
		case AnimalPose.Lie:
			return AnimalPose.Sleep;
		case AnimalPose.Float:
			return CanFloat(s) ? p : AnimalPose.Stand;
		case AnimalPose.Run:
			return AnimalPose.Walk;
		default:
			return p;
		}
	}

	public static IEnumerable<AnimalPose> PosesFor(AnimalSpecies s)
	{
		foreach (AnimalPose p in Enum.GetValues(typeof(AnimalPose)))
		{
			if (Allowed(s, p) == p)
			{
				yield return p;
			}
		}
	}
}
