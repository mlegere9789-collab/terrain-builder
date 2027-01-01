using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Sun;

namespace Terra.Render;

/// <summary>What the person wants to make.</summary>
public enum RenderAction
{
	Image,
	Animation,
	Export,
	Look,
	LodView,
	/// <summary>A picture that improves while the view is looked at (progressive CPU rendering of the active Rhino view).</summary>
	Live,
	/// <summary>One click: the sun for the place and date, a clean sky, automatic exposure, textures, then the live picture.</summary>
	Realistic,
}

/// <summary>The pages of the render dialog.</summary>
public enum RenderPage
{
	PlaceAndTime = 0,
	Action = 1,
	Details = 2,
}

/// <summary>The flow of the render dialog without any user-interface code: pages, what each action needs, validation, the quality estimate with its time phrase. The dialog only shows it.</summary>
public sealed class RenderWizardModel
{
	public RenderOptions Options { get; }

	public SunOptions Sun { get; }

	public RenderAction Action { get; set; } = RenderAction.Image;

	public RenderPage Page { get; private set; } = RenderPage.PlaceAndTime;

	public Msg Problem { get; private set; }

	public DateTime Today { get; set; } = DateTime.Today;

	/// <summary>Number of triangles in the scene the dialog will render (0 when not known yet).</summary>
	public long SceneTriangles { get; set; }

	public RenderWizardModel(RenderOptions options, SunOptions sun)
	{
		Options = options ?? throw new ArgumentNullException("options");
		Sun = sun ?? throw new ArgumentNullException("sun");
	}

	/// <summary>Place and time fields (the Sun settings).</summary>
	public static readonly IReadOnlyList<string> PlaceAndTimeFields = SunWizardModel.PlaceAndTimeFields;

	/// <summary>The settings most people use for an action, shown first on the details page.</summary>
	public static IReadOnlyList<string> CommonFields(RenderAction a)
	{
		switch (a)
		{
			case RenderAction.Image: return new[] { "Quality", "ImageWidth", "View", "CloudCover", "Snow", "OpenWhenDone" };
			case RenderAction.Animation: return new[] { "AnimationKind", "AnimationFrames", "Quality", "ImageWidth", "View", "OpenWhenDone" };
			case RenderAction.Export: return new[] { "ExportFormat", "ExportLod", "ExportAnimation", "AnimationKind", "Snow" };
			case RenderAction.Look: return new[] { "LookMode", "LookSun", "LookSky", "CloudCover", "Snow" };
			case RenderAction.Live: return new[] { "Quality", "ImageWidth", "CloudCover", "Snow", "ExposureEv" };
			case RenderAction.Realistic: return new[] { "CloudCover", "Snow", "ExposureEv" };
			default: return new[] { "Quality", "TriangleBudgetMillions" };
		}
	}

	/// <summary>The settings that sit under "More settings" for an action (all others of the render group that matter).</summary>
	public static IReadOnlyList<string> AdvancedFields(RenderAction a)
	{
		List<string> all;
		switch (a)
		{
			case RenderAction.Image:
				all = new List<string> { "ImageHeight", "ViewAzimuthDeg", "Turbidity", "ExposureEv", "SeasonalGrass", "Textures", "Denoise", "GroundPlane", "LensRadiusM", "FocusDistanceM", "WhiteBalanceK", "Bloom", "Vignette", "FogVisibilityM", "Clouds", "Seed", "Threads", "TriangleBudgetMillions", "OutputFolder" };
				break;
			case RenderAction.Animation:
				all = new List<string> { "AnimationFps", "ImageHeight", "ViewAzimuthDeg", "Turbidity", "CloudCover", "Snow", "ExposureEv", "SeasonalGrass", "Textures", "Denoise", "GroundPlane", "LensRadiusM", "FocusDistanceM", "WhiteBalanceK", "Bloom", "Vignette", "FogVisibilityM", "Clouds", "Seed", "Threads", "TriangleBudgetMillions", "OutputFolder" };
				break;
			case RenderAction.Export:
				all = new List<string> { "AnimationFrames", "AnimationFps", "ViewAzimuthDeg", "Turbidity", "CloudCover", "SeasonalGrass", "Textures", "TriangleBudgetMillions", "OutputFolder" };
				break;
			case RenderAction.Look:
				all = new List<string> { "Turbidity", "SeasonalGrass", "ExposureEv" };
				break;
			case RenderAction.Live:
			case RenderAction.Realistic:
				all = new List<string> { "Turbidity", "SeasonalGrass", "Textures", "GroundPlane", "LensRadiusM", "FocusDistanceM", "WhiteBalanceK", "Bloom", "Vignette", "FogVisibilityM", "Clouds", "Seed", "Threads", "TriangleBudgetMillions" };
				break;
			default:
				all = new List<string> { "ViewAzimuthDeg", "OutputFolder" };
				break;
		}
		HashSet<string> common = new HashSet<string>(CommonFields(a), StringComparer.Ordinal);
		return all.Where(f => !common.Contains(f)).ToList();
	}

