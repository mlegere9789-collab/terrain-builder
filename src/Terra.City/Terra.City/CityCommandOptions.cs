using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.City;

/// <summary>An option of a command line: the English name (letters and digits only, as Rhino requires) and the key of its localised label.</summary>
public sealed class CityOpt
{
	public string Name { get; }

	public string LabelKey { get; }

	public CityOpt(string name, string labelKey)
	{
		Name = name;
		LabelKey = labelKey;
	}
}

/// <summary>Every option list of the city commands, defined once so that the shell, the manual and the tests agree.</summary>
public static class CityCommandOptions
{
	public static readonly IReadOnlyList<CityOpt> Edit = new CityOpt[13]
	{
		new CityOpt("Height", "city.opt.height"),
		new CityOpt("Eave", "city.opt.eave"),
		new CityOpt("Base", "city.opt.base"),
		new CityOpt("Roof", "city.opt.roof"),
		new CityOpt("Slope", "city.opt.slope"),
		new CityOpt("Outline", "city.opt.outline"),
		new CityOpt("Move", "city.opt.move"),
		new CityOpt("Kind", "city.opt.kind"),
		new CityOpt("Lock", "city.opt.lock"),
		new CityOpt("Delete", "city.opt.delete"),
		new CityOpt("Reset", "city.opt.reset"),
		new CityOpt("Undo", "city.opt.undo"),
		new CityOpt("Redo", "city.opt.redo")
	};

	public static readonly IReadOnlyList<CityOpt> Roofs = new CityOpt[5]
	{
		new CityOpt("Flat", "city.opt.flat"),
		new CityOpt("Shed", "city.opt.shed"),
		new CityOpt("Gable", "city.opt.gable"),
		new CityOpt("Hip", "city.opt.hip"),
		new CityOpt("Mansard", "city.opt.mansard")
	};

	public static readonly IReadOnlyList<CityOpt> Kinds = new CityOpt[6]
	{
		new CityOpt("Building", "city.opt.building"),
		new CityOpt("Shed", "city.opt.shedkind"),
		new CityOpt("Tower", "city.opt.tower"),
		new CityOpt("Wall", "city.opt.wall"),
		new CityOpt("Fence", "city.opt.fence"),
		new CityOpt("Bridge", "city.opt.bridge")
	};

	public static readonly IReadOnlyList<CityOpt> Sources = new CityOpt[2]
	{
		new CityOpt("Files", "city.opt.files"),
		new CityOpt("Document", "city.opt.document")
	};

	public static readonly IReadOnlyList<CityOpt> Details = new CityOpt[2]
	{
		new CityOpt("Blocks", "city.opt.blocks"),
		new CityOpt("Roofs", "city.opt.roofs")
	};

	public static readonly IReadOnlyList<CityOpt> Scopes = new CityOpt[2]
	{
		new CityOpt("All", "city.opt.all"),
		new CityOpt("Selected", "city.opt.selected")
	};

	public static readonly IReadOnlyList<CityOpt> YesNo = new CityOpt[2]
	{
		new CityOpt("Yes", "city.opt.yes"),
		new CityOpt("No", "city.opt.no")
	};

	public static readonly IReadOnlyList<CityOpt> Formats = new CityOpt[6]
	{
		new CityOpt("CityJSON", "city.opt.cityjson"),
		new CityOpt("IFC", "city.opt.ifc"),
		new CityOpt("OBJ", "city.opt.obj"),
		new CityOpt("GLTF", "city.opt.gltf"),
		new CityOpt("GLB", "city.opt.glb"),
		new CityOpt("DXF", "city.opt.dxf")
	};

	public static IEnumerable<IReadOnlyList<CityOpt>> AllLists()
	{
		yield return Edit;
		yield return Roofs;
		yield return Kinds;
		yield return Sources;
		yield return Details;
		yield return Scopes;
		yield return YesNo;
		yield return Formats;
	}

	/// <summary>The export format name (lower case, as <see cref="CityExporter"/> knows it) of an option name.</summary>
	public static string FormatOf(string optionName)
	{
		return optionName.ToLowerInvariant();
	}

	public static RoofType RoofOf(string optionName)
	{
		return (RoofType)Enum.Parse(typeof(RoofType), optionName, true);
	}

	public static CityKind KindOf(string optionName)
	{
		return (CityKind)Enum.Parse(typeof(CityKind), optionName, true);
	}

	/// <summary>The default slope (degrees) offered for a new roof form.</summary>
	public static double DefaultSlope(RoofType t)
	{
		switch (t)
		{
		case RoofType.Shed:
			return 12.0;
		case RoofType.Gable:
			return 35.0;
		case RoofType.Hip:
			return 30.0;
		case RoofType.Mansard:
			return 28.0;
		default:
			return 0.0;
		}
	}
}
