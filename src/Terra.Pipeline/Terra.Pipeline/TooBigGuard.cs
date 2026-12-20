using System;
using System.Collections.Generic;
using Terra.Audit;
using Terra.Core;

namespace Terra.Pipeline;

public static class TooBigGuard
{
	public const long AmberFaces = 2000000L;

	public const long RedFaces = 10000000L;

	public const double AmberSeconds = 120.0;

	public const double RedSeconds = 600.0;

	public const long AmberNodes = 16000000L;

	public const long RedNodes = 25000000L;

	public const long TargetFaces = 1000000L;

	public static GuardAdvice Advise(long faces, double seconds, long memoryBytes, DetailLevel detail, long memoryBudgetBytes = 0L, long nodes = 0L)
	{
		bool flag = faces > 10000000 || seconds > 600.0 || nodes > 25000000 || (memoryBudgetBytes > 0 && memoryBytes > memoryBudgetBytes);
		bool flag2 = faces > 2000000 || seconds > 120.0 || nodes > 16000000;
		if (!flag && !flag2)
		{
			return GuardAdvice.Ok;
		}
		string value = QuickPath.FacesText(faces, french: false);
		string value2 = QuickPath.FacesText(faces, french: true);
		string value3 = QuickPath.DurationText(seconds, french: false);
		string value4 = QuickPath.DurationText(seconds, french: true);
		string text = $"This would make about {value} faces and take {value3}.";
		string text2 = $"Cela ferait environ {value2} faces et prendrait {value4}.";
		text += (flag ? " It may be refused or run out of memory." : " It may feel slow.");
		text2 += (flag ? " Le calcul peut être refusé ou manquer de mémoire." : " Cela peut être lent.");
		List<GuardFix> list = new List<GuardFix>
		{
			new GuardFix(GuardFixKind.SmallerArea, detail, ShrinkFraction(faces))
		};
		DetailLevel? detailLevel = LowerDetail(detail);
		if (detailLevel.HasValue)
		{
			list.Add(new GuardFix(GuardFixKind.LowerDetail, detailLevel.Value, 1.0));
		}
		return new GuardAdvice((!flag) ? GuardLevel.Amber : GuardLevel.Red, text, text2, list);
	}

	public static GuardAdvice Advise(BuildEstimate e, DetailLevel detail, long memoryBudgetBytes = 0L)
	{
		return Advise(e.TotalFaces, e.Seconds, e.PeakMemoryBytes, detail, memoryBudgetBytes, e.Nodes);
	}

	public static DetailLevel? LowerDetail(DetailLevel d)
	{
		return d switch
		{
			DetailLevel.Balanced => DetailLevel.Fast, 
			DetailLevel.Exact => DetailLevel.Balanced, 
			_ => null, 
		};
	}

	public static double ShrinkFraction(long faces)
	{
		if (faces > 0)
		{
			return Compat.Clamp(Math.Sqrt(1000000.0 / (double)faces), 0.1, 0.9);
		}
		return 0.9;
	}

	public static Aoi ShrinkArea(Aoi a, double fraction, double gridX0, double gridY0, double step)
	{
		double num = Compat.Clamp(fraction, 0.01, 1.0);
		double num2 = (a.XMin + a.XMax) / 2.0;
		double num3 = (a.YMin + a.YMax) / 2.0;
		if (a.Shape == AoiShape.Circle)
		{
			return Aoi.Circle(a.CenterX, a.CenterY, Math.Max(2.0 * step, AreaFit.Snap(a.Radius * num, 0.0, step)), a.Name);
		}
		double num4 = Math.Max(step, (a.XMax - a.XMin) / 2.0 * num);
		double num5 = Math.Max(step, (a.YMax - a.YMin) / 2.0 * num);
		double num6 = AreaFit.Snap(num2 - num4, gridX0, step);
		double num7 = AreaFit.Snap(num2 + num4, gridX0, step);
		double num8 = AreaFit.Snap(num3 - num5, gridY0, step);
		double num9 = AreaFit.Snap(num3 + num5, gridY0, step);
		if (num7 - num6 < 2.0 * step)
		{
			num7 = num6 + 2.0 * step;
		}
		if (num9 - num8 < 2.0 * step)
		{
			num9 = num8 + 2.0 * step;
		}
		return Aoi.Rect(num6, num8, num7, num9, a.Name);
	}
}
