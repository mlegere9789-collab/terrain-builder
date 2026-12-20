using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Terra.Geodesy;

public static class CrsWkt
{
	public const string Lambert93 = "PROJCS[\"RGF93_v1_Lambert_93\",GEOGCS[\"GCS_RGF_1993_v1\",DATUM[\"D_RGF_1993_v1\",SPHEROID[\"GRS_1980\",6378137.0,298.257222101]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic\"],PARAMETER[\"false_easting\",700000.0],PARAMETER[\"false_northing\",6600000.0],PARAMETER[\"central_meridian\",3.0],PARAMETER[\"standard_parallel_1\",49.0],PARAMETER[\"standard_parallel_2\",44.0],PARAMETER[\"latitude_of_origin\",46.5],UNIT[\"Meter\",1.0]]";

	private static string N(double v)
	{
		return v.ToString("R", CultureInfo.InvariantCulture);
	}

	private static string Safe(string s)
	{
		return new string(s.Select((char ch) => (!char.IsLetterOrDigit(ch)) ? '_' : ch).ToArray()).Trim('_');
	}

	private static string Geogcs(GeographicCrs g)
	{
		return $"GEOGCS[\"GCS_{Safe(g.Name)}\",DATUM[\"D_{Safe(g.Datum.Name)}\",SPHEROID[\"{Safe(g.Datum.Ellipsoid.Name)}\",{N(g.Datum.Ellipsoid.A)},{N(g.Datum.Ellipsoid.InvF)}]],PRIMEM[\"Greenwich\",{N(g.Datum.PrimeMeridianDeg)}],UNIT[\"Degree\",0.0174532925199433]]";
	}

	public static bool IsResolvable(string crsId)
	{
		bool flag = ModelCrs.IsLambert93(crsId);
		if (!flag)
		{
			ICrs crs = ModelCrs.TryResolve(crsId);
			bool flag2 = ((crs is GeographicCrs || crs is ProjectedCrs || crs is CompoundCrs) ? true : false);
			flag = flag2;
		}
		return flag;
	}

	public static string ToEsriWkt(string crsId)
	{
		if (ModelCrs.IsLambert93(crsId))
		{
			return "PROJCS[\"RGF93_v1_Lambert_93\",GEOGCS[\"GCS_RGF_1993_v1\",DATUM[\"D_RGF_1993_v1\",SPHEROID[\"GRS_1980\",6378137.0,298.257222101]],PRIMEM[\"Greenwich\",0.0],UNIT[\"Degree\",0.0174532925199433]],PROJECTION[\"Lambert_Conformal_Conic\"],PARAMETER[\"false_easting\",700000.0],PARAMETER[\"false_northing\",6600000.0],PARAMETER[\"central_meridian\",3.0],PARAMETER[\"standard_parallel_1\",49.0],PARAMETER[\"standard_parallel_2\",44.0],PARAMETER[\"latitude_of_origin\",46.5],UNIT[\"Meter\",1.0]]";
		}
		ICrs crs = ModelCrs.TryResolve(crsId);
		if (crs is CompoundCrs compoundCrs)
		{
			crs = compoundCrs.Horizontal;
		}
		Projection pr;
		if (!(crs is GeographicCrs g))
		{
			if (crs is ProjectedCrs projectedCrs)
			{
				pr = projectedCrs.Projection;
				StringBuilder stringBuilder = new StringBuilder($"PROJCS[\"{Safe(projectedCrs.Name)}\",{Geogcs(projectedCrs.Base)},");
				string value = ((projectedCrs.UnitToMetre == 1.0) ? "UNIT[\"Meter\",1.0]" : ("UNIT[\"Unit\"," + N(projectedCrs.UnitToMetre) + "]"));
				string method = pr.Method;
				StringBuilder stringBuilder2;
				StringBuilder.AppendInterpolatedStringHandler handler;
				if ((method == "utm" || method == "tmerc") ? true : false)
				{
					double value2;
					double v = ((pr.Method == "utm") ? 0.9996 : (pr.Parameters.TryGetValue("k_0", out value2) ? value2 : P("k", 1.0)));
					stringBuilder2 = stringBuilder;
					StringBuilder stringBuilder3 = stringBuilder2;
					handler = new StringBuilder.AppendInterpolatedStringHandler(183, 6, stringBuilder2);
					handler.AppendLiteral("PROJECTION[\"Transverse_Mercator\"],PARAMETER[\"False_Easting\",");
					handler.AppendFormatted(N(pr.X0));
					handler.AppendLiteral("],PARAMETER[\"False_Northing\",");
					handler.AppendFormatted(N(pr.Y0));
					handler.AppendLiteral("],PARAMETER[\"Central_Meridian\",");
					handler.AppendFormatted(N(pr.Lon0 * 180.0 / Math.PI));
					handler.AppendLiteral("],PARAMETER[\"Scale_Factor\",");
					handler.AppendFormatted(N(v));
					handler.AppendLiteral("],PARAMETER[\"Latitude_Of_Origin\",");
					handler.AppendFormatted(N(P("lat_0")));
					handler.AppendLiteral("],");
					handler.AppendFormatted(value);
					handler.AppendLiteral("]");
					stringBuilder3.Append(ref handler);
					return stringBuilder.ToString();
				}
				if (!(pr.Method == "lcc") || !pr.Parameters.ContainsKey("lat_1"))
				{
					return $"PROJCS[\"{Safe(projectedCrs.Name)}\",{Geogcs(projectedCrs.Base)},PROJECTION[\"{Safe(pr.Method)}\"],{value},AUTHORITY[\"{(crsId.Contains(':') ? crsId.Split(':')[0] : "EPSG")}\",\"{(crsId.Contains(':') ? crsId.Split(':')[1] : crsId)}\"]]";
				}
				stringBuilder2 = stringBuilder;
				StringBuilder stringBuilder4 = stringBuilder2;
				handler = new StringBuilder.AppendInterpolatedStringHandler(228, 7, stringBuilder2);
				handler.AppendLiteral("PROJECTION[\"Lambert_Conformal_Conic\"],PARAMETER[\"False_Easting\",");
				handler.AppendFormatted(N(pr.X0));
				handler.AppendLiteral("],PARAMETER[\"False_Northing\",");
				handler.AppendFormatted(N(pr.Y0));
				handler.AppendLiteral("],PARAMETER[\"Central_Meridian\",");
				handler.AppendFormatted(N(pr.Lon0 * 180.0 / Math.PI));
				handler.AppendLiteral("],PARAMETER[\"Standard_Parallel_1\",");
				handler.AppendFormatted(N(P("lat_1")));
				handler.AppendLiteral("],PARAMETER[\"Standard_Parallel_2\",");
				handler.AppendFormatted(N(P("lat_2", P("lat_1"))));
				handler.AppendLiteral("],PARAMETER[\"Latitude_Of_Origin\",");
				handler.AppendFormatted(N(P("lat_0")));
				handler.AppendLiteral("],");
				handler.AppendFormatted(value);
				handler.AppendLiteral("]");
				stringBuilder4.Append(ref handler);
				return stringBuilder.ToString();
			}
			return "LOCAL_CS[\"" + Safe(crsId) + "\",UNIT[\"Meter\",1.0]]";
		}
		return Geogcs(g);
		double P(string k, double d = 0.0)
		{
			if (!pr.Parameters.TryGetValue(k, out var value3))
			{
				return d;
			}
			return value3;
		}
	}
}
