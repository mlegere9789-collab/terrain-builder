using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Eto;
using Eto.Drawing;
using Rhino;
using Rhino.Commands;
using Rhino.Display;
using Rhino.DocObjects;
using Rhino.FileIO;
using Rhino.Geometry;
using Rhino.Geometry.Collections;
using Rhino.Runtime;
using Terra.Core;
using Terra.Geodesy;
using Terra.IO;
using Terra.Pipeline;
using Terra.RhinoBuild;
using Terra.Surface;
using Terra.UI;
using Terra.Verify;

namespace Terra.Plugin;

public static class SelfTest
{
	public static ArraySource Surface(int cols, int rows, Func<double, double, double> f)
	{
		GridInfo info = new GridInfo(500000.0, 5700000.0, 0.5, -0.5, cols, rows, -9999f, "EPSG:32631", "");
		float[] array = new float[(long)cols * (long)rows];
		for (int i = 0; i < rows; i++)
		{
			for (int j = 0; j < cols; j++)
			{
				array[(long)i * (long)cols + j] = (float)f(info.X(j), info.Y(i));
			}
		}
		return new ArraySource(info, array);
	}

	private static ModelPart Part(ArraySource src, Aoi aoi, out SolidResult solid)
	{
		SurfaceResult surfaceResult = ExactGrid.Build(src, aoi, new SurfaceOptions
		{
			FaceBudget = 100000000L
		});
		solid = SolidBuilder.Build(surfaceResult, new SolidOptions
		{
			BaseElevation = -5.0
		});
		return new ModelPart
		{
			Name = "SelfTest",
			Vertices = solid.Vertices,
			Triangles = solid.Triangles,
			Surface = surfaceResult,
			Solid = solid,
			IsSolid = true,
			TopTriangleCount = surfaceResult.TriangleCount,
			Aoi = aoi,
			Colors = new int[solid.Vertices.Length / 3]
		};
	}

