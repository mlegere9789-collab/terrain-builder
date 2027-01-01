using System;
using Terra.Core;
using Terra.Sun;

namespace Terra.Render;

/// <summary>The result of choosing the light of the one-click "Realistic view".</summary>
public sealed class RealisticLight
{
	/// <summary>The local clock time chosen on the given date.</summary>
	public DateTime Local { get; set; }

	/// <summary>Height of the sun at that time, in degrees.</summary>
	public double ElevationDeg { get; set; }

	/// <summary>False when the sun does not rise high enough on that date at that place (polar night): the time is then solar noon and the picture is lit by a low sun or the twilight sky.</summary>
	public bool SunIsUp { get; set; }
}

/// <summary>
/// The one-click "Realistic view": sensible defaults for a picture that looks like a photograph, for any place on Earth. The sun is placed for the place and the date (a low, warm afternoon sun about 40 degrees high where the sun reaches it, otherwise as high as it gets), the sky
/// is clear and clean, the exposure is automatic, the materials carry their textures, the grass and the snow follow the season, and the ground goes on to the horizon.
/// </summary>
public static class RealisticPreset
{
	/// <summary>The height the afternoon sun is aimed at, in degrees: high enough for clear shadows, low enough for relief.</summary>
	public const double TargetElevationDeg = 40.0;

	/// <summary>Sets the render options of the preset. Place and date are not touched: they come from the model and the person.</summary>
	public static void Apply(RenderOptions o)
	{
		o.Quality = RenderQuality.Good;
		o.Textures = true;
		o.Denoise = true;
		o.GroundPlane = true;
		o.Snow = true;
		o.SeasonalGrass = true;
		o.Turbidity = 2.5;
		o.CloudCover = 0.0;
		o.ExposureEv = 0.0;
		o.LensRadiusM = 0.0;
		o.FocusDistanceM = 0.0;
		o.WhiteBalanceK = 0.0;
		o.Bloom = 0.0;
		o.Vignette = 0.0;
		o.FogVisibilityM = 0.0;
		o.Clouds = 0.0;
		o.View = RenderView.Current;
	}

	/// <summary>
	/// The local time of the day at which the sun is nearest to <see cref="TargetElevationDeg"/> in the afternoon (after solar noon), looked for every five minutes between solar noon and sunset; solar noon when the sun never gets that low (a high sun
	/// near the equator at noon) or never rises that high (the polar night, where the answer says <see cref="RealisticLight.SunIsUp"/> is false).
	/// </summary>
	public static RealisticLight PickLight(SunSite site, DateTime localDate)
	{
		DateTime day = localDate.Date;
		// the highest sun of the day on a five-minute grid
		double best = double.MinValue;
		DateTime noon = day.AddHours(12);
		for (int m = 0; m < 24 * 60; m += 5)
		{
			DateTime t = day.AddMinutes(m);
			double e = ElevationAt(site, t);
			if (e > best)
			{
				best = e;
				noon = t;
			}
		}
		RealisticLight light = new RealisticLight { Local = noon, ElevationDeg = best, SunIsUp = best > 0.0 };
		if (best <= TargetElevationDeg)
		{
			// the sun never gets above the target: the highest moment is the one to show
			return light;
		}
		double bestDiff = double.MaxValue;
		for (DateTime t = noon; t < day.AddDays(1); t = t.AddMinutes(5))
		{
			double e = ElevationAt(site, t);
			if (e < 0.0)
			{
				break;
			}
			double diff = Math.Abs(e - TargetElevationDeg);
			if (diff < bestDiff)
			{
				bestDiff = diff;
				light = new RealisticLight { Local = t, ElevationDeg = e, SunIsUp = true };
			}
		}
		return light;
	}

	private static double ElevationAt(SunSite site, DateTime local)
	{
		long unix = site.Zone.ToUnix(local);
		return Solar.At(site.Observer, unix).Elevation;
	}
}
