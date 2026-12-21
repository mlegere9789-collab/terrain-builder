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

	/// <summary>The French name and description of each bundled preset (key: the English name, which is also the name stored in a preset file).</summary>
	private static readonly Dictionary<string, (string Name, string Description)> French = new Dictionary<string, (string, string)>(StringComparer.Ordinal)
	{
		["Soft hypsometric"] = ("Hypsométrique doux", "Aspect par défaut : teintes douces avec un léger ombrage."),
		["Classic atlas"] = ("Atlas classique", "Teintes d'atlas du vert au brun, bandes de 10 m et courbes maîtresses."),
		["Grayscale print"] = ("Impression en gris", "Dégradé de gris avec un fort ombrage, pour l'impression en noir et blanc."),
		["High contrast"] = ("Contraste élevé", "Dégradé saturé bleu-jaune-rouge pour la projection et les écrans."),
		["Colour-blind safe"] = ("Sûr pour le daltonisme", "Dégradé perceptuellement uniforme du violet foncé au jaune, distinguable en protanopie, deutéranopie et tritanopie."),
		["Slope analysis"] = ("Analyse des pentes", "Classes de pente à 10, 20, 30 et 45 degrés."),
		["Aspect"] = ("Exposition", "Couleurs d'exposition en rose des vents, les zones plates restant neutres."),
		["Hillshade multi-sun"] = ("Ombrage du relief", "Ombrage simple du relief, soleil à 315 degrés, hauteur de 40 degrés."),
		["Geomorphology: profile curvature"] = ("Géomorphologie : courbure en profil", "Courbure en profil (convexe en rouge, concave en bleu), Zevenbergen-Thorne."),
		["Geomorphology: plan curvature"] = ("Géomorphologie : courbure en plan", "Courbure en plan (crêtes et vallées en plan), Evans-Young."),
		["Site study"] = ("Étude de site", "Courbes de 0,5 m, courbes maîtresses étiquetées, cotes ponctuelles et grille."),
		["Coast and water"] = ("Côte et eau", "Terrain dont les zones plates proches du niveau de la mer sont colorées en eau."),
		["Alpine custom ramp"] = ("Dégradé alpin personnalisé", "Un dégradé personnalisé avec des repères à des altitudes exactes (mètres), interpolé en Oklab.")
	};

	/// <summary>The name of a bundled preset in the language asked; the name of any other preset is its own.</summary>
	public static string DisplayName(StylePreset preset, bool french)
	{
		return french && French.TryGetValue(preset.Name, out (string Name, string Description) f) ? f.Name : preset.Name;
	}

	public static string DisplayDescription(StylePreset preset, bool french)
	{
		return french && French.TryGetValue(preset.Name, out (string Name, string Description) f) ? f.Description : preset.Description;
	}

	/// <summary>The preset of that name; the English name or the French name of a bundled preset finds it.</summary>
	public static StylePreset? Find(string name)
	{
		string name2 = name;
		return Bundled.FirstOrDefault((StylePreset p) => string.Equals(p.Name, name2, StringComparison.OrdinalIgnoreCase) || (French.TryGetValue(p.Name, out (string Name, string Description) f) && string.Equals(f.Name, name2, StringComparison.OrdinalIgnoreCase)));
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
