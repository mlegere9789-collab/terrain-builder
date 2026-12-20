using System;
using System.Collections.Generic;
using System.Linq;

namespace Terra.Core;

/// <summary>One example of the tutorial: the file, its coordinate system, the area it builds and the texts of its steps.</summary>
public sealed class TutorialEntry
{
	/// <summary>Letters and digits only: it is the name of the option that picks the example.</summary>
	public string Id { get; }

	/// <summary>The file as it is shipped next to the plug-in (folder "tutorial").</summary>
	public string FileName { get; }

	/// <summary>The manifest resource name of the same file inside the plug-in (the fallback when the folder is missing).</summary>
	public string EmbeddedName => "Terra.Tutorial." + FileName;

	public string Crs { get; }

	public string CrsName { get; }

	/// <summary>The unit of the horizontal coordinates, for the texts: m or ft.</summary>
	public string Unit { get; }

	public double XMin { get; }

	public double YMin { get; }

	public double XMax { get; }

	public double YMax { get; }

	/// <summary>True for an invented tile: it says so in its steps, its provenance and its attribution file.</summary>
	public bool Synthetic { get; }

	/// <summary>The prefix of the string-table keys of its six steps ("tutorial." gives "tutorial.1" ... "tutorial.6").</summary>
	public string StepPrefix { get; }

	/// <summary>The string-table key of the line that describes the example in the chooser.</summary>
	public string ChoiceKey { get; }

	public string AoiName { get; }

	/// <summary>False only for the first example, which reproduces the 1.0.0 solid of 82,398 triangles.</summary>
	public bool CleanWalls { get; }

	public TutorialEntry(string id, string fileName, string crs, string crsName, string unit, double xMin, double yMin, double xMax, double yMax, bool synthetic, string stepPrefix, string choiceKey, string aoiName, bool cleanWalls)
	{
		Id = id;
		FileName = fileName;
		Crs = crs;
		CrsName = crsName;
		Unit = unit;
		XMin = xMin;
		YMin = yMin;
		XMax = xMax;
		YMax = yMax;
		Synthetic = synthetic;
		StepPrefix = stepPrefix;
		ChoiceKey = choiceKey;
		AoiName = aoiName;
		CleanWalls = cleanWalls;
	}
}

/// <summary>The examples of TerrainTutorial, one list for the command, the package and the tests (QC-1 N-17).</summary>
public static class TutorialCatalog
{
	/// <summary>
	/// Two SYNTHETIC examples that work for a person anywhere (a southern-hemisphere UTM zone, an Albers equal-area conic grid, both in metres) and one real one (a villa on a coast).
	/// The first one is the default (Enter), so that no country is the default. A foot-based tile was tried: the pipeline refuses horizontal feet on purpose (E207).
	/// </summary>
	public static IReadOnlyList<TutorialEntry> All { get; } = new List<TutorialEntry>
	{
		new TutorialEntry("SyntheticMetres", "Synthetic_UTM35S_metres.tif", "EPSG:32735", "WGS 84 / UTM zone 35S", "m", 420010.0, 7210010.0, 420110.0, 7210110.0, synthetic: true, "tutorial.syn.", "tutorial.choice.synm", "Synthetic A", cleanWalls: true),
		new TutorialEntry("SyntheticAlbers", "Synthetic_Albers_metres.tif", "EPSG:3577", "GDA94 / Australian Albers", "m", 278010.0, -3602390.0, 278100.0, -3602300.0, synthetic: true, "tutorial.syn.", "tutorial.choice.syna", "Synthetic B", cleanWalls: true),
		new TutorialEntry("Villa", TutorialData.FileName, "EPSG:2154", "RGF93 / Lambert-93", "m", 1059242.0, 6305757.0, 1059342.0, 6305857.0, synthetic: false, "tutorial.", "tutorial.choice.villa", "E-1027", cleanWalls: false)
	};

	/// <summary>The example Enter takes: a synthetic one, so that no place is the default.</summary>
	public static TutorialEntry Default => All[0];

	public static TutorialEntry Find(string id)
	{
		return All.FirstOrDefault((TutorialEntry e) => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase)) ?? Default;
	}

	/// <summary>Every file the package has to carry in its tutorial folder.</summary>
	public static IEnumerable<string> ShippedFiles => All.Select((TutorialEntry e) => e.FileName);
}
