using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Terra.IO.Imaging;

internal static class Gmljp2
{
	public static GeoTags? Parse(string xml)
	{
		if (!xml.Contains("gml", StringComparison.OrdinalIgnoreCase) || !xml.Contains("origin", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		GeoTags geoTags = new GeoTags();
		Match match = Regex.Match(xml, "srsName\\s*=\\s*\"[^\"]*?(?:EPSG[:/]+(?:\\d+\\.?\\d*[:/]+)?|EPSG::)(\\d+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		int num = (match.Success ? int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture) : 0);
		Match match2 = Regex.Match(xml, "<(?:\\w+:)?origin[^>]*>.*?<(?:\\w+:)?pos[^>]*>\\s*([^<]+?)\\s*</", RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant);
		MatchCollection matchCollection = Regex.Matches(xml, "<(?:\\w+:)?offsetVector[^>]*>\\s*([^<]+?)\\s*</", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
		if (!match2.Success || matchCollection.Count < 2)
		{
			return null;
		}
		double[] array = P(match2.Groups[1].Value);
		double[] v2 = P(matchCollection[0].Groups[1].Value);
		double[] v3 = P(matchCollection[1].Groups[1].Value);
		bool flag = ((num == 4171 || num == 4258 || num == 4326) ? true : false);
		bool latFirst = flag;
		double num2 = (latFirst ? array[1] : array[0]);
		double num3 = (latFirst ? array[0] : array[1]);
		double[] array2 = V(v2);
		double[] array3 = V(v3);
		geoTags.Transformation = new double[16]
		{
			array2[0],
			array3[0],
			0.0,
			num2,
			array2[1],
			array3[1],
			0.0,
			num3,
			0.0,
			0.0,
			0.0,
			0.0,
			0.0,
			0.0,
			0.0,
			1.0
		};
		geoTags.PixelIsPoint = true;
		geoTags.RasterTypeKnown = true;
		if (num != 0)
		{
			if (latFirst)
			{
				geoTags.GeographicEpsg = num;
			}
			else
			{
				geoTags.ProjectedEpsg = num;
			}
		}
		return geoTags;
		static double[] P(string s)
		{
			return (from v in s.Split(new char[4] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
				select double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
		}
		double[] V(double[] v)
		{
			if (latFirst)
			{
				return new double[2]
				{
					v[1],
					v[0]
				};
			}
			return new double[2]
			{
				v[0],
				v[1]
			};
		}
	}
}
