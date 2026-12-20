using System;
using System.Collections.Generic;
using Terra.Core;

namespace Terra.Pipeline;

public static class ExportFormats
{
	public static readonly IReadOnlyDictionary<string, ExportFormat> Names = new Dictionary<string, ExportFormat>(StringComparer.OrdinalIgnoreCase)
	{
		["obj"] = ExportFormat.Obj,
		["stl"] = ExportFormat.Stl,
		["stla"] = ExportFormat.StlAscii,
		["ply"] = ExportFormat.Ply,
		["plyb"] = ExportFormat.PlyBinary,
		["3mf"] = ExportFormat.ThreeMf,
		["fbx"] = ExportFormat.Fbx,
		["fbxa"] = ExportFormat.FbxAscii,
		["dxf"] = ExportFormat.Dxf,
		["dxfacis"] = ExportFormat.DxfAcis,
		["step"] = ExportFormat.Step,
		["stp"] = ExportFormat.Step,
		["step214"] = ExportFormat.Step,
		["step203"] = ExportFormat.Step203,
		["step242"] = ExportFormat.Step242,
		["stepadv"] = ExportFormat.StepAdvanced,
		["iges"] = ExportFormat.Iges,
		["igs"] = ExportFormat.Iges,
		["geotiff"] = ExportFormat.GeoTiff,
		["tif"] = ExportFormat.GeoTiff,
		["geojson"] = ExportFormat.GeoJson,
		["dwg"] = ExportFormat.Dwg,
		["3dm"] = ExportFormat.ThreeDm
	};

	public static readonly string[] AllPure = new string[17]
	{
		"obj", "stl", "stla", "ply", "plyb", "3mf", "fbx", "fbxa", "dxf", "dxfacis",
		"step", "step203", "step242", "stepadv", "iges", "geotiff", "geojson"
	};

	public static ExportFormat Parse(string name)
	{
		if (!Names.TryGetValue(name.Trim(), out var value))
		{
			throw new TerraException(FormatMessages.E434(name));
		}
		return value;
	}

	public static ExportRoute RouteOf(ExportFormat f)
	{
		if ((uint)(f - 17) > 1u)
		{
			return ExportRoute.PureDotNet;
		}
		return ExportRoute.Rhino;
	}

	public static bool IsRhinoRouted(string name)
	{
		if (Names.TryGetValue(name.Trim(), out var value))
		{
			return RouteOf(value) == ExportRoute.Rhino;
		}
		return false;
	}

	public static string Extension(ExportFormat f)
	{
		switch (f)
		{
		case ExportFormat.Obj:
			return "obj";
		case ExportFormat.Stl:
		case ExportFormat.StlAscii:
			return "stl";
		case ExportFormat.Ply:
		case ExportFormat.PlyBinary:
			return "ply";
		case ExportFormat.ThreeMf:
			return "3mf";
		case ExportFormat.Fbx:
		case ExportFormat.FbxAscii:
			return "fbx";
		case ExportFormat.Dxf:
		case ExportFormat.DxfAcis:
			return "dxf";
		case ExportFormat.Step:
		case ExportFormat.Step203:
		case ExportFormat.Step242:
		case ExportFormat.StepAdvanced:
			return "stp";
		case ExportFormat.Iges:
			return "igs";
		case ExportFormat.GeoTiff:
			return "tif";
		case ExportFormat.GeoJson:
			return "geojson";
		case ExportFormat.Dwg:
			return "dwg";
		default:
			return "3dm";
		}
	}
}
