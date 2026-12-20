using System;
using System.Drawing;

namespace Terra.RhinoBuild;

public static class DeviationMap
{
	public static Color Color(double diff, double scale)
	{
		if (!(diff <= 0.0))
		{
			return System.Drawing.Color.FromArgb((int)Math.Min(255.0, 40.0 + 215.0 * Math.Min(1.0, diff / scale)), (int)Math.Max(0.0, 80.0 - 80.0 * Math.Min(1.0, diff / scale)), (int)Math.Max(0.0, 200.0 - 200.0 * Math.Min(1.0, diff / scale)));
		}
		return System.Drawing.Color.FromArgb(40, 80, 200);
	}
}
