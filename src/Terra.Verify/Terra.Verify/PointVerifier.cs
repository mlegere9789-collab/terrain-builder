using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.Surface;

namespace Terra.Verify;

public static class PointVerifier
{
	public static NodeCheck ResamplePoints(PointTinModel m, Aoi aoi, double[] verts, int[] tris, ModelTransform xf, double slack = 0.0, bool keptOnly = false)
	{
		TriangleIndex triangleIndex = new TriangleIndex(verts, tris);
		Dictionary<(long, long), double> dictionary = new Dictionary<(long, long), double>();
		foreach (int topVertexId in triangleIndex.TopVertexIds)
		{
			dictionary[(BitConverter.DoubleToInt64Bits(verts[3 * topVertexId]), BitConverter.DoubleToInt64Bits(verts[3 * topVertexId + 1]))] = verts[3 * topVertexId + 2];
		}
		long num = 0L;
		long num2 = 0L;
		long num3 = 0L;
		long num4 = 0L;
		long num5 = 0L;
		double num6 = 0.0;
		double num7 = 0.0;
		double num8 = 0.0;
		double num9 = 0.0;
		int worstCol = -1;
		long[] array = new long[Verifier.HistogramEdges.Length];
		PointThinning thinning = m.Report.Thinning;
		bool flag = (uint)(thinning - 2) <= 1u;
		bool flag2 = flag;
		double num10 = Verifier.HeightFactor(xf);
		for (int i = 0; i < m.SrcX.Length; i++)
		{
			double num11 = m.SrcX[i];
			double num12 = m.SrcY[i];
			if (num11 < aoi.XMin || num11 > aoi.XMax || num12 < aoi.YMin || num12 > aoi.YMax || (keptOnly && !m.Kept[i]))
			{
				continue;
			}
			(double X, double Y, double Z) tuple = xf.Apply(num11, num12, m.SrcZ[i]);
			double item = tuple.X;
			double item2 = tuple.Y;
			double item3 = tuple.Z;
			num++;
			if (dictionary.TryGetValue((BitConverter.DoubleToInt64Bits(item), BitConverter.DoubleToInt64Bits(item2)), out var value))
			{
				num5++;
				double num13 = Math.Abs(value - item3) / num10;
				num9 = (double.IsNaN(num13) ? double.PositiveInfinity : Math.Max(num9, num13));
			}
			if (!triangleIndex.TrySampleWorst(item, item2, item3, slack, out var worstDiff))
			{
				num3++;
				if (m.Kept[i] || !flag2)
				{
					num4++;
				}
				continue;
			}
			num2++;
			worstDiff /= num10;
			if (double.IsNaN(worstDiff))
			{
				worstDiff = double.PositiveInfinity;
			}
			num8 += worstDiff;
			num7 += worstDiff * worstDiff;
			if (worstDiff > num6)
			{
				num6 = worstDiff;
				worstCol = i;
			}
			int j;
			for (j = 0; j + 1 < Verifier.HistogramEdges.Length && worstDiff > Verifier.HistogramEdges[j]; j++)
			{
			}
			array[j]++;
		}
		return new NodeCheck(num, num2, num3, num4, num6, (num2 > 0) ? Math.Sqrt(num7 / (double)num2) : 0.0, (num2 > 0) ? (num8 / (double)num2) : 0.0, worstCol, -1, array, num5, num9, 0L, 0L, 0L);
	}

