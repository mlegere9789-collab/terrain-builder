using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainSectionProbe : TerraCommand
{
	public override string EnglishName => "TerrainSectionProbe";

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0013: Unknown result type (might be due to invalid IL or missing references)
		//IL_001b: Expected O, but got Unknown
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0036: Invalid comparison between Unknown and I4
		//IL_00fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_013d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0147: Expected O, but got Unknown
		//IL_015d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0163: Invalid comparison between Unknown and I4
		//IL_0194: Unknown result type (might be due to invalid IL or missing references)
		//IL_019e: Expected O, but got Unknown
		//IL_01ba: Unknown result type (might be due to invalid IL or missing references)
		//IL_01d1: Unknown result type (might be due to invalid IL or missing references)
		//IL_01f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_01fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0219: Unknown result type (might be due to invalid IL or missing references)
		//IL_021c: Invalid comparison between Unknown and I4
		//IL_022c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0237: Unknown result type (might be due to invalid IL or missing references)
		//IL_032e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0335: Expected O, but got Unknown
		//IL_0335: Unknown result type (might be due to invalid IL or missing references)
		//IL_033a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0350: Unknown result type (might be due to invalid IL or missing references)
		//IL_035d: Expected O, but got Unknown
		//IL_03a6: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_03c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_03ca: Expected O, but got Unknown
		//IL_03cd: Unknown result type (might be due to invalid IL or missing references)
		//IL_03d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_03df: Unknown result type (might be due to invalid IL or missing references)
		//IL_03f6: Expected O, but got Unknown
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)48,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainCutFill.1"));
		val.EnablePreSelect(true, true);
		if ((int)val.Get() == 12)
		{
			ObjRef val2 = val.Object(0);
			Mesh mesh = val2.Mesh();
			if (mesh == null)
			{
				Brep val3 = val2.Brep();
				if (val3 != null)
				{
					mesh = NativeStage.BrepToMesh(val3);
				}
			}
			if (mesh == null || mesh.Faces.Count == 0)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainSectionProbe.3"));
				return (Result)3;
			}
			mesh = SectionProbe.TopSurface(mesh);
			if (mesh.Faces.Count == 0)
			{
				RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainSectionProbe.4"));
				return (Result)3;
			}
			Ui.JobOf(doc, val2.Object(), out string jobId);
			ModelTransform modelTransform = Ui.TransformOf(doc, jobId, val2.Object());
			double us = ((modelTransform.Scale > 0.0) ? modelTransform.Scale : RhinoUnits.UnitsPerMetre(doc, out bool _));
			double exag = ((modelTransform.Exaggeration > 0.0) ? modelTransform.Exaggeration : 1.0);
			GetPoint a = new GetPoint();
			a.AcceptNothing(true);
			((GetBaseClass)a).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSectionProbe.1"));
			if ((int)a.Get() == 8)
			{
				PreviewConduit previewConduit = new PreviewConduit();
				((DisplayConduit)previewConduit).Enabled = true;
				PreviewConduit conduit = previewConduit;
				Stopwatch sw = Stopwatch.StartNew();
				double last = -1.0;
				GetPoint b2 = new GetPoint();
				b2.AcceptNothing(true);
				((GetBaseClass)b2).SetCommandPrompt(Terra.Core.Localization.T("cmd.TerrainSectionProbe.2"));
				b2.SetBasePoint(((GetBaseClass)a).Point(), true);
				b2.DrawLineFromPoint(((GetBaseClass)a).Point(), true);
				b2.DynamicDraw += delegate(object? _, GetPointDrawEventArgs e)
				{
					//IL_0080: Unknown result type (might be due to invalid IL or missing references)
					//IL_0086: Unknown result type (might be due to invalid IL or missing references)
					if (sw.Elapsed.TotalMilliseconds - last < 40.0)
					{
						SectionProbe.DrawGraph(((DrawEventArgs)e).Display, ((DrawEventArgs)e).Viewport.Bounds, conduit.ProbeProfile ?? new List<(double, double)>(), conduit.ProbeText);
					}
					else
					{
						last = sw.Elapsed.TotalMilliseconds;
						List<(double, double)> list2 = SectionProbe.Profile(mesh, ((GetBaseClass)a).Point(), e.CurrentPoint);
						conduit.ProbeProfile = list2;
						(double, double, double, double) tuple2 = SectionProbe.Stats(list2, exag);
						conduit.ProbeText = Terra.Core.Localization.F("cmd.sectionprobe.stats", (tuple2.Item1 / us).ToString("F1", System.Globalization.CultureInfo.InvariantCulture), (tuple2.Item2 / us).ToString("F1", System.Globalization.CultureInfo.InvariantCulture), (tuple2.Item3 / us).ToString("F1", System.Globalization.CultureInfo.InvariantCulture), tuple2.Item4.ToString("F0", System.Globalization.CultureInfo.InvariantCulture));
						SectionProbe.DrawGraph(((DrawEventArgs)e).Display, ((DrawEventArgs)e).Viewport.Bounds, list2, conduit.ProbeText);
					}
				};
				GetResult val4;
				try
				{
					val4 = b2.Get();
				}
				finally
				{
					conduit.Close();
					doc.Views.Redraw();
				}
				if ((int)val4 == 8)
				{
					List<(double, double)> list = SectionProbe.Profile(mesh, ((GetBaseClass)a).Point(), ((GetBaseClass)b2).Point());
					if (list.Count < 2)
					{
						RhinoApp.WriteLine(Terra.Core.Localization.T("cmd.TerrainSectionProbe.5"));
						return (Result)3;
					}
					(double, double, double, double) tuple = SectionProbe.Stats(list, exag);
					RhinoApp.WriteLine(Terra.Core.Localization.F("cmd.TerrainSectionProbe.6", tuple.Item1 / us, tuple.Item2 / us, tuple.Item3 / us, tuple.Item4));
					PolylineCurve c = new PolylineCurve(list.Select<(double, double), Point3d>(delegate((double d, double z) q)
					{
						//IL_0008: Unknown result type (might be due to invalid IL or missing references)
						//IL_000d: Unknown result type (might be due to invalid IL or missing references)
						//IL_001b: Unknown result type (might be due to invalid IL or missing references)
						//IL_0020: Unknown result type (might be due to invalid IL or missing references)
						//IL_002f: Unknown result type (might be due to invalid IL or missing references)
						//IL_0034: Unknown result type (might be due to invalid IL or missing references)
						//IL_0042: Unknown result type (might be due to invalid IL or missing references)
						//IL_0047: Unknown result type (might be due to invalid IL or missing references)
						//IL_006c: Unknown result type (might be due to invalid IL or missing references)
						//IL_0071: Unknown result type (might be due to invalid IL or missing references)
						//IL_008e: Unknown result type (might be due to invalid IL or missing references)
						//IL_0093: Unknown result type (might be due to invalid IL or missing references)
						//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
						Point3d val8 = ((GetBaseClass)b2).Point();
						double x = val8.X;
						val8 = ((GetBaseClass)a).Point();
						double num3 = x - val8.X;
						val8 = ((GetBaseClass)b2).Point();
						double y3 = val8.Y;
						val8 = ((GetBaseClass)a).Point();
						Vector3d val9 = default(Vector3d);
						val9 = new Vector3d(num3, y3 - val8.Y, 0.0);
						val9.Unitize();
						val8 = ((GetBaseClass)a).Point();
						double num4 = val8.X + val9.X * q.d;
						val8 = ((GetBaseClass)a).Point();
						return new Point3d(num4, val8.Y + val9.Y * q.d, q.z);
					}));
					ObjectAttributes val5 = new ObjectAttributes
					{
						LayerIndex = RhinoBuilders.EnsureLayer(doc, "Terrain::Sections", Color.DarkRed),
						Name = "Terrain profile"
					};
					RhinoObject val6 = val2.Object();
					StampInfo s = ((val6 != null && val6.Attributes.GetUserString("Terra.JobId") != null) ? RhinoStamp.FromObject(val6) : StampInfo.Unlinked);
					RhinoStamp.AddCurve(doc, (Curve)(object)c, val5, s, "profile");
					BoundingBox bb = ((GeometryBase)mesh).GetBoundingBox(true);
					PolylineCurve c2 = new PolylineCurve(list.Select<(double, double), Point3d>(delegate((double d, double z) q)
					{
						//IL_0006: Unknown result type (might be due to invalid IL or missing references)
						//IL_000b: Unknown result type (might be due to invalid IL or missing references)
						//IL_0020: Unknown result type (might be due to invalid IL or missing references)
						//IL_0025: Unknown result type (might be due to invalid IL or missing references)
						//IL_003c: Unknown result type (might be due to invalid IL or missing references)
						//IL_0041: Unknown result type (might be due to invalid IL or missing references)
						//IL_004f: Unknown result type (might be due to invalid IL or missing references)
						//IL_0054: Unknown result type (might be due to invalid IL or missing references)
						//IL_0065: Unknown result type (might be due to invalid IL or missing references)
						//IL_006a: Unknown result type (might be due to invalid IL or missing references)
						//IL_0083: Unknown result type (might be due to invalid IL or missing references)
						Point3d val7 = bb.Min;
						double num = val7.X + q.d;
						val7 = bb.Min;
						double y = val7.Y;
						val7 = bb.Max;
						double y2 = val7.Y;
						val7 = bb.Min;
						double num2 = y - 0.1 * (y2 - val7.Y);
						val7 = bb.Max;
						return new Point3d(num, num2 - (val7.Z - q.z), 0.0);
					}));
					RhinoStamp.AddCurve(doc, (Curve)(object)c2, new ObjectAttributes
					{
						LayerIndex = val5.LayerIndex,
						Name = "Terrain profile (2D: distance, height)"
					}, s, "profile");
					doc.Views.Redraw();
					return (Result)0;
				}
				return (Result)1;
			}
			return (Result)1;
		}
		return (Result)1;
	}
}