	public static SelfTestReport Run(RhinoDoc doc)
	{
		List<string> lines = new List<string>();
		bool ok = true;
		(string, Func<double, double, double>, double)[] array = new(string, Func<double, double, double>, double)[3]
		{
			("plane z=10 + 0.1 x", (double x, double y) => 10.0 + 0.1 * (x - 500000.0), 0.0),
			("paraboloid", (double x, double y) => 5.0 + 0.002 * ((x - 500025.0) * (x - 500025.0) + (y - 5699975.0) * (y - 5699975.0)), 0.0),
			("sinusoid", (double x, double y) => 20.0 + 4.0 * Math.Sin((x - 500000.0) * 0.2) * Math.Cos((y - 5700000.0) * 0.15), 0.0)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(string name, Func<double, double, double> f, double analytic) c = array[i];
			List<(string, bool, string)> list;
			try
			{
				list = NativeStage.Run("Self-test " + c.name, delegate(WorkContext ctx)
				{
					//IL_0235: Unknown result type (might be due to invalid IL or missing references)
					//IL_023a: Unknown result type (might be due to invalid IL or missing references)
					List<(string name, bool pass, string detail)> res = new List<(string, bool, string)>();
					ArraySource arraySource = Surface(101, 101, c.f);
					Aoi aoi = Aoi.Rect(arraySource.Info.X0, arraySource.Info.Y(100), arraySource.Info.X(100), arraySource.Info.Y0);
					SolidResult solid;
					ModelPart modelPart = Part(arraySource, aoi, out solid);
					VerificationReport verificationReport = Verifier.Verify(arraySource, aoi, modelPart.Vertices, modelPart.Triangles, new ModelTransform(), new VerifyContext
					{
						Mode = "EXACT",
						Tolerance = 0.0
					}, expectSolid: true);
					Chk("core pipeline " + c.name, verificationReport.Verified, System.FormattableString.Invariant($"max |dz| {verificationReport.Nodes.MaxAbs:G3}; Euler {verificationReport.Topology.EulerCharacteristic}; volume rel diff {verificationReport.VolumeRelDiff:E1}"));
					ctx.Check("mesh");
					bool doublePrecision;
					Mesh val = RhinoBuilders.ToMesh(modelPart, out doublePrecision);
					Chk("Rhino mesh valid " + c.name, ((CommonObject)val).IsValid && val.IsClosed, $"valid={((CommonObject)val).IsValid} closed={val.IsClosed} double-precision vertices={doublePrecision}");
					double num = 0.0;
					for (int j = 0; j < val.Vertices.Count; j++)
					{
						Point3d val2 = val.Vertices.Point3dAt(j);
						num = Math.Max(num, Math.Abs(val2.Z - modelPart.Vertices[3 * j + 2]));
					}
					Chk("Rhino mesh keeps heights " + c.name, num <= (doublePrecision ? 0.0 : 0.001), System.FormattableString.Invariant($"max vertex difference {num:G3} m ({(doublePrecision ? "double" : "single")} precision)"));
					ctx.Check("Brep");
					Brep val3 = Brep.CreateFromMesh(val, false);
					bool pass3 = val3 != null && val3.IsSolid;
					Chk("Rhino Brep solid " + c.name, pass3, (val3 == null) ? "CreateFromMesh returned null" : $"IsSolid={val3.IsSolid} IsValid={((CommonObject)val3).IsValid}");
					if (val3 != null)
					{
						ctx.Check("Brep volume");
						VolumeMassProperties val4 = VolumeMassProperties.Compute(val3);
						double num2 = modelPart.Verification?.IndependentMeasures?.Volume ?? Verifier.IndependentVolume(modelPart.Vertices, modelPart.Triangles).volume;
						double num3 = ((val4 != null) ? (Math.Abs(val4.Volume - num2) / num2) : double.NaN);
						Chk("Rhino volume " + c.name, num3 < 1E-06, System.FormattableString.Invariant($"Rhino {((val4 != null) ? new double?(val4.Volume) : null):R} vs independent {num2:R}; relative difference {num3:E2} (target 1e-9 is open item R-04)"));
					}
					return res;
					void Chk(string name, bool pass, string detail)
					{
						res.Add((name, pass, detail));
					}
				});
			}
			catch (OperationCanceledException)
			{
				lines.Add("STOPPED  the self-test was stopped with Esc");
				ok = false;
				break;
			}
			foreach (var (name2, pass2, detail2) in list)
			{
				Check(name2, pass2, detail2);
			}
		}
		string[] array2 = new string[16]
		{
			"terrain", "terrain-brep", "contour", "annotation", "section", "section-job", "profile", "probe", "credit", "nurbs",
			"water", "filled", "footprint", "spot", "grid", "label"
		};
		List<string> list2 = array2.Where((string k) => StampKeys.Missing((string key) => RhinoStamp.Apply(new ObjectAttributes(), StampInfo.Minimal("selftest"), k).GetUserString(key)).Count > 0).ToList();
		Check("F-02 every object kind carries the eight keys", list2.Count == 0, (list2.Count == 0) ? $"{array2.Length} kinds checked with the thinnest stamp" : ("missing for: " + string.Join(", ", list2)));
		List<string> list3 = RhinoBuilders.StampProblems(doc);
		Check("F-02 user text of the objects in the document", list3.Count == 0, (list3.Count == 0) ? "no plug-in object lacks a key" : string.Join("; ", list3.Take(5)));
		return new SelfTestReport(lines, ok);
		void Check(string name, bool pass, string detail)
		{
			lines.Add($"{(pass ? "PASS" : "FAIL")}  {name}: {detail}");
			ok &= pass;
		}
	}