	public static (long Count, double MaxDeviation, double MaxSlope) CutVertexDeviation(PointTinModel m, double[] verts, int[] tris, ModelTransform xf)
	{
		(double[] Vertices, int[] Triangles) tuple = m.FullMesh();
		double[] item = tuple.Vertices;
		int[] item2 = tuple.Triangles;
		double[] array = new double[item.Length];
		for (int i = 0; i < item.Length; i += 3)
		{
			var (num, num2, num3) = xf.Apply(item[i], item[i + 1], item[i + 2]);
			array[i] = num;
			array[i + 1] = num2;
			array[i + 2] = num3;
		}
		TriangleIndex triangleIndex = new TriangleIndex(array, item2);
		HashSet<(long, long)> hashSet = new HashSet<(long, long)>();
		for (int j = 0; j < array.Length; j += 3)
		{
			hashSet.Add((BitConverter.DoubleToInt64Bits(array[j]), BitConverter.DoubleToInt64Bits(array[j + 1])));
		}
		double num4 = 0.0;
		for (int k = 0; k + 2 < item2.Length; k += 3)
		{
			int num5 = item2[k];
			int num6 = item2[k + 1];
			int num7 = item2[k + 2];
			double num8 = item[3 * num6] - item[3 * num5];
			double num9 = item[3 * num6 + 1] - item[3 * num5 + 1];
			double num10 = item[3 * num6 + 2] - item[3 * num5 + 2];
			double num11 = item[3 * num7] - item[3 * num5];
			double num12 = item[3 * num7 + 1] - item[3 * num5 + 1];
			double num13 = item[3 * num7 + 2] - item[3 * num5 + 2];
			double value = num8 * num12 - num9 * num11;
			double num14 = num9 * num13 - num10 * num12;
			double num15 = num10 * num11 - num8 * num13;
			if (Math.Abs(value) > 1E-12)
			{
				num4 = Math.Max(num4, Math.Sqrt(num14 * num14 + num15 * num15) / Math.Abs(value));
			}
		}
		TriangleIndex triangleIndex2 = new TriangleIndex(verts, tris);
		long num16 = 0L;
		double num17 = 0.0;
		foreach (int topVertexId in triangleIndex2.TopVertexIds)
		{
			double num18 = verts[3 * topVertexId];
			double num19 = verts[3 * topVertexId + 1];
			double expected = verts[3 * topVertexId + 2];
			if (!hashSet.Contains((BitConverter.DoubleToInt64Bits(num18), BitConverter.DoubleToInt64Bits(num19))))
			{
				num16++;
				if (!triangleIndex.TrySampleWorst(num18, num19, expected, 1E-09, out var worstDiff))
				{
					worstDiff = double.PositiveInfinity;
				}
				num17 = Math.Max(num17, worstDiff);
			}
		}
		return (Count: num16, MaxDeviation: num17, MaxSlope: num4);
	}

	public static double CutVertexLimit(double coordMagnitude, double slope = 0.0)
	{
		if (!Compat.IsFinite(coordMagnitude))
		{
			return 1E-09;
		}
		double num = Compat.BitIncrement(coordMagnitude) - coordMagnitude;
		double num2 = 1.0 + Math.Min(Math.Max(slope, 0.0), 20.0);
		return Math.Min(1E-06, Math.Max(1E-09, 16.0 * num * num2));
	}

