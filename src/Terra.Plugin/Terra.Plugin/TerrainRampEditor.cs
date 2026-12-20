using System.Linq;
using Eto.Forms;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.UI;
using Terra.Core;
using Terra.RhinoBuild;
using Terra.Style;
using Terra.UI;

namespace Terra.Plugin;

public sealed class TerrainRampEditor : TerraCommand
{
	public override string EnglishName => "TerrainRampEditor";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Unknown result type (might be due to invalid IL or missing references)
		//IL_00e6: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0132: Unknown result type (might be due to invalid IL or missing references)
		//IL_0137: Unknown result type (might be due to invalid IL or missing references)
		//IL_0160: Unknown result type (might be due to invalid IL or missing references)
		//IL_0165: Unknown result type (might be due to invalid IL or missing references)
		Loc.French = Help.French;
		Job job = TerraPlugin.Instance.LoadDefaults();
		RampDefinition start = null;
		try
		{
			if (!string.IsNullOrWhiteSpace(job.Style.CustomRampJson))
			{
				start = RampDefinition.FromJson(job.Style.CustomRampJson);
			}
		}
		catch (TerraException)
		{
		}
		double zmin = 0.0;
		double zmax = 100.0;
		if (Ui.CurrentJob(doc, out string curId) != null && curId != null)
		{
			BoundingBox empty = BoundingBox.Empty;
			foreach (RhinoObject item3 in from o in RhinoBuilders.AllObjects(doc)
				where o.Attributes.GetUserString("Terra.JobId") == curId && o.Attributes.GetUserString("Terra.Kind") == "terrain"
				select o)
			{
				GeometryBase geometry = item3.Geometry;
				Mesh val = (Mesh)(object)((geometry is Mesh) ? geometry : null);
				((BoundingBox)(ref empty)).Union((val != null) ? ((GeometryBase)SectionProbe.TopSurface(val)).GetBoundingBox(true) : item3.Geometry.GetBoundingBox(true));
			}
			if (((BoundingBox)(ref empty)).IsValid)
			{
				ModelTransform t = Ui.TransformOf(doc, curId);
				Point3d val2 = ((BoundingBox)(ref empty)).Min;
				double item = t.Invert(0.0, 0.0, ((Point3d)(ref val2)).Z).Z;
				val2 = ((BoundingBox)(ref empty)).Max;
				double item2 = t.Invert(0.0, 0.0, ((Point3d)(ref val2)).Z).Z;
				if (item2 > item)
				{
					zmin = item;
					zmax = item2;
				}
			}
		}
		if (Ui.Scripted)
		{
			RhinoApp.WriteLine("The ramp editor needs a window. In a macro set Style.CustomRampJson with -_TerrainSet.");
			return (Result)3;
		}
		string text = ((Dialog<string>)(object)new RampEditorDialog(start, zmin, zmax)).ShowModal((Control)(object)RhinoEtoApp.MainWindow);
		if (text != null)
		{
			job.Style.CustomRampJson = text;
			TerraPlugin.Instance.SaveDefaults(job);
			RhinoApp.WriteLine("Custom colour ramp stored. TerrainRecolor or the next build uses it.");
			return (Result)0;
		}
		return (Result)1;
	}
}
