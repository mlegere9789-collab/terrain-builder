using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Sun;

/// <summary>What the document and the settings tell about the place.</summary>
public sealed class SiteInputs
{
	public SunOptions Options { get; set; } = new SunOptions();
	/// <summary>True when the Rhino document has an Earth anchor point with a location.</summary>
	public bool AnchorSet { get; set; }
	public double AnchorLatitude { get; set; }
	public double AnchorLongitude { get; set; }
	public double AnchorElevationM { get; set; }
	/// <summary>The model-north vector of the Earth anchor (x, y).</summary>
	public double AnchorNorthX { get; set; }
	public double AnchorNorthY { get; set; } = 1.0;
	/// <summary>True when a Terrain Builder model stamped its source CRS and origin into the document.</summary>
	public bool HasStamp { get; set; }
	public string StampCrs { get; set; } = "";
	public double StampOriginX { get; set; }
	public double StampOriginY { get; set; }
	public double StampRotationDeg { get; set; }
	/// <summary>A zone named in the document text (Terra.Sun.TimeZone, or Terra.Site.TimeZone from the site data), or empty.</summary>
	public string DocumentTimeZone { get; set; } = "";
}

/// <summary>Where a piece of the site came from.</summary>
public enum SiteSource
{
	Settings,
	EarthAnchor,
	TerrainModel,
	Assumed,
	Nearest,
	Longitude,
	Document,
}

/// <summary>The place, the time zone and the direction of north of a sun study, with the messages that explain how they were found.</summary>
public sealed class SunSite
{
	public Observer Observer { get; internal set; }
	public ZoneInfo Zone { get; internal set; }
	public SunFrame Frame { get; internal set; }
	public SiteSource PlaceSource { get; internal set; }
	public SiteSource ZoneSource { get; internal set; }
	public SiteSource NorthSource { get; internal set; }
	public IReadOnlyList<Msg> Messages { get; internal set; } = new List<Msg>();
	/// <summary>The blocking message, or null when the site is usable.</summary>
	public Msg Error { get; internal set; }
	public bool Ok => (object)Error == null;
}

/// <summary>Decides the place, zone and north for a sun study from the settings, the Rhino Earth anchor and a Terrain Builder model, in that order of trust for each manual choice.</summary>
public static class SunSiteResolver
{
	public static SunSite Resolve(SiteInputs i)
	{
		SunOptions o = i.Options;
		var msgs = new List<Msg>();
		var site = new SunSite();
		double lat, lon, elev = 0.0;
		if (o.PlaceMode == SunPlaceMode.Manual)
		{
			if (double.IsNaN(o.Latitude) || double.IsNaN(o.Longitude) || Math.Abs(o.Latitude) > 90.0 || Math.Abs(o.Longitude) > 180.0)
			{
				site.Error = SunMessages.E1104();
				site.Messages = msgs;
				return site;
			}
			lat = o.Latitude;
			lon = o.Longitude;
			elev = o.ElevationM;
			site.PlaceSource = SiteSource.Settings;
		}
		else if (i.AnchorSet)
		{
			lat = i.AnchorLatitude;
			lon = i.AnchorLongitude;
			elev = i.AnchorElevationM;
			site.PlaceSource = SiteSource.EarthAnchor;
		}
		else if (i.HasStamp && TryStampPlace(i, out lat, out lon))
		{
			site.PlaceSource = SiteSource.TerrainModel;
		}
		else
		{
			site.Error = SunMessages.E1104();
			site.Messages = msgs;
			return site;
		}
		if (Math.Abs(lat) > 90.0 || double.IsNaN(lat) || double.IsNaN(lon))
		{
			site.Error = SunMessages.E1104();
			site.Messages = msgs;
			return site;
		}
		site.Observer = new Observer(lat, lon, elev);
		// time zone: the setting, else the document text, else the nearest known place, else the longitude
		string named = !string.IsNullOrWhiteSpace(o.TimeZone) ? o.TimeZone : i.DocumentTimeZone;
		ZoneChoice zc = TimeZoneDb.Choose(site.Observer.Latitude, site.Observer.Longitude, named);
		if (zc.Kind == ZoneChoiceKind.Named)
		{
			site.ZoneSource = !string.IsNullOrWhiteSpace(o.TimeZone) ? SiteSource.Settings : SiteSource.Document;
		}
		else if (!string.IsNullOrWhiteSpace(named))
		{
			// a name that is not a zone: fall back to the nearest and tell
			site.ZoneSource = zc.FromPlace ? SiteSource.Nearest : SiteSource.Longitude;
		}
		else
		{
			site.ZoneSource = zc.FromPlace ? SiteSource.Nearest : SiteSource.Longitude;
		}
		site.Zone = zc.Zone;
		if (zc.Kind == ZoneChoiceKind.Boundary && !zc.Confident)
		{
			msgs.Add(SunMessages.W1220(zc.Zone.Id, zc.BorderKm));
		}
		else if (zc.Kind == ZoneChoiceKind.NearestZone && !zc.Confident)
		{
			msgs.Add(SunMessages.W1100(zc.Zone.Id, zc.DistanceKm));
		}
		else if (zc.Kind == ZoneChoiceKind.LongitudeOffset)
		{
			msgs.Add(SunMessages.W1101(zc.Zone.Id));
		}
		else if (!string.IsNullOrWhiteSpace(named) && zc.Kind != ZoneChoiceKind.Named)
		{
			msgs.Add(SunMessages.W1100(zc.Zone.Id, zc.DistanceKm));
		}
		// north
		if (o.NorthMode == SunNorthMode.Manual)
		{
			site.Frame = new SunFrame(o.NorthAngleDeg);
			site.NorthSource = SiteSource.Settings;
		}
		else if (i.AnchorSet)
		{
			site.Frame = SunFrame.FromModelNorth(i.AnchorNorthX, i.AnchorNorthY);
			site.NorthSource = SiteSource.EarthAnchor;
		}
		else if (i.HasStamp && TryStampNorth(i, out SunFrame f))
		{
			site.Frame = f;
			site.NorthSource = SiteSource.TerrainModel;
		}
		else
		{
			site.Frame = new SunFrame(0.0);
			site.NorthSource = SiteSource.Assumed;
			msgs.Add(SunMessages.W1106());
		}
		site.Messages = msgs;
		return site;
	}

	private static bool TryStampPlace(SiteInputs i, out double lat, out double lon)
	{
		lat = lon = 0;
		try
		{
			var ll = Terra.Geodesy.ModelCrs.ToLonLat(i.StampCrs, i.StampOriginX, i.StampOriginY);
			lon = ll.Lon;
			lat = ll.Lat;
			return !double.IsNaN(lat) && !double.IsNaN(lon) && Math.Abs(lat) <= 90.0;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static bool TryStampNorth(SiteInputs i, out SunFrame frame)
	{
		frame = new SunFrame(0.0);
		try
		{
			frame = SunFrame.FromCrs(i.StampCrs, i.StampOriginX, i.StampOriginY, i.StampRotationDeg);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}
}
