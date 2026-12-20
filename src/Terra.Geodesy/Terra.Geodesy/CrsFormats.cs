using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.Geodesy;

public static class CrsFormats
{
	private static string N(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	private static void Ellipsoid(StringBuilder sb, Ellipsoid e)
	{
		if (e.IsSphere)
		{
			sb.Append(" +R=").Append(N(e.A));
		}
		else
		{
			sb.Append(" +a=").Append(N(e.A)).Append(" +rf=")
				.Append(N(e.InvF));
		}
	}

	private static void Datum(StringBuilder sb, GeodeticDatum d)
	{
		Ellipsoid(sb, d.Ellipsoid);
		if (d.PrimeMeridianDeg != 0.0)
		{
			sb.Append(" +pm=").Append(N(d.PrimeMeridianDeg));
		}
		HelmertShift toWgs = d.ToWgs84;
		if ((object)toWgs != null)
		{
			if (toWgs.IsIdentity)
			{
				sb.Append(" +towgs84=0,0,0");
				return;
			}
			sb.Append(" +towgs84=").Append(string.Join(",", new double[7] { toWgs.Tx, toWgs.Ty, toWgs.Tz, toWgs.Rx, toWgs.Ry, toWgs.Rz, toWgs.Ds }.Select(N)));
		}
	}

	public static string ToProjString(ICrs crs)
	{
		StringBuilder stringBuilder = new StringBuilder();
		if (!(crs is GeographicCrs geographicCrs))
		{
			if (!(crs is GeocentricCrs geocentricCrs))
			{
				if (!(crs is ProjectedCrs projectedCrs))
				{
					if (!(crs is CompoundCrs compoundCrs))
					{
						if (crs is VerticalCrs verticalCrs)
						{
							return "+vto_meter=" + N(verticalCrs.UnitToMetre);
						}
						throw new CrsException("A local engineering CRS has no PROJ string; export its parent and the affine matrix.");
					}
					return ToProjString(compoundCrs.Horizontal) + " +vto_meter=" + N(compoundCrs.Vertical.UnitToMetre);
				}
				Projection projection = projectedCrs.Projection;
				string method = projection.Method;
				stringBuilder.Append("+proj=").Append(method);
				GeodeticDatum datum = projectedCrs.Datum;
				double primeMeridianDeg = datum.PrimeMeridianDeg;
				foreach (KeyValuePair<string, double> item in projection.Parameters.OrderBy<KeyValuePair<string, double>, string>((KeyValuePair<string, double> k) => k.Key, StringComparer.Ordinal))
				{
					string key = item.Key;
					if ((!(key == "x_0") && !(key == "y_0")) || 1 == 0)
					{
						double num = item.Value;
						bool flag = primeMeridianDeg != 0.0;
						if (flag)
						{
							key = item.Key;
							bool flag2 = ((key == "lon_0" || key == "lonc") ? true : false);
							flag = flag2;
						}
						if (flag)
						{
							num -= primeMeridianDeg;
						}
						switch (item.Key)
						{
						case "south":
						case "no_uoff":
						case "no_off":
						case "R_A":
							flag = true;
							break;
						default:
							flag = false;
							break;
						}
						if (flag)
						{
							stringBuilder.Append(" +").Append(item.Key);
						}
						else
						{
							stringBuilder.Append(" +").Append(item.Key).Append('=')
								.Append(N(num));
						}
					}
				}
				stringBuilder.Append(" +x_0=").Append(N(projection.X0)).Append(" +y_0=")
					.Append(N(projection.Y0));
				double? sphereRadius = projectedCrs.SphereRadius;
				if (sphereRadius.HasValue)
				{
					double valueOrDefault = sphereRadius.GetValueOrDefault();
					stringBuilder.Append(" +R=").Append(N(valueOrDefault));
				}
				else
				{
					Ellipsoid(stringBuilder, projection.Ellipsoid);
				}
				if (primeMeridianDeg != 0.0)
				{
					stringBuilder.Append(" +pm=").Append(N(primeMeridianDeg));
				}
				if (projectedCrs.SphereRadius.HasValue)
				{
					stringBuilder.Append(" +nadgrids=@null");
				}
				else
				{
					HelmertShift toWgs = datum.ToWgs84;
					if ((object)toWgs != null)
					{
						stringBuilder.Append(toWgs.IsIdentity ? " +towgs84=0,0,0" : (" +towgs84=" + string.Join(",", new double[7] { toWgs.Tx, toWgs.Ty, toWgs.Tz, toWgs.Rx, toWgs.Ry, toWgs.Rz, toWgs.Ds }.Select(N))));
					}
				}
				if (projectedCrs.UnitToMetre != 1.0)
				{
					stringBuilder.Append(" +to_meter=").Append(N(projectedCrs.UnitToMetre));
				}
				else
				{
					stringBuilder.Append(" +units=m");
				}
				if (projectedCrs.AxisDirections != "EN")
				{
					stringBuilder.Append(" +axis=").Append(projectedCrs.AxisDirections.ToLowerInvariant()).Append('u');
				}
				stringBuilder.Append(" +no_defs");
			}
			else
			{
				stringBuilder.Append("+proj=geocent");
				Datum(stringBuilder, geocentricCrs.Datum);
				stringBuilder.Append(" +units=m +no_defs");
			}
		}
		else
		{
			stringBuilder.Append("+proj=longlat");
			Datum(stringBuilder, geographicCrs.Datum);
			stringBuilder.Append(" +no_defs");
		}
		return stringBuilder.ToString();
	}
}
