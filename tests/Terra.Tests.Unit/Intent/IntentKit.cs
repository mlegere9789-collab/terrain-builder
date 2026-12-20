using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;
using Terra.Figures;
using Terra.Intent;
using Terra.Materials;

namespace Terra.Tests.Intent;

/// <summary>A document stand-in: records what the steps ask for and lets a test make a step fail.</summary>
internal sealed class FakeHost : IIntentHost, IFigureIntentHost, IFloraIntentHost, ISunIntentHost, ICityIntentHost, IPlaceIntentHost, IGeometryIntentHost, IMaterialHost, IModuleIntentHost
{
	public List<string> Log = new List<string>();

	public int Begun;

	public int Ended;

	public int Undone;

	public string FailOn = "";

	public Dictionary<Type, object> Extra = new Dictionary<Type, object>();

	public T Service<T>() where T : class
	{
		if (Extra.TryGetValue(typeof(T), out object o))
		{
			return o as T;
		}
		return this as T;
	}

	public void BeginPlan(string title)
	{
		Begun++;
		Log.Add("begin " + title);
	}

	public void EndPlan()
	{
		Ended++;
	}

	public bool UndoPlan()
	{
		Undone++;
		Log.Add("undo");
		return true;
	}

	public void Report(string text)
	{
		Log.Add("report " + text);
	}

	private int Do(string what, int n = 1)
	{
		Log.Add(what);
		return FailOn.Length > 0 && what.StartsWith(FailOn, StringComparison.Ordinal) ? 0 : n;
	}

	public int AddPeople(FigurePersonOptions person, int count) => Do("people " + count + " age " + person.Age + " " + person.Activity, count);

	public int AddAnimals(FigureAnimalOptions animal, int count) => Do("animals " + count + " " + animal.Species + " " + animal.Pose, count);

	public int AddCrowd(FigureCrowdOptions crowd) => Do("crowd " + crowd.Count + " " + crowd.Profile, Math.Max(1, crowd.Count));

	public int EditSelectedPeople(IReadOnlyList<FigureEdit> edits) => Do("edit people " + string.Join(";", edits.Select(e => e.Property + " " + e.Mode + " " + e.Number + e.Text)));

	public int Run(FloraRequest r) => Do("flora " + r.Mode + " " + r.SpeciesId + " " + r.Count + " " + (r.Height != null ? r.Height.ToString() : "") + " " + r.Irrigation);

	public bool Run(SunRequest r)
	{
		Do("sun " + r.Kind + " " + r.Date + " " + r.Time + " " + r.PlaceName);
		return FailOn != "sun";
	}

	public int Run(CityIntentRequest r) => Do("city " + r.Action + " " + r.Format + " " + r.Roof + " " + (r.Height != null ? r.Height.ToString() : "") + " " + r.Delete);

	public bool Locate(double latitude, double longitude, string label)
	{
		Do("locate " + label);
		return true;
	}

	public bool RotateAbout(string objectId, double angleDeg, double pivotX, double pivotY)
	{
		Do("rotate " + objectId + " " + Math.Round(angleDeg, 3) + " about " + Math.Round(pivotX, 3) + "," + Math.Round(pivotY, 3));
		return FailOn != "rotate";
	}

	public int RotateSelection(double angleDeg) => Do("rotate selection " + angleDeg);

	public int MoveSelection(double dx, double dy, double dz) => Do("move " + dx + " " + dy + " " + dz);

	public int ScaleSelection(double factor) => Do("scale " + factor);

	public bool Run(string operationId, IDictionary<string, string> slots, out string message)
	{
		Log.Add("module " + operationId);
		message = "opened " + operationId;
		return FailOn != "module";
	}

	public int Apply(MaterialScope scope, PbrMaterial material, MaterialStyle style) => Do("material " + scope + " " + material.Id);

	public int Adjust(MaterialScope scope, Func<MaterialStyle, MaterialStyle> change) => Do("adjust " + scope);

	public int Undo() => Do("material undo");

	public void SetSky(SkySpec sky)
	{
		Log.Add("sky " + sky.Id);
	}

	public void Show(IReadOnlyList<PbrMaterial> materials)
	{
		Log.Add("list " + materials.Count);
	}
}
