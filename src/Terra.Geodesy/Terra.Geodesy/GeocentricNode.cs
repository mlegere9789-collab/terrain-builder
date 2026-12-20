namespace Terra.Geodesy;

internal sealed class GeocentricNode : HNode
{
	private readonly GeocentricCrs _c;

	public override GeodeticDatum Datum => _c.Datum;

	public override bool Is3D => true;

	public GeocentricNode(GeocentricCrs c)
	{
		_c = c;
	}

	public override void ToGeodetic(ref double x, ref double y, ref double z, out double lon, out double lat, out double h)
	{
		_c.Datum.Ellipsoid.ToGeodetic(x, y, z, out lon, out lat, out h);
	}

	public override void FromGeodetic(double lon, double lat, double z, out double x, out double y, out double zOut)
	{
		_c.Datum.Ellipsoid.ToCartesian(lon, lat, double.IsNaN(z) ? 0.0 : z, out x, out y, out zOut);
	}

	public override string Describe(bool source)
	{
		return (source ? "from" : "to") + " geocentric " + _c.Name;
	}
}
