using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainPickArea : TerraCommand
{
	public override string EnglishName => "TerrainPickArea";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0010: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Expected O, but got Unknown
		//IL_002c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0033: Invalid comparison between Unknown and I4
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)2097164,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt("Select a closed planar curve, or a surface, that outlines the area");
		val.EnablePreSelect(true, true);
		if ((int)val.Get() == 12)
		{
			ModelTransform modelTransform = Quick.StoredTransform(doc);
			if (modelTransform.OriginX == 0.0 && modelTransform.OriginY == 0.0)
			{
				Job job = TerraPlugin.Instance.LoadDefaults();
				modelTransform = BuildRunner.TransformFor(doc, job);
			}
			if (!RhinoAoi.TryFromObject(val.Object(0).Object(), modelTransform, doc.ModelAbsoluteTolerance, out Aoi aoi, out string error))
			{
				RhinoApp.WriteLine(error);
				return (Result)3;
			}
			Job job2 = TerraPlugin.Instance.LoadDefaults();
			job2.Aoi = aoi;
			job2.Document.AoiCurveId = ((val.Object(0).Object().Geometry is Curve) ? val.Object(0).ObjectId.ToString() : "");
			TerraPlugin.Instance.SaveDefaults(job2);
			RhinoApp.WriteLine($"Area set from the Rhino object: {aoi.Shape}, {Ui.CrsLabel(doc)} X {aoi.XMin:F2}..{aoi.XMax:F2}, Y {aoi.YMin:F2}..{aoi.YMax:F2}. Nodes are snapped to the source grid when built.");
			return (Result)0;
		}
		return (Result)1;
	}
}
