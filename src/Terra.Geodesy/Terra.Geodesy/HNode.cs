namespace Terra.Geodesy;

internal abstract class HNode
{
	public abstract GeodeticDatum Datum { get; }

	public abstract bool Is3D { get; }

	public abstract void ToGeodetic(ref double x, ref double y, ref double z, out double lon, out double lat, out double h);

	public abstract void FromGeodetic(double lon, double lat, double z, out double x, out double y, out double zOut);

	public abstract string Describe(bool source);

	public static HNode For(ICrs crs, bool authority)
	{
		if (!(crs is GeographicCrs g))
		{
			if (!(crs is ProjectedCrs p))
			{
				if (!(crs is GeocentricCrs c))
				{
					if (!(crs is LocalCrs l))
					{
						if (!(crs is CompoundCrs compoundCrs))
						{
							if (crs is VerticalCrs)
							{
								throw new CrsException("A vertical CRS has no horizontal position: use it in a compound CRS or with CrsTransformer's height API.");
							}
							throw new CrsException("Unsupported CRS type " + crs.GetType().Name);
						}
						return For(compoundCrs.Horizontal, authority);
					}
					return new LocalNode(l, authority);
				}
				return new GeocentricNode(c);
			}
			return new ProjNode(p, authority);
		}
		return new GeoNode(g, authority);
	}
}
