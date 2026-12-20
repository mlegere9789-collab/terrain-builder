using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Rhino;
using Rhino.Geometry;
using Rhino.Runtime;
using Terra.Core;
using Terra.Pipeline;

namespace Terra.RhinoBuild;

public static class RhinoExportVerify
{
	public static (double[] vertices, int[] triangles, bool hadQuads, bool singlePrecision) ToArrays(Mesh m)
	{
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		//IL_0027: Unknown result type (might be due to invalid IL or missing references)
		//IL_0085: Unknown result type (might be due to invalid IL or missing references)
		//IL_008a: Unknown result type (might be due to invalid IL or missing references)
		int count = m.Vertices.Count;
		double[] array = new double[count * 3];
		for (int i = 0; i < count; i++)
		{
			Point3d val = m.Vertices.Point3dAt(i);
			array[3 * i] = val.X;
			array[3 * i + 1] = val.Y;
			array[3 * i + 2] = val.Z;
		}
		List<int> list = new List<int>(m.Faces.Count * 3);
		bool item = false;
		foreach (MeshFace face in m.Faces)
		{
			MeshFace current = face;
			list.Add(current.A);
			list.Add(current.B);
			list.Add(current.C);
			if (current.IsQuad)
			{
				item = true;
				list.Add(current.A);
				list.Add(current.C);
				list.Add(current.D);
			}
		}
		bool item2 = true;
		try
		{
			item2 = !m.Vertices.UseDoublePrecisionVertices;
		}
		catch (Exception ex) when (((ex is MissingMemberException || ex is NotSupportedException) ? 1 : 0) != 0)
		{
		}
		return (vertices: array, triangles: list.ToArray(), hadQuads: item, singlePrecision: item2);
	}

	private static double CornerDistance(BoundingBox a, BoundingBox b)
	{
		//IL_0002: Unknown result type (might be due to invalid IL or missing references)
		//IL_0007: Unknown result type (might be due to invalid IL or missing references)
		//IL_000c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0018: Unknown result type (might be due to invalid IL or missing references)
		//IL_001d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0022: Unknown result type (might be due to invalid IL or missing references)
		Point3d val = a.Min;
		double val2 = val.DistanceTo(b.Min);
		val = a.Max;
		return Math.Max(val2, val.DistanceTo(b.Max));
	}