	public static List<string> History(RhinoDoc doc)
	{
		//IL_005d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0062: Unknown result type (might be due to invalid IL or missing references)
		//IL_0084: Unknown result type (might be due to invalid IL or missing references)
		//IL_0089: Unknown result type (might be due to invalid IL or missing references)
		//IL_00ab: Unknown result type (might be due to invalid IL or missing references)
		//IL_00b0: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d2: Unknown result type (might be due to invalid IL or missing references)
		//IL_00d7: Unknown result type (might be due to invalid IL or missing references)
		//IL_00f9: Unknown result type (might be due to invalid IL or missing references)
		//IL_00fe: Unknown result type (might be due to invalid IL or missing references)
		//IL_0103: Unknown result type (might be due to invalid IL or missing references)
		//IL_011d: Expected O, but got Unknown
		//IL_011e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0125: Expected O, but got Unknown
		//IL_01b7: Unknown result type (might be due to invalid IL or missing references)
		//IL_01c6: Expected O, but got Unknown
		//IL_0205: Unknown result type (might be due to invalid IL or missing references)
		//IL_024f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0254: Unknown result type (might be due to invalid IL or missing references)
		List<string> list = new List<string>();
		Guid guid = Guid.Empty;
		Guid guid2 = Guid.Empty;
		Func<RhinoDoc, string, string, Curve, string, Mesh> rebuilder = TerrainHistoryCommand.Rebuilder;
		try
		{
			int calls = 0;
			TerrainHistoryCommand.Rebuilder = delegate(RhinoDoc d, string jobId, string json, Curve crv, string part)
			{
				//IL_0010: Unknown result type (might be due to invalid IL or missing references)
				//IL_0018: Unknown result type (might be due to invalid IL or missing references)
				//IL_001d: Unknown result type (might be due to invalid IL or missing references)
				//IL_001e: Unknown result type (might be due to invalid IL or missing references)
				//IL_0026: Unknown result type (might be due to invalid IL or missing references)
				//IL_002b: Unknown result type (might be due to invalid IL or missing references)
				//IL_0035: Unknown result type (might be due to invalid IL or missing references)
				//IL_003a: Unknown result type (might be due to invalid IL or missing references)
				//IL_0051: Unknown result type (might be due to invalid IL or missing references)
				//IL_0059: Unknown result type (might be due to invalid IL or missing references)
				//IL_005e: Unknown result type (might be due to invalid IL or missing references)
				//IL_0068: Unknown result type (might be due to invalid IL or missing references)
				//IL_006d: Unknown result type (might be due to invalid IL or missing references)
				//IL_0084: Unknown result type (might be due to invalid IL or missing references)
				//IL_008c: Unknown result type (might be due to invalid IL or missing references)
				//IL_0091: Unknown result type (might be due to invalid IL or missing references)
				//IL_009b: Unknown result type (might be due to invalid IL or missing references)
				//IL_00a0: Unknown result type (might be due to invalid IL or missing references)
				//IL_00b7: Unknown result type (might be due to invalid IL or missing references)
				//IL_00bf: Unknown result type (might be due to invalid IL or missing references)
				//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
				//IL_00ce: Unknown result type (might be due to invalid IL or missing references)
				//IL_00d3: Unknown result type (might be due to invalid IL or missing references)
				//IL_00ea: Unknown result type (might be due to invalid IL or missing references)
				//IL_00fb: Expected O, but got Unknown
				calls++;
				Mesh val3 = new Mesh();
				BoundingBox boundingBox = ((GeometryBase)crv).GetBoundingBox(true);
				MeshVertexList vertices = val3.Vertices;
				Point3d val4 = boundingBox.Min;
				double x = val4.X;
				val4 = boundingBox.Min;
				vertices.Add(x, val4.Y, 0.0);
				MeshVertexList vertices2 = val3.Vertices;
				val4 = boundingBox.Max;
				double x2 = val4.X;
				val4 = boundingBox.Min;
				vertices2.Add(x2, val4.Y, 0.0);
				MeshVertexList vertices3 = val3.Vertices;
				val4 = boundingBox.Max;
				double x3 = val4.X;
				val4 = boundingBox.Max;
				vertices3.Add(x3, val4.Y, 0.0);
				MeshVertexList vertices4 = val3.Vertices;
				val4 = boundingBox.Min;
				double x4 = val4.X;
				val4 = boundingBox.Max;
				vertices4.Add(x4, val4.Y, 0.0);
				val3.Faces.AddFace(0, 1, 2, 3);
				return val3;
			};
			guid = RhinoStamp.AddCurve(doc, (Curve)new PolylineCurve((IEnumerable<Point3d>)(object)new Point3d[5]
			{
				new Point3d(0.0, 0.0, 0.0),
				new Point3d(10.0, 0.0, 0.0),
				new Point3d(10.0, 10.0, 0.0),
				new Point3d(0.0, 10.0, 0.0),
				new Point3d(0.0, 0.0, 0.0)
			}), null, StampInfo.Minimal("selftest"), "selftest");
			Mesh val = new Mesh();
			val.Vertices.Add(0f, 0f, 0f);
			val.Vertices.Add(10f, 0f, 0f);
			val.Vertices.Add(10f, 10f, 0f);
			val.Vertices.Add(0f, 10f, 0f);
			val.Faces.AddFace(0, 1, 2, 3);
			HistoryRecord history = TerrainHistory.Create((Command)(object)TerrainBuild.Instance, "selftest", "{}", new ObjRef(doc, guid), "part");
			guid2 = RhinoStamp.AddMesh(doc, val, null, StampInfo.Minimal("selftest"), "selftest", history);
			doc.Objects.Transform(guid, Transform.Translation(100.0, 0.0, 0.0), true);
			doc.Views.Redraw();
			RhinoObject obj = ((CommonComponentTable<RhinoObject>)(object)doc.Objects).FindId(guid2);
			GeometryBase obj2 = ((obj != null) ? obj.Geometry : null);
			GeometryBase obj3 = ((obj2 is Mesh) ? obj2 : null);
			float? obj4;
			if (obj3 == null)
			{
				obj4 = null;
			}
			else
			{
				Point3f val2 = ((Mesh)obj3).Vertices[0];
				obj4 = val2.X;
			}
			double num = ((double?)obj4) ?? double.NaN;
			list.Add(System.FormattableString.Invariant($"R-11 object history: Rebuilder called {calls} time(s); mesh vertex 0 X after moving the curve by +100 = {num:F3} (expected 100 when history replays). Result: {((Math.Abs(num - 100.0) < 1E-06) ? "HISTORY WORKS - enable Document.UseHistory" : "history did NOT replay here - leave Document.UseHistory off")}"));
		}
		catch (Exception ex)
		{
			list.Add("R-11 failed: " + ex.GetType().Name + ": " + ex.Message);
		}
		finally
		{
			TerrainHistoryCommand.Rebuilder = rebuilder;
			if (guid2 != Guid.Empty)
			{
				doc.Objects.Delete(guid2, true);
			}
			if (guid != Guid.Empty)
			{
				doc.Objects.Delete(guid, true);
			}
		}
		return list;
	}

