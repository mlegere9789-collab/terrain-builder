namespace Terra.Geodesy;

internal sealed class LocalNode : HNode
{
	private readonly LocalCrs _l;

	private readonly HNode _parent;

	public override GeodeticDatum Datum => _parent.Datum;

	public override bool Is3D => false;

	public LocalNode(LocalCrs l, bool authority)
	{
		_l = l;
		ICrs crs = ((l.Parent is CompoundCrs compoundCrs) ? compoundCrs.Horizontal : l.Parent);
		_parent = HNode.For(crs, authority: true);
		if (crs is ProjectedCrs projectedCrs && AxisMapping.NeedsSwap(projectedCrs.AxisDirections))
		{
			_parent = new ProjNode(projectedCrs, authority: false);
		}
	}

	public override void ToGeodetic(ref double x, ref double y, ref double z, out double lon, out double lat, out double h)
	{
		_l.ToParent(x, y, out var e, out var n);
		double z2 = z * _l.ZScale + _l.ZOffset;
		if (double.IsNaN(z))
		{
			z2 = double.NaN;
		}
		_parent.ToGeodetic(ref e, ref n, ref z2, out lon, out lat, out h);
		z = z2;
		h = z2;
	}

	public override void FromGeodetic(double lon, double lat, double z, out double x, out double y, out double zOut)
	{
		_parent.FromGeodetic(lon, lat, z, out var x2, out var y2, out var zOut2);
		_l.FromParent(x2, y2, out x, out y);
		zOut = (double.IsNaN(zOut2) ? zOut2 : ((zOut2 - _l.ZOffset) / _l.ZScale));
	}

	public override string Describe(bool source)
	{
		return $"{(source ? "from" : "to")} local system '{_l.Name}' (affine to {_parent.Describe(source: true)})";
	}
}
