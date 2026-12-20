using System;
using System.Collections.Generic;
using System.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Audit;
using Terra.Core;
using Terra.Geodesy;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainProbe : TerraCommand
{
	public override string EnglishName => "TerrainProbe";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0012: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Expected O, but got Unknown
		//IL_0053: Unknown result type (might be due to invalid IL or missing references)
		//IL_0058: Unknown result type (might be due to invalid IL or missing references)
		//IL_005a: Unknown result type (might be due to invalid IL or missing references)
		//IL_005d: Invalid comparison between Unknown and I4
		//IL_0232: Unknown result type (might be due to invalid IL or missing references)
		//IL_0237: Unknown result type (might be due to invalid IL or missing references)
		//IL_024d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0266: Expected O, but got Unknown
		//IL_0267: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b1: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b4: Invalid comparison between Unknown and I4
		//IL_02b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0074: Unknown result type (might be due to invalid IL or missing references)
		//IL_007b: Expected O, but got Unknown
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_0090: Invalid comparison between Unknown and I4
		//IL_029c: Unknown result type (might be due to invalid IL or missing references)
		string jobId;
		Job job = Ui.CurrentJob(doc, out jobId);
		ModelTransform modelTransform = Ui.TransformOf(doc, jobId);
		GetPoint val = new GetPoint();
		((GetBaseClass)val).SetCommandPrompt("Pick a point on the terrain, or choose Coordinates to jump to a position");
		string text = doc.Strings.GetValue("Terra.SourceCrs");
		if (string.IsNullOrEmpty(text))
		{
			text = "EPSG:2154";
		}
		int num = ((GetBaseClass)val).AddOption("Coordinates");
		GetResult val2 = val.Get();
		double num2;
		double num3;
		double num4;
		Point3d val4 = default(Point3d);
		if ((int)val2 == 3 && ((GetBaseClass)val).Option().Index == num)
		{
			GetString val3 = new GetString();
			((GetBaseClass)val3).SetCommandPrompt("Position (for example 45.1234 5.6789, or 1059262 6305777)");
			if ((int)val3.GetLiteralString() != 13)
			{
				return (Result)1;
			}
			if (!LocationParser.TryParse(((GetBaseClass)val3).StringResult(), out LocationFix fix, out string error))
			{
				RhinoApp.WriteLine(string.IsNullOrEmpty(error) ? "That position could not be read." : error);
				return (Result)3;
			}
			(double X, double Y) tuple = ModelCrs.FromLonLat(text, fix.Lon, fix.Lat);
			num2 = tuple.X;
			num3 = tuple.Y;
			num4 = 0.0;
			if (job != null)
			{
				List<IDisposable> list = null;
				try
				{
					(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple2 = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
					IElevationSource item = tuple2.source;
					list = tuple2.handles;
					GridInfo info = item.Info;
					int num5 = (int)Math.Round((num2 - info.X0) / info.Dx);
					int num6 = (int)Math.Round((num3 - info.Y0) / info.Dy);
					float[] array = new float[1];
					if (num5 >= 0 && num6 >= 0 && num5 < info.Cols && num6 < info.Rows)
					{
						item.Read(new GridWindow(num5, num6, 1, 1), array);
						if (array[0] != info.NoData && !float.IsNaN(array[0]))
						{
							num4 = array[0];
						}
					}
				}
				catch (TerraException ex)
				{
					RhinoApp.WriteLine(ex.Msg.ToString());
				}
				finally
				{
					if (list != null)
					{
						foreach (IDisposable item3 in list)
						{
							item3.Dispose();
						}
					}
				}
			}
			var (num7, num8, num9) = modelTransform.Apply(num2, num3, num4);
			((Point3d)(ref val4))._002Ector(num7, num8, num9);
			ObjectAttributes a = new ObjectAttributes
			{
				LayerIndex = RhinoBuilders.EnsureLayer(doc, "Terrain::Sections", Color.Red),
				Name = "Probe " + fix.Description
			};
			RhinoStamp.AddPoint(doc, val4, a, RhinoStamp.FromDocument(doc, jobId), "probe");
			RhinoView activeView = doc.Views.ActiveView;
			RhinoViewport val5 = ((activeView != null) ? activeView.ActiveViewport : null);
			if (val5 != null)
			{
				val5.SetCameraTarget(val4, true);
			}
			doc.Views.Redraw();
		}
		else
		{
			if ((int)val2 != 8)
			{
				return (Result)1;
			}
			val4 = ((GetBaseClass)val).Point();
			(num2, num3, num4) = modelTransform.Invert(((Point3d)(ref val4)).X, ((Point3d)(ref val4)).Y, ((Point3d)(ref val4)).Z);
		}
		var (value, value2) = ModelCrs.ToLonLat(text, num2, num3);
		RhinoApp.WriteLine($"Rhino ({((Point3d)(ref val4)).X:F4}, {((Point3d)(ref val4)).Y:F4}, {((Point3d)(ref val4)).Z:F4}) -> {text} X {num2:F3} Y {num3:F3}; lat {value2:F7} lon {value:F7}; IGN69 altitude {num4:F3} m (exaggeration {modelTransform.Exaggeration:0.###}{((modelTransform.RotationDeg != 0.0) ? $", rotation {modelTransform.RotationDeg:0.###} deg undone" : "")})");
		if (job != null)
		{
			List<IDisposable> list2 = null;
			try
			{
				(IElevationSource source, AuditReport audit, List<IDisposable> handles) tuple6 = PipelineRunner.Prepare(job, BuildRunner.AuditOptionsFor(doc));
				IElevationSource item2 = tuple6.source;
				list2 = tuple6.handles;
				GridInfo info2 = item2.Info;
				int num10 = (int)Math.Round((num2 - info2.X0) / info2.Dx);
				int num11 = (int)Math.Round((num3 - info2.Y0) / info2.Dy);
				float[] array2 = new float[1];
				int num12;
				if (num10 >= 0 && num11 >= 0 && num10 < info2.Cols)
				{
					num12 = ((num11 < info2.Rows) ? 1 : 0);
					if (num12 != 0)
					{
						item2.Read(new GridWindow(num10, num11, 1, 1), array2);
					}
				}
				else
				{
					num12 = 0;
				}
				RhinoApp.WriteLine((num12 != 0 && array2[0] != info2.NoData && !float.IsNaN(array2[0])) ? $"Nearest source node (col {num10}, row {num11}) at ({info2.X(num10):F2}, {info2.Y(num11):F2}): {array2[0]} m" : "No source node with data at that position (outside the tiles or nodata).");
			}
			catch (TerraException ex2)
			{
				RhinoApp.WriteLine(ex2.Msg.ToString());
			}
			finally
			{
				if (list2 != null)
				{
					foreach (IDisposable item4 in list2)
					{
						item4.Dispose();
					}
				}
			}
		}
		return (Result)0;
	}
}
