using System;
using System.Collections.Generic;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainDeviation : TerraCommand
{
	public override string EnglishName => "TerrainDeviation";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Expected O, but got Unknown
		//IL_003a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0041: Invalid comparison between Unknown and I4
		//IL_0045: Unknown result type (might be due to invalid IL or missing references)
		//IL_004b: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Invalid comparison between Unknown and I4
		//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_0130: Unknown result type (might be due to invalid IL or missing references)
		//IL_0135: Unknown result type (might be due to invalid IL or missing references)
		//IL_0219: Unknown result type (might be due to invalid IL or missing references)
		//IL_021e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0229: Unknown result type (might be due to invalid IL or missing references)
		//IL_0230: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null)
		{
			RhinoApp.WriteLine("No terrain job found.");
			return (Result)3;
		}
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)48
		};
		((GetBaseClass)val).SetCommandPrompt("Select the terrain");
		val.EnablePreSelect(true, true);
		if ((int)val.Get() == 12)
		{
			GetNumber val2 = new GetNumber();
			((GetBaseClass)val2).SetCommandPrompt("Colour scale: difference shown in red (m)");
			((GetBaseClass)val2).SetDefaultNumber(Math.Max(job.Surface.MaxError, 0.01));
			if ((int)val2.Get() == 4)
			{
				ModelTransform xf = Ui.TransformOf(doc, jobId, val.Object(0).Object());
				Mesh val3 = Ui.MeshOf(val.Object(0));
				if (val3 != null)
				{
					double[] array = new double[val3.Vertices.Count * 3];
					List<int> list = new List<int>();
					for (int i = 0; i < val3.Vertices.Count; i++)
					{
						Point3d val4 = val3.Vertices.Point3dAt(i);
						array[3 * i] = ((Point3d)(ref val4)).X;
						array[3 * i + 1] = ((Point3d)(ref val4)).Y;
						array[3 * i + 2] = ((Point3d)(ref val4)).Z;
					}
					foreach (MeshFace face in val3.Faces)
					{
						MeshFace current = face;
						list.Add(((MeshFace)(ref current)).A);
						list.Add(((MeshFace)(ref current)).B);
						list.Add(((MeshFace)(ref current)).C);
						if (((MeshFace)(ref current)).IsQuad)
						{
							list.Add(((MeshFace)(ref current)).A);
							list.Add(((MeshFace)(ref current)).C);
							list.Add(((MeshFace)(ref current)).D);
						}
					}
					var (src, _, list2) = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
					try
					{
						Mesh heatMap = DeviationMesh.Build(src, job.Aoi, array, list.ToArray(), xf, ((GetBaseClass)val2).Number());
						PreviewConduit obj = new PreviewConduit
						{
							HeatMap = heatMap
						};
						((DisplayConduit)obj).Enabled = true;
						PreviewConduit previewConduit = obj;
						try
						{
							doc.Views.Redraw();
							if (!Ui.Scripted)
							{
								GetOption val5 = new GetOption();
								((GetBaseClass)val5).SetCommandPrompt("Deviation heat map (blue = 0, red = scale). Press Enter to close");
								((GetBaseClass)val5).AcceptNothing(true);
								val5.Get();
							}
						}
						finally
						{
							previewConduit.Close();
							doc.Views.Redraw();
						}
					}
					finally
					{
						foreach (IDisposable item in list2)
						{
							item.Dispose();
						}
					}
					return (Result)0;
				}
				return (Result)3;
			}
			return (Result)1;
		}
		return (Result)1;
	}
}
