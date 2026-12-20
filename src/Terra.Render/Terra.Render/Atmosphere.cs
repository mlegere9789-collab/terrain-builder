using System;
using Terra.Core;
using Terra.Sun;

namespace Terra.Render;

/// <summary>Where and when a picture is taken, as typed by a person (the same fields as the sun tools).</summary>
public sealed class PlaceRequest
{
	public double Latitude { get; set; }

	public double Longitude { get; set; }

	public double ElevationM { get; set; }

	/// <summary>IANA zone name or an offset such as UTC+05:30; empty chooses the zone of the nearest known place.</summary>
	public string TimeZone { get; set; } = "";

	/// <summary>Counter-clockwise angle in degrees from the scene +Y axis to true north.</summary>
	public double NorthAngleDeg { get; set; }

	public DateTime Local { get; set; } = new DateTime(2026, 6, 21, 12, 0, 0);

	public double Turbidity { get; set; } = 2.5;

	public double CloudCover { get; set; }

	public double GroundAlbedo { get; set; } = 0.25;

	public bool Moon { get; set; }

	public PlaceRequest Clone()
	{
		return (PlaceRequest)MemberwiseClone();
	}
}

/// <summary>The sun for a place and a moment, put into a scene.</summary>
public sealed class SunPlacing
{
	public SunSite Site { get; set; }

	public SunPosition Position { get; set; }

	public double UnixSeconds { get; set; }

	/// <summary>Unit direction to the sun in scene coordinates.</summary>
	public V3 Direction { get; set; }

	public System.Collections.Generic.List<Msg> Messages { get; } = new System.Collections.Generic.List<Msg>();

	public bool Ok => Site != null && Site.Ok;

	/// <summary>Resolves the place with the Sun module and computes the sun for the local time.</summary>
	public static SunPlacing Compute(PlaceRequest p)
	{
		SunPlacing r = new SunPlacing();
		SunOptions o = new SunOptions
		{
			PlaceMode = SunPlaceMode.Manual,
			Latitude = p.Latitude,
			Longitude = p.Longitude,
			ElevationM = p.ElevationM,
			TimeZone = p.TimeZone ?? "",
			NorthMode = SunNorthMode.Manual,
			NorthAngleDeg = p.NorthAngleDeg,
		};
		SunSite site = SunSiteResolver.Resolve(new SiteInputs { Options = o });
		r.Messages.AddRange(site.Messages);
		r.Site = site;
		if (!site.Ok)
		{
			r.Messages.Add(site.Error);
			return r;
		}
		if (p.Local.Year < 1 || p.Local.Year > 6000)
		{
			r.Site = null;
			r.Messages.Add(SunMessages.E1108(p.Local.Year));
			return r;
		}
		long unix = site.Zone.ToUnix(p.Local);
		r.UnixSeconds = unix;
		r.Position = Solar.At(site.Observer, unix);
		Vec3 d = site.Frame.SunDirection(r.Position);
		r.Direction = new V3(d.X, d.Y, d.Z).Unit();
		return r;
	}

	/// <summary>Puts the sun, the sky settings and the place record into the scene. Returns the messages (a warning when the sun is down).</summary>
	public static SunPlacing Apply(RenderScene scene, PlaceRequest p)
	{
		SunPlacing r = Compute(p);
		if (!r.Ok)
		{
			return r;
		}
		scene.SunDirection = r.Direction;
		scene.NorthAngleDeg = p.NorthAngleDeg;
		SkySettings sky = scene.Sky ?? new SkySettings();
		sky.Turbidity = Rm.Clamp(p.Turbidity, 1.0, 10.0);
		sky.CloudCover = Rm.Sat(p.CloudCover);
		sky.GroundAlbedo = Rm.Sat(p.GroundAlbedo);
		sky.DistanceAu = r.Position.DistanceAu > 0.9 && r.Position.DistanceAu < 1.1 ? r.Position.DistanceAu : 1.0;
		sky.Moon = p.Moon;
		scene.Sky = sky;
		scene.Place = new ScenePlace
		{
			Latitude = r.Site.Observer.Latitude,
			Longitude = r.Site.Observer.Longitude,
			ElevationM = r.Site.Observer.ElevationM,
			TimeZone = r.Site.Zone.Id,
			Local = p.Local,
			SunAzimuthDeg = r.Position.Azimuth,
			SunElevationDeg = r.Position.ElevationGeometric,
		};
		if (r.Position.ElevationGeometric < -0.8333 && !p.Moon)
		{
			r.Messages.Add(RenderMessages.W1087(r.Position.ElevationGeometric));
		}
		return r;
	}
}
