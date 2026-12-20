using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Figures;

/// <summary>Starting points offered by the figure window and the command line.</summary>
public static class FigurePresets
{
	public static readonly string[] Names = { "AdultMan", "AdultWoman", "Teen", "Child", "Toddler", "Elder" };

	public static FigurePersonOptions Get(string name)
	{
		FigurePersonOptions s = new FigurePersonOptions();
		switch (name)
		{
		case "AdultMan":
			s.Age = 35; s.Sex = FigureSex.Male; s.HairStyle = FigureHairStyle.Short; s.Top = FigureTop.TShirt; s.TopColour = "Blue"; s.Bottom = FigureBottom.Trousers; s.BottomColour = "Navy";
			break;
		case "AdultWoman":
			s.Age = 32; s.Sex = FigureSex.Female; s.HairStyle = FigureHairStyle.Long; s.HairColour = "Brown"; s.Top = FigureTop.LongSleeve; s.TopColour = "Teal"; s.Bottom = FigureBottom.Trousers; s.BottomColour = "Charcoal"; s.ShoeColour = "Black";
			break;
		case "Teen":
			s.Age = 14; s.Sex = FigureSex.Neutral; s.HairStyle = FigureHairStyle.Medium; s.Top = FigureTop.TShirt; s.TopColour = "Red"; s.Bottom = FigureBottom.Shorts; s.BottomColour = "Denim"; s.Shoes = FigureShoes.Shoes; s.ShoeColour = "White"; s.Backpack = true;
			break;
		case "Child":
			s.Age = 6; s.Sex = FigureSex.Neutral; s.HairStyle = FigureHairStyle.Short; s.Top = FigureTop.TShirt; s.TopColour = "Yellow"; s.Bottom = FigureBottom.Shorts; s.BottomColour = "Green"; s.ShoeColour = "Red";
			break;
		case "Toddler":
			s.Age = 3; s.Sex = FigureSex.Neutral; s.HairStyle = FigureHairStyle.Short; s.Top = FigureTop.TShirt; s.TopColour = "Orange"; s.Bottom = FigureBottom.Trousers; s.BottomColour = "Denim"; s.ShoeColour = "Blue";
			break;
		case "Elder":
			s.Age = 75; s.Sex = FigureSex.Neutral; s.HairStyle = FigureHairStyle.Short; s.Top = FigureTop.Jacket; s.TopColour = "Olive"; s.Bottom = FigureBottom.Trousers; s.BottomColour = "Khaki"; s.Hat = FigureHat.Cap; s.HatColour = "Navy"; s.Glasses = true; s.Activity = FigureActivity.Walk; s.Intensity = 0.25;
			break;
		default:
			throw new TerraException(FigureMessages.E1301(name ?? "", "preset"));
		}
		return s;
	}

	/// <summary>A varied person for the "surprise me" button; the same seed gives the same person.</summary>
	public static FigurePersonOptions Random(long seed, FigureActivity? activity = null)
	{
		Rng rng = new Rng(seed);
		FigureCrowdOptions o = new FigureCrowdOptions { Profile = CrowdProfile.Mixed, Arrangement = CrowdArrangement.Scattered };
		FigurePersonOptions s = CrowdPlanner.MakeVariant(rng, o);
		if (activity.HasValue)
		{
			s.Activity = ActivityRules.Allowed(s.Age, activity.Value);
		}
		return s;
	}
}
