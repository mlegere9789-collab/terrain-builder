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

public sealed class TerrainCompare : TerraCommand
{
	public override string EnglishName => "TerrainCompare";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0026: Expected O, but got Unknown
		//IL_0032: Unknown result type (might be due to invalid IL or missing references)
		//IL_0039: Invalid comparison between Unknown and I4
		//IL_003d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0043: Expected O, but got Unknown
		//IL_0076: Unknown result type (might be due to invalid IL or missing references)
		//IL_007c: Invalid comparison between Unknown and I4
		//IL_010c: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a7: Unknown result type (might be due to invalid IL or missing references)
		//IL_0264: Unknown result type (might be due to invalid IL or missing references)
		//IL_0269: Unknown result type (might be due to invalid IL or missing references)
		//IL_0274: Unknown result type (might be due to invalid IL or missing references)
		//IL_027b: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0142: Unknown result type (might be due to invalid IL or missing references)
		//IL_0297: Unknown result type (might be due to invalid IL or missing references)
		//IL_019a: Unknown result type (might be due to invalid IL or missing references)
		//IL_019f: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		if (job == null)
		{
			RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainAnnotate.2"));
			return (Result)3;
		}
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)32
		};
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainCompare.1"));
		if ((int)val.Get() != 12)
		{
			return (Result)1;
		}
		GetOption val2 = new GetOption();
		val2.AcceptNothing(true);
		((GetBaseClass)val2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainCompare.2"));
		int num = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Ghost"));
		int num2 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("HeatMap"));
		int num3 = ((GetBaseClass)val2).AddOption(CmdOpt.Pair("Both"));
		if ((int)val2.Get() != 3)
		{
			return (Result)1;
		}
		int index = ((GetBaseClass)val2).Option().Index;
		using PipelineResult pipelineResult = Quick.Surface(doc, job);
		PreviewConduit previewConduit = new PreviewConduit();
		((DisplayConduit)previewConduit).Enabled = true;
		PreviewConduit previewConduit2 = previewConduit;
		try
		{
			if (index == num || index == num3)
			{
				previewConduit2.Ghost = RhinoBuilders.ToMesh(pipelineResult.Parts[0], out var _);
			}
			ModelTransform xf = Quick.StoredTransform(doc, jobId);
			if (index == num2 || index == num3)
			{
				Mesh val3 = Ui.MeshOf(val.Object(0));
				if (val3 == null)
				{
					RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainCompare.4"));
					return (Result)3;
				}
				double[] array = new double[val3.Vertices.Count * 3];
				List<int> list = new List<int>();
				for (int i = 0; i < val3.Vertices.Count; i++)
				{
					Point3d val4 = val3.Vertices.Point3dAt(i);
					array[3 * i] = val4.X;
					array[3 * i + 1] = val4.Y;
					array[3 * i + 2] = val4.Z;
				}
				foreach (MeshFace face in val3.Faces)
				{
					MeshFace current = face;
					list.Add(current.A);
					list.Add(current.B);
					list.Add(current.C);
					if (current.IsQuad)
					{
						list.Add(current.A);
						list.Add(current.C);
						list.Add(current.D);
					}
				}
				previewConduit2.HeatMap = DeviationMesh.Build(pipelineResult.Source, job.Aoi, array, list.ToArray(), xf, Math.Max(job.Surface.MaxError, 0.01));
			}
			doc.Views.Redraw();
			if (!Ui.Scripted)
			{
				GetOption val5 = new GetOption();
				((GetBaseClass)val5).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainCompare.3"));
				((GetBaseClass)val5).AcceptNothing(true);
				val5.Get();
			}
		}
		finally
		{
			previewConduit2.Close();
			doc.Views.Redraw();
		}
		return (Result)0;
	}
}
