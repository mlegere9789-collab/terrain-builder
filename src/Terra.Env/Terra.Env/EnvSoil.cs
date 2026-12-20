using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Env;

/// <summary>What the soil data says, in plain classes. The ids are keys of the string catalog (<c>env.soil.texture.&lt;id&gt;</c> and so on).</summary>
public sealed class SoilSummary
{
	public double SandPct { get; set; } = double.NaN;

	public double SiltPct { get; set; } = double.NaN;

	public double ClayPct { get; set; } = double.NaN;

	/// <summary>One of the twelve USDA texture classes, or "" when sand, silt and clay are missing.</summary>
	public string Texture { get; set; } = "";

	public double Ph { get; set; } = double.NaN;

	public string PhClass { get; set; } = "";

	/// <summary>Organic carbon in grams per kilogram.</summary>
	public double OrganicCarbonGkg { get; set; } = double.NaN;

	public string CarbonClass { get; set; } = "";

	/// <summary>Bulk density of the fine soil in kilograms per cubic decimetre.</summary>
	public double BulkDensity { get; set; } = double.NaN;

	/// <summary>Cation exchange capacity in centimole per kilogram.</summary>
	public double Cec { get; set; } = double.NaN;

	/// <summary>Total nitrogen in grams per kilogram.</summary>
	public double NitrogenGkg { get; set; } = double.NaN;

	/// <summary>Drainage class typical of the texture: excessive, good, moderate or poor.</summary>
	public string Drainage { get; set; } = "";

	/// <summary>Hydrologic soil group typical of the texture: A, B, C or D ("" when unknown).</summary>
	public string HydrologicGroup { get; set; } = "";

	/// <summary>The three sizes add to between 97 and 103 percent.</summary>
	public bool SizesConsistent { get; set; }

	public bool Empty { get; set; }
}

public static class SoilAnalysis
{
	public static readonly string[] Textures =
	{
		"sand", "loamy-sand", "sandy-loam", "loam", "silt-loam", "silt", "sandy-clay-loam", "clay-loam", "silty-clay-loam", "sandy-clay", "silty-clay", "clay"
	};

	/// <summary>The USDA texture class of a soil from its sand, silt and clay percentages (they are scaled to add to 100 first). Returns "" when a value is missing.</summary>
	public static string Texture(double sandPct, double siltPct, double clayPct)
	{
		if (double.IsNaN(sandPct) || double.IsNaN(siltPct) || double.IsNaN(clayPct) || sandPct < 0.0 || siltPct < 0.0 || clayPct < 0.0)
		{
			return "";
		}
		double total = sandPct + siltPct + clayPct;
		if (total <= 0.0)
		{
			return "";
		}
		double sand = sandPct * 100.0 / total;
		double silt = siltPct * 100.0 / total;
		double clay = clayPct * 100.0 / total;
		if (silt + 1.5 * clay < 15.0)
		{
			return "sand";
		}
		if (silt + 1.5 * clay >= 15.0 && silt + 2.0 * clay < 30.0)
		{
			return "loamy-sand";
		}
		if ((clay >= 7.0 && clay < 20.0 && sand > 52.0 && silt + 2.0 * clay >= 30.0) || (clay < 7.0 && silt < 50.0 && silt + 2.0 * clay >= 30.0))
		{
			return "sandy-loam";
		}
		if (clay >= 7.0 && clay < 27.0 && silt >= 28.0 && silt < 50.0 && sand <= 52.0)
		{
			return "loam";
		}
		if ((silt >= 50.0 && clay >= 12.0 && clay < 27.0) || (silt >= 50.0 && silt < 80.0 && clay < 12.0))
		{
			return "silt-loam";
		}
		if (silt >= 80.0 && clay < 12.0)
		{
			return "silt";
		}
		if (clay >= 20.0 && clay < 35.0 && silt < 28.0 && sand > 45.0)
		{
			return "sandy-clay-loam";
		}
		if (clay >= 27.0 && clay < 40.0 && sand > 20.0 && sand <= 45.0)
		{
			return "clay-loam";
		}
		if (clay >= 27.0 && clay < 40.0 && sand <= 20.0)
		{
			return "silty-clay-loam";
		}
		if (clay >= 35.0 && sand > 45.0)
		{
			return "sandy-clay";
		}
		if (clay >= 40.0 && silt >= 40.0)
		{
			return "silty-clay";
		}
		if (clay >= 40.0 && sand <= 45.0 && silt < 40.0)
		{
			return "clay";
		}
		return "";
	}