	public static double ExpectedCoveredArea(PointTinModel m, Aoi aoi)
	{
		Aoi aoi2 = aoi;
		List<(double, double)> list = new List<(double, double)>();
		for (int i = 0; i < m.SrcX.Length; i++)
		{
			if (m.Kept[i])
			{
				list.Add((m.SrcX[i], m.SrcY[i]));
			}
		}
		list.Sort(((double x, double y) a, (double x, double y) b) => (a.x == b.x) ? a.y.CompareTo(b.y) : a.x.CompareTo(b.x));
		List<(double, double)> list2 = new List<(double, double)>();
		foreach (var item in list)
		{
			while (list2.Count >= 2)
			{
				if (!(Cross(list2[list2.Count - 2], list2[list2.Count - 1], item) <= 0.0))
				{
					break;
				}
				list2.RemoveAt(list2.Count - 1);
			}
			list2.Add(item);
		}
		int num = list2.Count + 1;
		for (int num2 = list.Count - 2; num2 >= 0; num2--)
		{
			(double, double) tuple = list[num2];
			while (list2.Count >= num)
			{
				if (!(Cross(list2[list2.Count - 2], list2[list2.Count - 1], tuple) <= 0.0))
				{
					break;
				}
				list2.RemoveAt(list2.Count - 1);
			}
			list2.Add(tuple);
		}
		if (list2.Count > 1)
		{
			list2.RemoveAt(list2.Count - 1);
		}
		List<(double x, double y)> poly = list2;
		ClipSide(((double x, double y) p) => p.x - aoi2.XMin);
		ClipSide(((double x, double y) p) => aoi2.XMax - p.x);
		ClipSide(((double x, double y) p) => p.y - aoi2.YMin);
		ClipSide(((double x, double y) p) => aoi2.YMax - p.y);
		if (poly.Count < 3)
		{
			return 0.0;
		}
		double num3 = 0.0;
		for (int j = 1; j + 1 < poly.Count; j++)
		{
			num3 += Cross(poly[0], poly[j], poly[j + 1]);
		}
		return num3 / 2.0;
		void ClipSide(Func<(double x, double y), double> dist)
		{
			List<(double, double)> list3 = new List<(double, double)>();
			for (int k = 0; k < poly.Count; k++)
			{
				(double, double) tuple2 = poly[k];
				(double, double) arg = poly[(k + 1) % poly.Count];
				double num4 = dist(tuple2);
				double num5 = dist(arg);
				if (num4 >= 0.0)
				{
					list3.Add(tuple2);
					if (num5 < 0.0)
					{
						double num6 = num4 / (num4 - num5);
						list3.Add((tuple2.Item1 + num6 * (arg.Item1 - tuple2.Item1), tuple2.Item2 + num6 * (arg.Item2 - tuple2.Item2)));
					}
				}
				else if (num5 >= 0.0)
				{
					double num7 = num4 / (num4 - num5);
					list3.Add((tuple2.Item1 + num7 * (arg.Item1 - tuple2.Item1), tuple2.Item2 + num7 * (arg.Item2 - tuple2.Item2)));
				}
			}
			poly = list3;
		}
		static double Cross((double x, double y) o, (double x, double y) a, (double x, double y) b)
		{
			return (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);
		}
	}