	public static List<string> Spike(RhinoDoc doc)
	{
		//IL_008e: Unknown result type (might be due to invalid IL or missing references)
		//IL_0094: Expected O, but got Unknown
		//IL_011d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0122: Unknown result type (might be due to invalid IL or missing references)
		//IL_023a: Unknown result type (might be due to invalid IL or missing references)
		//IL_0241: Expected O, but got Unknown
		//IL_0291: Unknown result type (might be due to invalid IL or missing references)
		//IL_0296: Unknown result type (might be due to invalid IL or missing references)
		//IL_08a8: Unknown result type (might be due to invalid IL or missing references)
		List<string> list = new List<string>();
		list.Add($"Terrain spike {DateTime.UtcNow:u}; Rhino {RhinoApp.Version}; runtime {TerraPlugin.RuntimeDescription}; machine {System.Environment.ProcessorCount} cores");
		try
		{
			Mesh val = new Mesh();
			val.Vertices.UseDoublePrecisionVertices = true;
			double num = 500291.123456789;
			double num2 = 5699807.987654321;
			double num3 = 12.345678912345;
			val.Vertices.Add(num, num2, num3);
			val.Vertices.Add(num + 1.0, num2, num3);
			val.Vertices.Add(num, num2 + 1.0, num3);
			val.Faces.AddFace(0, 1, 2);
			Point3d val2 = val.Vertices.Point3dAt(0);
			list.Add(System.FormattableString.Invariant($"R-02 in memory: UseDoublePrecisionVertices={val.Vertices.UseDoublePrecisionVertices}; stored ({val2.X:R}, {val2.Y:R}, {val2.Z:R}); difference X {Math.Abs(val2.X - num):E2} Y {Math.Abs(val2.Y - num2):E2} Z {Math.Abs(val2.Z - num3):E2}"));
			string text = Path.Combine(Path.GetTempPath(), "terra-r02.3dm");
			File3dm val3 = new File3dm();
			try
			{
				val3.Objects.AddMesh(val);
				val3.Write(text, 8);
			}
			finally
			{
				((IDisposable)val3)?.Dispose();
			}
			File3dm val4 = File3dm.Read(text);
			try
			{
				GeometryBase geometry = ((IEnumerable<File3dmObject>)val4.Objects).First().Geometry;
				Mesh val5 = (Mesh)(object)((geometry is Mesh) ? geometry : null);
				Point3d val6 = val5.Vertices.Point3dAt(0);
				list.Add(System.FormattableString.Invariant($"R-02 after save/reopen (.3dm v8): double={val5.Vertices.UseDoublePrecisionVertices}; ({val6.X:R}, {val6.Y:R}, {val6.Z:R}); difference X {Math.Abs(val6.X - num):E2} Y {Math.Abs(val6.Y - num2):E2} Z {Math.Abs(val6.Z - num3):E2}"));
			}
			finally
			{
				((IDisposable)val4)?.Dispose();
			}
		}
		catch (Exception ex)
		{
			list.Add("R-02 failed: " + ex.Message);
		}
		int[] array = new int[5] { 10000, 50000, 100000, 250000, 500000 };
		foreach (int target2 in array)
		{
			try
			{
				string item = NativeStage.Run(System.FormattableString.Invariant($"R-03/R-04 {target2:N0} faces"), delegate(WorkContext ctx)
				{
					int num7 = (int)Math.Ceiling(Math.Sqrt((double)target2 / 2.0)) + 1;
					ArraySource arraySource3 = Surface(num7, num7, (double px, double py) => 20.0 + 6.0 * Math.Sin((px - 500000.0) * 0.07) + 4.0 * Math.Cos((py - 5699900.0) * 0.05));
					Aoi aoi3 = Aoi.Rect(arraySource3.Info.X0, arraySource3.Info.Y(num7 - 1), arraySource3.Info.X(num7 - 1), arraySource3.Info.Y0);
					Stopwatch stopwatch2 = Stopwatch.StartNew();
					SolidResult solid3;
					ModelPart modelPart3 = Part(arraySource3, aoi3, out solid3);
					double totalSeconds5 = stopwatch2.Elapsed.TotalSeconds;
					ctx.Check("mesh");
					stopwatch2.Restart();
					bool doublePrecision2;
					Mesh val13 = RhinoBuilders.ToMesh(modelPart3, out doublePrecision2);
					double totalSeconds6 = stopwatch2.Elapsed.TotalSeconds;
					ctx.Check("Brep");
					stopwatch2.Restart();
					Brep val14 = Brep.CreateFromMesh(val13, false);
					double totalSeconds7 = stopwatch2.Elapsed.TotalSeconds;
					bool value2 = val14 != null && val14.IsSolid;
					string text4 = "";
					ctx.Check("Brep validity");
					stopwatch2.Restart();
					bool flag = val14 != null && ((CommonObject)val14).IsValidWithLog(out text4);
					double totalSeconds8 = stopwatch2.Elapsed.TotalSeconds;
					ctx.Check("Brep volume");
					double num8;
					if (val14 == null)
					{
						num8 = double.NaN;
					}
					else
					{
						VolumeMassProperties obj = VolumeMassProperties.Compute(val14);
						num8 = ((obj != null) ? obj.Volume : double.NaN);
					}
					double num9 = modelPart3.Verification?.IndependentMeasures?.Volume ?? Verifier.IndependentVolume(modelPart3.Vertices, modelPart3.Triangles).volume;
					double value3 = Math.Abs(num8 - num9) / num9;
					return System.FormattableString.Invariant($"R-03/R-04 faces {modelPart3.Triangles.Length / 3:N0}: core {totalSeconds5:F2}s, mesh {totalSeconds6:F2}s ({(doublePrecision2 ? "double" : "single")}), CreateFromMesh {totalSeconds7:F2}s, IsSolid={value2}, IsValid={flag}, validity {totalSeconds8:F2}s, volume rel diff {value3:E2}{(flag ? "" : (" log: " + text4.Replace("\n", " | ")))}");
				});
				list.Add(item);
			}
			catch (OperationCanceledException)
			{
				list.Add(System.FormattableString.Invariant($"R-03/R-04 {target2:N0} faces was stopped with Esc; the remaining sizes were skipped."));
				break;
			}
			catch (Exception ex3)
			{
				list.Add(System.FormattableString.Invariant($"R-03/R-04 target {target2:N0} failed: {ex3.GetType().Name}: {ex3.Message}"));
			}
		}
		array = new int[3] { 10000, 50000, 100000 };
		foreach (int target in array)
		{
			try
			{
				string item2 = NativeStage.Run(System.FormattableString.Invariant($"F-09 {target:N0} faces"), delegate(WorkContext ctx)
				{
					//IL_0140: Unknown result type (might be due to invalid IL or missing references)
					//IL_0145: Unknown result type (might be due to invalid IL or missing references)
					int num4 = (int)Math.Ceiling(Math.Sqrt((double)target / 2.0)) + 1;
					ArraySource arraySource2 = Surface(num4, num4, (double px, double py) => 20.0 + 3.0 * Math.Sin((px - 500000.0) * 0.07) + 2.0 * Math.Cos((py - 5699900.0) * 0.05));
					Aoi aoi2 = Aoi.Rect(arraySource2.Info.X0, arraySource2.Info.Y(num4 - 1), arraySource2.Info.X(num4 - 1), arraySource2.Info.Y0);
					SolidResult solid2;
					ModelPart modelPart2 = Part(arraySource2, aoi2, out solid2);
					ctx.Check("mesh and Brep");
					bool doublePrecision;
					Mesh val8 = RhinoBuilders.ToMesh(modelPart2, out doublePrecision);
					Brep val9 = Brep.CreateFromMesh(val8, false);
					double num5 = arraySource2.Info.X0 + (double)(num4 - 1) * 0.25;
					double num6 = arraySource2.Info.Y0 - (double)(num4 - 1) * 0.25;
					BoundingBox val10 = new BoundingBox(num5 - 3.0, num6 - 3.0, 5.0, num5 + 3.0, num6 + 3.0, 40.0);
					Brep val11 = Brep.CreateFromBox(val10);
					Mesh val12 = Mesh.CreateFromBox(val10, 1, 1, 1);
					Stopwatch stopwatch = Stopwatch.StartNew();
					ctx.Check("Brep union");
					Brep[] array3 = ((val9 != null) ? Brep.CreateBooleanUnion((IEnumerable<Brep>)(object)new Brep[2] { val9, val11 }, 1E-06) : null);
					double totalSeconds = stopwatch.Elapsed.TotalSeconds;
					stopwatch.Restart();
					ctx.Check("Brep difference");
					Brep[] array4 = ((val9 != null) ? Brep.CreateBooleanDifference(val9, val11, 1E-06) : null);
					double totalSeconds2 = stopwatch.Elapsed.TotalSeconds;
					stopwatch.Restart();
					ctx.Check("mesh union");
					Mesh[] array5 = Mesh.CreateBooleanUnion((IEnumerable<Mesh>)(object)new Mesh[2] { val8, val12 });
					double totalSeconds3 = stopwatch.Elapsed.TotalSeconds;
					stopwatch.Restart();
					ctx.Check("mesh difference");
					Mesh[] array6 = Mesh.CreateBooleanDifference((IEnumerable<Mesh>)(object)new Mesh[1] { val8 }, (IEnumerable<Mesh>)(object)new Mesh[1] { val12 });
					double totalSeconds4 = stopwatch.Elapsed.TotalSeconds;
					return System.FormattableString.Invariant($"F-09 faces {modelPart2.Triangles.Length / 3:N0}: Brep union {((array3 != null) ? array3.Length : 0)} result(s) {totalSeconds:F2}s, Brep difference {((array4 != null) ? array4.Length : 0)} result(s) {totalSeconds2:F2}s, mesh union {((array5 != null) ? array5.Length : 0)} {totalSeconds3:F2}s, mesh difference {((array6 != null) ? array6.Length : 0)} {totalSeconds4:F2}s");
				});
				list.Add(item2);
			}
			catch (OperationCanceledException)
			{
				list.Add(System.FormattableString.Invariant($"F-09 {target:N0} faces was stopped with Esc; the remaining sizes were skipped."));
				break;
			}
			catch (Exception ex5)
			{
				list.Add(System.FormattableString.Invariant($"F-09 target {target:N0} failed: {ex5.GetType().Name}: {ex5.Message}"));
			}
		}
		try
		{
			ArraySource arraySource = Surface(41, 41, (double px, double py) => 12.0 + 0.03 * (px - 500000.0));
			Aoi aoi = Aoi.Rect(arraySource.Info.X0, arraySource.Info.Y(40), arraySource.Info.X(40), arraySource.Info.Y0);
			SolidResult solid;
			ModelPart modelPart = Part(arraySource, aoi, out solid);
			MeshData m2 = new MeshData(modelPart.Vertices, modelPart.Triangles);
			string[] array2 = new string[2] { "dxf", "obj" };
			foreach (string text2 in array2)
			{
				string text3 = Path.Combine(Path.GetTempPath(), "terra-r05." + text2);
				if (text2 == "dxf")
				{
					MeshFormats.WriteDxf(text3, m2);
				}
				else
				{
					MeshFormats.WriteObj(text3, m2);
				}
				RhinoDoc val7 = RhinoDoc.CreateHeadless((string)null);
				try
				{
					bool value = val7.Import(text3);
					List<Mesh> list2 = ((IEnumerable<RhinoObject>)val7.Objects).Select((RhinoObject o) => o.Geometry).OfType<Mesh>().ToList();
					list.Add(System.FormattableString.Invariant($"R-05 {text2}: import returned {value}; objects {((CommonComponentTable<RhinoObject>)(object)val7.Objects).Count}; meshes {list2.Count}; faces {list2.Sum((Mesh m) => m.Faces.Count):N0} (expected {modelPart.Triangles.Length / 3:N0}); units {val7.ModelUnitSystem}"));
				}
				finally
				{
					((IDisposable)val7)?.Dispose();
				}
			}
		}
		catch (Exception ex6)
		{
			list.Add("R-05 failed: " + ex6.Message);
		}
		list.AddRange(ResearchProbes(doc));
		list.AddRange(History(doc));
		return list;
	}

