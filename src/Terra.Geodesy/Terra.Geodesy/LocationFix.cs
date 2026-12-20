using System.Collections.Generic;
using Terra.Core;

namespace Terra.Geodesy;

public sealed record LocationFix(double Lat, double Lon, double X, double Y, string Format, string Description, IReadOnlyList<string> Notes)
{
	public bool InMetropolitanFrance
	{
		get
		{
			double x = X;
			if (x >= 90000.0 && x <= 1300000.0)
			{
				x = Y;
				if (x >= 6040000.0)
				{
					return x <= 7130000.0;
				}
				return false;
			}
			return false;
		}
	}

	public Aoi ToAoi(double widthM, double heightM, string name = "AOI")
	{
		return Aoi.Rect(X - widthM / 2.0, Y - heightM / 2.0, X + widthM / 2.0, Y + heightM / 2.0, name);
	}
}