	public static VerificationReport Verify(PointTinModel m, Aoi aoi, double[] verts, int[] tris, ModelTransform xf, VerifyContext ctx, bool expectSolid)
	{
		long num = 0L;
		for (int i = 0; i < verts.Length; i++)
		{
			if (!Compat.IsFinite(verts[i]))
			{
				num++;
			}
		}
		NodeCheck nodeCheck = ResamplePoints(m, aoi, verts, tris, xf, ctx.Slack);
		double num2 = 0.0;
		double num3 = 0.0;
		long num4 = 0L;
		for (int j = 0; j < tris.Length; j += 3)
		{
			int a = tris[j];
			int b = tris[j + 1];
			int c = tris[j + 2];
			double num5 = FaceOrientation.ProjectedArea2(verts, a, b, c);
			if (num5 > 0.0)
			{
				double num6 = num5 / 2.0 - num3;
				double num7 = num2 + num6;
				num3 = num7 - num2 - num6;
				num2 = num7;
			}
			else if (num5 < 0.0)
			{
				num4++;
			}
		}
		double num8 = ExpectedCoveredArea(m, aoi) * xf.Scale * xf.Scale;
		double num9 = ((num8 > 0.0) ? (Math.Abs(num2 - num8) / num8) : ((num2 == 0.0) ? 0.0 : double.PositiveInfinity));
		TopologyReport topologyReport = Topology.Check(verts, tris);
		SolidIndependent.Comparison comparison = (expectSolid ? SolidIndependent.Compare(verts, tris, ctx.TerrainTriangleCount, ctx.Base?.ToModel(xf), topologyReport.SignedVolume) : null);
		double valueOrDefault = (comparison?.Independent?.Volume).GetValueOrDefault();
		bool flag = comparison?.Independent != null;
		double signedVolume = topologyReport.SignedVolume;
		double num10 = (flag ? comparison.VolumeRel : 0.0);
		string text = Hashing.GeometryHash(verts, tris);
		double tolerance = ctx.Tolerance;
		PointTinReport report = m.Report;
		CultureInfo invariantCulture = CultureInfo.InvariantCulture;
		bool flag2 = report.Thinning == PointThinning.Error;
		PointThinning thinning = report.Thinning;
		bool flag3 = (uint)(thinning - 2) <= 1u;
		bool flag4 = flag3;
		long num11 = 0L;
		for (int k = 0; k < m.SrcX.Length; k++)
		{
			if (m.Kept[k] && m.SrcX[k] > aoi.XMin && m.SrcX[k] < aoi.XMax && m.SrcY[k] > aoi.YMin && m.SrcY[k] < aoi.YMax)
			{
				num11++;
			}
		}
		(long Count, double MaxDeviation, double MaxSlope) tuple = CutVertexDeviation(m, verts, tris, xf);
		long item = tuple.Count;
		double item2 = tuple.MaxDeviation;
		double item3 = tuple.MaxSlope;
		double num12 = item2 / Verifier.HeightFactor(xf);
		double num13 = CutVertexLimit(Math.Max(Math.Max(Math.Abs(aoi.XMin), Math.Abs(aoi.XMax)), Math.Max(Math.Abs(aoi.YMin), Math.Abs(aoi.YMax))), item3);
		List<Guarantee> list = new List<Guarantee>();
		list.Add(new Guarantee("AC-1", "Point fidelity at vertices", (nodeCheck.MaxAbsAtVertices <= tolerance && nodeCheck.VerticesOnNodes >= num11 && num12 <= num13 + tolerance) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"{nodeCheck.VerticesOnNodes:N0} vertices sit on source points ({num11:N0} kept points lie inside the area); max |dz| = {nodeCheck.MaxAbsAtVertices:G6} m (tolerance {tolerance:G6} m); {item:N0} vertices where the area cuts the surface lie on it within {num12:G3} m. Points are snapped to a {report.LatticeMetres * 1000.0:G4} mm lattice before triangulation: horizontal snap error max {report.SnapMaxXY * 1000.0:F3} mm, RMS {report.SnapRmsXY * 1000.0:F3} mm; heights are not snapped."), Terra.Core.FrFormat.Invariant($"{nodeCheck.VerticesOnNodes:N0} sommets sont sur des points de la source ({num11:N0} points conservés dans la zone) ; |dz| max = {nodeCheck.MaxAbsAtVertices:G6} m (tolérance {tolerance:G6} m) ; {item:N0} sommets où la zone coupe la surface sont sur elle à {num12:G3} m près. Les points sont ramenés sur un réseau de {report.LatticeMetres * 1000.0:G4} mm avant la triangulation : erreur horizontale max {report.SnapMaxXY * 1000.0:F3} mm, EQM {report.SnapRmsXY * 1000.0:F3} mm ; les altitudes ne sont pas ramenées."))));
		double? placementDeviation = ctx.PlacementDeviation;
		Guarantee item4;
		if (placementDeviation.HasValue)
		{
			double valueOrDefault2 = placementDeviation.GetValueOrDefault();
			item4 = new Guarantee("AC-2", "Placement agreement", (valueOrDefault2 <= 0.001) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"max disagreement = {valueOrDefault2:G6} m"), Terra.Core.FrFormat.Invariant($"écart maximal = {valueOrDefault2:G6} m")));
		}
		else
		{
			item4 = new Guarantee("AC-2", "Placement agreement", "NA", Bi.T("point clouds carry their coordinates; the tile name / sidecar cross-check applies to raster tiles", "les nuages de points portent leurs coordonnées ; le recoupement par le nom de la dalle ou le fichier annexe concerne les dalles raster"));
		}
		list.Add(item4);
		list.Add(new Guarantee("AC-3", "Seamless tile joins", "NA", Bi.T("points of several files are merged before triangulation, so there are no seams to compare", "les points de plusieurs fichiers sont fusionnés avant la triangulation : il n'y a pas de raccords à comparer")));
		list.Add(new Guarantee("AC-4", "Nodata never silently elevation", "NA", Bi.T("a point cloud has no nodata nodes; where no point of the selected classes exists the surface is interpolated between the nearest ones and stays inside their convex hull", "un nuage de points n'a pas de nœuds sans donnée ; là où aucun point des classes choisies n'existe, la surface est interpolée entre les plus proches et reste dans leur enveloppe convexe")));
		if (flag4)
		{
			list.Add(new Guarantee("AC-5", "Surface stays within e of every source point", (nodeCheck.UncoveredUnexpected == 0L && num == 0L) ? "INFO" : "FAIL", Bi.T(System.FormattableString.Invariant($"thinning by {report.Thinning} ({report.ThinningParameter:G4} m) has no error bound by design; measured over {nodeCheck.NodesChecked:N0} points inside the area: max |dz| = {nodeCheck.MaxAbs:G6} m, RMS {nodeCheck.Rms:G4} m, mean {nodeCheck.Mean:G4} m; kept points not covered: {nodeCheck.UncoveredUnexpected}"), Terra.Core.FrFormat.Invariant($"l'éclaircissement par {report.Thinning} ({report.ThinningParameter:G4} m) n'a pas de borne d'erreur par construction ; mesuré sur {nodeCheck.NodesChecked:N0} points dans la zone : |dz| max = {nodeCheck.MaxAbs:G6} m, EQM {nodeCheck.Rms:G4} m, moyenne {nodeCheck.Mean:G4} m ; points conservés non couverts : {nodeCheck.UncoveredUnexpected}"))));
		}
		else
		{
			double num14 = (flag2 ? Math.Max(report.ErrorBound, tolerance) : tolerance);
			bool flag5 = nodeCheck.MaxAbs <= num14 + 1E-12 && nodeCheck.UncoveredUnexpected == 0L && num == 0;
			list.Add(new Guarantee("AC-5", "Surface stays within e of every source point", flag5 ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"mode {ctx.Mode}; points {nodeCheck.NodesChecked:N0}; max |dz| = {nodeCheck.MaxAbs:G6} m (limit {num14:G6}); RMS {nodeCheck.Rms:G4}; mean {nodeCheck.Mean:G4}; worst point {nodeCheck.WorstCol}; points the model does not cover: {nodeCheck.UncoveredUnexpected}; non-finite coordinates: {num}; builder's residual {report.ResidualError:G6}"), Terra.Core.FrFormat.Invariant($"mode {ctx.Mode} ; points {nodeCheck.NodesChecked:N0} ; |dz| max = {nodeCheck.MaxAbs:G6} m (limite {num14:G6}) ; EQM {nodeCheck.Rms:G4} ; moyenne {nodeCheck.Mean:G4} ; pire point {nodeCheck.WorstCol} ; points que le modèle ne couvre pas : {nodeCheck.UncoveredUnexpected} ; coordonnées non finies : {num} ; résidu du constructeur {report.ResidualError:G6}"))));
		}
		if (expectSolid)
		{
			bool flag6 = topologyReport.IsValidSolid && topologyReport.Components == 1;
			bool flag7 = !ctx.ExpectGenusZero || topologyReport.EulerCharacteristic == 2;
			bool flag8 = (!flag || num10 <= 1E-09) && num9 <= 1E-09 && num == 0L && (comparison?.Ok ?? true);
			list.Add(new Guarantee("AC-6", "Closed, oriented, manifold solid with independent volume", (flag6 && flag7 && flag8) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"{topologyReport}; independent volume {(flag ? valueOrDefault.ToString("R", invariantCulture) : "n/a (no upward faces)")}; relative difference {num10:E2}; top-surface projected area vs the independently clipped convex hull: relative difference {num9:E2}") + ((comparison != null) ? ("; " + comparison.Describe()) : ""), Terra.Core.FrFormat.Invariant($"{topologyReport.ToFrench()} ; volume indépendant {(flag ? valueOrDefault.ToString("R", Terra.Core.FrFormat.Culture) : "sans objet (aucune face tournée vers le haut)")} ; différence relative {num10:E2} ; aire projetée de la surface supérieure contre l'enveloppe convexe découpée indépendamment : différence relative {num9:E2}") + ((comparison != null) ? (" ; " + comparison.DescribeFrench()) : ""))));
		}
		else
		{
			bool flag9 = num4 == 0L && num9 <= 1E-09 && num == 0;
			list.Add(new Guarantee("AC-6", "Surface is a complete height field (surface-only build)", flag9 ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"downward-facing triangles: {num4}; projected area {num2:R} vs {num8:R} for the area clipped by the convex hull of the kept points (relative difference {num9:E2}); no solid requested"), Terra.Core.FrFormat.Invariant($"triangles tournés vers le bas : {num4} ; aire projetée {num2:R} contre {num8:R} pour la zone découpée par l'enveloppe convexe des points conservés (différence relative {num9:E2}) ; aucun solide demandé"))));
		}
		list.Add(new Guarantee("AC-7", "Vertical exaggeration stamped", (xf.Exaggeration == 1.0 || ctx.ExaggerationStamped) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"exaggeration {xf.Exaggeration:G6}; stamped on the object/layer name, user text and this report: {((xf.Exaggeration == 1.0) ? "not required (1.000)" : ctx.ExaggerationStamped.ToString())}"), Terra.Core.FrFormat.Invariant($"exagération {xf.Exaggeration:G6} ; inscrite sur le nom de l'objet ou du calque, le texte utilisateur et ce rapport : {((xf.Exaggeration == 1.0) ? "non requise (1)" : ctx.ExaggerationStamped.ToString())}"))));
		string previousHash = ctx.PreviousHash;
		list.Add((previousHash != null) ? new Guarantee("AC-8", "Reproducible geometry", (previousHash == text) ? "PASS" : "FAIL", Bi.T($"hash {text.Substring(0, 16)}... vs previous {previousHash.Substring(0, Math.Min(16, previousHash.Length))}...", $"empreinte {text.Substring(0, 16)}... contre la précédente {previousHash.Substring(0, Math.Min(16, previousHash.Length))}...")) : new Guarantee("AC-8", "Reproducible geometry", "INFO", Bi.T("hash " + text + " recorded. The surface depends only on the point coordinates and the options, never on file order or thread count.", "empreinte " + text + " enregistrée. La surface ne dépend que des coordonnées des points et des options, jamais de l'ordre des fichiers ni du nombre de fils.")));
		list.Add(new Guarantee("AC-9", "Report does not claim better than the source", "PASS", Bi.T("This report states that the model reproduces the classified source points under the stated rules; it does not improve on the source accuracy. ", "Ce rapport affirme que le modèle reproduit les points sources classés selon les règles indiquées ; il n'améliore pas la précision de la source. ") + SourceAccuracy.Statement(ctx.Attribution)));
		list.Add(new Guarantee("AC-10", "Ground only by default", ctx.ProductIsGround ? "PASS" : "FAIL", Bi.T("point classes used: ", "classes de points utilisées : ") + ctx.Product));
		List<string> list2 = new List<string> { System.FormattableString.Invariant($"Point-cloud surface: {report.InputPoints:N0} points read, {report.Duplicates:N0} duplicate lattice positions reduced to the lowest, {report.WorkPoints:N0} used, {report.KeptVertices:N0} kept as vertices; thinning {report.Thinning}.") };
		if (xf.RotationDeg != 0.0)
		{
			list2.Add($"Rotation {xf.RotationDeg}° applied: expected values are the source passed through the same transform.");
		}
		if (xf.Scale != 1.0)
		{
			list2.Add(System.FormattableString.Invariant($"Scale {xf.Scale:R} applied: verification compares the scaled model with the scaled source."));
		}
		if (!xf.IsIdentityZ)
		{
			list2.Add($"Height offset {xf.ZOffset} / exaggeration {xf.Exaggeration} applied and stamped.");
		}
		return new VerificationReport(ctx.Mode, xf, tolerance, nodeCheck, topologyReport, signedVolume, valueOrDefault, num10, flag, text, list, list2, DateTime.UtcNow, comparison?.Mesh, comparison?.Independent);
	}
}
