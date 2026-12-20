namespace Terra.Geodesy;

internal sealed class ProjNode : HNode
{
	private readonly ProjectedCrs _p;

	private readonly bool _swap;

	private readonly string _dirs;

	public override GeodeticDatum Datum => _p.Datum;

	public override bool Is3D => false;

	public ProjNode(ProjectedCrs p, bool authority)
	{
		_p = p;
		_swap = !authority && AxisMapping.NeedsSwap(p.AxisDirections);
		_dirs = (_swap ? new string(new char[2]
		{
			p.AxisDirections[1],
			p.AxisDirections[0]
		}) : p.AxisDirections);
	}

	public override void ToGeodetic(ref double x, ref double y, ref double z, out double lon, out double lat, out double h)
	{
		AxisMapping.ToEN(_dirs, x, y, out var e, out var n);
		_p.Projection.Inverse(e * _p.UnitToMetre, n * _p.UnitToMetre, out lon, out lat);
		h = z;
	}

	public override void FromGeodetic(double lon, double lat, double z, out double x, out double y, out double zOut)
	{
		_p.Projection.Forward(lon, lat, out var x2, out var y2);
		AxisMapping.FromEN(_dirs, x2 / _p.UnitToMetre, y2 / _p.UnitToMetre, out x, out y);
		zOut = z;
	}

	public override string Describe(bool source)
	{
		return $"{(source ? "inverse" : "forward")} {_p.Projection.Method} ({_p.Id} {_p.Name})";
	}
}
