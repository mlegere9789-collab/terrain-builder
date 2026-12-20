using System;
using Terra.Core;

namespace Terra.Pipeline;

public static class QuickGaps
{
	public const double MaxFillFraction = 0.05;

	public const double MaxVoidFraction = 0.02;

	public const int MinSuggestedSide = 20;

	public const long MinSuggestedNodes = 10000L;

	public static GapAssessment Assess(VoidReport r, DetailLevel effective, bool solid, GridInfo g, Aoi aoi)
	{
		if (r.Nodata == 0L)
		{
			return new GapAssessment(r, GapAction.None, 0.0, null, new QuickNote("", ""));
		}
		double fraction = r.Fraction;
		if (fraction < 0.05 && r.LargestFraction <= 0.02)
		{
			double maxFillDistance = Math.Max(50.0, Math.Ceiling((double)(r.MaxDepthNodes + 1) * g.Step * 1.25));
			return new GapAssessment(r, GapAction.Fill, maxFillDistance, null, new QuickNote(GapWording.WillFill(fraction, french: false), GapWording.WillFill(fraction, french: true)));
		}
		if (effective == DetailLevel.Exact && !solid)
		{
			return new GapAssessment(r, GapAction.KeepHoles, 0.0, null, new QuickNote(GapWording.KeepsHoles(fraction, french: false), GapWording.KeepsHoles(fraction, french: true)));
		}
		double acrossMetres = Math.Sqrt(r.LargestVoid) * g.Step;
		return new GapAssessment(r, GapAction.Block, 0.0, SuggestedArea(r, g), new QuickNote(GapWording.TooLarge(fraction, acrossMetres, french: false), GapWording.TooLarge(fraction, acrossMetres, french: true)));
	}

	public static Aoi? SuggestedArea(VoidReport r, GridInfo g)
	{
		(int, int, int, int)? fullRect = r.FullRect;
		if (fullRect.HasValue)
		{
			(int, int, int, int) valueOrDefault = fullRect.GetValueOrDefault();
			if (valueOrDefault.Item3 >= 20 && valueOrDefault.Item4 >= 20 && (long)valueOrDefault.Item3 * (long)valueOrDefault.Item4 >= 10000)
			{
				double val = g.X(valueOrDefault.Item1);
				double val2 = g.X(valueOrDefault.Item1 + valueOrDefault.Item3 - 1);
				double val3 = g.Y(valueOrDefault.Item2);
				double val4 = g.Y(valueOrDefault.Item2 + valueOrDefault.Item4 - 1);
				return Aoi.Rect(Math.Min(val, val2), Math.Min(val3, val4), Math.Max(val, val2), Math.Max(val3, val4), "Area with data");
			}
		}
		return null;
	}
}
