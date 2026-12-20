using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Terra.IO;

/// <summary>
/// The GeoJSON file of the footprint polygons a user draws (TerrainFootprint): RFC 7946 like every other writer of the program: positions are longitude and latitude (WGS 84), there is no <c>crs</c> member, the
/// model's coordinate system is the foreign member <c>sourceCrs</c>, and a polygon that crosses the antimeridian is cut into the parts of a <c>MultiPolygon</c>. <see cref="FootprintReader"/> reads the file back
/// (positions that are valid longitudes and latitudes are converted to the model's system).
/// </summary>
public static class FootprintGeoJson
{
	/// <summary>The FeatureCollection text of the polygons (each an x,y list of the model's coordinate system <paramref name="crs"/>); polygons with fewer than three corners are left out, <paramref name="count"/> says how many were written.</summary>
	public static string Build(string crs, IEnumerable<(string Name, double[] XY)> polygons, out int count)
	{
		GeoJsonSpace.Require(crs, GeoJsonCoordinates.Wgs84);
		StringBuilder sb = new StringBuilder("{\"type\":\"FeatureCollection\",\"name\":\"footprints\"");
		sb.Append(GeoJsonSpace.Members(crs, GeoJsonCoordinates.Wgs84));
		sb.Append(",\"features\":[");
		count = 0;
		foreach ((string name, double[] xy0) in polygons)
		{
			double[] xy = OpenRing(xy0);
			if (xy.Length < 6)
			{
				continue;
			}
			List<string> parts = GeoJsonSpace.PolygonParts(crs, GeoJsonCoordinates.Wgs84, xy, Array.Empty<double[]>());
			if (count++ > 0)
			{
				sb.Append(',');
			}
			sb.Append("{\"type\":\"Feature\",\"properties\":{\"name\":").Append(JsonSerializer.Serialize(name ?? "")).Append("},\"geometry\":");
			if (parts.Count == 1)
			{
				sb.Append("{\"type\":\"Polygon\",\"coordinates\":").Append(parts[0]).Append('}');
			}
			else
			{
				sb.Append("{\"type\":\"MultiPolygon\",\"coordinates\":[").Append(string.Join(",", parts)).Append("]}");
			}
			sb.Append('}');
		}
		return sb.Append("]}").ToString();
	}

	/// <summary>The corners of a ring without the repeated closing corner (the writer closes every ring itself).</summary>
	private static double[] OpenRing(double[] xy)
	{
		int n = xy.Length / 2;
		if (n > 1 && xy[0] == xy[2 * (n - 1)] && xy[1] == xy[2 * (n - 1) + 1])
		{
			return xy.Take(2 * (n - 1)).ToArray();
		}
		return xy.Take(2 * n).ToArray();
	}
}