	public static List<ExportResult> Compare(IReadOnlyList<RhinoExportObject> originals, IReadOnlyList<GeometryBase> imported, IElevationSource src, IReadOnlyList<Aoi> aois, ModelTransform xf, string format, string path, string units, out string detail, Action<string, int, int>? step = null)
	{
		//IL_00c4: Unknown result type (might be due to invalid IL or missing references)
		//IL_00c9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0116: Unknown result type (might be due to invalid IL or missing references)
		//IL_0120: Unknown result type (might be due to invalid IL or missing references)
		//IL_0254: Unknown result type (might be due to invalid IL or missing references)
		//IL_0259: Unknown result type (might be due to invalid IL or missing references)
		//IL_025b: Unknown result type (might be due to invalid IL or missing references)
		//IL_025d: Unknown result type (might be due to invalid IL or missing references)
		//IL_0629: Unknown result type (might be due to invalid IL or missing references)
		//IL_062e: Unknown result type (might be due to invalid IL or missing references)
		List<ExportResult> list = new List<ExportResult>();
		List<string> list2 = new List<string>();
		long bytes = (File.Exists(path) ? new FileInfo(path).Length : 0);
		List<(GeometryBase, int)> list3 = imported.Select((GeometryBase g, int i) => (g: g, i: i)).ToList();
		int num = 0;
		foreach (RhinoExportObject original in originals)
		{
			string text = ((originals.Count > 1) ? (format + " (" + original.Part + ")") : format);
			step?.Invoke(Terra.Core.Localization.F("ev.comparing", text), ++num, originals.Count);
			BoundingBox boundingBox = original.Geometry.GetBoundingBox(true);
			(GeometryBase g, int i)? pair = null;
			double num2 = double.MaxValue;
			foreach (var item9 in list3)
			{
				if (original.Geometry is Mesh == item9.Item1 is Mesh)
				{
					double num3 = CornerDistance(boundingBox, item9.Item1.GetBoundingBox(true));
					if (num3 < num2)
					{
						num2 = num3;
						pair = item9;
					}
				}
			}
			if (!pair.HasValue)
			{
				RoundTripError t = new RoundTripError(text, path, bytes, FaceCount(original.Geometry), 0, double.PositiveInfinity, 0.0, double.NaN, double.NaN, double.PositiveInfinity, 0.0, double.PositiveInfinity, 0.0, UnitsStamped: false, "", "", Passed: false, Terra.Core.Localization.F("ev.nopart", Terra.Core.Localization.T((original.Geometry is Mesh) ? "ev.kind.mesh" : "ev.kind.brep")));
				list.Add(ReimportMeasure.ToResult(t, text));
				list2.Add(Terra.Core.Localization.F("ev.nothing", text));
				continue;
			}
			list3.RemoveAll(((GeometryBase g, int i) x) => x.i == pair.Value.i);
			GeometryBase item = pair.Value.g;
			BoundingBox boundingBox2 = item.GetBoundingBox(true);
			double num4 = CornerDistance(boundingBox, boundingBox2);
			GeometryBase geometry = original.Geometry;
			Mesh val = (Mesh)(object)((geometry is Mesh) ? geometry : null);
			if (val != null)
			{
				Mesh val2 = (Mesh)(object)((item is Mesh) ? item : null);
				if (val2 != null)
				{
					(double[] vertices, int[] triangles, bool hadQuads, bool singlePrecision) tuple = ToArrays(val);
					double[] item2 = tuple.vertices;
					int[] item3 = tuple.triangles;
					bool item4 = tuple.singlePrecision;
					(double[] vertices, int[] triangles, bool hadQuads, bool singlePrecision) tuple2 = ToArrays(val2);
					double[] item5 = tuple2.vertices;
					int[] item6 = tuple2.triangles;
					bool item7 = tuple2.hadQuads;
					bool item8 = tuple2.singlePrecision;
					bool flag = item4 || item8;
					double num5 = ReimportMeasure.FileTolerance(item2, flag);
					Aoi aoi = AoiOfMesh(item2, xf, aois);
					RoundTripError roundTripError = ReimportMeasure.Measure(text, path, bytes, item2, item3, val.IsClosed ? original.TopTriangles : 0, item5, item6, item7, val.IsClosed, src, aoi, xf, original.EffectiveError, num5, num4 <= Math.Max(num5, 1E-09), Terra.Core.Localization.F("ev.units", units, num4.ToString("G4", System.Globalization.CultureInfo.InvariantCulture)), Terra.Core.Localization.T(flag ? "ev.prec.single" : "ev.prec.double"));
					list.Add(ReimportMeasure.ToResult(roundTripError, text));
					list2.Add(Terra.Core.Localization.F("ev.line.mesh", text, roundTripError.MaxVertexDeviation.ToString("G4", System.Globalization.CultureInfo.InvariantCulture), roundTripError.VertexTolerance.ToString("G3", System.Globalization.CultureInfo.InvariantCulture), roundTripError.MaxNodeDeviation.ToString("G4", System.Globalization.CultureInfo.InvariantCulture), roundTripError.NodeTolerance.ToString("G3", System.Globalization.CultureInfo.InvariantCulture), roundTripError.ReimportFaces.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), roundTripError.Faces.ToString("N0", System.Globalization.CultureInfo.InvariantCulture), Terra.Core.Localization.T(roundTripError.Passed ? "cmd.pass" : "cmd.fail")));
					continue;
				}
			}
			GeometryBase geometry2 = original.Geometry;
			Brep val3 = (Brep)(object)((geometry2 is Brep) ? geometry2 : null);
			if (val3 != null)
			{
				Brep val4 = (Brep)(object)((item is Brep) ? item : null);
				if (val4 != null)
				{
					step?.Invoke(Terra.Core.Localization.F("ev.step.vol", text), num, originals.Count);
					VolumeMassProperties obj = VolumeMassProperties.Compute(val3);
					double num6 = ((obj != null) ? obj.Volume : double.NaN);
					step?.Invoke(Terra.Core.Localization.F("ev.step.volre", text), num, originals.Count);
					VolumeMassProperties obj2 = VolumeMassProperties.Compute(val4);
					double num7 = ((obj2 != null) ? obj2.Volume : double.NaN);
					step?.Invoke(Terra.Core.Localization.F("ev.step.area", text), num, originals.Count);
					AreaMassProperties obj3 = AreaMassProperties.Compute(val3);
					double num8 = ((obj3 != null) ? obj3.Area : double.NaN);
					step?.Invoke(Terra.Core.Localization.F("ev.step.areare", text), num, originals.Count);
					AreaMassProperties obj4 = AreaMassProperties.Compute(val4);
					double num9 = ((obj4 != null) ? obj4.Area : double.NaN);
					double num10 = ((num6 != 0.0 && Compat.IsFinite(num6)) ? (Math.Abs(num7 - num6) / Math.Abs(num6)) : Math.Abs(num7 - num6));
					double num11 = ((num8 != 0.0 && Compat.IsFinite(num8)) ? (Math.Abs(num9 - num8) / Math.Abs(num8)) : Math.Abs(num9 - num8));
					Vector3d diagonal = boundingBox.Diagonal;
					double num12 = Math.Max(1E-09, diagonal.Length);
					double num13 = 1E-06 * num12;
					bool flag2 = val3.Faces.Count == val4.Faces.Count;
					bool flag3 = num4 <= num13 && num10 <= 1E-06 && num11 <= 1E-06 && flag2 && ((CommonObject)val4).IsValid;
					RoundTripError t2 = new RoundTripError(text, path, bytes, val3.Faces.Count, val4.Faces.Count, num4, num13, num6, num7, num10, 1E-06, double.NaN, 0.0, num4 <= num13, Terra.Core.Localization.F("ev.units", units, num4.ToString("G4", System.Globalization.CultureInfo.InvariantCulture)), "Brep", flag3, Terra.Core.Localization.F("ev.brepnote", num11.ToString("G3", System.Globalization.CultureInfo.InvariantCulture), Terra.Core.Localization.T(((CommonObject)val4).IsValid ? "cmd.yes" : "cmd.no")));
					list.Add(ReimportMeasure.ToResult(t2, text));
					list2.Add(Terra.Core.Localization.F("ev.line.brep", text, num10.ToString("G3", System.Globalization.CultureInfo.InvariantCulture), num11.ToString("G3", System.Globalization.CultureInfo.InvariantCulture), val4.Faces.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), val3.Faces.Count.ToString(System.Globalization.CultureInfo.InvariantCulture), Terra.Core.Localization.T(flag3 ? "cmd.pass" : "cmd.fail")));
					continue;
				}
			}
			RoundTripError t3 = new RoundTripError(text, path, bytes, FaceCount(original.Geometry), FaceCount(item), num4, 0.0, double.NaN, double.NaN, double.NaN, 0.0, double.NaN, 0.0, UnitsStamped: false, "", "", Passed: false, Terra.Core.Localization.F("ev.kinddiff", ((object)item).GetType().Name));
			list.Add(ReimportMeasure.ToResult(t3, text));
			list2.Add(Terra.Core.Localization.F("ev.cameback", text, ((object)item).GetType().Name, Terra.Core.Localization.T("cmd.fail")));
		}
		if (list3.Count > 0)
		{
			list2.Add(Terra.Core.Localization.F("ev.extra", list3.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));
		}
		detail = string.Join("; ", list2);
		return list;
	}

	public static List<ExportResult> Compare(IReadOnlyList<Mesh> imported, PipelineResult res, string format, string path, RhinoDoc doc)
	{
		//IL_004f: Unknown result type (might be due to invalid IL or missing references)
		//IL_0054: Unknown result type (might be due to invalid IL or missing references)
		//IL_0155: Unknown result type (might be due to invalid IL or missing references)
		//IL_015d: Unknown result type (might be due to invalid IL or missing references)
		//IL_01b9: Unknown result type (might be due to invalid IL or missing references)
		List<ExportResult> list = new List<ExportResult>();
		List<Mesh> list2 = imported.ToList();
		long bytes = (File.Exists(path) ? new FileInfo(path).Length : 0);
		foreach (ModelPart part in res.Parts)
		{
			BoundingBox bb = Bounds(part.Vertices);
			string format2 = ((res.Parts.Count > 1) ? (format + " (" + part.Name + ")") : format);
			Mesh val = list2.OrderBy((Mesh m) => CornerDistance(bb, ((GeometryBase)m).GetBoundingBox(true))).FirstOrDefault();
			if (val == null)
			{
				list.Add(ReimportMeasure.ToResult(new RoundTripError(format2, path, bytes, part.Triangles.Length / 3, 0, double.PositiveInfinity, 0.0, double.NaN, double.NaN, double.PositiveInfinity, 0.0, double.PositiveInfinity, 0.0, UnitsStamped: false, "", "", Passed: false, Terra.Core.Localization.T("ev.nothing.part")), format2));
				continue;
			}
			list2.Remove(val);
			(double[] vertices, int[] triangles, bool hadQuads, bool singlePrecision) tuple = ToArrays(val);
			double[] item = tuple.vertices;
			int[] item2 = tuple.triangles;
			bool item3 = tuple.hadQuads;
			bool item4 = tuple.singlePrecision;
			double num = CornerDistance(bb, ((GeometryBase)val).GetBoundingBox(true));
			double val2 = ReimportMeasure.FileTolerance(part.Vertices, item4);
			RoundTripError t = ReimportMeasure.Measure(res, part, format2, path, bytes, item, item2, item3, item4, num <= Math.Max(val2, 1E-09), Terra.Core.Localization.F("ev.units", doc.ModelUnitSystem.ToString(), num.ToString("G4", System.Globalization.CultureInfo.InvariantCulture)));
			list.Add(ReimportMeasure.ToResult(t, format2));
		}
		return list;
	}

	private static BoundingBox Bounds(double[] v)
	{
		//IL_0000: Unknown result type (might be due to invalid IL or missing references)
		//IL_0005: Unknown result type (might be due to invalid IL or missing references)
		//IL_0019: Unknown result type (might be due to invalid IL or missing references)
		//IL_002f: Unknown result type (might be due to invalid IL or missing references)
		BoundingBox empty = BoundingBox.Empty;
		for (int i = 0; i + 2 < v.Length; i += 3)
		{
			empty.Union(new Point3d(v[i], v[i + 1], v[i + 2]));
		}
		return empty;
	}

	private static int FaceCount(GeometryBase g)
	{
		Mesh val = (Mesh)(object)((g is Mesh) ? g : null);
		if (val == null)
		{
			Brep val2 = (Brep)(object)((g is Brep) ? g : null);
			if (val2 == null)
			{
				return 0;
			}
			return val2.Faces.Count;
		}
		return val.Faces.Count;
	}

	internal static Aoi AoiOfMesh(double[] modelVertices, ModelTransform xf, IReadOnlyList<Aoi> aois)
	{
		if (aois.Count == 1)
		{
			return aois[0];
		}
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = double.MinValue;
		for (int i = 0; i + 2 < modelVertices.Length; i += 3)
		{
			(double X, double Y, double Z) tuple = xf.Invert(modelVertices[i], modelVertices[i + 1], modelVertices[i + 2]);
			double item = tuple.X;
			double item2 = tuple.Y;
			num = Math.Min(num, item);
			num3 = Math.Max(num3, item);
			num2 = Math.Min(num2, item2);
			num4 = Math.Max(num4, item2);
		}
		Aoi result = aois[0];
		double num5 = -1.0;
		foreach (Aoi aoi in aois)
		{
			double num6 = Math.Min(aoi.XMax, num3) - Math.Max(aoi.XMin, num);
			double num7 = Math.Min(aoi.YMax, num4) - Math.Max(aoi.YMin, num2);
			double num8 = ((num6 > 0.0 && num7 > 0.0) ? (num6 * num7) : 0.0);
			if (num8 > num5)
			{
				num5 = num8;
				result = aoi;
			}
		}
		return result;
	}

	public static string Table(IEnumerable<ExportResult> results)
	{
		return RoundTripTable.ToText(results);
	}
}
