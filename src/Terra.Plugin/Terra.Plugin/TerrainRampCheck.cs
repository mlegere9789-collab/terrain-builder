using System.IO;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.Style;

namespace Terra.Plugin;

public sealed class TerrainRampCheck : TerraCommand
{
	public override string EnglishName => "TerrainRampCheck";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0041: Unknown result type (might be due to invalid IL or missing references)
		//IL_0046: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_00a2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0102: Unknown result type (might be due to invalid IL or missing references)
		//IL_012b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		Job job = TerraPlugin.Instance.LoadDefaults();
		double zmin = 0.0;
		double zmax = 100.0;
		if (Ui.CurrentJob(doc, out string rid) != null && rid != null)
		{
			BoundingBox empty = BoundingBox.Empty;
			foreach (RhinoObject item3 in from o in RhinoBuilders.AllObjects(doc)
				where o.Attributes.GetUserString("Terra.JobId") == rid && o.Attributes.GetUserString("Terra.Kind") == "terrain"
				select o)
			{
				GeometryBase geometry = item3.Geometry;
				Mesh val = (Mesh)(object)((geometry is Mesh) ? geometry : null);
				((BoundingBox)(ref empty)).Union((val != null) ? ((GeometryBase)SectionProbe.TopSurface(val)).GetBoundingBox(true) : item3.Geometry.GetBoundingBox(true));
			}
			if (((BoundingBox)(ref empty)).IsValid)
			{
				ModelTransform t = Ui.TransformOf(doc, rid);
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
		RampAccessibilityReport rampAccessibilityReport = RampAccessibility.Check(DerivedStage.RampFor(job.Style, zmin, zmax));
		RhinoApp.WriteLine(rampAccessibilityReport.ToText());
		string path = Path.Combine(Path.GetTempPath(), "terrain-ramp-check.svg");
		File.WriteAllText(path, rampAccessibilityReport.ToSvg());
		Ui.Open(path);
		if (rampAccessibilityReport.Passed)
		{
			return (Result)0;
		}
		return (Result)3;
	}
}
