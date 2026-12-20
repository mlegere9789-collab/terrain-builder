using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Collections;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;
using Rhino.Input;
using Rhino.Input.Custom;
using Terra.Core;
using Terra.Pipeline;
using Terra.RhinoBuild;

namespace Terra.Plugin;

public sealed class TerrainSection : TerraCommand
{
	private sealed record Picked(List<Point3d> Path, bool ByCurve);

	public override string EnglishName => "TerrainSection";

	private static List<Point3d>? PickCurve(RhinoDoc doc)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Invalid comparison between Unknown and I4
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)4,
			SubObjectSelect = false
		};
		((GetBaseClass)val).SetCommandPrompt("Select the curve that gives the section line");
		if ((int)val.Get() != 12)
		{
			return null;
		}
		Curve val2 = val.Object(0).Curve();
		if (val2 == null)
		{
			return null;
		}
		Polyline val3 = default(Polyline);
		object obj2;
		if (!val2.TryGetPolyline(ref val3))
		{
			PolylineCurve obj = val2.ToPolyline(0, 0, 0.1, 0.0, 0.0, doc.ModelAbsoluteTolerance, doc.ModelAbsoluteTolerance * 10.0, 0.0, true);
			Polyline val4 = default(Polyline);
			obj2 = ((obj != null && ((Curve)obj).TryGetPolyline(ref val4)) ? ((RhinoList<Point3d>)(object)val4).ToArray() : null);
		}
		else
		{
			obj2 = ((RhinoList<Point3d>)(object)val3).ToArray();
		}
		Point3d[] array = (Point3d[])obj2;
		if (array == null || array.Length < 2)
		{
			RhinoApp.WriteLine("The curve could not be followed.");
			return null;
		}
		return array.ToList();
	}

	protected override Result Execute(RhinoDoc doc, RunMode mode)
	{
		//IL_0006: Unknown result type (might be due to invalid IL or missing references)
		//IL_000b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0014: Expected O, but got Unknown
		//IL_0020: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Invalid comparison between Unknown and I4
		//IL_04b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_04bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_0548: Unknown result type (might be due to invalid IL or missing references)
		//IL_054d: Unknown result type (might be due to invalid IL or missing references)
		//IL_055a: Unknown result type (might be due to invalid IL or missing references)
		//IL_055f: Unknown result type (might be due to invalid IL or missing references)
		//IL_056f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0574: Unknown result type (might be due to invalid IL or missing references)
		//IL_0581: Unknown result type (might be due to invalid IL or missing references)
		//IL_0586: Unknown result type (might be due to invalid IL or missing references)
		//IL_0599: Unknown result type (might be due to invalid IL or missing references)
		//IL_059e: Unknown result type (might be due to invalid IL or missing references)
		//IL_010b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0112: Expected O, but got Unknown
		//IL_0121: Unknown result type (might be due to invalid IL or missing references)
		//IL_0128: Expected O, but got Unknown
		//IL_0645: Unknown result type (might be due to invalid IL or missing references)
		//IL_064a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0656: Unknown result type (might be due to invalid IL or missing references)
		//IL_065b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0668: Unknown result type (might be due to invalid IL or missing references)
		//IL_066d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0679: Unknown result type (might be due to invalid IL or missing references)
		//IL_067e: Unknown result type (might be due to invalid IL or missing references)
		//IL_069a: Unknown result type (might be due to invalid IL or missing references)
		//IL_069f: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_06b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c2: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_06c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_06ce: Unknown result type (might be due to invalid IL or missing references)
		//IL_012f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0136: Expected O, but got Unknown
		//IL_074d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0752: Unknown result type (might be due to invalid IL or missing references)
		//IL_075f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0764: Unknown result type (might be due to invalid IL or missing references)
		//IL_0774: Unknown result type (might be due to invalid IL or missing references)
		//IL_0779: Unknown result type (might be due to invalid IL or missing references)
		//IL_0786: Unknown result type (might be due to invalid IL or missing references)
		//IL_078b: Unknown result type (might be due to invalid IL or missing references)
		//IL_0880: Unknown result type (might be due to invalid IL or missing references)
		//IL_0885: Unknown result type (might be due to invalid IL or missing references)
		//IL_088d: Unknown result type (might be due to invalid IL or missing references)
		//IL_08a8: Expected O, but got Unknown
		//IL_08ad: Unknown result type (might be due to invalid IL or missing references)
		//IL_08b2: Unknown result type (might be due to invalid IL or missing references)
		//IL_08c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_08c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_08d8: Unknown result type (might be due to invalid IL or missing references)
		//IL_08dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_08f7: Unknown result type (might be due to invalid IL or missing references)
		//IL_08fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_090c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0911: Unknown result type (might be due to invalid IL or missing references)
		//IL_0938: Unknown result type (might be due to invalid IL or missing references)
		//IL_093d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0945: Unknown result type (might be due to invalid IL or missing references)
		//IL_0965: Expected O, but got Unknown
		//IL_01c3: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c8: Unknown result type (might be due to invalid IL or missing references)
		//IL_01ca: Unknown result type (might be due to invalid IL or missing references)
		//IL_01cd: Invalid comparison between Unknown and I4
		//IL_06f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_06f6: Unknown result type (might be due to invalid IL or missing references)
		//IL_06fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0719: Expected O, but got Unknown
		//IL_01dd: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e0: Invalid comparison between Unknown and I4
		//IL_01e5: Unknown result type (might be due to invalid IL or missing references)
		//IL_01e8: Invalid comparison between Unknown and I4
		//IL_022b: Unknown result type (might be due to invalid IL or missing references)
		//IL_022e: Invalid comparison between Unknown and I4
		//IL_07df: Unknown result type (might be due to invalid IL or missing references)
		//IL_07e4: Unknown result type (might be due to invalid IL or missing references)
		//IL_07fc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0801: Unknown result type (might be due to invalid IL or missing references)
		//IL_0823: Unknown result type (might be due to invalid IL or missing references)
		//IL_0233: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Expected O, but got Unknown
		//IL_024a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0259: Unknown result type (might be due to invalid IL or missing references)
		//IL_0266: Unknown result type (might be due to invalid IL or missing references)
		//IL_026c: Invalid comparison between Unknown and I4
		//IL_027e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0283: Unknown result type (might be due to invalid IL or missing references)
		//IL_028e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0293: Unknown result type (might be due to invalid IL or missing references)
		//IL_029f: Unknown result type (might be due to invalid IL or missing references)
		//IL_02a4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02af: Unknown result type (might be due to invalid IL or missing references)
		//IL_02b4: Unknown result type (might be due to invalid IL or missing references)
		//IL_02c7: Unknown result type (might be due to invalid IL or missing references)
		//IL_02cc: Unknown result type (might be due to invalid IL or missing references)
		//IL_0302: Unknown result type (might be due to invalid IL or missing references)
		//IL_030f: Unknown result type (might be due to invalid IL or missing references)
		GetObject val = new GetObject
		{
			GeometryFilter = (ObjectType)48
		};
		((GetBaseClass)val).SetCommandPrompt("Select the terrain");
		if ((int)val.Get() == 12)
		{
			Mesh val2 = Ui.MeshOf(val.Object(0));
			if (val2 == null)
			{
				RhinoApp.WriteLine("The object has no mesh.");
				return (Result)3;
			}
			RhinoObject val3 = val.Object(0).Object();
			string jobId = ((val3 != null) ? val3.Attributes.GetUserString("Terra.JobId") : null);
			ModelTransform xf = Ui.TransformOf(doc, jobId, val3);
			double num = ((xf.Exaggeration > 0.0) ? xf.Exaggeration : 1.0);
			StampInfo s = ((val3 != null && val3.Attributes.GetUserString("Terra.JobId") != null) ? RhinoStamp.FromObject(val3) : StampInfo.Unlinked);
			string jobId2;
			Job job = Ui.JobOf(doc, val3, out jobId2);
			RhinoBuilders.UseStyle((job ?? Ui.CurrentJob(doc, out string _))?.Style ?? new StyleOptions());
			OptionToggle val4 = new OptionToggle(false, "No", "Yes");
			OptionToggle val5 = new OptionToggle(job != null, "No", "Yes");
			List<Picked> list = new List<Picked>();
			Point3d val9;
			Vector3d val10;
			do
			{
				IL_012f:
				GetPoint val6 = new GetPoint();
				((GetBaseClass)val6).SetCommandPrompt((list.Count == 0) ? "Section start (Curve follows a curve)" : $"Start of the next section ({list.Count} so far; Enter to finish)");
				int num2 = ((GetBaseClass)val6).AddOption("Curve");
				((GetBaseClass)val6).AddOptionToggle("Multiple", ref val4);
				((GetBaseClass)val6).AddOptionToggle("SaveInJob", ref val5);
				((GetBaseClass)val6).AcceptNothing(list.Count > 0);
				GetResult val7 = val6.Get();
				if ((int)val7 == 1)
				{
					if (list.Count != 0)
					{
						break;
					}
					return (Result)1;
				}
				if ((int)val7 == 2)
				{
					break;
				}
				if ((int)val7 == 3)
				{
					if (((GetBaseClass)val6).Option().Index != num2)
					{
						goto IL_012f;
					}
					List<Point3d> list2 = PickCurve(doc);
					if (list2 == null)
					{
						if (list.Count != 0)
						{
							break;
						}
						return (Result)1;
					}
					list.Add(new Picked(list2, ByCurve: true));
					continue;
				}
				if ((int)val7 == 8)
				{
					GetPoint val8 = new GetPoint();
					((GetBaseClass)val8).SetCommandPrompt("Section end");
					val8.SetBasePoint(((GetBaseClass)val6).Point(), true);
					val8.DrawLineFromPoint(((GetBaseClass)val6).Point(), true);
					if ((int)val8.Get() != 8)
					{
						if (list.Count != 0)
						{
							break;
						}
						return (Result)1;
					}
					val9 = ((GetBaseClass)val8).Point();
					double x = ((Point3d)(ref val9)).X;
					val9 = ((GetBaseClass)val6).Point();
					double num3 = x - ((Point3d)(ref val9)).X;
					val9 = ((GetBaseClass)val8).Point();
					double y = ((Point3d)(ref val9)).Y;
					val9 = ((GetBaseClass)val6).Point();
					val10 = new Vector3d(num3, y - ((Point3d)(ref val9)).Y, 0.0);
					if (((Vector3d)(ref val10)).Length < 1E-09)
					{
						RhinoApp.WriteLine("The two points are on the same vertical line.");
						if (list.Count == 0)
						{
							return (Result)3;
						}
						goto IL_012f;
					}
					list.Add(new Picked(new List<Point3d>
					{
						((GetBaseClass)val6).Point(),
						((GetBaseClass)val8).Point()
					}, ByCurve: false));
					continue;
				}
				return (Result)1;
			}
			while (val4.CurrentValue);
			Mesh mesh = SectionProbe.TopSurface(val2);
			List<RhinoExportPart> parts = ((val3 == null) ? new List<RhinoExportPart>() : new List<RhinoExportPart>
			{
				new RhinoExportPart(val3.Attributes.GetUserString("Terra.Part") ?? "", val3.Attributes.GetUserString("Terra.GeometryHash") ?? "", (val3.Attributes.GetUserString("Terra.Verification") ?? "UNVERIFIED").Split(' ')[0])
			});
			List<SectionSpec> list3 = new List<SectionSpec>(job?.Derived.Sections ?? new List<SectionSpec>());
			List<SectionSpec> list4 = new List<SectionSpec>();
			int num4 = 0;
			double toM = ((xf.Scale > 0.0) ? (1.0 / xf.Scale) : 1.0);
			string text = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
			uint num5 = doc.BeginUndoRecord((list.Count > 1) ? "Terrain sections" : "Terrain section");
			try
			{
				Vector3d val11 = default(Vector3d);
				Vector3d val12 = default(Vector3d);
				foreach (Picked item3 in list)
				{
					List<Point3d> path = item3.Path;
					string text2 = SectionAuthoring.NextName(list3);
					list3.Add(new SectionSpec
					{
						Name = text2
					});
					List<(double, double)> list5 = new List<(double, double)>();
					double num6 = 0.0;
					for (int i = 0; i + 1 < path.Count; i++)
					{
						foreach (var (num7, item) in SectionProbe.Profile(mesh, path[i], path[i + 1]))
						{
							if (list5.Count != 0)
							{
								if (!(num6 + num7 > list5[list5.Count - 1].Item1 + 1E-09))
								{
									continue;
								}
							}
							list5.Add((num6 + num7, item));
						}
						double num8 = num6;
						val9 = path[i + 1];
						double x2 = ((Point3d)(ref val9)).X;
						val9 = path[i];
						double num9 = x2 - ((Point3d)(ref val9)).X;
						val9 = path[i + 1];
						double y2 = ((Point3d)(ref val9)).Y;
						val9 = path[i];
						val10 = new Vector3d(num9, y2 - ((Point3d)(ref val9)).Y, 0.0);
						num6 = num8 + ((Vector3d)(ref val10)).Length;
					}
					if (list5.Count < 2)
					{
						RhinoApp.WriteLine(text2 + ": the section line does not cross the terrain.");
						continue;
					}
					bool flag = val5.CurrentValue && job != null && jobId2 != null;
					string kind = (flag ? "section-job" : "section");
					string kind2 = (flag ? "section-job" : "profile");
					int layerIndex = RhinoBuilders.EnsureLayer(doc, RhinoBuilders.ExagLayer("Terrain::Sections", num), Color.DarkRed);
					if (!item3.ByCurve)
					{
						val9 = path[1];
						double x3 = ((Point3d)(ref val9)).X;
						val9 = path[0];
						double num10 = x3 - ((Point3d)(ref val9)).X;
						val9 = path[1];
						double y3 = ((Point3d)(ref val9)).Y;
						val9 = path[0];
						((Vector3d)(ref val11))._002Ector(num10, y3 - ((Point3d)(ref val9)).Y, 0.0);
						val9 = path[0];
						double x4 = ((Point3d)(ref val9)).X;
						val9 = path[0];
						Polyline[] array = Intersection.MeshPlane(val2, new Plane(new Point3d(x4, ((Point3d)(ref val9)).Y, 0.0), val11, Vector3d.ZAxis));
						if (array != null)
						{
							Polyline[] array2 = array;
							foreach (Polyline pts in array2)
							{
								RhinoStamp.AddPolyline(doc, (IEnumerable<Point3d>)pts, new ObjectAttributes
								{
									LayerIndex = layerIndex,
									Name = "Terrain section " + text2
								}, s, kind);
							}
						}
					}
					List<Point3d> list6 = new List<Point3d>();
					double num11 = 0.0;
					int k = 0;
					for (int l = 0; l + 1 < path.Count; l++)
					{
						val9 = path[l + 1];
						double x5 = ((Point3d)(ref val9)).X;
						val9 = path[l];
						double num12 = x5 - ((Point3d)(ref val9)).X;
						val9 = path[l + 1];
						double y4 = ((Point3d)(ref val9)).Y;
						val9 = path[l];
						((Vector3d)(ref val12))._002Ector(num12, y4 - ((Point3d)(ref val9)).Y, 0.0);
						double length = ((Vector3d)(ref val12)).Length;
						if (!(length < 1E-12))
						{
							((Vector3d)(ref val12)).Unitize();
							for (; k < list5.Count && list5[k].Item1 <= num11 + length + 1E-09; k++)
							{
								double num13 = list5[k].Item1 - num11;
								val9 = path[l];
								double num14 = ((Point3d)(ref val9)).X + ((Vector3d)(ref val12)).X * num13;
								val9 = path[l];
								list6.Add(new Point3d(num14, ((Point3d)(ref val9)).Y + ((Vector3d)(ref val12)).Y * num13, list5[k].Item2));
							}
							num11 += length;
						}
					}
					RhinoStamp.AddPolyline(doc, list6, new ObjectAttributes
					{
						LayerIndex = layerIndex,
						Name = "Terrain profile " + text2
					}, s, kind2);
					BoundingBox bb = ((GeometryBase)val2).GetBoundingBox(true);
					double num15 = num4;
					val9 = ((BoundingBox)(ref bb)).Max;
					double z = ((Point3d)(ref val9)).Z;
					val9 = ((BoundingBox)(ref bb)).Min;
					double num16 = z - ((Point3d)(ref val9)).Z;
					val9 = ((BoundingBox)(ref bb)).Max;
					double y5 = ((Point3d)(ref val9)).Y;
					val9 = ((BoundingBox)(ref bb)).Min;
					double drop = num15 * (num16 + 0.05 * (y5 - ((Point3d)(ref val9)).Y));
					RhinoStamp.AddPolyline(doc, list5.Select<(double, double), Point3d>(delegate((double d, double z) q)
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
						//IL_008a: Unknown result type (might be due to invalid IL or missing references)
						Point3d val13 = ((BoundingBox)(ref bb)).Min;
						double num17 = ((Point3d)(ref val13)).X + q.d;
						val13 = ((BoundingBox)(ref bb)).Min;
						double y6 = ((Point3d)(ref val13)).Y;
						val13 = ((BoundingBox)(ref bb)).Max;
						double y7 = ((Point3d)(ref val13)).Y;
						val13 = ((BoundingBox)(ref bb)).Min;
						double num18 = y6 - 0.1 * (y7 - ((Point3d)(ref val13)).Y);
						val13 = ((BoundingBox)(ref bb)).Max;
						return new Point3d(num17, num18 - (((Point3d)(ref val13)).Z - q.z) - drop, 0.0);
					}), new ObjectAttributes
					{
						LayerIndex = layerIndex,
						Name = "Terrain profile " + text2 + " (2D: distance, height)"
					}, s, kind2);
					num4++;
					List<(double, double)> list7 = list5.Select<(double, double), (double, double)>(((double d, double z) q) => (d: q.d * toM, z: xf.Invert(0.0, 0.0, q.z).Z)).ToList();
					(double, double, double, double) tuple2 = ProfileExport.Stats(list7);
					RhinoApp.WriteLine($"{text2}: length {tuple2.Item1:F1} m, ascent {tuple2.Item2:F1} m, descent {tuple2.Item3:F1} m, steepest {tuple2.Item4:F0} % (ground values; vertical exaggeration {num:0.###} removed).");
					try
					{
						string text3 = Path.Combine(BuildRunner.OutputFolder(doc), "terrain-section-" + SectionStage.FileSafe(text2) + "-" + text);
						SectionAuthoring.WriteProfileFiles(text3, list7, job ?? new Job(), xf, parts, "Rhino " + RhinoApp.ExeVersion + " TerrainSection", text2);
						RhinoApp.WriteLine("2D profile written with the source credit and provenance: " + text3 + ".csv, .dxf, .svg");
					}
					catch (Exception ex) when (((ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
					{
						RhinoApp.WriteLine("The 2D profile files could not be written: " + ex.Message);
					}
					if (!flag)
					{
						continue;
					}
					try
					{
						SectionSpec item2 = SectionAuthoring.FromModelPoints(text2, item3.ByCurve ? SectionKind.Curve : SectionKind.Plane, path.Select((Point3d q) => (X: ((Point3d)(ref q)).X, Y: ((Point3d)(ref q)).Y)), xf);
						list4.Add(item2);
					}
					catch (TerraException ex2)
					{
						RhinoApp.WriteLine(ex2.Msg.ToString());
					}
				}
				if (list4.Count > 0 && job != null && jobId2 != null)
				{
					job.Derived.Sections.AddRange(list4);
					DocStateUndo.Remember(doc, "Terrain Builder stored job", "Terra.Job." + jobId2);
					doc.Strings.SetString("Terra.Job." + jobId2, job.ToJson());
					RhinoApp.WriteLine($"{list4.Count} section(s) saved in the job ({job.Derived.Sections.Count} in all); TerrainUpdate recreates them.");
				}
				else if (val5.CurrentValue && job == null)
				{
					RhinoApp.WriteLine("The terrain has no stored job in this document, so the sections are drawn but not saved.");
				}
			}
			finally
			{
				if (num5 != 0)
				{
					doc.EndUndoRecord(num5);
				}
			}
			if (num4 != 0)
			{
				doc.Views.Redraw();
				return (Result)0;
			}
			return (Result)3;
		}
		return (Result)1;
	}
}
