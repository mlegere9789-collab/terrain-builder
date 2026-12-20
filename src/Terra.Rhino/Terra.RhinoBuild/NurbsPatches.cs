using System;
using System.Collections.Generic;
using System.Linq;
using Rhino.Geometry;
using Terra.Core;
using Terra.IO;
using Terra.Surface;
using Terra.Verify;

namespace Terra.RhinoBuild;

public static class NurbsPatches
{
	public sealed record PatchReport(int Patches, bool Joined, int NakedEdges, double MaxBetweenNodeDeviation, double MaxNodeResidual, string Label);

	public static (List<Brep> breps, PatchReport report) Build(SurfaceResult exact, ModelTransform xf, int block, int degree, int overlap, double joinTolerance, Action<string>? check = null)
	{
		//IL_0172: Unknown result type (might be due to invalid IL or missing references)
		//IL_0265: Unknown result type (might be due to invalid IL or missing references)
		//IL_026a: Unknown result type (might be due to invalid IL or missing references)
		//IL_02bd: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d0: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d5: Unknown result type (might be due to invalid IL or missing references)
		//IL_02d9: Unknown result type (might be due to invalid IL or missing references)
		//IL_0519: Unknown result type (might be due to invalid IL or missing references)
		//IL_052c: Unknown result type (might be due to invalid IL or missing references)
		//IL_0531: Unknown result type (might be due to invalid IL or missing references)
		//IL_0535: Unknown result type (might be due to invalid IL or missing references)
		GridWindow window = exact.NodeToVertex.Window;
		if (block <= degree || block < 4)
		{
			throw new ArgumentOutOfRangeException("block");
		}
		if (overlap < 1 || overlap > 8 || overlap > block - 2)
		{
			throw new TerraException(ShellMessages.E233(overlap, block));
		}
		List<Brep> list = new List<Brep>();
		double num = 0.0;
		double num2 = 0.0;
		TriangleIndex triangleIndex = new TriangleIndex(exact.Vertices, exact.Triangles);
		double num14 = default(double);
		double num15 = default(double);
		Point3d val4 = default(Point3d);
		double num19 = default(double);
		double num20 = default(double);
		foreach (var (num3, num4, num5, num6) in NurbsLayout.Patches(window.Rows, window.Cols, block, overlap))
		{
			check?.Invoke("patch " + (list.Count + 1));
			List<Point3d> list2 = new List<Point3d>();
			for (int i = num5; i <= num6; i++)
			{
				for (int k = num3; k <= num4; k++)
				{
					int num7 = exact.NodeToVertex.Get(window.Col0 + i, window.Row0 + k);
					if (num7 < 0)
					{
						throw new TerraException(Messages.E150(Terra.Core.Localization.T("nurbs.needsnodes")));
					}
					var (num8, num9, num10) = xf.Apply(exact.Vertices[3 * num7], exact.Vertices[3 * num7 + 1], exact.Vertices[3 * num7 + 2]);
					list2.Add(new Point3d(num8, num9, num10));
				}
			}
			int num11 = num6 - num5 + 1;
			int num12 = num4 - num3 + 1;
			NurbsSurface val = NurbsSurface.CreateThroughPoints((IEnumerable<Point3d>)list2, num11, num12, NurbsLayout.PatchDegree(num11, degree), NurbsLayout.PatchDegree(num12, degree), false, false);
			if (val == null)
			{
				throw new TerraException(new Msg("E501", Severity.Block, "The smooth surface could not be built.", Terra.Core.Localization.F("nurbs.block", num5.ToString(System.Globalization.CultureInfo.InvariantCulture), num6.ToString(System.Globalization.CultureInfo.InvariantCulture), num3.ToString(System.Globalization.CultureInfo.InvariantCulture), num4.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Use a mesh mode."));
			}
			int num13 = 0;
			Point3d val3;
			foreach (Point3d item2 in list2)
			{
				if ((num13++ & 0xF) == 0)
				{
					check?.Invoke(Terra.Core.Localization.F("nurbs.check.resid", (list.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)));
				}
				((Rhino.Geometry.Surface)val).ClosestPoint(item2, out num14, out num15);
				double val2 = num;
				val3 = ((Rhino.Geometry.Surface)val).PointAt(num14, num15);
				num = Math.Max(val2, val3.DistanceTo(item2));
			}
			if (num > Math.Max(joinTolerance, 1E-06) * 10.0)
			{
				throw new TerraException(new Msg("E501", Severity.Block, "NURBS patch does not pass through its nodes.", Terra.Core.Localization.F("nurbs.residual", num.ToString("G4", System.Globalization.CultureInfo.InvariantCulture)), "Use a mesh mode."));
			}
			for (int l = num3; l < num4; l += Math.Max(1, (num4 - num3) / 8))
			{
				for (int m = num5; m < num6; m += Math.Max(1, (num6 - num5) / 8))
				{
					double x = exact.Vertices[3 * exact.NodeToVertex.Get(window.Col0 + m, window.Row0 + l)] + 0.5 * (exact.Vertices[3 * exact.NodeToVertex.Get(window.Col0 + m + 1, window.Row0 + l)] - exact.Vertices[3 * exact.NodeToVertex.Get(window.Col0 + m, window.Row0 + l)]);
					double y = exact.Vertices[3 * exact.NodeToVertex.Get(window.Col0 + m, window.Row0 + l) + 1] + 0.5 * (exact.Vertices[3 * exact.NodeToVertex.Get(window.Col0 + m, window.Row0 + l + 1) + 1] - exact.Vertices[3 * exact.NodeToVertex.Get(window.Col0 + m, window.Row0 + l) + 1]);
					check?.Invoke(Terra.Core.Localization.F("nurbs.check.dev", (list.Count + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)));
					if (triangleIndex.TrySample(x, y, out var z))
					{
						var (num16, num17, num18) = xf.Apply(x, y, z);
						val4 = new Point3d(num16, num17, num18);
						((Rhino.Geometry.Surface)val).ClosestPoint(val4, out num19, out num20);
						double val5 = num2;
						val3 = ((Rhino.Geometry.Surface)val).PointAt(num19, num20);
						num2 = Math.Max(val5, val3.DistanceTo(val4));
					}
				}
			}
			Brep val6 = ((Rhino.Geometry.Surface)val).ToBrep();
			if (val6 != null)
			{
				list.Add(val6);
			}
		}
		string text = Terra.Core.Localization.T("nurbs.devnote");
		if (!NurbsLayout.Joinable(overlap))
		{
			return (breps: list, report: new PatchReport(list.Count, Joined: false, -1, num2, num, text + Terra.Core.Localization.F("nurbs.overlapnote", overlap.ToString(System.Globalization.CultureInfo.InvariantCulture))));
		}
		check?.Invoke(Terra.Core.Localization.T("nurbs.check.join"));
		Brep[] array = Brep.JoinBreps((IEnumerable<Brep>)list, joinTolerance);
		bool joined = array != null && array.Length == 1;
		int nakedEdges = array?.Sum((Brep j) => ((IEnumerable<BrepEdge>)j.Edges).Count((BrepEdge e) => (int)e.Valence == 1)) ?? (-1);
		PatchReport item = new PatchReport(list.Count, joined, nakedEdges, num2, num, text);
		return (breps: (array != null) ? array.ToList() : list, report: item);
	}
}
