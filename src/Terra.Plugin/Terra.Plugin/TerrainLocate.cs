using System;
using System.Globalization;
using Rhino;
using Rhino.Commands;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using Terra.AnyPlace;
using Terra.Core;
using Terra.Geodesy;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Centres the area on a place typed by name or position, anywhere on Earth. Names not in the built-in list go online only if you switched online place search on.</summary>
public sealed class TerrainLocate : TerraCommand
{
	public override string EnglishName => "TerrainLocate";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		OptionToggle online = new OptionToggle(AnyPlaceSettings.OnlineSearch, Loc.T("opt.no"), Loc.T("opt.yes"));
		string text = null;
		while (text == null)
		{
			GetString gs = new GetString();
			gs.SetCommandPrompt(Loc.T("cmd.locate.prompt"));
			gs.AcceptNothing(true);
			gs.AddOptionToggle(OptionPair.Of("OnlineSearch", Loc.T("opt.onlineSearch")), ref online);
			if (job.Place.Text.Length > 0)
			{
				gs.SetDefaultString(job.Place.Text);
			}
			GetResult r = gs.GetLiteralString();
			if (r == GetResult.Option)
			{
				AnyPlaceSettings.OnlineSearch = online.CurrentValue;
				continue;
			}
			if (r == GetResult.String)
			{
				text = gs.StringResult();
			}
			else if (r == GetResult.Nothing && job.Place.Text.Length > 0)
			{
				text = job.Place.Text;
			}
			else
			{
				return Result.Cancel;
			}
		}
		bool onlineAllowed = online.CurrentValue;
		bool french = Loc.French;
		PlaceFix fix = null;
		System.Collections.Generic.IReadOnlyList<PlaceChoice> choices = null;
		using (HttpClientGet http = new HttpClientGet(null, null, NetPurpose.PlaceSearch, () => onlineAllowed))
		{
			if (onlineAllowed)
			{
				RhinoApp.WriteLine(Loc.T("cmd.locate.searching"));
			}
			string typed = text;
			try
			{
				fix = RhinoWait.Run((ct, msgs) => PlaceResolver.ResolveAsync(typed, new ResolveOptions { OnlineAllowed = onlineAllowed, Http = http, French = french, SharedThrottle = true }, ct));
			}
			catch (TerraException ex) when (ex.Msg.Code == "E1410")
			{
				// several places or countries fit: the person says which one, nothing is picked by size
				choices = PlaceParser.Choices(typed);
				if (choices.Count < 2)
				{
					throw;
				}
			}
		}
		if (choices != null)
		{
			RhinoApp.WriteLine(Loc.F("cmd.locate.which", text.Trim()));
			for (int i = 0; i < choices.Count; i++)
			{
				RhinoApp.WriteLine((i + 1).ToString(CultureInfo.InvariantCulture) + ") " + choices[i].Display + "  [" + choices[i].Typed + "]");
			}
			GetInteger gw = new GetInteger();
			gw.SetCommandPrompt(Loc.T("cmd.locate.whichnumber"));
			gw.SetLowerLimit(1, false);
			gw.SetUpperLimit(choices.Count, false);
			gw.AcceptNothing(true);
			// Enter is not an answer here: nothing is picked for the person, so it ends the command like Esc
			if (gw.Get() != GetResult.Number)
			{
				return Result.Cancel;
			}
			fix = choices[(int)gw.Number() - 1].Fix;
		}
		else if (fix.Kind == PlaceKind.Online && fix.Alternatives.Count > 0)
		{
			RhinoApp.WriteLine("1) " + fix.Describe(french));
			for (int i = 0; i < fix.Alternatives.Count; i++)
			{
				RhinoApp.WriteLine((i + 2).ToString(CultureInfo.InvariantCulture) + ") " + fix.Alternatives[i].Describe(french));
			}
			GetInteger gi = new GetInteger();
			gi.SetCommandPrompt(Loc.T("cmd.locate.pick"));
			gi.SetDefaultInteger(1);
			gi.SetLowerLimit(1, false);
			gi.SetUpperLimit(fix.Alternatives.Count + 1, false);
			gi.AcceptNothing(true);
			GetResult gr = gi.Get();
			if (gr == GetResult.Cancel)
			{
				return Result.Cancel;
			}
			int pick = gr == GetResult.Number ? (int)gi.Number() : 1;
			if (pick >= 2)
			{
				fix = fix.Alternatives[pick - 2];
			}
		}
		foreach (Msg w in fix.Warnings)
		{
			RhinoApp.WriteLine(w.ToString());
		}
		GetNumber gn = new GetNumber();
		gn.SetCommandPrompt(Loc.T("cmd.locate.side"));
		gn.SetDefaultNumber(job.Place.AreaSide);
		gn.SetLowerLimit(10.0, false);
		gn.SetUpperLimit(100000.0, false);
		gn.AcceptNothing(true);
		GetResult sr = gn.Get();
		if (sr == GetResult.Cancel)
		{
			return Result.Cancel;
		}
		double side = sr == GetResult.Number ? gn.Number() : job.Place.AreaSide;
		string dataCrs = Ui.SourceCrsCode(doc);
		PlaceArea area;
		bool nameIt = false;
		try
		{
			area = PlaceWorkflow.AreaFor(fix, side, job.Place.Crs, dataCrs, false);
		}
		catch (TerraException ex) when (ex.Msg.Code == "E201")
		{
			CrsChoice auto = CrsResolver.AutoUtm(fix.Lat, fix.Lon);
			RhinoApp.WriteLine(Loc.T("place.nocrs"));
			GetOption go = new GetOption();
			go.AcceptNothing(true);
			go.SetCommandPrompt(Loc.T("cmd.locate.crs"));
			go.AcceptNothing(true);
			int optAuto = go.AddOption(OptionPair.Of("AutomaticZone", Loc.T("opt.autoZone")), OptionPair.Value(auto.Epsg.Replace(":", ""), auto.Epsg.Replace(":", "")));
			int optType = go.AddOption(OptionPair.Of("TypeCode", Loc.T("opt.typeCode")));
			GetResult cr = go.Get();
			if (cr != GetResult.Option)
			{
				return Result.Cancel;
			}
			string named = "";
			bool autoRequested = false;
			if (go.OptionIndex() == optAuto)
			{
				autoRequested = true;
			}
			else
			{
				GetString gc = new GetString();
				gc.AcceptNothing(true);
				gc.SetCommandPrompt(Loc.T("cmd.locate.crs.prompt"));
				gc.AcceptNothing(true);
				if (gc.GetLiteralString() != GetResult.String)
				{
					return Result.Cancel;
				}
				named = gc.StringResult();
			}
			area = PlaceWorkflow.AreaFor(fix, side, named, "", autoRequested);
			nameIt = true;
		}
		PlaceWorkflow.Record(job, fix, text, side, area, nameIt);
		TerraPlugin.Instance.SaveDefaults(job);
		foreach (Msg n in area.Notes)
		{
			RhinoApp.WriteLine(n.ToString());
		}
		PlacePlan recorded = PlacePlan.For(fix, side);
		RhinoApp.WriteLine(Loc.F("place.recorded", recorded.StatusLine(french)));
		string nearest = recorded.NearestLine(french);
		if (nearest.Length > 0)
		{
			// a typed position: the populated place nearest to it, offline
			RhinoApp.WriteLine(nearest);
		}
		RhinoApp.WriteLine(Loc.F("place.centred", area.Aoi.XMin.ToString("F1", CultureInfo.InvariantCulture), area.Aoi.XMax.ToString("F1", CultureInfo.InvariantCulture), area.Aoi.YMin.ToString("F1", CultureInfo.InvariantCulture), area.Aoi.YMax.ToString("F1", CultureInfo.InvariantCulture), area.Crs.Epsg));
		if (fix.Kind == PlaceKind.Online)
		{
			RhinoApp.WriteLine(Loc.T("place.credit.nominatim"));
		}
		RhinoApp.WriteLine(Loc.T("cmd.locate.next"));
		return Result.Success;
	}
}
