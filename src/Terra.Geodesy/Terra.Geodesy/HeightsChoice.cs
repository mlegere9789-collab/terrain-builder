using System.Collections.Generic;

namespace Terra.Geodesy;

/// <summary>
/// The choices of the question "What are the heights counted in?" of the coordinate-system chooser (FixZ). The default is the unit of the horizontal system, as the product has always done, and is said in the list; the
/// others name the unit (and, for the last, that the heights are ellipsoidal). A height is never converted without one of these or a stated vertical system saying so.
/// </summary>
/// <param name="Index">Position in the list.</param>
/// <param name="UnitId">"" (same as horizontal), "m", "usft" or "ft": the value of <c>JobSource.VerticalUnit</c>.</param>
/// <param name="Vertical">"" or "ellipsoidal": the value of <c>JobSource.Vertical</c> that this choice sets.</param>
/// <param name="Key">The string key of the words of the choice (Loc).</param>
public sealed record HeightsChoice(int Index, string UnitId, string Vertical, string Key)
{
	/// <summary>The five choices, in the order of the list.</summary>
	public static IReadOnlyList<HeightsChoice> All { get; } = new[]
	{
		new HeightsChoice(0, "", "", "heights.same"),
		new HeightsChoice(1, "m", "", "heights.m"),
		new HeightsChoice(2, "usft", "", "heights.usft"),
		new HeightsChoice(3, "ft", "", "heights.ft"),
		new HeightsChoice(4, "m", VerticalUnitChoice.Ellipsoidal, "heights.ellipsoidal")
	};

	/// <summary>The choice at a list position (the default for a position outside the list).</summary>
	public static HeightsChoice At(int index)
	{
		return index >= 0 && index < All.Count ? All[index] : All[0];
	}

	/// <summary>The position of the choice that a job's two values stand for.</summary>
	public static int IndexOf(string? unitId, string? vertical)
	{
		string unit = VerticalUnitChoice.Normalise(unitId);
		bool ellipsoidal = VerticalUnitChoice.IsEllipsoidal(vertical);
		if (ellipsoidal)
		{
			return 4;
		}
		switch (unit)
		{
		case "m":
			return 1;
		case "usft":
			return 2;
		case "ft":
			return 3;
		default:
			return 0;
		}
	}
}