	public static List<string> ResearchProbes(RhinoDoc doc)
	{
		//IL_05e8: Unknown result type (might be due to invalid IL or missing references)
		//IL_05ef: Expected O, but got Unknown
		//IL_05f1: Unknown result type (might be due to invalid IL or missing references)
		//IL_05f8: Expected O, but got Unknown
		//IL_05fa: Unknown result type (might be due to invalid IL or missing references)
		//IL_0606: Unknown result type (might be due to invalid IL or missing references)
		//IL_0638: Unknown result type (might be due to invalid IL or missing references)
		//IL_063d: Unknown result type (might be due to invalid IL or missing references)
		List<string> list = new List<string>();
		try
		{
			double num = VerticalDatum.Convert("EPSG:4979", "EPSG:5720", 2.35, 48.85, 100.0);
			list.Add(System.FormattableString.Invariant($"R-01 IGN altimetric conversion (RAF20, bilinear) in this runtime: h = 100 m at Paris gives H = {num:F4} m (PROJ vgridshift: 56.2045); {((Math.Abs(num - 56.2045) < 0.0005) ? "MATCHES" : "DIFFERS")}"));
			// the world geoid that comes with Terra, at a place that is not French (PROJ vgridshift on the same NGA grid: N = 20.9595 m)
			double world = VerticalDatum.Convert("EPSG:4979", "EPSG:5773", -71.62, -33.05, 100.0);
			list.Add(System.FormattableString.Invariant($"R-01b world geoid (EGM96, bilinear) in this runtime: h = 100 m at longitude -71.62, latitude -33.05 gives H = {world:F4} m (PROJ vgridshift: 79.0405); {((Math.Abs(world - 79.0405) < 0.0005) ? "MATCHES" : "DIFFERS")}"));
		}
		catch (Exception ex) when (((ex is CrsException || ex is TerraException || ex is IOException) ? 1 : 0) != 0)
		{
			list.Add("R-01 conversion grid not usable in this runtime: " + ex.Message);
		}
		try
		{
			string how;
			string text = TerrainTutorial.Resolve(TutorialCatalog.Default, out how);
			if (text == null)
			{
				list.Add("R-06 GeoTIFF reader: the tutorial tile is neither next to the plug-in nor embedded.");
			}
			else
			{
				ReaderProbeResult readerProbeResult = ReaderProbe.GeoTiff(text);
				list.Add(System.FormattableString.Invariant($"{readerProbeResult.Name}: {(readerProbeResult.Ok ? "PASS" : "FAIL")} ({how} copy) in {readerProbeResult.Seconds * 1000.0:F0} ms: {readerProbeResult.Detail}"));
			}
		}
		catch (Exception ex2) when (((ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			list.Add("R-06 failed: " + ex2.Message);
		}
		try
		{
			string path = Path.Combine(Path.GetTempPath(), "TerrainBuilder", "probe", "copc_small.copc.laz");
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			using (Stream stream = typeof(TerraPlugin).Assembly.GetManifestResourceStream("Terra.Probe.copc_small.copc.laz"))
			{
				if (stream == null)
				{
					throw new IOException("the probe file is not embedded");
				}
				using FileStream destination = File.Create(path);
				stream.CopyTo(destination);
			}
			ReaderProbeResult readerProbeResult2 = ReaderProbe.Copc(path);
			list.Add(System.FormattableString.Invariant($"{readerProbeResult2.Name}: {(readerProbeResult2.Ok ? "PASS" : "FAIL")} in {readerProbeResult2.Seconds * 1000.0:F0} ms: {readerProbeResult2.Detail}"));
		}
		catch (Exception ex3) when (((ex3 is IOException || ex3 is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			list.Add("R-07 failed: " + ex3.Message);
		}
		try
		{
			string text2 = "";
			list.Add("R-08 IGN services: no request is sent by the spike (the network is only used with your consent); run TerrainDownload on a small area to answer it" + text2);
		}
		catch (Exception ex4) when (((ex4 is InvalidOperationException || ex4 is NotSupportedException) ? 1 : 0) != 0)
		{
			list.Add("R-08 runtime check failed: " + ex4.Message);
		}
		try
		{
			string value = (HostUtils.RunningOnOSX ? "macOS" : (HostUtils.RunningOnWindows ? "Windows" : "other"));
			string path2 = Path.GetDirectoryName(typeof(TerraPlugin).Assembly.Location) ?? ".";
			List<string> list2 = new List<string>();
			int num2 = 0;
			foreach (string item in Directory.EnumerateFiles(path2, "*.dll").Concat(Directory.EnumerateFiles(path2, "*.dylib")).Concat(Directory.EnumerateFiles(path2, "*.so")))
			{
				try
				{
					AssemblyName.GetAssemblyName(item);
					num2++;
				}
				catch (BadImageFormatException)
				{
					list2.Add(Path.GetFileName(item));
				}
			}
			DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(119, 8);
			defaultInterpolatedStringHandler.AppendLiteral("R-09 platform: Rhino ");
			defaultInterpolatedStringHandler.AppendFormatted(RhinoApp.Version);
			defaultInterpolatedStringHandler.AppendLiteral(" on ");
			defaultInterpolatedStringHandler.AppendFormatted(value);
			defaultInterpolatedStringHandler.AppendLiteral("; ");
			defaultInterpolatedStringHandler.AppendFormatted(RuntimeInformation.OSDescription);
			defaultInterpolatedStringHandler.AppendLiteral("; process ");
			defaultInterpolatedStringHandler.AppendFormatted(RuntimeInformation.ProcessArchitecture);
			defaultInterpolatedStringHandler.AppendLiteral("; runtime ");
			defaultInterpolatedStringHandler.AppendFormatted(TerraPlugin.RuntimeDescription);
			defaultInterpolatedStringHandler.AppendLiteral("; Eto platform ");
			Platform instance = Platform.Instance;
			defaultInterpolatedStringHandler.AppendFormatted(((instance != null) ? instance.ID : null) ?? "none");
			defaultInterpolatedStringHandler.AppendLiteral("; plug-in folder: ");
			defaultInterpolatedStringHandler.AppendFormatted(num2);
			defaultInterpolatedStringHandler.AppendLiteral(" managed assemblies, native libraries: ");
			defaultInterpolatedStringHandler.AppendFormatted((list2.Count == 0) ? "none" : string.Join(", ", list2));
			list.Add(defaultInterpolatedStringHandler.ToStringAndClear());
		}
		catch (Exception ex6) when (((ex6 is IOException || ex6 is UnauthorizedAccessException || ex6 is InvalidOperationException) ? 1 : 0) != 0)
		{
			list.Add("R-09 failed: " + ex6.Message);
		}
		try
		{
			Bitmap val = new Bitmap(32, 32, (PixelFormat)0);
			try
			{
				Graphics val2 = new Graphics(val);
				try
				{
					val2.Clear(Colors.White);
					val2.FillRectangle(Colors.Red, 4f, 4f, 16f, 16f);
				}
				finally
				{
					((IDisposable)val2)?.Dispose();
				}
				Color pixel = val.GetPixel(10, 10);
				bool flag = pixel.R > 0.9f && pixel.G < 0.1f && pixel.B < 0.1f;
				bool value2 = new TileMapView() != null;
				bool flag2;
				try
				{
					PreviewConduit previewConduit = new PreviewConduit();
					((DisplayConduit)previewConduit).Enabled = false;
					previewConduit.Close();
					flag2 = true;
				}
				catch (Exception ex7) when (((ex7 is InvalidOperationException || ex7 is NotSupportedException) ? 1 : 0) != 0)
				{
					flag2 = false;
				}
				bool value3 = typeof(RhinoApp).Assembly.GetType("Rhino.UI.Controls.ViewportControl") != null;
				list.Add(System.FormattableString.Invariant($"R-10 custom drawing: Eto off-screen drawing {(flag ? "works" : "FAILED")} (pixel {pixel.R:F1},{pixel.G:F1},{pixel.B:F1}); the wizard's tile map (an Eto Drawable) was created: {value2}; display conduit for live viewport previews: {(flag2 ? "works" : "FAILED")}; embedded Rhino viewport control (Rhino.UI.Controls.ViewportControl) present: {value3}. Look at the wizard's Area page to see the map itself (step 16 of the verification list)."));
			}
			finally
			{
				((IDisposable)val)?.Dispose();
			}
		}
		catch (Exception ex8) when (((ex8 is InvalidOperationException || ex8 is NotSupportedException || ex8 is ArgumentException) ? 1 : 0) != 0)
		{
			list.Add("R-10 failed: " + ex8.GetType().Name + ": " + ex8.Message);
		}
		try
		{
			string text3 = Process.GetCurrentProcess().MainModule?.FileName;
			string dir = Path.GetDirectoryName(text3 ?? "") ?? "";
			string text4 = new string[2] { "yak.exe", "yak" }.Select((string n) => Path.Combine(dir, n)).FirstOrDefault(File.Exists);
			if (text4 == null)
			{
				list.Add("R-14 Yak: not found next to " + (text3 ?? "Rhino") + "; install the package with the Package Manager or `yak install terrain-builder-" + Terra.Core.ProductVersion.Short + "-rh8_0-any.yak` from a machine that has yak.exe");
			}
			else
			{
				using Process process = Process.Start(new ProcessStartInfo(text4, "version")
				{
					RedirectStandardOutput = true,
					RedirectStandardError = true,
					UseShellExecute = false,
					CreateNoWindow = true
				});
				string text5 = process.StandardOutput.ReadToEnd().Trim();
				if (!process.WaitForExit(8000))
				{
					try
					{
						process.Kill();
					}
					catch (InvalidOperationException)
					{
					}
				}
				list.Add($"R-14 Yak: {text4}; `yak version` says: {((text5.Length > 0) ? text5.Replace("\n", " | ") : "(nothing)")}. Next: run `yak build` in dist/pkg, compare its listing with scripts/package.sh, then `yak install` the file (verification list step 27)");
			}
		}
		catch (Exception ex10) when (((ex10 is IOException || ex10 is Win32Exception || ex10 is InvalidOperationException) ? 1 : 0) != 0)
		{
			list.Add("R-14 Yak probe failed: " + ex10.Message);
		}
		list.Add("R-12, R-13, R-15 need no Rhino: see docs/RHINO_VERIFICATION.md (section Research items) for what answers them");
		return list;
	}
}
