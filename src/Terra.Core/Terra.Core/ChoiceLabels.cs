using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

public static class ChoiceLabels
{
	private static readonly Dictionary<string, Dictionary<string, string>> Keys = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase)
	{
		["Surface.Mode"] = new Dictionary<string, string>
		{
			["ExactGrid"] = "mode.exact",
			["AdaptiveTin"] = "mode.tin",
			["PointCloudTin"] = "mode.points",
			["NurbsPatches"] = "mode.nurbs"
		},
		["Surface.Diagonal"] = new Dictionary<string, string>
		{
			["BestFit"] = "diag.best",
			["Alternating"] = "diag.alt",
			["Shortest"] = "diag.short"
		},
		["Tin.ErrorMode"] = new Dictionary<string, string>
		{
			["Absolute"] = "err.abs",
			["PercentOfRelief"] = "err.pct",
			["TargetFaces"] = "err.faces"
		},
		["Surface.Nodata"] = new Dictionary<string, string>
		{
			["Void"] = "nd.void",
			["Constant"] = "nd.const",
			["Interpolate"] = "nd.interp",
			["Tin"] = "nd.tin",
			["Idw"] = "nd.idw",
			["MinCurvature"] = "nd.mincurv",
			["OtherSource"] = "nd.other"
		},
		["Solid.Base"] = new Dictionary<string, string>
		{
			["Flat"] = "base.flat",
			["Shell"] = "base.shell",
			["Plinth"] = "base.plinth",
			["Stepped"] = "base.stepped"
		},
		["Texture.Mode"] = new Dictionary<string, string>
		{
			["Replace"] = "pm.replace",
			["Blend"] = "pm.blend",
			["Off"] = "pm.off"
		},
		["Solid.Output"] = new Dictionary<string, string>
		{
			["Auto"] = "output.auto",
			["Mesh"] = "output.mesh",
			["Brep"] = "output.brep",
			["Both"] = "output.both"
		},
		["Height.Mode"] = new Dictionary<string, string>
		{
			["Ign69AsSupplied"] = "h.asis",
			["EllipsoidalToIgn69"] = "h.ell2ign",
			["Ign69ToEllipsoidal"] = "h.ign2ell"
		},
		["Audit.WarnPolicy"] = new Dictionary<string, string>
		{
			["Acknowledge"] = "warn.ack",
			["Block"] = "warn.block",
			["Ignore"] = "warn.ignore"
		}
	};

	public static readonly string[] Ramps = new string[6] { "hypsometric-soft", "terrain", "classic-atlas", "gray", "high-contrast", "colorblind-safe" };

	public static readonly string[] ColorVisions = new string[5] { "off", "protanopia", "deuteranopia", "tritanopia", "grayscale" };

	public static readonly string[] Overlaps = new string[6] { "Ask", "First", "Last", "Average", "NewestEdition", "HighestDensity" };

	public static IEnumerable<(string Path, string Value, string Key)> AllKeys()
	{
		return Keys.SelectMany<KeyValuePair<string, Dictionary<string, string>>, (string, string, string)>((KeyValuePair<string, Dictionary<string, string>> p) => p.Value.Select((KeyValuePair<string, string> v) => (p.Key, v.Key, Value: v.Value)));
	}

	public static string Text(string path, string value)
	{
		if (ChoiceLists.IsClosedList(path) && ChoiceLists.For(path) != null)
		{
			return ChoiceLists.Label(path, value);
		}
		if (Keys.TryGetValue(path, out Dictionary<string, string> value2) && value2.TryGetValue(value, out var value3))
		{
			return Localization.T(value3);
		}
		return OptionNames.Humanize(value);
	}

	public static string? SourceOf(string path)
	{
		return path switch
		{
			"Style.Ramp" => "ramp", 
			"Style.ColorVision" => "colorvision", 
			"ColorMode" => "colormode", 
			"Style.Materials" => "materials", 
			"Extras.Printer.Profile" => "printer", 
			"OverlapRule" => "overlap", 
			_ => (ChoiceLists.IsClosedList(path) && ChoiceLists.For(path) != null) ? "closed" : null, 
		};
	}
}
