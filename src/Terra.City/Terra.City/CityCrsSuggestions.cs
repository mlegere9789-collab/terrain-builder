using System.Collections.Generic;
using Terra.Geodesy;

namespace Terra.City;

/// <summary>
/// The coordinate systems the city window offers for a point cloud whose files name none. They are suggestions only: the person still chooses one, and nothing is applied or assumed.
/// The order is: the system already named for the model, then the UTM zone of the place written in the job, or, when there is none, of the document's Earth anchor point.
/// </summary>
public static class CityCrsSuggestions
{
	/// <param name="namedCrs">The coordinate system already named for the model (may be empty).</param>
	/// <param name="position">The place of the job as the person typed it (a name is not read here; coordinates are).</param>
	/// <param name="anchorLatitude">Latitude of the document's Earth anchor point, 0 when it was never set.</param>
	/// <param name="anchorLongitude">Longitude of the document's Earth anchor point, 0 when it was never set.</param>
	public static List<string> For(string namedCrs, string position, double anchorLatitude, double anchorLongitude)
	{
		List<string> list = new List<string>();
		if (!string.IsNullOrWhiteSpace(namedCrs))
		{
			list.Add(namedCrs.Trim());
		}
		double lat = double.NaN;
		double lon = double.NaN;
		if (LocationParser.TryParse(position ?? "", out LocationFix fix, out string _, ""))
		{
			lat = fix.Lat;
			lon = fix.Lon;
		}
		else if (anchorLatitude != 0.0 || anchorLongitude != 0.0)
		{
			lat = anchorLatitude;
			lon = anchorLongitude;
		}
		if (!double.IsNaN(lat) && !double.IsNaN(lon) && lat >= -90.0 && lat <= 90.0 && lon >= -180.0 && lon <= 180.0)
		{
			string utm = LocationParser.AutoUtmId(lat, lon);
			if (!list.Contains(utm))
			{
				list.Add(utm);
			}
		}
		return list;
	}
}