	/// <summary>The USDA soil reaction class of a pH.</summary>
	public static string PhClassOf(double ph)
	{
		if (double.IsNaN(ph))
		{
			return "";
		}
		if (ph < 3.5)
		{
			return "ultra-acid";
		}
		if (ph < 4.5)
		{
			return "extremely-acid";
		}
		if (ph < 5.1)
		{
			return "very-strongly-acid";
		}
		if (ph < 5.6)
		{
			return "strongly-acid";
		}
		if (ph < 6.1)
		{
			return "moderately-acid";
		}
		if (ph < 6.6)
		{
			return "slightly-acid";
		}
		if (ph < 7.4)
		{
			return "neutral";
		}
		if (ph < 7.9)
		{
			return "slightly-alkaline";
		}
		if (ph < 8.5)
		{
			return "moderately-alkaline";
		}
		if (ph < 9.1)
		{
			return "strongly-alkaline";
		}
		return "very-strongly-alkaline";
	}

	/// <summary>Terrain Builder's rule of thumb for organic carbon (grams per kilogram of fine soil).</summary>
	public static string CarbonClassOf(double gPerKg)
	{
		if (double.IsNaN(gPerKg))
		{
			return "";
		}
		if (gPerKg < 5.0)
		{
			return "very-low";
		}
		if (gPerKg < 10.0)
		{
			return "low";
		}
		if (gPerKg < 20.0)
		{
			return "moderate";
		}
		if (gPerKg < 40.0)
		{
			return "high";
		}
		return "very-high";
	}

	public static string DrainageOf(string texture)
	{
		switch (texture)
		{
		case "sand":
		case "loamy-sand":
			return "excessive";
		case "sandy-loam":
		case "loam":
		case "silt-loam":
		case "sandy-clay-loam":
			return "good";
		case "clay-loam":
		case "silty-clay-loam":
		case "silt":
			return "moderate";
		case "sandy-clay":
		case "silty-clay":
		case "clay":
			return "poor";
		default:
			return "";
		}
	}

	/// <summary>The hydrologic soil group that the USDA National Engineering Handbook lists for a texture (a typical value: the real group also depends on the depth of the water table and of rock).</summary>
	public static string HydrologicGroupOf(string texture)
	{
		switch (texture)
		{
		case "sand":
		case "loamy-sand":
		case "sandy-loam":
			return "A";
		case "loam":
		case "silt-loam":
		case "silt":
			return "B";
		case "sandy-clay-loam":
			return "C";
		case "clay-loam":
		case "silty-clay-loam":
		case "sandy-clay":
		case "silty-clay":
		case "clay":
			return "D";
		default:
			return "";
		}
	}

	/// <summary>Reads the soil profile into plain classes (the top 30 cm).</summary>
	public static SoilSummary Summarise(SoilProfile p)
	{
		SoilSummary s = new SoilSummary { Empty = p == null || p.Empty };
		if (s.Empty)
		{
			return s;
		}
		s.SandPct = Mean(p, "sand");
		s.SiltPct = Mean(p, "silt");
		s.ClayPct = Mean(p, "clay");
		s.Texture = Texture(s.SandPct, s.SiltPct, s.ClayPct);
		if (!double.IsNaN(s.SandPct + s.SiltPct + s.ClayPct))
		{
			double total = s.SandPct + s.SiltPct + s.ClayPct;
			s.SizesConsistent = total >= 97.0 && total <= 103.0;
		}
		s.Ph = Mean(p, "phh2o");
		s.PhClass = PhClassOf(s.Ph);
		s.OrganicCarbonGkg = Mean(p, "soc");
		s.CarbonClass = CarbonClassOf(s.OrganicCarbonGkg);
		s.BulkDensity = Mean(p, "bdod");
		s.Cec = Mean(p, "cec");
		s.NitrogenGkg = Mean(p, "nitrogen");
		s.Drainage = DrainageOf(s.Texture);
		s.HydrologicGroup = HydrologicGroupOf(s.Texture);
		return s;
	}

	private static double Mean(SoilProfile p, string name)
	{
		SoilProperty prop = p.Find(name);
		return prop == null ? double.NaN : prop.Mean();
	}
}
