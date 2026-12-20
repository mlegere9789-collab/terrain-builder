using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Surface;

namespace Terra.Verify;

public static class Verifier
{
	public static readonly double[] HistogramEdges = new double[7] { 0.0, 1E-09, 1E-06, 0.001, 0.01, 0.1, 1.0 };

	public const string SourceAccuracyStatement = SourceAccuracy.IgnStatement;

	public static NodeCheck ResampleNodes(IElevationSource src, Aoi aoi, double[] verts, int[] tris, ModelTransform xf, ISet<(int col, int row)>? filledNodes = null, double slack = 0.0, ToleranceMap? tolerances = null)
	{
		ISet<(int col, int row)> filledNodes2 = filledNodes;
		ModelTransform xf2 = xf;
		GridInfo g = src.Info;
		GridWindow win = aoi.NodeWindow(g).Intersect(g.Full);
		float[] z = new float[win.Count];
		Cancel.Stage("verify");
		src.Read(win, z);
		bool[] mask = aoi.NodeMask(g, win);
		float nd = g.NoData;
		TriangleIndex index = new TriangleIndex(verts, tris);
		double hk = HeightFactor(xf2);
		Dictionary<(long, long), double> vtx = new Dictionary<(long, long), double>();
		foreach (int topVertexId in index.TopVertexIds)
		{
			vtx[(BitConverter.DoubleToInt64Bits(verts[3 * topVertexId]), BitConverter.DoubleToInt64Bits(verts[3 * topVertexId + 1]))] = verts[3 * topVertexId + 2];
		}
		long num = 0L;
		long num2 = 0L;
		long num3 = 0L;
		long num4 = 0L;
		long num5 = 0L;
		long num6 = 0L;
		long num7 = 0L;
		double num8 = 0.0;
		double num9 = 0.0;
		double num10 = 0.0;
		double num11 = 0.0;
		int worstCol = -1;
		int worstRow = -1;
		long[] array = new long[HistogramEdges.Length];
		int W = win.Cols;
		int H = win.Rows;
		long num12 = 0L;
		for (int i = 0; i < H - 1; i++)
		{
			if ((i & 0x3F) == 0)
			{
				Cancel.Poll();
			}
			for (int j = 0; j < W - 1; j++)
			{
				if (ValidOrFilled(j, i) && ValidOrFilled(j + 1, i) && ValidOrFilled(j, i + 1) && ValidOrFilled(j + 1, i + 1))
				{
					num12++;
				}
			}
		}
		double[] array2 = null;
		int[] array3 = null;
		ZoneStat[] array4 = null;
		long[] array5 = null;
		double[] array6 = null;
		double[] array7 = null;
		if (tolerances != null)
		{
			if (tolerances.Window != win)
			{
				throw new ArgumentException("the tolerance map does not cover the node window of the AOI");
			}
			array2 = tolerances.ClassLimits();
			array3 = tolerances.ClassOwners();
			int num13 = tolerances.ZoneNames.Length;
			array5 = new long[num13];
			array6 = new double[num13];
			array7 = new double[num13];
			Compat.Fill(array7, double.NegativeInfinity);
		}
		double num14 = double.NegativeInfinity;
		double num15 = 0.0;
		foreach (int topVertexId2 in index.TopVertexIds)
		{
			num15 = Math.Max(num15, Math.Max(Math.Max(Math.Abs(verts[3 * topVertexId2]), Math.Abs(verts[3 * topVertexId2 + 1])), Math.Abs(verts[3 * topVertexId2 + 2])));
		}
		double val = PointVerifier.CutVertexLimit(num15) / hk;
		byte[] flags = new byte[32L * (long)W];
		double[] dd = new double[32L * (long)W];
		double[] dvv = new double[32L * (long)W];
		int rb;
		for (rb = 0; rb < H; rb += 32)
		{
			int num16 = Math.Min(H, rb + 32);
			Cancel.Poll();
			Par.ForBlocks(num16 - rb, 4, delegate(long k0, long k1)
			{
				for (long num27 = k0; num27 < k1; num27++)
				{
					int num28 = rb + (int)num27;
					Cancel.Poll();
					for (int num29 = 0; num29 < W; num29++)
					{
						long num30 = num27 * W + num29;
						byte b2 = 0;
						dd[num30] = 0.0;
						dvv[num30] = 0.0;
						if (!Valid(num29, num28))
						{
							if ((mask == null || mask[num28 * W + num29]) && (z[num28 * W + num29] == nd || float.IsNaN(z[num28 * W + num29])))
							{
								b2 = (byte)(b2 | 0x10u);
								if (filledNodes2 == null || !filledNodes2.Contains((win.Col0 + num29, win.Row0 + num28)))
								{
									var (num31, num32, _) = xf2.Apply(g.X(win.Col0 + num29), g.Y(win.Row0 + num28), 0.0);
									if (TryVertex(num31, num32, out var vz2) || index.TrySample(num31, num32, out vz2, slack))
									{
										b2 = (byte)(b2 | 0x20u);
									}
								}
							}
							flags[num30] = b2;
						}
						else
						{
							(double X, double Y, double Z) tuple2 = xf2.Apply(g.X(win.Col0 + num29), g.Y(win.Row0 + num28), z[num28 * W + num29]);
							double item = tuple2.X;
							double item2 = tuple2.Y;
							double item3 = tuple2.Z;
							b2 = (byte)(b2 | 1u);
							if (TryVertex(item, item2, out var vz3))
							{
								b2 = (byte)(b2 | 0x40u);
								dvv[num30] = Math.Abs(vz3 - item3) / hk;
							}
							if (!index.TrySampleWorst(item, item2, item3, slack, out var worstDiff))
							{
								b2 = (byte)(b2 | 4u);
								bool flag = false;
								for (int num33 = -1; num33 <= 0; num33++)
								{
									if (flag)
									{
										break;
									}
									for (int num34 = -1; num34 <= 0; num34++)
									{
										if (flag)
										{
											break;
										}
										int num35 = num29 + num34;
										int num36 = num28 + num33;
										if (num35 >= 0 && num36 >= 0 && num35 + 1 < W && num36 + 1 < H && Valid(num35, num36) && Valid(num35 + 1, num36) && Valid(num35, num36 + 1) && Valid(num35 + 1, num36 + 1))
										{
											flag = true;
										}
									}
								}
								if (flag)
								{
									b2 = (byte)(b2 | 8u);
								}
							}
							else
							{
								b2 = (byte)(b2 | 2u);
								dd[num30] = worstDiff / hk;
							}
							flags[num30] = b2;
						}
					}
				}
			});
			for (int l = rb; l < num16; l++)
			{
				for (int m = 0; m < W; m++)
				{
					long num17 = (long)(l - rb) * (long)W + m;
					byte b = flags[num17];
					if ((b & 0x10u) != 0)
					{
						num6++;
					}
					if ((b & 0x20u) != 0)
					{
						num7++;
					}
					if ((b & 1) == 0)
					{
						continue;
					}
					num++;
					if ((b & 0x40u) != 0)
					{
						num5++;
						double num18 = dvv[num17];
						num11 = (double.IsNaN(num18) ? double.PositiveInfinity : Math.Max(num11, num18));
					}
					if ((b & 4u) != 0)
					{
						num3++;
						if ((b & 8u) != 0)
						{
							num4++;
						}
						continue;
					}
					num2++;
					double num19 = dd[num17];
					if (double.IsNaN(num19))
					{
						num19 = double.PositiveInfinity;
					}
					num10 += num19;
					num9 += num19 * num19;
					if (num19 > num8)
					{
						num8 = num19;
						worstCol = win.Col0 + m;
						worstRow = win.Row0 + l;
					}
					int n;
					for (n = 0; n + 1 < HistogramEdges.Length && num19 > HistogramEdges[n]; n++)
					{
					}
					array[n]++;
					if (array2 != null)
					{
						int num20 = tolerances.ClassOf[(long)l * (long)W + m];
						int num21 = array3[num20];
						double num22 = num19 - Math.Max(array2[num20], val);
						array5[num21]++;
						array6[num21] = Math.Max(array6[num21], num19);
						if (num22 > array7[num21])
						{
							array7[num21] = num22;
						}
						if (num22 > num14)
						{
							num14 = num22;
						}
					}
				}
			}
		}
		if (tolerances != null)
		{
			array4 = new ZoneStat[tolerances.ZoneNames.Length];
			for (int num23 = 0; num23 < array4.Length; num23++)
			{
				double num24 = double.PositiveInfinity;
				for (int num25 = 0; num25 < array3.Length; num25++)
				{
					if (array3[num25] == num23)
					{
						num24 = Math.Min(num24, array2[num25]);
					}
				}
				array4[num23] = new ZoneStat(tolerances.ZoneNames[num23], double.IsPositiveInfinity(num24) ? tolerances.ZoneErrors[num23] : num24, array5[num23], array6[num23], array7[num23]);
			}
		}
		return new NodeCheck(num, num2, num3, num4, num8, (num2 > 0) ? Math.Sqrt(num9 / (double)num2) : 0.0, (num2 > 0) ? (num10 / (double)num2) : 0.0, worstCol, worstRow, array, num5, num11, num6, num7, num12, array4, num14);
		bool TryVertex(double ex, double ey, out double vz)
		{
			if (!vtx.TryGetValue((BitConverter.DoubleToInt64Bits(ex), BitConverter.DoubleToInt64Bits(ey)), out vz))
			{
				if (slack > 0.0)
				{
					return vtx.TryGetValue((BitConverter.DoubleToInt64Bits((float)ex), BitConverter.DoubleToInt64Bits((float)ey)), out vz);
				}
				return false;
			}
			return true;
		}
		bool Valid(int c, int r)
		{
			int num26 = r * W + c;
			if ((mask == null || mask[num26]) && z[num26] != nd && !float.IsNaN(z[num26]))
			{
				return !float.IsInfinity(z[num26]);
			}
			return false;
		}
		bool ValidOrFilled(int c, int r)
		{
			if (!Valid(c, r))
			{
				if (filledNodes2 != null && (mask == null || mask[r * W + c]))
				{
					return filledNodes2.Contains((win.Col0 + c, win.Row0 + r));
				}
				return false;
			}
			return true;
		}
	}