	public bool PlaceFieldsVisible => Sun.PlaceMode == SunPlaceMode.Manual;

	public bool NorthFieldVisible => Sun.NorthMode == SunNorthMode.Manual;

	public bool CanBack => Page != RenderPage.PlaceAndTime;

	/// <summary>Looking at the scene only needs the place and time.</summary>
	public bool NeedsQuality => Action == RenderAction.Image || Action == RenderAction.Animation || Action == RenderAction.LodView || Action == RenderAction.Live;

	public bool IsLastPage(RenderPage p) => p == RenderPage.Details;

	public string NextKey => Page == RenderPage.Details ? "render.ui.run." + Action.ToString().ToLowerInvariant() : "render.ui.next";

	public void Back()
	{
		Problem = null;
		if (Page != RenderPage.PlaceAndTime)
		{
			Page = (RenderPage)((int)Page - 1);
		}
	}

	public bool TryNext(out bool finished)
	{
		finished = false;
		Problem = Check(Page);
		if ((object)Problem != null)
		{
			return false;
		}
		if (Page == RenderPage.Details)
		{
			finished = true;
			return true;
		}
		Page = (RenderPage)((int)Page + 1);
		return true;
	}

	private Msg Check(RenderPage page)
	{
		if (page == RenderPage.PlaceAndTime)
		{
			if (Sun.PlaceMode == SunPlaceMode.Manual && (double.IsNaN(Sun.Latitude) || double.IsNaN(Sun.Longitude) || Math.Abs(Sun.Latitude) > 90.0 || Math.Abs(Sun.Longitude) > 180.0))
			{
				return SunMessages.E1104();
			}
			if (!string.IsNullOrWhiteSpace(Sun.TimeZone) && TimeZoneDb.Find(Sun.TimeZone) == null)
			{
				return SunMessages.E1105("Sun.TimeZone", Sun.TimeZone);
			}
			return SunInput.Read(new SunOptions { Date = Sun.Date, Time = Sun.Time }, Today).Error;
		}
		if (page == RenderPage.Details)
		{
			if (NeedsQuality)
			{
				if (Options.ImageWidth < 16 || Options.ImageWidth > 16384 || (Options.ImageHeight != 0 && (Options.ImageHeight < 16 || Options.ImageHeight > 16384)))
				{
					return RenderMessages.E1084("size " + Options.ImageWidth.ToString(System.Globalization.CultureInfo.InvariantCulture) + " x " + Options.ImageHeight.ToString(System.Globalization.CultureInfo.InvariantCulture));
				}
				QualityPlan p = RenderSetup.PlanOf(Options, 16.0 / 9.0);
				Msg m = RenderPipeline.CheckPlan(p);
				if (m != null)
				{
					return m;
				}
			}
			if (Action == RenderAction.Export && Options.ExportAnimation && Options.AnimationFrames < 2)
			{
				return RenderMessages.E1084("animation frames " + Options.AnimationFrames.ToString(System.Globalization.CultureInfo.InvariantCulture));
			}
		}
		return null;
	}

	/// <summary>The estimated seconds of one picture at the options for the known size of the scene.</summary>
	public double EstimateSeconds(double aspect = 16.0 / 9.0)
	{
		QualityPlan p = RenderSetup.PlanOf(Options, aspect);
		double one = RenderEstimator.Estimate(Math.Max(1000L, SceneTriangles), p, Options.Threads);
		return Action == RenderAction.Animation ? one * Options.AnimationFrames : one;
	}

	/// <summary>The estimate as a sentence key and its argument: for example ("render.time.minutes", "4").</summary>
	public void EstimatePhrase(out string key, out string value, double aspect = 16.0 / 9.0)
	{
		RenderEstimator.Describe(EstimateSeconds(aspect), out string unit, out double v);
		key = "render.time." + unit;
		value = Rm.Inv(v, "0.#");
	}

	/// <summary>A one-line description of the sun at the dialog's date and time, shared with the sun dialog.</summary>
	public string LiveSummary(SiteInputs site, bool french)
	{
		return new SunWizardModel(Sun) { Today = Today }.LiveSummary(site, french);
	}

	/// <summary>The picture sizes offered as a drop-down: width and height at the aspect of the view.</summary>
	public static IReadOnlyList<int> WidthChoices => QualityPlan.Widths;
}
