using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.AnyPlace;

/// <summary>What a provider supplies.</summary>
[Flags]
public enum ProviderKind
{
	None = 0,
	/// <summary>Point clouds (LAS/LAZ/COPC/EPT).</summary>
	Lidar = 1,
	/// <summary>Elevation rasters (terrain or surface models).</summary>
	Dem = 2,
	/// <summary>Aerial or satellite images.</summary>
	Imagery = 4,
	/// <summary>Building footprints or 3D buildings.</summary>
	Buildings = 8
}

/// <summary>How the tiles of a provider are found.</summary>
public enum AccessKind
{
	/// <summary>A STAC API searched with a bounding box (swisstopo, Natural Resources Canada, ...).</summary>
	Stac,
	/// <summary>A static STAC catalogue walked from its root (LINZ New Zealand).</summary>
	StaticStac,
	/// <summary>Regular tiles named from their coordinates in a projected grid; names computed offline.</summary>
	Grid,
	/// <summary>Tiles of 1 or more whole degrees named from their corner (SRTM, Copernicus, 3DEP 1/3 arc-second ...).</summary>
	DegreeGrid,
	/// <summary>A published file list or tile index (directory XML, GeoJSON, CSV, WFS) that is read and filtered.</summary>
	Index,
	/// <summary>A web coverage service: the area is cut into requests (PDOK AHN, IGN, Poland ...).</summary>
	Wcs,
	/// <summary>The USGS National Map products API.</summary>
	Tnm,
	/// <summary>Slippy-map tiles z/x/y.</summary>
	Xyz,
	/// <summary>One web request returns the whole box (address template with west, south, east, north).</summary>
	BoxRequest,
	/// <summary>A web portal without a machine interface: the plug-in shows the page and reads the files you download.</summary>
	Portal
}

/// <summary>Description of one data source. Immutable; loaded from the embedded providers.json.</summary>
public sealed class Provider
{
	public string Id { get; set; } = "";

	public string Name { get; set; } = "";

	public string NameFr { get; set; } = "";

	/// <summary>ISO 3166 alpha-2 codes, or "XX" for world-wide.</summary>
	public string[] Countries { get; set; } = new string[0];

	/// <summary>Coverage west, south, east, north in degrees (west greater than east crosses the antimeridian).</summary>
	public double[] Bbox { get; set; } = new double[] { -180, -90, 180, 90 };

	public string[] Kinds { get; set; } = new string[0];

	/// <summary>
	/// Other kinds of data the provider offers that are not one of the four <see cref="ProviderKind"/> values (flood hazard, boundaries, soils, hydrography ...): short words from <see cref="ProviderTopics"/>.
	/// A provider with topics and no kind is listed under "More data for this place", never under a kind.
	/// </summary>
	public string[] Topics { get; set; } = new string[0];

	/// <summary>
	/// ISO 3166-2 code of the region (a state of the United States, "US-MA") the record covers; empty = the whole of its countries. A regional record is listed only for places inside the region
	/// (tested against the region's outline, see <see cref="RegionLocator"/>, not only against the bounding box) and ahead of the national and world-wide ones.
	/// </summary>
	public string Region { get; set; } = "";

	public string Access { get; set; } = "Portal";

	public string Endpoint { get; set; } = "";

	public Dictionary<string, string> Params { get; set; } = new Dictionary<string, string>();

	/// <summary>Native horizontal coordinate system of the files (authority code); empty when it varies by tile.</summary>
	public string Crs { get; set; } = "";

	public string VerticalDatum { get; set; } = "";

	/// <summary>Ground sample distance or point spacing in metres (0 = not applicable).</summary>
	public double ResolutionM { get; set; }

	public string Format { get; set; } = "";

	public string Licence { get; set; } = "";

	public string LicenceUrl { get; set; } = "";

	/// <summary>The credit line to print (provenance); never replaced by another provider's.</summary>
	public string Credit { get; set; } = "";

	public string Homepage { get; set; } = "";

	/// <summary>True when an account, token or key is needed.</summary>
	public bool KeyRequired { get; set; }

	/// <summary>"terrain" (bare earth), "surface" (includes trees and buildings) or "" (not applicable / mixed). Terrain models are listed first.</summary>
	public string Model { get; set; } = "";

	/// <summary>Order among providers that are otherwise equal (lower first). World-wide sources: Copernicus GLO-30 20, SRTM 40, others 50-80.</summary>
	public int Priority { get; set; } = 50;

	public string Note { get; set; } = "";

	public string NoteFr { get; set; } = "";

	/// <summary>"" = endpoint taken from the provider's documentation, not called; otherwise a date and what was called (for example "2026-12-20 items answered").</summary>
	public string Checked { get; set; } = "";

	public GeoBox Coverage => new GeoBox(Bbox[0], Bbox[1], Bbox[2], Bbox[3]);

	public bool IsRegional => Region != null && Region.Length > 0;

	/// <summary>True when the point is inside the coverage: the bounding box and, for a regional record, the outline of its region.</summary>
	public bool Covers(double lat, double lon)
	{
		return Coverage.ContainsPoint(lat, lon) && (!IsRegional || string.Equals(RegionLocator.Locate(lat, lon), Region, StringComparison.Ordinal));
	}

	/// <summary>True when the area touches the coverage: the bounding box and, for a regional record, the region (some part of the area is inside it).</summary>
	public bool Covers(GeoBox area)
	{
		return Covers(area, IsRegional ? RegionLocator.RegionsIn(area) : null);
	}

	/// <summary>As <see cref="Covers(GeoBox)"/> with the regions of the area already known (null when the record is not regional).</summary>
	public bool Covers(GeoBox area, IReadOnlyList<string> regionsOfArea)
	{
		return Coverage.Intersects(area) && (!IsRegional || (regionsOfArea != null && regionsOfArea.Contains(Region, StringComparer.Ordinal)));
	}

	public AccessKind AccessKind
	{
		get
		{
			AccessKind k;
			return Enum.TryParse(Access, true, out k) ? k : AccessKind.Portal;
		}
	}

	public ProviderKind KindFlags
	{
		get
		{
			ProviderKind r = ProviderKind.None;
			foreach (string s in Kinds)
			{
				ProviderKind k;
				if (Enum.TryParse(s, true, out k))
				{
					r |= k;
				}
			}
			return r;
		}
	}

	public bool IsWorldWide => Countries.Any(c => c == "XX");

	public bool Supplies(ProviderKind kind)
	{
		return (KindFlags & kind) != ProviderKind.None;
	}

	public string Param(string key, string fallback = "")
	{
		string v;
		return Params != null && Params.TryGetValue(key, out v) ? v : fallback;
	}

	public override string ToString()
	{
		return Id + " (" + Name + ")";
	}
}
