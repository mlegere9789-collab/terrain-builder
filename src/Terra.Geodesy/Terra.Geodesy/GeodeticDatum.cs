using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

namespace Terra.Geodesy;

/// <summary>
/// A geodetic datum.  <see cref="ToWgs84"/> is ONE Helmert shift (what a WKT TOWGS84 or a +towgs84 gives).  Datums that come from the
/// registry also carry <see cref="Operations"/>: every EPSG shift to WGS 84 with its own area of use (F-01); then ToWgs84 is only the
/// shift that is valid at the centre of the CRS's area of use (null when none covers it), and transformations use <see cref="Resolve"/>.
/// </summary>
public sealed record GeodeticDatum(string Name, Ellipsoid Ellipsoid, double PrimeMeridianDeg = 0.0, HelmertShift? ToWgs84 = null)
{
	/// <summary>Area-aware shifts to WGS 84 (registry datums), in PROJ's order; null for datums defined by a WKT / PROJ string.</summary>
	public IReadOnlyList<DatumOperation>? Operations { get; init; }

	/// <summary>
	/// How many of <see cref="Operations"/> (from the start) are the list PROJ gives for the CRS this datum object belongs to (restricted and sorted by that CRS's area of use);
	/// the others are only used where none of those covers a point (a point outside the CRS's area of use). -1 = all of them.
	/// </summary>
	public int PrimaryOperationCount { get; init; } = -1;

	/// <summary>True when there is any shift to WGS 84 (single or area-aware).</summary>
	public bool HasShift
	{
		get
		{
			if (ToWgs84 == null)
			{
				if (Operations != null)
				{
					return Operations.Count > 0;
				}
				return false;
			}
			return true;
		}
	}

	public bool IsWgs84Compatible
	{
		get
		{
			if (Operations != null && Operations.Count > 0)
			{
				return Operations.All((DatumOperation o) => o.Shift.IsIdentity);
			}
			if (ToWgs84 != null)
			{
				return ToWgs84.IsIdentity;
			}
			return false;
		}
	}

	/// <summary>The shift that applies at this position (degrees), or null when no known operation covers it (a ballpark applies then: the latitude and longitude are kept).</summary>
	public DatumOperation? Resolve(double lonDeg, double latDeg)
	{
		return (Operations == null || Operations.Count == 0) ? null : DatumOperation.Select(Operations, lonDeg, latDeg, PrimaryOperationCount);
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
		Operations = original.Operations;
		PrimaryOperationCount = original.PrimaryOperationCount;
	}
}
