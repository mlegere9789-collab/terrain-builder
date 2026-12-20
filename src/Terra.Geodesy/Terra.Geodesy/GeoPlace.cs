using System;

namespace Terra.Geodesy;

public sealed record GeoPlace(string Name, double Lat, double Lon, string Kind, double Importance, double[]? BoundingBoxSnwe, string Attribution)
{
	public LocationFix ToFix()
	{
		LocationFix locationFix = LocationParser.Parse(FormattableString.Invariant($"{Lat:R}, {Lon:R}"));
		return locationFix with
		{
			Format = "place search",
			Description = Name + ": " + locationFix.Description
		};
	}
}
