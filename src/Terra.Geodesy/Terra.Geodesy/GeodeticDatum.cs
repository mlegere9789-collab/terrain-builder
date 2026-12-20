using System.Runtime.CompilerServices;

namespace Terra.Geodesy;

public sealed record GeodeticDatum(string Name, Ellipsoid Ellipsoid, double PrimeMeridianDeg = 0.0, HelmertShift? ToWgs84 = null)
{
	public bool IsWgs84Compatible
	{
		get
		{
			if (ToWgs84 != null)
			{
				return ToWgs84.IsIdentity;
			}
			return false;
		}
	}

	public static readonly GeodeticDatum Wgs84 = new GeodeticDatum("World Geodetic System 1984", Terra.Geodesy.Ellipsoid.Wgs84, 0.0, HelmertShift.Identity);

	public static readonly GeodeticDatum Rgf93 = new GeodeticDatum("Reseau Geodesique Francais 1993", Terra.Geodesy.Ellipsoid.Grs80, 0.0, HelmertShift.Identity with
	{
		Note = "RGF93 = ETRS89 = WGS 84 within 1 m (EPSG:1671)"
	});

	public static readonly GeodeticDatum Etrs89 = new GeodeticDatum("European Terrestrial Reference System 1989", Terra.Geodesy.Ellipsoid.Grs80, 0.0, HelmertShift.Identity);

	public static readonly GeodeticDatum Ntf = new GeodeticDatum("Nouvelle Triangulation Francaise", Terra.Geodesy.Ellipsoid.Clarke1880Ign, 0.0, new HelmertShift(-168.0, -60.0, 320.0, 0.0, 0.0, 0.0, 0.0, "EPSG:1193 NTF to WGS 84 (1): 3-parameter geocentric translation, accuracy about 2 m; for decimetre accuracy use IGN's grid gr3df97a", 2.0));

	public static readonly GeodeticDatum NtfParis = Ntf with
	{
		Name = "Nouvelle Triangulation Francaise (Paris)",
		PrimeMeridianDeg = 2.337229166666667
	};

	[CompilerGenerated]
	private GeodeticDatum(GeodeticDatum original)
	{
		Name = original.Name;
		Ellipsoid = original.Ellipsoid;
		PrimeMeridianDeg = original.PrimeMeridianDeg;
		ToWgs84 = original.ToWgs84;
	}
}
