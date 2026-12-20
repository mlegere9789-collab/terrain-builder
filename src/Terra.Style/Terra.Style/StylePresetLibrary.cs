using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;

namespace Terra.Style;

public static class StylePresetLibrary
{
	public static IReadOnlyList<StylePreset> Bundled { get; } = new List<StylePreset>
	{
		P("Soft hypsometric", "Default look: soft tints with gentle hillshade.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Style.Ramp = "soft";
		}),
		P("Classic atlas", "Green-to-brown atlas tints with 10 m bands and index contours.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Style.Ramp = "classic-atlas";
			p.Style.BandInterval = 10.0;
			p.Style.ContourInterval = 5.0;
			p.Style.IndexInterval = 5;
			p.Derived.Labels.Enabled = true;
		}),
		P("Grayscale print", "Gray ramp with strong hillshade, for black-and-white printing.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Style.Ramp = "gray";
			p.Style.HillshadeStrength = 0.6;
		}),
		P("High contrast", "Saturated blue-yellow-red ramp for projection and screens.", "Hypsometric", delegate(StylePreset p)
		{
			p.Style.Ramp = "high-contrast";
		}),
		P("Colour-blind safe", "Perceptually uniform dark-purple to yellow ramp, distinguishable under protan, deutan and tritan vision.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Style.Ramp = "colorblind-safe";
		}),
		P("Slope analysis", "Slope classes at 10, 20, 30 and 45 degrees.", "Slope"),
		P("Aspect", "Compass-wheel aspect colours with flat areas neutral.", "Aspect"),
		P("Hillshade multi-sun", "Plain relief shading, sun 315 degrees, altitude 40 degrees.", "Hillshade"),
		P("Geomorphology: profile curvature", "Profile curvature (convex red, concave blue), Zevenbergen-Thorne.", "ProfileCurvature", delegate(StylePreset p)
		{
			p.Derived.Curvature.Kind = CurvatureKind.Profile;
		}),
		P("Geomorphology: plan curvature", "Plan curvature (ridges and valleys in plan), Evans-Young.", "PlanCurvature", delegate(StylePreset p)
		{
			p.Derived.Curvature.Kind = CurvatureKind.Plan;
			p.Derived.Curvature.Method = CurvatureMethod.Evans;
		}),
		P("Site study", "0.5 m contours, labelled index contours, spot heights and a grid.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Style.Ramp = "soft";
			p.Style.ContourInterval = 0.5;
			p.Style.IndexInterval = 5;
			p.Derived.Labels.Enabled = true;
			p.Derived.Spot.Enabled = true;
			p.Derived.Grid.Enabled = true;
		}),
		P("Coast and water", "Terrain with near-sea-level flat areas coloured as water.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Style.Ramp = "terrain";
			p.Style.Water.Source = WaterSource.NearLevel;
			p.Style.Water.Level = 0.0;
			p.Style.Water.Tolerance = 0.05;
			p.Style.Water.ShadeStrength = 0.3;
		}),
		P("Alpine custom ramp", "A custom gradient with stops at exact elevations (metres), interpolated in Oklab.", "HypsoHillshade", delegate(StylePreset p)
		{
			p.Ramp = new RampDefinition("Alpine", RampPositionMode.Absolute, RampInterpolation.Oklab, new RampStopDef[5]
			{
				new RampStopDef(0.0, "#3B6E3B"),
				new RampStopDef(800.0, "#B7C26A"),
				new RampStopDef(1500.0, "#C9A66B"),
				new RampStopDef(2300.0, "#8C7B75"),
				new RampStopDef(3000.0, "#FFFFFF")
			});
		})
	};


	private static StylePreset P(string name, string description, string mode, Action<StylePreset>? tweak = null)
	{
		StylePreset stylePreset = new StylePreset
		{
			Name = name,
			Description = description,
			Author = "Terrain Builder",
			ColorMode = mode
		};
		tweak?.Invoke(stylePreset);
		return stylePreset;
	}

	public static StylePreset? Find(string name)
	{
		string name2 = name;
		return Bundled.FirstOrDefault((StylePreset p) => string.Equals(p.Name, name2, StringComparison.OrdinalIgnoreCase));
	}

	public static List<StylePreset> LoadFolder(string dir, List<Msg>? problems = null)
	{
		List<StylePreset> list = new List<StylePreset>();
		if (!Directory.Exists(dir))
		{
			return list;
		}
		foreach (string item in Directory.GetFiles(dir, "*.terrastyle").OrderBy<string, string>((string f) => f, StringComparer.Ordinal))
		{
			try
			{
				list.Add(StylePreset.Load(item).Preset);
			}
			catch (TerraException ex)
			{
				problems?.Add(ex.Msg with
				{
					Evidence = Path.GetFileName(item) + ": " + ex.Msg.Evidence
				});
			}
		}
		return list;
	}
}