	public static double HeightFactor(ModelTransform xf)
	{
		double num = Math.Abs((xf.Scale == 0.0) ? 1.0 : xf.Scale) * Math.Abs((xf.Exaggeration == 0.0) ? 1.0 : xf.Exaggeration);
		if (!(num > 0.0) || !Compat.IsFinite(num))
		{
			return 1.0;
		}
		return num;
	}

	public static (GridWindow window, float[] diff) NodeDifferences(IElevationSource src, Aoi aoi, double[] verts, int[] tris, ModelTransform xf)
	{
		GridInfo info = src.Info;
		GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
		float[] array = new float[gridWindow.Count];
		src.Read(gridWindow, array);
		bool[] array2 = aoi.NodeMask(info, gridWindow);
		TriangleIndex triangleIndex = new TriangleIndex(verts, tris);
		float[] array3 = new float[gridWindow.Count];
		double num = HeightFactor(xf);
		for (int i = 0; i < gridWindow.Rows; i++)
		{
			for (int j = 0; j < gridWindow.Cols; j++)
			{
				int num2 = i * gridWindow.Cols + j;
				array3[num2] = float.NaN;
				if ((array2 == null || array2[num2]) && array[num2] != info.NoData && !float.IsNaN(array[num2]))
				{
					var (x, y, num3) = xf.Apply(info.X(gridWindow.Col0 + j), info.Y(gridWindow.Row0 + i), array[num2]);
					if (triangleIndex.TrySample(x, y, out var z))
					{
						array3[num2] = (float)(Math.Abs(z - num3) / num);
					}
				}
			}
		}
		return (window: gridWindow, diff: array3);
	}

