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
