namespace Terra.Core;

/// <summary>Where the work is: the place the user named and the choices made from the data finder. Nothing here is a country default.</summary>
public sealed class PlaceOptions
{
	/// <summary>The position of the place in degrees, "latitude, longitude" (WGS 84); empty until a place was chosen.</summary>
	public string Position { get; set; } = "";

	/// <summary>What the person typed, shown again in the panel.</summary>
	public string Text { get; set; } = "";

	/// <summary>Side of the square area around the place, in metres.</summary>
	public double AreaSide { get; set; } = 500.0;

	/// <summary>Coordinate system the user named for the model (an EPSG code, WKT or PROJ text); empty = none named (the data's own is used, or error E201).</summary>
	public string Crs { get; set; } = "";

	public string LidarSource { get; set; } = "";

	public string ElevationSource { get; set; } = "";

	public string BuildingsSource { get; set; } = "";

	public string ImagerySource { get; set; } = "";
}