	public static (double volume, bool applicable) IndependentVolume(double[] v, int[] t)
	{
		double num = double.NaN;
		bool flag = true;
		double num2 = 0.0;
		double num3 = 0.0;
		bool item = false;
		for (int i = 0; i < t.Length; i += 3)
		{
			int num4 = t[i];
			int num5 = t[i + 1];
			int num6 = t[i + 2];
			double num7 = FaceOrientation.ProjectedArea2(v, num4, num5, num6);
			double num8 = v[3 * num4 + 2];
			double num9 = v[3 * num5 + 2];
			double num10 = v[3 * num6 + 2];
			if (num7 < 0.0)
			{
				if (double.IsNaN(num))
				{
					num = num8;
				}
				if (num8 != num || num9 != num || num10 != num)
				{
					flag = false;
				}
			}
		}
		if (double.IsNaN(num) || !flag)
		{
			return (volume: 0.0, applicable: false);
		}
		for (int j = 0; j < t.Length; j += 3)
		{
			int num11 = t[j];
			int num12 = t[j + 1];
			int num13 = t[j + 2];
			double num14 = FaceOrientation.ProjectedArea2(v, num11, num12, num13);
			if (!(num14 <= 0.0))
			{
				item = true;
				double num15 = (v[3 * num11 + 2] + v[3 * num12 + 2] + v[3 * num13 + 2]) / 3.0 - num;
				double num16 = num14 / 2.0 * num15 - num3;
				double num17 = num2 + num16;
				num3 = num17 - num2 - num16;
				num2 = num17;
			}
		}
		return (volume: num2, applicable: item);
	}

