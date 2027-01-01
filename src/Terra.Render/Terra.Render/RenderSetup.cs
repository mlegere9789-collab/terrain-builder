using System;
using System.Collections.Generic;
using Terra.Core;
using Terra.Materials;
using Terra.Sun;

namespace Terra.Render;

/// <summary>The bridge from the saved settings (Terra.Core options) to the render library: place and moment, quality, camera view, sky for the real-time look.</summary>
public static class RenderSetup
{
	public static QualityPreset PresetOf(RenderQuality q)
	{
		return (QualityPreset)(int)q;
	}

	/// <summary>The quality plan of the settings for a picture of the given aspect (width over height) when the height is not typed.</summary>
	public static QualityPlan PlanOf(RenderOptions o, double aspect)
	{
		int w = Math.Max(16, Math.Min(16384, o.ImageWidth));
		int h = o.ImageHeight > 0 ? Math.Max(16, Math.Min(16384, o.ImageHeight)) : (int)Math.Round(w / Math.Max(0.1, aspect));
		h = Math.Max(16, Math.Min(16384, h));
		QualityPlan p = QualityPlan.Create(PresetOf(o.Quality), w, h);
		p.Denoise = o.Denoise;
		if (!o.Textures)
		{
			p.TextureSize = 0;
		}
		if (o.TriangleBudgetMillions > 0.0)
		{
			p.TriangleBudget = (long)Math.Round(o.TriangleBudgetMillions * 1e6);
		}
		return p;
	}

	/// <summary>The view kind of the settings, or null for the camera of the active view.</summary>
	public static ViewKind? ViewOf(RenderView v)
	{
		if (v == RenderView.Current)
		{
			return null;
		}
		return (ViewKind)((int)v - 1);
	}

	public static PlaceRequest PlaceOf(SunSite site, DateTime local, RenderOptions o)
	{
		return new PlaceRequest
		{
			Latitude = site.Observer.Latitude,
			Longitude = site.Observer.Longitude,
			ElevationM = site.Observer.ElevationM,
			TimeZone = site.Zone.Id,
			NorthAngleDeg = site.Frame.NorthAngleDeg,
			Local = local,
			Turbidity = o.Turbidity,
			CloudCover = o.CloudCover,
			Clouds = o.Clouds,
			CloudSeed = o.Seed,
			FogVisibilityM = o.FogVisibilityM,
		};
	}

	/// <summary>Puts the picture settings that are not weather into a scene: lens blur, exposure, white balance, bloom and vignette. Call after the camera is chosen.</summary>
	public static void ApplyPicture(RenderOptions o, RenderScene scene)
	{
		scene.Camera.LensRadius = o.LensRadiusM;
		scene.Camera.FocusDistance = o.FocusDistanceM;
		scene.ExposureEv = o.ExposureEv;
		scene.Effects = new PictureEffects { WhiteBalanceK = o.WhiteBalanceK, Bloom = o.Bloom, Vignette = o.Vignette };
	}

	/// <summary>Reads the sun settings of a job into a place request. Returns the blocking message (unknown place, bad date or time) or null.</summary>
	public static Msg ResolvePlace(SiteInputs site, RenderOptions o, DateTime today, out PlaceRequest place, out List<Msg> notes)
	{
		place = null;
		notes = new List<Msg>();
		SunSite s = SunSiteResolver.Resolve(site);
		notes.AddRange(s.Messages);
		if (!s.Ok)
		{
			return s.Error;
		}
		SunInput.Parsed p = SunInput.Read(site.Options, today);
		if (!p.Ok)
		{
			return p.Error;
		}
		place = PlaceOf(s, p.Date.AddMinutes(p.TimeMinutes), o);
		return null;
	}
}

/// <summary>What the real-time look of the Rhino view needs: the sun values to give the Rhino sun and the sky for the background and the light.</summary>
public sealed class LookPlan
{
	public SunHostValues Sun { get; set; }

	public SkySpec Sky { get; set; }

	/// <summary>A one-line description of the look for the command line.</summary>
	public string Summary { get; set; } = "";

	public double SnowCover { get; set; }

	public double Greenness { get; set; }

	public bool SunIsUp { get; set; }

	/// <summary>Builds the look for a place and a moment. The sky takes the sun height and direction, the haze and the clouds, and a ground albedo that rises with snow.</summary>
	public static LookPlan Build(SunSite site, DateTime local, RenderOptions o, string skyId = "")
	{
		long unix = site.Zone.ToUnix(local);
		SunHostValues v = SunHostValues.For(site, unix);
		SunPosition pos = Solar.At(site.Observer, unix);
		double cover = o.Snow ? SnowClimate.Cover(site.Observer.Latitude, site.Observer.ElevationM, local) : 0.0;
		double green = o.SeasonalGrass ? SeasonLook.Greenness(site.Observer.Latitude, local) : 1.0;
		SkySpec s = new SkySpec
		{
			Id = "terra-look",
			NameEn = "Look of " + local.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
			NameFr = "Aspect du " + local.ToString("yyyy-MM-dd HH:mm", System.Globalization.CultureInfo.InvariantCulture),
			SunElevationDeg = pos.ElevationGeometric,
			SunAzimuthDeg = pos.Azimuth,
			Turbidity = Rm.Clamp(o.Turbidity, 1.7, 10.0),
			CloudCover = Rm.Sat(o.CloudCover),
			GroundAlbedo = Rm.Lerp(0.25, 0.7, cover),
			Exposure = 1.0,
			Seed = 1,
		};
		return new LookPlan { Sun = v, Sky = s.Sanitised(), SnowCover = cover, Greenness = green, SunIsUp = v.SunIsUp, Summary = "" };
	}
}
