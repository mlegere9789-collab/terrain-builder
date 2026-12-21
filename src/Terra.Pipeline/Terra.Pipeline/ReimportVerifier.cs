using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Surface;
using Terra.Verify;

namespace Terra.Pipeline;

public static class ReimportVerifier
{
	public static MeshData Combine(IEnumerable<(double[] vertices, int[] triangles)> meshes)
	{
		List<double> list = new List<double>();
		List<int> list2 = new List<int>();
		foreach (var (array, array2) in meshes)
		{
			if (array.Length % 3 != 0 || array2.Length % 3 != 0)
			{
				throw new ArgumentException("vertices and triangles must be multiples of three");
			}
			int num = list.Count / 3;
			list.AddRange(array);
			int[] array3 = array2;
			foreach (int num2 in array3)
			{
				list2.Add(num2 + num);
			}
		}
		return new MeshData(list.ToArray(), list2.ToArray());
	}

	public static double SingleToleranceFor(double[] vertices)
	{
		double num = 0.0;
		foreach (double value in vertices)
		{
			num = Math.Max(num, Math.Abs(value));
		}
		return num * 1.2E-07;
	}

	public static RoundTripError Verify(ReimportModel model, string format, string path, MeshData imported, ExportUnits? units = null, bool unitsMatch = true, string unitsDetail = "units as the document", string precision = "double", double vertexToleranceModelUnits = 0.0, double heightToleranceMetres = 0.0, string note = "")
	{
		ExportUnits u = (units ?? ExportUnits.Meters).WithModel(model.Transform.Scale, model.Transform.Exaggeration);
		long bytes = (File.Exists(path) ? new FileInfo(path).Length : 0);
		return Measure(model, format, path, bytes, imported, u, heightToleranceMetres, vertexToleranceModelUnits, precision, unitsMatch, unitsDetail, note);
	}

	public static ExportResult ToResult(RoundTripError rt, string path)
	{
		return new ExportResult(path, rt.Format, rt.MaxNodeDeviation, rt.NodeTolerance, rt.Passed, "", "", rt.Passed ? null : Messages.E403(rt.MaxNodeDeviation))
		{
			RoundTrip = rt,
			Reverified = true
		};
	}

	/// <summary>The steepest gradient (rise over run, in the units of the vertices) of the first <paramref name="count"/> triangles. A triangle with no horizontal extent (a vertical sliver) is skipped; the result is capped at 1000.</summary>
	public static double MaxSlope(double[] v, int[] tris, int count)
	{
		double max = 0.0;
		count = Math.Min(count, tris.Length / 3);
		for (int t = 0; t < count; t++)
		{
			int a = 3 * tris[3 * t], b = 3 * tris[3 * t + 1], c = 3 * tris[3 * t + 2];
			double ux = v[b] - v[a], uy = v[b + 1] - v[a + 1], uz = v[b + 2] - v[a + 2];
			double wx = v[c] - v[a], wy = v[c + 1] - v[a + 1], wz = v[c + 2] - v[a + 2];
			double det = ux * wy - uy * wx;
			if (Math.Abs(det) < 1E-12)
			{
				continue;
			}
			double gx = (uz * wy - wz * uy) / det;
			double gy = (ux * wz - wx * uz) / det;
			max = Math.Max(max, Math.Sqrt(gx * gx + gy * gy));
		}
		return Math.Min(max, 1000.0);
	}

	public static RoundTripError Measure(ReimportModel m, string formatName, string path, long bytes, MeshData back, ExportUnits u, double heightTol, double vertexFileTolMeters, string precision, bool unitsOk, string unitsDetail, string note = "")
	{
		double factor = 1.0 / u.FromMeters;
		MeshData meshData = MeshWeld.Scale(back, factor);
		MeshData m2 = new MeshData(m.Vertices, m.Triangles);
		double num = MeshCompare.VertexDeviation(MeshCompare.UsedVertices(m2), MeshCompare.UsedVertices(meshData));
		double num2 = double.NaN;
		double num3 = double.NaN;
		double num4 = 0.0;
		double num5 = 0.0;
		if (m.IsSolid)
		{
			num2 = MeshWeld.VolumeAndClosure(m2).volume;
			num3 = MeshWeld.VolumeAndClosure(meshData).volume;
			num4 = ((num2 != 0.0) ? (Math.Abs(num3 - num2) / Math.Abs(num2)) : Math.Abs(num3 - num2));
			double num6 = MeshCompare.SurfaceArea(m2);
			num5 = 1E-12 + ((vertexFileTolMeters > 0.0 && num2 != 0.0) ? (1.02 * vertexFileTolMeters * num6 / Math.Abs(num2)) : 0.0);
		}
		// A node is read from the re-imported mesh at its own x,y: a coordinate rounded by the file (binary32) moves the point sideways by up to the vertex tolerance, and on a steep face that
		// is a height error of slope times that tolerance (QC-11 M-2: a DSM with 11 m building walls over one-metre cells failed its own STL read-back by 0.00008 m with an exact mesh).
		double num7 = heightTol + vertexFileTolMeters * (1.0 + MaxSlope(m.Vertices, m.Triangles, m.IsSolid ? m.TopTriangleCount : m.Triangles.Length / 3)) / Verifier.HeightFactor(m.Transform);
		int[] array = ((m.IsSolid && m.TopTriangleCount * 3 <= meshData.Triangles.Length) ? Compat.SliceTo(meshData.Triangles, 3 * m.TopTriangleCount) : meshData.Triangles);
		NodeCheck nodeCheck;
		if (m.Points != null)
		{
			PointTinModel points = m.Points;
			Aoi aoi = m.Aoi;
			double[] vertices = meshData.Vertices;
			int[] tris = array;
			ModelTransform transform = m.Transform;
			PointThinning thinning = m.Points.Report.Thinning;
			bool keptOnly = (uint)(thinning - 2) <= 1u;
			nodeCheck = PointVerifier.ResamplePoints(points, aoi, vertices, tris, transform, vertexFileTolMeters, keptOnly);
		}
		else
		{
			nodeCheck = Verifier.ResampleNodes(m.Source, m.Aoi, meshData.Vertices, array, m.Transform, null, vertexFileTolMeters, m.Tolerances);
		}
		NodeCheck nodeCheck2 = nodeCheck;
		double num8 = Math.Max(nodeCheck2.MaxAbs, (nodeCheck2.UncoveredUnexpected > 0) ? double.PositiveInfinity : 0.0);
		if (meshData.Vertices.Any((double x) => !Compat.IsFinite(x)))
		{
			num8 = double.PositiveInfinity;
		}
		int num9 = m.Triangles.Length / 3;
		int num10 = back.Triangles.Length / 3;
		bool flag = num10 == num9;
		bool passed = num8 <= num7 && num <= vertexFileTolMeters && (!m.IsSolid || num4 <= num5) && flag && unitsOk;
		if (!flag)
		{
			note += $" Triangle count changed from {num9} to {num10}.";
		}
		return new RoundTripError(formatName, path, bytes, num9, num10, num, vertexFileTolMeters, num2, num3, num4, num5, num8, num7, unitsOk, unitsDetail, precision, passed, note.Trim());
	}
}
