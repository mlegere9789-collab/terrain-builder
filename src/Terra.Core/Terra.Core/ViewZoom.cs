using System;
using System.Collections.Generic;

namespace Terra.Core;

public static class ViewZoom
{
	public const double MarginFraction = 0.05;

	public static Box3? ZoomBox(IEnumerable<Box3> boxes, double minMargin = 1.0)
	{
		Box3? box = null;
		foreach (Box3 box2 in boxes)
		{
			if (box2.IsFinite)
			{
				box = ((!box.HasValue) ? box2 : box.Value.Union(box2));
			}
		}
		if (!box.HasValue)
		{
			return null;
		}
		Box3 value = box.Value;
		double num = Math.Max((Compat.IsFinite(minMargin) && minMargin > 0.0) ? minMargin : 0.0, 0.05 * Math.Max(value.X1 - value.X0, value.Y1 - value.Y0));
		return new Box3(value.X0 - num, value.Y0 - num, value.Z0 - num, value.X1 + num, value.Y1 + num, value.Z1 + num);
	}

	public static bool ShouldZoom(bool settingOn, bool scripted)
	{
		if (settingOn)
		{
			return !scripted;
		}
		return false;
	}
}