	public static VerificationReport Verify(IElevationSource src, Aoi aoi, double[] verts, int[] tris, ModelTransform xf, VerifyContext ctx, bool expectSolid)
	{
		long num = 0L;
		for (int i = 0; i < verts.Length; i++)
		{
			if (!Compat.IsFinite(verts[i]))
			{
				num++;
			}
		}
		int? terrainTriangleCount = ctx.TerrainTriangleCount;
		int[] array;
		if (terrainTriangleCount.HasValue)
		{
			int valueOrDefault = terrainTriangleCount.GetValueOrDefault();
			if (valueOrDefault >= 0 && 3L * (long)valueOrDefault <= tris.Length)
			{
				array = Compat.SliceTo(tris, 3 * valueOrDefault);
				goto IL_0065;
			}
		}
		array = tris;
		goto IL_0065;
		IL_0065:
		int[] array2 = array;
		NodeCheck nodeCheck = ResampleNodes(src, aoi, verts, array2, xf, ctx.FilledNodes, ctx.Slack, ctx.Tolerances);
		double num2 = 0.0;
		double num3 = 0.0;
		long num4 = 0L;
		for (int j = 0; j < array2.Length; j += 3)
		{
			int a = array2[j];
			int b = array2[j + 1];
			int c = array2[j + 2];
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
		double num8 = Math.Abs(src.Info.Dx * src.Info.Dy) * xf.Scale * xf.Scale;
		double num9 = ctx.ExtraTopArea;
		string value = "";
		string valueFr = "";
		if (!ctx.SnapToNodes && aoi.Shape == AoiShape.Rectangle)
		{
			GridInfo info = src.Info;
			GridWindow gridWindow = aoi.NodeWindow(info).Intersect(info.Full);
			long num10 = (gridWindow.IsEmpty ? 0 : ((long)(gridWindow.Cols - 1) * (long)(gridWindow.Rows - 1)));
			if (num10 > 0 && nodeCheck.ExpectedCells == num10)
			{
				double num11 = Math.Max(aoi.XMin, info.X(0));
				double num12 = Math.Min(aoi.XMax, info.X(info.Cols - 1));
				double num13 = Math.Max(aoi.YMin, info.Y(info.Rows - 1));
				double num14 = Math.Min(aoi.YMax, info.Y(0));
				double num15 = Math.Max(0.0, num12 - num11) * Math.Max(0.0, num14 - num13);
				double num16 = (double)num10 * Math.Abs(info.Dx * info.Dy);
				num9 = Math.Max(0.0, num15 - num16);
				value = System.FormattableString.Invariant($"; edge strips expected {num9:R} m2 (area rectangle clipped to the grid minus the cells between nodes), the build reports {ctx.ExtraTopArea:R} m2");
				valueFr = Terra.Core.FrFormat.Invariant($" ; bandes de bord attendues {num9:R} m2 (rectangle de la zone découpé par la grille moins les cellules entre les nœuds), la construction annonce {ctx.ExtraTopArea:R} m2");
			}
			else
			{
				value = "; edge strips: nodata inside the area, so the strip area is the build's own figure (not independent)";
				valueFr = " ; bandes de bord : données manquantes dans la zone, l'aire des bandes est donc le chiffre de la construction elle-même (non indépendant)";
			}
		}
		double num17 = (double)nodeCheck.ExpectedCells * num8 + num9 * xf.Scale * xf.Scale;
		double num18 = ((num17 > 0.0) ? (Math.Abs(num2 - num17) / num17) : ((num2 == 0.0) ? 0.0 : double.PositiveInfinity));
		double num19 = 1E-09;
		if (ctx.Slack > 0.0 && num17 > 0.0)
		{
			GridWindow gridWindow2 = aoi.NodeWindow(src.Info).Intersect(src.Info.Full);
			num19 += 2.0 * ctx.Slack * 2.0 * (double)(gridWindow2.Cols - 1 + (gridWindow2.Rows - 1)) * Math.Abs(src.Info.Dx) * xf.Scale / num17;
		}
		TopologyReport topologyReport = Topology.Check(verts, tris);
		SolidIndependent.Comparison comparison = (expectSolid ? SolidIndependent.Compare(verts, tris, ctx.TerrainTriangleCount, ctx.Base?.ToModel(xf), topologyReport.SignedVolume, ctx.Slack) : null);
		SolidMeasures solidMeasures = comparison?.Independent;
		SolidMeasures meshMeasures = comparison?.Mesh;
		double volumeIndependent = solidMeasures?.Volume ?? 0.0;
		bool flag = solidMeasures != null;
		double signedVolume = topologyReport.SignedVolume;
		double num20 = (flag ? comparison.VolumeRel : 0.0);
		string text = Hashing.GeometryHash(verts, tris);
		double tol = ctx.Tolerance;
		bool flag2 = ctx.Mode == "EXACT";
		List<Guarantee> list = new List<Guarantee>();
		double num21 = OptionRanges.For("Verify.Tolerance").Max + Math.Max(0.0, Compat.IsFinite(ctx.PrecisionTolerance) ? ctx.PrecisionTolerance : 0.0);
		bool flag3 = Compat.IsFinite(tol) && tol >= 0.0 && tol <= num21;
		string value2 = (flag3 ? "" : $"; REFUSED: the tolerance {tol.ToString("R", CultureInfo.InvariantCulture)} m is outside the allowed 0 to {num21.ToString("R", CultureInfo.InvariantCulture)} m");
		bool flag4 = nodeCheck.VerticesOnNodes == 0;
		list.Add(new Guarantee("AC-1", "Node fidelity at vertices", (!flag3) ? "FAIL" : (flag4 ? "NA" : ((nodeCheck.MaxAbsAtVertices <= tol) ? "PASS" : "FAIL")), Bi.T(System.FormattableString.Invariant($"{nodeCheck.VerticesOnNodes:N0} vertices on source nodes; max |dz| = {nodeCheck.MaxAbsAtVertices:G6} m (tolerance {tol:G6} m){((flag4 && flag3) ? "; no vertex coincides with a source node, so this guarantee is not applicable (AC-5 measures the heights between nodes)" : "")}{value2}"), Terra.Core.FrFormat.Invariant($"{nodeCheck.VerticesOnNodes:N0} sommets sur des nœuds de la source ; |dz| max = {nodeCheck.MaxAbsAtVertices:G6} m (tolérance {tol:G6} m){((flag4 && flag3) ? " ; aucun sommet ne coïncide avec un nœud de la source, cette garantie est donc sans objet (AC-5 mesure les altitudes entre les nœuds)" : "")}{value2}"))));
		double? placementDeviation = ctx.PlacementDeviation;
		Guarantee item;
		if (placementDeviation.HasValue)
		{
			double valueOrDefault2 = placementDeviation.GetValueOrDefault();
			item = new Guarantee("AC-2", "Placement agreement", (valueOrDefault2 <= 0.001) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"max disagreement between embedded tags, name and sidecar = {valueOrDefault2:G6} m (limit 0.001 m)"), Terra.Core.FrFormat.Invariant($"écart maximal entre les balises intégrées, le nom et le fichier annexe = {valueOrDefault2:G6} m (limite 0,001 m)")));
		}
		else
		{
			item = new Guarantee("AC-2", "Placement agreement", "NA", Bi.T("single source without name/sidecar cross-check", "source unique sans recoupement par le nom ou le fichier annexe"));
		}
		list.Add(item);
		bool? seamsExact = ctx.SeamsExact;
		Guarantee item2;
		if (seamsExact.HasValue)
		{
			bool valueOrDefault3 = seamsExact.GetValueOrDefault();
			item2 = new Guarantee("AC-3", "Seamless tile joins", (valueOrDefault3 && ctx.SeamRatioOk) ? "PASS" : "FAIL", ctx.SeamDetail);
		}
		else
		{
			item2 = new Guarantee("AC-3", "Seamless tile joins", "NA", Bi.T("single tile, no seams", "une seule dalle, aucun raccord"));
		}
		list.Add(item2);
		long num22 = ctx.FilledNodes?.Count ?? 0;
		bool flag5 = nodeCheck.NodataInvented == 0L && num22 == ctx.NodataFilled;
		list.Add(new Guarantee("AC-4", "Nodata never silently elevation", flag5 ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"nodata nodes in AOI (re-counted from the source): {nodeCheck.NodataNodes:N0}; filled and flagged by the build: {num22:N0} (build reports {ctx.NodataFilled:N0}); nodes where the model carries a vertex or surface that was not flagged as filled: {nodeCheck.NodataInvented:N0}"), Terra.Core.FrFormat.Invariant($"nœuds sans donnée dans la zone (recomptés depuis la source) : {nodeCheck.NodataNodes:N0} ; comblés et signalés par la construction : {num22:N0} (la construction en annonce {ctx.NodataFilled:N0}) ; nœuds où le modèle porte un sommet ou une surface non signalé comme comblé : {nodeCheck.NodataInvented:N0}"))));
		bool flag6 = nodeCheck.Zones != null && nodeCheck.Zones.Length > 1;
		bool flag7 = flag3 && ((!flag6) ? (nodeCheck.MaxAbs <= (flag2 ? tol : Math.Max(ctx.MaxError, tol)) && nodeCheck.UncoveredUnexpected == 0L && num == 0) : (nodeCheck.MaxExcess <= tol && nodeCheck.UncoveredUnexpected == 0L && num == 0));
		list.Add(new Guarantee("AC-5", "Surface stays within e of every source node", flag7 ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"mode {ctx.Mode}; nodes {nodeCheck.NodesChecked:N0}; max |dz| = {nodeCheck.MaxAbs:G6} m (limit {(flag6 ? "per zone, see B-07" : (flag2 ? tol : ctx.MaxError).ToString("G6", CultureInfo.InvariantCulture))}); RMS {nodeCheck.Rms:G4}; mean {nodeCheck.Mean:G4}; worst node col {nodeCheck.WorstCol}, row {nodeCheck.WorstRow}; valid nodes the model does not cover: {nodeCheck.UncoveredUnexpected}; non-finite vertex coordinates: {num}{value2}"), Terra.Core.FrFormat.Invariant($"mode {ctx.Mode} ; nœuds {nodeCheck.NodesChecked:N0} ; |dz| max = {nodeCheck.MaxAbs:G6} m (limite {(flag6 ? "par zone, voir B-07" : (flag2 ? tol : ctx.MaxError).ToString("G6", CultureInfo.InvariantCulture))}) ; EQM {nodeCheck.Rms:G4} ; moyenne {nodeCheck.Mean:G4} ; pire nœud colonne {nodeCheck.WorstCol}, ligne {nodeCheck.WorstRow} ; nœuds valides non couverts par le modèle : {nodeCheck.UncoveredUnexpected} ; coordonnées de sommets non finies : {num}{value2}"))));
		if (expectSolid)
		{
			bool flag8 = topologyReport.IsValidSolid && topologyReport.Components == 1;
			bool flag9 = !ctx.ExpectGenusZero || topologyReport.EulerCharacteristic == 2;
			bool flag10 = (!flag || num20 <= comparison.VolumeTol) && num18 <= num19 && num == 0L && (comparison?.Ok ?? true);
			list.Add(new Guarantee("AC-6", "Closed, oriented, manifold solid with independent volume", (flag8 && flag9 && flag10) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"{topologyReport}; independent volume {(flag ? volumeIndependent.ToString("R", CultureInfo.InvariantCulture) : "n/a (no upward faces)")}; relative difference {num20:E2}; top-surface projected area relative difference {num18:E2}{value}") + ((comparison != null) ? ("; " + comparison.Describe()) : ""), Terra.Core.FrFormat.Invariant($"{topologyReport.ToFrench()} ; volume indépendant {(flag ? volumeIndependent.ToString("R", Terra.Core.FrFormat.Culture) : "sans objet (aucune face tournée vers le haut)")} ; différence relative {num20:E2} ; différence relative de l'aire projetée de la surface supérieure {num18:E2}{valueFr}") + ((comparison != null) ? (" ; " + comparison.DescribeFrench()) : ""))));
		}
		else
		{
			bool flag11 = num4 == 0L && num18 <= num19 && num == 0;
			list.Add(new Guarantee("AC-6", "Surface is a complete height field (surface-only build)", flag11 ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"downward-facing triangles: {num4}; projected area {num2:R} vs {nodeCheck.ExpectedCells:N0} cells with data = {num17:R} (relative difference {num18:E2}){value}; no solid requested"), Terra.Core.FrFormat.Invariant($"triangles tournés vers le bas : {num4} ; aire projetée {num2:R} contre {nodeCheck.ExpectedCells:N0} cellules avec données = {num17:R} (différence relative {num18:E2}){valueFr} ; aucun solide demandé"))));
		}
		list.Add(new Guarantee("AC-7", "Vertical exaggeration stamped", (xf.Exaggeration == 1.0 || ctx.ExaggerationStamped) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"exaggeration {xf.Exaggeration:G6}; stamped on the object/layer name, user text and this report: {((xf.Exaggeration == 1.0) ? "not required (1.000)" : ctx.ExaggerationStamped.ToString())}"), Terra.Core.FrFormat.Invariant($"exagération {xf.Exaggeration:G6} ; inscrite sur le nom de l'objet ou du calque, le texte utilisateur et ce rapport : {((xf.Exaggeration == 1.0) ? "non requise (1,000)" : ctx.ExaggerationStamped.ToString())}"))));
		string previousHash = ctx.PreviousHash;
		list.Add((previousHash != null) ? new Guarantee("AC-8", "Reproducible geometry", (previousHash == text) ? "PASS" : "FAIL", Bi.T($"hash {text.Substring(0, 16)}... vs previous {previousHash.Substring(0, Math.Min(16, previousHash.Length))}... (same machine/build; cross-machine is checked at release gates)", Terra.Core.FrFormat.Invariant($"empreinte {text.Substring(0, 16)}... contre la précédente {previousHash.Substring(0, Math.Min(16, previousHash.Length))}... (même machine et même version ; d'une machine à l'autre, c'est contrôlé aux jalons de livraison)"))) : new Guarantee("AC-8", "Reproducible geometry", "INFO", Bi.T("hash " + text + " recorded. To check reproducibility rebuild from the same job and compare hashes (TerrainUpdate prints the comparison; `terra build` twice; checks the current machine only)", "empreinte " + text + " enregistrée. Pour contrôler la reproductibilité, reconstruisez depuis le même job et comparez les empreintes (TerrainUpdate affiche la comparaison ; `terra build` deux fois ; ne vérifie que cette machine)")));
		list.Add(new Guarantee("AC-9", "Report does not claim better than the source", "PASS", Bi.T("This report states that the model reproduces the supplied elevation data under the stated rules; it does not improve on the source accuracy. ", "Ce rapport affirme que le modèle reproduit les données d'altitude fournies selon les règles indiquées ; il n'améliore pas la précision de la source. ") + SourceAccuracy.Statement(ctx.Attribution)));
		list.Add(new Guarantee("AC-10", "Ground only by default", ctx.ProductIsGround ? "PASS" : "FAIL", Bi.T("product type ", "type de produit ") + ctx.Product));
		if (flag6)
		{
			List<ZoneStat> source = nodeCheck.Zones.Where((ZoneStat zz) => zz.Nodes > 0).ToList();
			list.Add(new Guarantee("B-07", "Detail zones: every node within the e of its zone", (flag3 && source.All((ZoneStat zz) => zz.MaxExcess <= tol)) ? "PASS" : "FAIL", string.Join("; ", source.Select((ZoneStat zz) => System.FormattableString.Invariant($"{zz.Name}: {zz.Nodes:N0} nodes, max |dz| {zz.MaxAbs:G6} m, limit {zz.Limit:G6} m, {((zz.MaxExcess <= tol) ? "ok" : ("EXCEEDED by " + zz.MaxExcess.ToString("G3", CultureInfo.InvariantCulture) + " m"))}"))) + Bi.T("; a node on a zone edge or outside every zone is held to the stricter of the zone and base e", " ; un nœud sur le bord d'une zone ou hors de toute zone est tenu à la plus stricte des erreurs de la zone et de base")));
		}
		IReadOnlyList<BreakPath> breakPaths = ctx.BreakPaths;
		if (breakPaths != null && breakPaths.Count > 0)
		{
			BreakLineVerdict breakLineVerdict = BreakLineCheck.Check(src.Info, ctx.BreakWindow ?? aoi.NodeWindow(src.Info).Intersect(src.Info.Full), ctx.BreakPaths, verts, tris, xf, src, ctx.Slack);
			list.Add(new Guarantee("S-04", "Break lines are edges of the model", (breakLineVerdict.Missing == 0L) ? "PASS" : "FAIL", Bi.T(System.FormattableString.Invariant($"{breakLineVerdict.Paths} break line(s) snapped to nodes; {breakLineVerdict.Segments:N0} edges required, {breakLineVerdict.Present:N0} present in the model, {breakLineVerdict.Missing:N0} missing; vertices on break lines carry the exact node heights (max |dz| {breakLineVerdict.MaxVertexDz:G6} m)"), Terra.Core.FrFormat.Invariant($"{breakLineVerdict.Paths} ligne(s) de rupture accrochée(s) aux nœuds ; {breakLineVerdict.Segments:N0} arêtes requises, {breakLineVerdict.Present:N0} présentes dans le modèle, {breakLineVerdict.Missing:N0} manquantes ; les sommets des lignes de rupture portent les altitudes exactes des nœuds (|dz| max {breakLineVerdict.MaxVertexDz:G6} m)"))));
		}
		List<string> list2 = new List<string>();
		if (xf.RotationDeg != 0.0)
		{
			list2.Add($"Rotation {xf.RotationDeg}° applied: expected values are the source passed through the same transform; horizontal positions are exact only to double-precision rounding of sin/cos.");
		}
		if (xf.Scale != 1.0)
		{
			list2.Add(System.FormattableString.Invariant($"Scale {xf.Scale:R} applied: verification compares the scaled model with the scaled source."));
		}
		if (!xf.IsIdentityZ)
		{
			list2.Add($"Height offset {xf.ZOffset} / exaggeration {xf.Exaggeration} applied and stamped.");
		}
		if (ctx.ExtraNotes != null)
		{
			list2.AddRange(ctx.ExtraNotes);
		}
		return new VerificationReport(ctx.Mode, xf, tol, nodeCheck, topologyReport, signedVolume, volumeIndependent, num20, flag, text, list, list2, DateTime.UtcNow, meshMeasures, solidMeasures, ctx.ExtraTables);
	}
}
