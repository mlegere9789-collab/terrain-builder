using System;
using System.Collections.Generic;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Plants;
using Terra.RhinoBuild;
using Terra.RhinoPlants;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Makes the planting and care calendar of gardens that TerrainGarden made: select beds or plants (or use every garden of the document), choose what to save, and get a spreadsheet file and a calendar file.</summary>
public sealed class TerrainGardenSchedule : TerraCommand
{
	public override string EnglishName => "TerrainGardenSchedule";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		List<RhinoObject> objects = PickGardens(doc);
		if (objects == null)
		{
			return Result.Cancel;
		}
		if (objects.Count == 0)
		{
			RhinoApp.WriteLine(Loc.T("plants.cmd.nobeds"));
			return Result.Failure;
		}
		List<GardenRecord> records = new List<GardenRecord>();
		foreach (RhinoObject o in objects)
		{
			try
			{
				GardenRecord r = PlantsObjects.Read(o);
				if (r != null)
				{
					records.Add(r);
				}
			}
			catch (TerraException ex)
			{
				PlantsCommon.Say(ex.Msg);
			}
		}
		GardenRecord firstBed = records.FirstOrDefault((GardenRecord r) => r.Kind == GardenKind.Bed);
		if (firstBed == null)
		{
			RhinoApp.WriteLine(Loc.T("plants.cmd.nobeds"));
			return Result.Failure;
		}
		PlantsSettings s = firstBed.ReadSettings();
		HashSet<string> ids = new HashSet<string>(StringComparer.Ordinal);
		foreach (GardenRecord r in records)
		{
			if (r.Kind == GardenKind.Plant)
			{
				ids.Add(r.Species);
			}
			else
			{
				foreach (BedEntry e in PlantPalette.Parse(r.ReadSettings().Get("Plants.List")))
				{
					ids.Add(e.SpeciesId);
				}
			}
		}
		List<PlantSpecies> plants = ids.OrderBy((string i) => i, StringComparer.Ordinal).Select((string i) => PlantLibrary.Get(i)).ToList();
		PlantsDialogContext ctx = PlantsCommon.Context(firstBed.Latitude, firstBed.Longitude);
		ctx.CalendarOnly = true;
		ctx.TitleKey = "plants.title.calendar";
		ctx.CalendarPlants = plants;
		PlantsDialogResult dr = PlantsCommon.Ask(s, ctx);
		if (dr == null)
		{
			return Result.Cancel;
		}
		s = dr.Settings;
		PlantsSite.Resolved site = PlantsCommon.ResolveSite(doc, s, firstBed.Latitude, firstBed.Longitude);
		if (site == null)
		{
			RhinoApp.WriteLine(Loc.T("plants.cmd.noclimate"));
			return Result.Failure;
		}
		ScheduleOptions so = new ScheduleOptions { Irrigated = s.Bool("Site.Irrigated"), IncludeWatering = s.Bool("Calendar.Watering"), Efficiency = s.Num("Calendar.Efficiency") };
		List<ScheduleItem> items = GardenSchedule.Build(plants, site.Climate, so);
		PlantsCommon.Say(PlantsMessages.CalendarReady(items.Count, plants.Count));
		string save = s.Get("Calendar.Save");
		PlantsCommon.WriteCalendar(doc, save == "none" ? "both" : save, items, PlantsCommon.YearOf(s));
		return Result.Success;
	}

	private static List<RhinoObject> PickGardens(RhinoDoc doc)
	{
		GetObject go = new GetObject();
		go.SetCommandPrompt(Loc.T("plants.cmd.pickbed"));
		go.AcceptNothing(true);
		go.EnablePreSelect(true, true);
		go.SubObjectSelect = false;
		go.AddOption(FloraCommon.Opt("Exit", "plants.opt.exit"));
		GetResult r = go.GetMultiple(1, 0);
		if (r == GetResult.Option)
		{
			return null;
		}
		if (r == GetResult.Nothing)
		{
			return PlantsObjects.All(doc);
		}
		if (r != GetResult.Object)
		{
			return null;
		}
		List<RhinoObject> list = new List<RhinoObject>();
		for (int i = 0; i < go.ObjectCount; i++)
		{
			RhinoObject o = go.Object(i).Object();
			if (o != null && PlantsObjects.IsGarden(o))
			{
				list.Add(o);
			}
		}
		return list;
	}
}
