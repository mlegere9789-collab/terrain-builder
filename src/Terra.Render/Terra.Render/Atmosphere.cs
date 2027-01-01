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

	/// <summary>Procedural clouds, 0 to 1 (see <see cref="SkySettings.Clouds"/>).</summary>
	public double Clouds { get; set; }

	public int CloudSeed { get; set; } = 1;

	/// <summary>Visibility in fog in metres; 0 = no fog.</summary>
	public double FogVisibilityM { get; set; }

	public bool Moon { get; set; }

	/// <summary>
	/// The coordinate system of the model and the position (in that system's own units) of a point of it, when the place is to be found from the model instead of typed:
	/// used only while <see cref="Latitude"/> is not a number. Empty = none.
	/// </summary>
	public string StampCrs { get; set; } = "";

	public double StampX { get; set; }

	public double StampY { get; set; }

	/// <summary>True when the direction of north is to come from the model's coordinate system (grid convergence) instead of <see cref="NorthAngleDeg"/>.</summary>
	public bool NorthFromStamp { get; set; }

	/// <summary>True when the user typed the angle of north (it then wins over the one found from the model).</summary>
	public bool NorthTyped { get; set; }

	/// <summary>True when the latitude and the longitude are numbers (typed or taken from somewhere); false when the place has still to be found.</summary>
	public bool HasPosition => !double.IsNaN(Latitude) && !double.IsNaN(Longitude);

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

	/// <summary>The Moon at the same place and moment (computed when the picture is lit by the moon, null otherwise).</summary>
	public MoonPosition Moon { get; set; }

	/// <summary>Unit direction to the Moon in scene coordinates (zero when <see cref="Moon"/> is null).</summary>
	public V3 MoonDirection { get; set; }

	/// <summary>Unit direction to the sun in scene coordinates (always).</summary>
	public V3 SunDirectionVector { get; set; }

	public double UnixSeconds { get; set; }

	/// <summary>Unit direction to the sun in scene coordinates.</summary>
	public V3 Direction { get; set; }

	public System.Collections.Generic.List<Msg> Messages { get; } = new System.Collections.Generic.List<Msg>();

	public bool Ok => Site != null && Site.Ok;

	/// <summary>Resolves the place with the Sun module and computes the sun for the local time.</summary>
	public static SunPlacing Compute(PlaceRequest p)
	{
		SunPlacing r = new SunPlacing();
		bool fromModel = !p.HasPosition && !string.IsNullOrWhiteSpace(p.StampCrs);
		SunOptions o = new SunOptions
		{
			PlaceMode = fromModel ? SunPlaceMode.Auto : SunPlaceMode.Manual,
			Latitude = p.Latitude,
			Longitude = p.Longitude,
			ElevationM = p.ElevationM,
			TimeZone = p.TimeZone ?? "",
			NorthMode = (fromModel && p.NorthFromStamp) ? SunNorthMode.Auto : SunNorthMode.Manual,
			NorthAngleDeg = p.NorthAngleDeg,
		};
		SunSite site = SunSiteResolver.Resolve(new SiteInputs
		{
			Options = o,
			HasStamp = fromModel,
			StampCrs = p.StampCrs ?? "",
			StampOriginX = p.StampX,
			StampOriginY = p.StampY,
		});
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
		r.Messages.AddRange(SunMessages.LocalTimeWarnings(site.Zone, p.Local));
		long unix = site.Zone.ToUnix(p.Local);
		r.UnixSeconds = unix;
		r.Position = Solar.At(site.Observer, unix);
		Vec3 d = site.Frame.SunDirection(r.Position);
		r.Direction = new V3(d.X, d.Y, d.Z).Unit();
		r.SunDirectionVector = r.Direction;
		if (p.Moon)
		{
			// lit by the moon: the light comes from the real Moon of that place and moment (position and phase), not from the sun
			r.Moon = Lunar.At(site.Observer, unix);
			Vec3 md = site.Frame.Direction(r.Moon.Azimuth, r.Moon.ElevationGeometric);
			r.MoonDirection = new V3(md.X, md.Y, md.Z).Unit();
			r.Direction = r.MoonDirection;
		}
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
		sky.Clouds = Rm.Sat(p.Clouds);
		sky.CloudSeed = p.CloudSeed;
		sky.FogVisibilityM = Math.Max(0.0, p.FogVisibilityM);
		if (p.Moon && r.Moon != null)
		{
			sky.MoonIlluminatedFraction = r.Moon.IlluminatedFraction;
			sky.MoonPhaseAngleDeg = r.Moon.PhaseAngleDeg;
			sky.MoonSunDirection = r.SunDirectionVector;
		}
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
			Basis = r.Site.PlaceSource == SiteSource.TerrainModel ? "model" : "typed",
		};
		if (r.Moon != null)
		{
			scene.Place.MoonAzimuthDeg = r.Moon.Azimuth;
			scene.Place.MoonElevationDeg = r.Moon.ElevationGeometric;
			scene.Place.MoonIlluminatedFraction = r.Moon.IlluminatedFraction;
		}
		if (p.Moon && r.Moon != null)
		{
			if (r.Moon.ElevationGeometric < -0.5667)
			{
				r.Messages.Add(RenderInputMessages.W1158(r.Moon.ElevationGeometric));
			}
		}
		else if (r.Position.ElevationGeometric < -0.8333 && !p.Moon)
		{
			r.Messages.Add(RenderMessages.W1087(r.Position.ElevationGeometric));
		}
		return r;
	}
}
