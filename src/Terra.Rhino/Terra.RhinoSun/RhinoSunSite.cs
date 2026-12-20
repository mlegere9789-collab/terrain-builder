using System;
using System.Text.Json;
using Rhino;
using Rhino.DocObjects;
using Terra.Core;
using Terra.Sun;

namespace Terra.RhinoSun;

/// <summary>Reads the place, north and zone facts out of a Rhino document (compile-only shell: the decisions are made by SunSiteResolver).</summary>
public static class RhinoSunSite
{
	public const string ZoneKey = "Terra.Sun.TimeZone";
	public const string SiteZoneKey = "Terra.Site.TimeZone";

	public static SiteInputs Read(RhinoDoc doc, SunOptions options)
	{
		var i = new SiteInputs { Options = options };
		try
		{
			EarthAnchorPoint a = doc.EarthAnchorPoint;
			if (a != null && a.EarthLocationIsSet())
			{
				i.AnchorSet = true;
				i.AnchorLatitude = a.EarthBasepointLatitude;
				i.AnchorLongitude = a.EarthBasepointLongitude;
				i.AnchorElevationM = a.EarthBasepointElevation; // metres, as RhinoCommon documents it
				i.AnchorNorthX = a.ModelNorth.X;
				i.AnchorNorthY = a.ModelNorth.Y;
			}
		}
		catch (Exception ex) when (ex is InvalidOperationException || ex is NullReferenceException)
		{
			i.AnchorSet = false;
		}
		string crs = Get(doc, "Terra.SourceCrs");
		string transform = Get(doc, "Terra.Transform");
		if (!string.IsNullOrWhiteSpace(crs) && !string.IsNullOrWhiteSpace(transform))
		{
			try
			{
				ModelTransform t = JsonSerializer.Deserialize<ModelTransform>(transform);
				if (t != null)
				{
					i.HasStamp = true;
					i.StampCrs = crs.Trim().Length > 0 && char.IsDigit(crs.Trim()[0]) ? "EPSG:" + crs.Trim() : crs.Trim();
					i.StampOriginX = t.OriginX;
					i.StampOriginY = t.OriginY;
					i.StampRotationDeg = t.RotationDeg;
				}
			}
			catch (JsonException)
			{
				i.HasStamp = false;
			}
		}
		string zone = Get(doc, ZoneKey);
		if (string.IsNullOrWhiteSpace(zone))
		{
			zone = Get(doc, SiteZoneKey);
		}
		i.DocumentTimeZone = zone ?? "";
		return i;
	}

	private static string Get(RhinoDoc doc, string key)
	{
		try
		{
			return doc.Strings.GetValue(key);
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}
}
