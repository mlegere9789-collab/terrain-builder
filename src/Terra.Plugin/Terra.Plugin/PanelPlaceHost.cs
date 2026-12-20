using Rhino;
using Rhino.PlugIns;
using Terra.AnyPlace;
using Terra.Core;
using Terra.UI;

namespace Terra.Plugin;

/// <summary>Connects the panel's "Where?" box to the plug-in: persistent settings, the job and the model's coordinate system.</summary>
internal sealed class PanelPlaceHost : IPlaceHost
{
	public bool OnlineSearch
	{
		get
		{
			return AnyPlaceSettings.OnlineSearch;
		}
		set
		{
			AnyPlaceSettings.OnlineSearch = value;
		}
	}

	public bool OnlineData
	{
		get
		{
			return AnyPlaceSettings.OnlineData;
		}
		set
		{
			AnyPlaceSettings.OnlineData = value;
		}
	}

	public string KnownCrs
	{
		get
		{
			Job job = TerraPlugin.Instance.LoadDefaults();
			string fromDoc = Ui.SourceCrsCode(RhinoDoc.ActiveDoc);
			return job.Place.Crs.Length > 0 ? job.Place.Crs : fromDoc;
		}
	}

	public double AreaSide
	{
		get
		{
			return TerraPlugin.Instance.LoadDefaults().Place.AreaSide;
		}
		set
		{
			Job job = TerraPlugin.Instance.LoadDefaults();
			job.Place.AreaSide = value;
			TerraPlugin.Instance.SaveDefaults(job);
		}
	}

	public string LastText => TerraPlugin.Instance.LoadDefaults().Place.Text;

	public bool FirstRunHintPending => !((PlugIn)TerraPlugin.Instance).Settings.GetBool("placeHintShown", false);

	public void FirstRunHintShown()
	{
		((PlugIn)TerraPlugin.Instance).Settings.SetBool("placeHintShown", true);
	}

	public PlaceArea UsePlace(PlaceFix fix, string typed, double side, bool autoZone)
	{
		Job job = TerraPlugin.Instance.LoadDefaults();
		PlaceArea area = PlaceWorkflow.AreaFor(fix, side, job.Place.Crs, Ui.SourceCrsCode(RhinoDoc.ActiveDoc), autoZone);
		PlaceWorkflow.Record(job, fix, typed, side, area, autoZone);
		TerraPlugin.Instance.SaveDefaults(job);
		return area;
	}

	public void RunCommand(string command)
	{
		RhinoApp.RunScript(command, false);
	}
}
