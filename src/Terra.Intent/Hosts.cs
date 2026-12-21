using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.Figures;

namespace Terra.Intent;

public enum ChangeMode
{
	Set,
	Add,
	Scale
}

/// <summary>A number to put, add or multiply (metres, degrees, years).</summary>
public sealed class NumberChange
{
	public ChangeMode Mode;

	public double Value;

	public double Apply(double current)
	{
		switch (Mode)
		{
		case ChangeMode.Add:
			return current + Value;
		case ChangeMode.Scale:
			return current * Value;
		default:
			return Value;
		}
	}

	public override string ToString() => Mode + " " + Value.ToString("R", CultureInfo.InvariantCulture);
}

/// <summary>People, animals and crowds. The Rhino shell asks for a point or an area while it runs.</summary>
public interface IFigureIntentHost
{
	int AddPeople(FigurePersonOptions person, int count);

	int AddAnimals(FigureAnimalOptions animal, int count);

	int AddCrowd(FigureCrowdOptions crowd);

	/// <summary>Applies the edits to every selected Terrain Builder person; returns how many changed.</summary>
	int EditSelectedPeople(IReadOnlyList<FigureEdit> edits);
}

public sealed class FloraRequest
{
	/// <summary>tree.add, lawn.add, tree.edit or lawn.edit.</summary>
	public string Mode = "";

	public string SpeciesId = "";

	/// <summary>Tree height in metres (add: absolute or empty; edit: set, add or scale).</summary>
	public NumberChange Height;

	public int Count = 1;

	public string Pattern = "";

	public string Season = "";

	/// <summary>Mowing height in metres.</summary>
	public NumberChange MowHeight;

	public string Irrigation = "";

	public bool AllObjects;
}

public interface IFloraIntentHost
{
	/// <summary>Plants, makes or changes trees and lawns; returns how many objects were made or changed.</summary>
	int Run(FloraRequest request);
}

public sealed class SunRequest
{
	/// <summary>set, shadows, hours or series.</summary>
	public string Kind = "set";

	public string Date = "";

	public string Time = "";

	public string FirstDate = "";

	public string LastDate = "";

	public string PlaceName = "";

	public double Latitude = double.NaN;

	public double Longitude = double.NaN;
}

public interface ISunIntentHost
{
	bool Run(SunRequest request);
}

public sealed class CityIntentRequest
{
	/// <summary>edit, update, export, report or build.</summary>
	public string Action = "";

	public NumberChange Height;

	public string Roof = "";

	public bool Delete;

	/// <summary>True to lock, false to unlock, null for no change.</summary>
	public bool? Lock;

	public string Format = "";

	public bool AllObjects;
}

public interface ICityIntentHost
{
	int Run(CityIntentRequest request);
}

public interface IPlaceIntentHost
{
	/// <summary>Moves the document's working place to the position (the model is not rebuilt).</summary>
	bool Locate(double latitude, double longitude, string label);
}

/// <summary>Moves selected objects. Distances are metres in the model's plan; the host converts with RhinoUnits.</summary>
public interface IGeometryIntentHost
{
	/// <summary>Rotates the object about the vertical axis through the given plan point; degrees counter-clockwise seen from above.</summary>
	bool RotateAbout(string objectId, double angleDeg, double pivotX, double pivotY);

	int RotateSelection(double angleDeg);

	int MoveSelection(double dx, double dy, double dz);

	int ScaleSelection(double factor);
}

/// <summary>A report or a render that another module provides. The language layer only passes the request on.</summary>
public interface IModuleIntentHost
{
	bool Run(string operationId, IDictionary<string, string> slots, out string message);
}

/// <summary>A command of the plug-in that a request in words starts (build, audit, export ...). <see cref="Macro"/> is exactly what Rhino runs, with the values of the request as the answers to the command's prompts.</summary>
public sealed class TerrainRequest
{
	/// <summary>The operation id (terrain.build, terrain.export ...).</summary>
	public string Action = "";

	public string Macro = "";

	public SortedDictionary<string, string> Slots = new SortedDictionary<string, string>(StringComparer.Ordinal);
}

public interface ITerrainIntentHost
{
	/// <summary>Starts the command when the plan has finished (a running command cannot start another one). False with a message when it cannot be started.</summary>
	bool Run(TerrainRequest request, out string message);
}

/// <summary>The saved settings of the plug-in: the job defaults every dialog starts from, and the settings of the plant tools. A request in words that carries a value (a size, a time, a place) writes it here before the window opens.</summary>
public interface ISettingsIntentHost
{
	Job Load();

	void Save(Job job);

	/// <summary>Sets settings of the plant tools (path, value); false with the reason when one is refused.</summary>
	bool SetPlants(IList<KeyValuePair<string, string>> settings, out string error);
}

/// <summary>Shows and hides the layers of Terrain Builder by the plain names of <see cref="LayerGroups"/>.</summary>
public interface ILayerIntentHost
{
	/// <summary>Sets the visibility of every layer of the group; returns how many layers changed (0 when the group has none in this document).</summary>
	int SetVisible(string group, bool visible);
}

/// <summary>A layer of a group that was not changed, and why (QC10-18).</summary>
public sealed class LayerSkip
{
	public LayerSkip(string path, bool isCurrent)
	{
		Path = path;
		IsCurrent = isCurrent;
	}

	public string Path { get; }

	/// <summary>True when the layer is the current layer of the document, which Rhino does not hide; false when Rhino refused the change for another reason.</summary>
	public bool IsCurrent { get; }
}

/// <summary>A layer host that says which layers it could not change (Rhino never hides the current layer), so that the plan can tell the person instead of reporting a smaller count.</summary>
public interface ILayerIntentHostDetail : ILayerIntentHost
{
	/// <summary>Like <see cref="ILayerIntentHost.SetVisible(string, bool)"/>; the layers that were asked to change and did not are added to <paramref name="notChanged"/>.</summary>
	int SetVisible(string group, bool visible, IList<LayerSkip> notChanged);
}
