using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;

namespace Terra.Verify;

public static class SolidIndependent
{
	private struct Kahan
	{
		public double Sum;

		public double C;

		public void Add(double x)
		{
			double num = x - C;
			double num2 = Sum + num;
			C = num2 - Sum - num;
			Sum = num2;
		}
	}

	public sealed record Comparison(SolidMeasures? Independent, SolidMeasures Mesh, double VolumeRel, double AreaRel, double CentroidDifference, bool Ok, double VolumeTol = 1E-09, double AreaTol = 1E-09)
	{
		/// <summary>The line of <see cref="Describe"/> in French, with the French number format and the French names of the methods and rules.</summary>
		public string DescribeFrench()
		{
			if (Independent == null)
			{
				return "mesures indépendantes sans objet (aucune face tournée vers le haut)";
			}
			CultureInfo fr = Terra.Core.FrFormat.Culture;
			return Terra.Core.FrFormat.Invariant($"aire de la surface du maillage {Mesh.Area.ToString("R", fr)} contre indépendante {Independent.Area.ToString("R", fr)} (relative {AreaRel:E2}) ; centre de volume du maillage ({Mesh.Cx:F6} ; {Mesh.Cy:F6} ; {Mesh.Cz:F6}) contre indépendant ({Independent.Cx:F6} ; {Independent.Cy:F6} ; {Independent.Cz:F6}) (écart max {CentroidDifference:E2}) ; méthode : {SolidTextFr.Method(Independent.Method)}{((Independent.Rules.Length > 0) ? (" ; " + SolidTextFr.Rules(Independent.Rules)) : "")}");
		}

		public string Describe(string inv = "R")
		{
			if (Independent == null)
			{
				return "independent measures n/a (no upward faces)";
			}
			CultureInfo invariantCulture = CultureInfo.InvariantCulture;
			return System.FormattableString.Invariant($"surface area mesh {Mesh.Area.ToString("R", invariantCulture)} vs independent {Independent.Area.ToString("R", invariantCulture)} (relative {AreaRel:E2}); volume centroid mesh ({Mesh.Cx:F6}, {Mesh.Cy:F6}, {Mesh.Cz:F6}) vs independent ({Independent.Cx:F6}, {Independent.Cy:F6}, {Independent.Cz:F6}) (max difference {CentroidDifference:E2}); method: {Independent.Method}{((Independent.Rules.Length > 0) ? ("; " + Independent.Rules) : "")}");
		}
	}

	private static (double x, double y, double z) Origin(double[] v)
	{
		double num = double.MaxValue;
		double num2 = num;
		double num3 = num;
		for (int i = 0; i + 2 < v.Length; i += 3)
		{
			num = Math.Min(num, v[i]);
			num2 = Math.Min(num2, v[i + 1]);
			num3 = Math.Min(num3, v[i + 2]);
		}
		if (v.Length != 0)
		{
			return (x: num, y: num2, z: num3);
		}
		return (x: 0.0, y: 0.0, z: 0.0);
	}

	public static SolidMeasures FromMesh(double[] v, int[] t)
	{
		(double x, double y, double z) tuple = Origin(v);
		double item = tuple.x;
		double item2 = tuple.y;
		double item3 = tuple.z;
		Kahan kahan = default(Kahan);
		Kahan kahan2 = default(Kahan);
		Kahan kahan3 = default(Kahan);
		Kahan kahan4 = default(Kahan);
		Kahan kahan5 = default(Kahan);
		for (int i = 0; i < t.Length; i += 3)
		{
			int num = t[i];
			int num2 = t[i + 1];
			int num3 = t[i + 2];
			double num4 = v[3 * num] - item;
			double num5 = v[3 * num + 1] - item2;
			double num6 = v[3 * num + 2] - item3;
			double num7 = v[3 * num2] - item;
			double num8 = v[3 * num2 + 1] - item2;
			double num9 = v[3 * num2 + 2] - item3;
			double num10 = v[3 * num3] - item;
			double num11 = v[3 * num3 + 1] - item2;
			double num12 = v[3 * num3 + 2] - item3;
			double num13 = (num4 * (num8 * num12 - num9 * num11) - num5 * (num7 * num12 - num9 * num10) + num6 * (num7 * num11 - num8 * num10)) / 6.0;
			kahan.Add(num13);
			kahan3.Add(num13 * (num4 + num7 + num10) / 4.0);
			kahan4.Add(num13 * (num5 + num8 + num11) / 4.0);
			kahan5.Add(num13 * (num6 + num9 + num12) / 4.0);
			double num14 = num7 - num4;
			double num15 = num8 - num5;
			double num16 = num9 - num6;
			double num17 = num10 - num4;
			double num18 = num11 - num5;
			double num19 = num12 - num6;
			double num20 = num15 * num19 - num16 * num18;
			double num21 = num16 * num17 - num14 * num19;
			double num22 = num14 * num18 - num15 * num17;
			kahan2.Add(0.5 * Math.Sqrt(num20 * num20 + num21 * num21 + num22 * num22));
		}
		double sum = kahan.Sum;
		return new SolidMeasures(sum, kahan2.Sum, (sum != 0.0) ? (kahan3.Sum / sum + item) : double.NaN, (sum != 0.0) ? (kahan4.Sum / sum + item2) : double.NaN, (sum != 0.0) ? (kahan5.Sum / sum + item3) : double.NaN, "tetrahedra about a reference point + cross-product area");
	}

	private static double Heron(double[] v, int a, int b, int c)
	{
		double num = Dist(v, a, b);
		double num2 = Dist(v, b, c);
		double num3 = Dist(v, c, a);
		if (num < num2)
		{
			double num4 = num2;
			num2 = num;
			num = num4;
		}
		if (num < num3)
		{
			double num5 = num3;
			num3 = num;
			num = num5;
		}
		if (num2 < num3)
		{
			double num6 = num3;
			num3 = num2;
			num2 = num6;
		}
		double val = (num + (num2 + num3)) * (num3 - (num - num2)) * (num3 + (num - num2)) * (num + (num2 - num3));
		return 0.25 * Math.Sqrt(Math.Max(0.0, val));
	}

	private static double Dist(double[] v, int a, int b)
	{
		double num = v[3 * a] - v[3 * b];
		double num2 = v[3 * a + 1] - v[3 * b + 1];
		double num3 = v[3 * a + 2] - v[3 * b + 2];
		return Math.Sqrt(num * num + num2 * num2 + num3 * num3);
	}

	private static double Proj2(double[] v, int a, int b, int c)
	{
		return FaceOrientation.ProjectedArea2(v, a, b, c);
	}

	private static (double vol, double mx, double my, double mz) ColumnMoments(double[] v, int[] t, double ox, double oy, double oz)
	{
		Kahan kahan = default(Kahan);
		Kahan kahan2 = default(Kahan);
		Kahan kahan3 = default(Kahan);
		Kahan kahan4 = default(Kahan);
		for (int i = 0; i < t.Length; i += 3)
		{
			int num = t[i];
			int num2 = t[i + 1];
			int num3 = t[i + 2];
			double num4 = Proj2(v, num, num2, num3) / 2.0;
			if (num4 != 0.0)
			{
				double num5 = v[3 * num] - ox;
				double num6 = v[3 * num2] - ox;
				double num7 = v[3 * num3] - ox;
				double num8 = v[3 * num + 1] - oy;
				double num9 = v[3 * num2 + 1] - oy;
				double num10 = v[3 * num3 + 1] - oy;
				double num11 = v[3 * num + 2] - oz;
				double num12 = v[3 * num2 + 2] - oz;
				double num13 = v[3 * num3 + 2] - oz;
				double num14 = num11 + num12 + num13;
				kahan.Add(num4 * num14 / 3.0);
				kahan2.Add(num4 / 12.0 * ((num5 + num6 + num7) * num14 + num5 * num11 + num6 * num12 + num7 * num13));
				kahan3.Add(num4 / 12.0 * ((num8 + num9 + num10) * num14 + num8 * num11 + num9 * num12 + num10 * num13));
				kahan4.Add(num4 / 24.0 * (num14 * num14 + num11 * num11 + num12 * num12 + num13 * num13));
			}
		}
		return (vol: kahan.Sum, mx: kahan2.Sum, my: kahan3.Sum, mz: kahan4.Sum);
	}

	public static SolidMeasures? Compute(double[] v, int[] t, int? terrainTriangles, SolidSpec? spec, double slack = 0.0)
	{
		double[] v2 = v;
		int[] t2 = t;
		double slack2 = slack;
		if (!(slack2 >= 0.0) || !Compat.IsFinite(slack2))
		{
			slack2 = 0.0;
		}
		if (t2.Length == 0)
		{
			return null;
		}
		(double x, double y, double z) tuple = Origin(v2);
		double item = tuple.x;
		double item2 = tuple.y;
		double item3 = tuple.z;
		int nt = t2.Length / 3;
		int num;
		if (terrainTriangles.HasValue)
		{
			int valueOrDefault = terrainTriangles.GetValueOrDefault();
			if (valueOrDefault >= 0 && valueOrDefault <= nt)
			{
				num = valueOrDefault;
				goto IL_00aa;
			}
		}
		num = -1;
		goto IL_00aa;
		IL_00aa:
		int tn = num;
		(double vol, double mx, double my, double mz) tuple2 = ColumnMoments(v2, t2, item, item2, item3);
		double item4 = tuple2.vol;
		double item5 = tuple2.mx;
		double item6 = tuple2.my;
		double item7 = tuple2.mz;
		double cx = ((item4 != 0.0) ? (item5 / item4 + item) : double.NaN);
		double cy = ((item4 != 0.0) ? (item6 / item4 + item2) : double.NaN);
		double cz = ((item4 != 0.0) ? (item7 / item4 + item3) : double.NaN);
		Kahan kahan = default(Kahan);
		bool flag = false;
		double num2 = ((spec != null && !double.IsNaN(spec.BaseZ)) ? spec.BaseZ : double.NaN);
		bool flag2 = double.IsNaN(num2);
		double num3 = double.NaN;
		bool flag3 = true;
		bool flag4 = false;
		for (int i = 0; i < nt; i++)
		{
			int num4 = t2[3 * i];
			int num5 = t2[3 * i + 1];
			int num6 = t2[3 * i + 2];
			if (Proj2(v2, num4, num5, num6) < 0.0)
			{
				flag4 = true;
				if (double.IsNaN(num3))
				{
					num3 = v2[3 * num4 + 2];
				}
				if (v2[3 * num4 + 2] != num3 || v2[3 * num5 + 2] != num3 || v2[3 * num6 + 2] != num3)
				{
					flag3 = false;
				}
			}
		}
		string text = spec?.Kind.ToUpperInvariant() ?? "FLAT";
		bool flag5 = spec != null;
		if (flag5)
		{
			bool flag6;
			switch (text)
			{
			case "FLAT":
			case "SHELL":
			case "PLINTH":
			case "STEPPED":
				flag6 = true;
				break;
			default:
				flag6 = false;
				break;
			}
			flag5 = flag6;
		}
		bool flag7 = flag5;
		bool rulesOk = true;
		string rules = "";
		double num7 = 0.0;
		Kahan kahan2 = default(Kahan);
		for (int j = 0; j < nt; j++)
		{
			if (IsTerrain(j))
			{
				kahan2.Add(Heron(v2, t2[3 * j], t2[3 * j + 1], t2[3 * j + 2]));
			}
		}
		num7 = kahan2.Sum;
		double verticalPerimeter = 0.0;
		string areaNote = "";
		double volume;
		double areaRef2;
		string text2;
		switch (text)
		{
		case "FLAT":
			if (flag4 && flag3 && (flag2 || Math.Abs(num3 - num2) <= Math.Max(Tol(num2), slack2)))
			{
				num2 = num3;
				for (int num16 = 0; num16 < nt; num16++)
				{
					double num17 = Proj2(v2, t2[3 * num16], t2[3 * num16 + 1], t2[3 * num16 + 2]);
					if (!(num17 <= 0.0))
					{
						flag = true;
						double num18 = (v2[3 * t2[3 * num16] + 2] + v2[3 * t2[3 * num16 + 1] + 2] + v2[3 * t2[3 * num16 + 2] + 2]) / 3.0 - num2;
						kahan.Add(num17 / 2.0 * num18);
					}
				}
				volume = kahan.Sum;
				List<(int a, int b)> list = Boundary();
				Kahan kahan6 = default(Kahan);
				foreach (var (num19, num20) in list)
				{
					kahan6.Add(Xy(num19, num20) * ((v2[3 * num19 + 2] + v2[3 * num20 + 2]) / 2.0 - num2));
				}
				areaRef2 = num7 + kahan6.Sum + Aproj();
				CheckWalls(kahan6.Sum, ref areaRef2);
				text2 = "flat base: prisms between the terrain and the base elevation; area = top (Heron) + wall trapezoids + projected footprint";
				break;
			}
			goto default;
		case "SHELL":
			if (spec != null && spec.ShellThickness > 0.0 && spec.ShellNormal)
			{
				(double, double, double, double, bool, string) tuple4 = ShellOffsetMeasures(v2, t2, tn, spec, slack2, item, item2, item3);
				flag = tuple4.Item1 != 0.0 || tn > 0;
				volume = tuple4.Item1;
				Kahan kahan7 = default(Kahan);
				for (int num21 = 0; num21 < nt; num21++)
				{
					kahan7.Add(Heron(v2, t2[3 * num21], t2[3 * num21 + 1], t2[3 * num21 + 2]));
				}
				areaRef2 = kahan7.Sum;
				if (tuple4.Item1 != 0.0)
				{
					cx = tuple4.Item2;
					cy = tuple4.Item3;
					cz = tuple4.Item4;
				}
				rulesOk = tuple4.Item5;
				rules = tuple4.Item6;
				text2 = "parallel-offset shell: the sum of the volumes of the prisms between each top triangle and its offset copy (shared lateral faces cancel, so no whole-mesh divergence sum is used); offsets checked to be exactly the thickness along the vertex normals; area = Heron over all faces";
				break;
			}
			if (spec != null && spec.ShellThickness > 0.0)
			{
				double num22 = Aproj();
				flag = num22 > 0.0;
				volume = num22 * spec.ShellThickness;
				List<(int a, int b)> list2 = Boundary();
				Kahan kahan8 = default(Kahan);
				foreach (var (a2, b2) in list2)
				{
					kahan8.Add(Xy(a2, b2) * spec.ShellThickness);
				}
				areaRef2 = 2.0 * num7 + kahan8.Sum;
				CheckWalls(kahan8.Sum, ref areaRef2);
				text2 = "shell: projected area x shell thickness; area = top + bottom copy (Heron) + wall parallelograms";
				break;
			}
			goto default;
		case "PLINTH":
			if (spec != null && spec.PlinthHeight > 0.0 && !double.IsNaN(num2))
			{
				double num23 = num2 + spec.PlinthHeight;
				double plinthWidth = spec.PlinthWidth;
				double num24 = Math.Cos((-spec.RotationDeg) * Math.PI / 180.0);
				double num25 = Math.Sin((-spec.RotationDeg) * Math.PI / 180.0);
				double num26 = double.MaxValue;
				double num27 = double.MinValue;
				double num28 = double.MaxValue;
				double num29 = double.MinValue;
				HashSet<int> hashSet = new HashSet<int>();
				for (int num30 = 0; num30 < nt; num30++)
				{
					if (!IsTerrain(num30))
					{
						continue;
					}
					for (int num31 = 0; num31 < 3; num31++)
					{
						if (hashSet.Add(t2[3 * num30 + num31]))
						{
							double num32 = v2[3 * t2[3 * num30 + num31]];
							double num33 = v2[3 * t2[3 * num30 + num31] + 1];
							double val = num32 * num24 - num33 * num25;
							double val2 = num32 * num25 + num33 * num24;
							num26 = Math.Min(num26, val);
							num27 = Math.Max(num27, val);
							num28 = Math.Min(num28, val2);
							num29 = Math.Max(num29, val2);
						}
					}
				}
				double num34 = num27 - num26 + 2.0 * plinthWidth;
				double num35 = num29 - num28 + 2.0 * plinthWidth;
				for (int num36 = 0; num36 < nt; num36++)
				{
					if (IsTerrain(num36))
					{
						double num37 = Proj2(v2, t2[3 * num36], t2[3 * num36 + 1], t2[3 * num36 + 2]);
						if (!(num37 <= 0.0))
						{
							flag = true;
							double num38 = (v2[3 * t2[3 * num36] + 2] + v2[3 * t2[3 * num36 + 1] + 2] + v2[3 * t2[3 * num36 + 2] + 2]) / 3.0 - num23;
							kahan.Add(num37 / 2.0 * num38);
						}
					}
				}
				volume = num34 * num35 * spec.PlinthHeight + kahan.Sum;
				List<(int a, int b)> list3 = Boundary();
				Kahan kahan9 = default(Kahan);
				foreach (var (num39, num40) in list3)
				{
					kahan9.Add(Xy(num39, num40) * ((v2[3 * num39 + 2] + v2[3 * num40 + 2]) / 2.0 - num23));
				}
				areaRef2 = num7 + kahan9.Sum + (num34 * num35 - Aproj()) + 2.0 * (num34 + num35) * spec.PlinthHeight + num34 * num35;
				CheckWalls(kahan9.Sum + 2.0 * (num34 + num35) * spec.PlinthHeight, ref areaRef2);
				text2 = "plinth: outer block (rectangle x plinth height) + prisms above the plinth top; area = top (Heron) + terrain walls + plateau + outer walls + base";
				break;
			}
			goto default;
		case "STEPPED":
			if (spec != null && spec.Sheet > 0.0 && !double.IsNaN(num2))
			{
				Kahan kahan3 = default(Kahan);
				long num8 = 0L;
				long num9 = 0L;
				for (int k = 0; k < nt; k++)
				{
					int num10 = t2[3 * k];
					int num11 = t2[3 * k + 1];
					int num12 = t2[3 * k + 2];
					double num13 = Proj2(v2, num10, num11, num12);
					double num14 = (v2[3 * num10 + 2] + v2[3 * num11 + 2] + v2[3 * num12 + 2]) / 3.0 - num2;
					if (num13 > 0.0 && IsTerrain(k))
					{
						flag = true;
						kahan.Add(num13 / 2.0 * num14);
					}
					else if (num13 < 0.0)
					{
						kahan3.Add((-num13) / 2.0 * num14);
						num9++;
						double num15 = (v2[3 * num10 + 2] - num2) / spec.Sheet;
						if (v2[3 * num10 + 2] != v2[3 * num11 + 2] || v2[3 * num10 + 2] != v2[3 * num12 + 2] || Math.Abs(num15 - Math.Round(num15)) > 1E-09 * Math.Max(1.0, Math.Abs(num15)) + slack2 / spec.Sheet || num15 < -1E-09)
						{
							num8++;
						}
					}
				}
				volume = kahan.Sum - kahan3.Sum;
				rulesOk = num8 == 0;
				rules = System.FormattableString.Invariant($"{num9:N0} floor faces, {num8:N0} not on a whole number of {spec.Sheet.ToString("G6", CultureInfo.InvariantCulture)} sheets above the base elevation");
				Kahan kahan4 = default(Kahan);
				for (int l = 0; l < nt; l++)
				{
					kahan4.Add(Heron(v2, t2[3 * l], t2[3 * l + 1], t2[3 * l + 2]));
				}
				areaRef2 = kahan4.Sum;
				text2 = "stepped base: terrain prisms minus floor prisms (floors checked to be whole sheets above the base); area = Heron over all faces";
				break;
			}
			goto default;
		default:
		{
			for (int m = 0; m < nt; m++)
			{
				if (Proj2(v2, t2[3 * m], t2[3 * m + 1], t2[3 * m + 2]) > 0.0)
				{
					flag = true;
				}
			}
			volume = item4;
			Kahan kahan5 = default(Kahan);
			for (int n = 0; n < nt; n++)
			{
				kahan5.Add(Heron(v2, t2[3 * n], t2[3 * n + 1], t2[3 * n + 2]));
			}
			areaRef2 = kahan5.Sum;
			text2 = "column integral over the upward and downward faces (the base does not match its description, so no closed form applies); area = Heron over all faces";
			if (flag7 && !spec.BaseFeatures)
			{
				rulesOk = false;
				rules = $"the {text} base does not match its description (lowest-level floor {((!flag4) ? "is missing" : (flag3 ? ("is flat at " + num3.ToString("R", CultureInfo.InvariantCulture)) : "is not one flat level"))}; described base elevation {(double.IsNaN(num2) ? "n/a" : num2.ToString("R", CultureInfo.InvariantCulture))}) and no base feature (keys, labels, pockets, engraving) is declared";
			}
			break;
		}
		}
		if (!flag)
		{
			return null;
		}
		return new SolidMeasures(volume, areaRef2, cx, cy, cz, text2 + areaNote, rulesOk, rules);
		double AllHeron()
		{
			Kahan kahan10 = default(Kahan);
			for (int num41 = 0; num41 < nt; num41++)
			{
				kahan10.Add(Heron(v2, t2[3 * num41], t2[3 * num41 + 1], t2[3 * num41 + 2]));
			}
			return kahan10.Sum;
		}
		double Aproj()
		{
			Kahan kahan13 = default(Kahan);
			for (int num47 = 0; num47 < nt; num47++)
			{
				if (IsTerrain(num47))
				{
					double num48 = Proj2(v2, t2[3 * num47], t2[3 * num47 + 1], t2[3 * num47 + 2]);
					if (num48 > 0.0)
					{
						kahan13.Add(num48 / 2.0);
					}
				}
			}
			return kahan13.Sum;
		}
		List<(int a, int b)> Boundary()
		{
			HashSet<long> hashSet2 = new HashSet<long>(MixedLongComparer.Instance);
			List<(int, int)> list4 = new List<(int, int)>();
			for (int num51 = 0; num51 < nt; num51++)
			{
				if (IsTerrain(num51))
				{
					for (int num52 = 0; num52 < 3; num52++)
					{
						hashSet2.Add(((long)t2[3 * num51 + num52] << 32) | (uint)t2[3 * num51 + (num52 + 1) % 3]);
					}
				}
			}
			foreach (long item8 in hashSet2)
			{
				int num53 = (int)(item8 >> 32);
				int num54 = (int)(item8 & 0xFFFFFFFFu);
				if (!hashSet2.Contains(((long)num54 << 32) | (uint)num53))
				{
					list4.Add((num53, num54));
				}
			}
			return list4;
		}
		void CheckWalls(double closedWalls, ref double areaRef)
		{
			double num46 = VerticalHeron();
			if (Math.Abs(num46 - closedWalls) > 1E-09 * Math.Max(1.0, num46) + slack2 * verticalPerimeter)
			{
				areaRef = AllHeron();
				areaNote = "; the vertical faces carry features the base type does not describe (keys, pockets, text), so the area is summed over all faces by Heron's formula";
			}
		}
		bool IsTerrain(int f)
		{
			if (tn < 0)
			{
				return Proj2(v2, t2[3 * f], t2[3 * f + 1], t2[3 * f + 2]) > 0.0;
			}
			return f < tn;
		}
		static double Tol(double x)
		{
			return 1E-09 * Math.Max(1.0, Math.Abs(x));
		}
		double VerticalHeron()
		{
			Kahan kahan11 = default(Kahan);
			Kahan kahan12 = default(Kahan);
			for (int num42 = 0; num42 < nt; num42++)
			{
				if (Proj2(v2, t2[3 * num42], t2[3 * num42 + 1], t2[3 * num42 + 2]) == 0.0)
				{
					int num43 = t2[3 * num42];
					int num44 = t2[3 * num42 + 1];
					int num45 = t2[3 * num42 + 2];
					kahan11.Add(Heron(v2, num43, num44, num45));
					kahan12.Add(Dist(v2, num43, num44) + Dist(v2, num44, num45) + Dist(v2, num45, num43));
				}
			}
			verticalPerimeter = kahan12.Sum;
			return kahan11.Sum;
		}
		double Xy(int a, int b)
		{
			double num49 = v2[3 * a] - v2[3 * b];
			double num50 = v2[3 * a + 1] - v2[3 * b + 1];
			return Math.Sqrt(num49 * num49 + num50 * num50);
		}
	}

	private static (double Volume, double Cx, double Cy, double Cz, bool Ok, string Rules) ShellOffsetMeasures(double[] v, int[] t, int nTop, SolidSpec spec, double slack, double ox, double oy, double oz)
	{
		double[] v2 = v;
		int num = v2.Length / 3;
		int num2 = num / 2;
		double shellThickness = spec.ShellThickness;
		if (num % 2 != 0 || nTop <= 0 || nTop * 3 > t.Length)
		{
			return (Volume: 0.0, Cx: double.NaN, Cy: double.NaN, Cz: double.NaN, Ok: false, Rules: "the shell does not have the layout of a top surface followed by its offset copy");
		}
		for (int i = 0; i < nTop * 3; i++)
		{
			if (t[i] < 0 || t[i] >= num2)
			{
				return (Volume: 0.0, Cx: double.NaN, Cy: double.NaN, Cz: double.NaN, Ok: false, Rules: "a terrain triangle uses a vertex of the offset copy");
			}
		}
		double num3 = 1E-09 * Math.Max(1.0, shellThickness) + 2.0 * slack;
		double[] array = new double[3 * num2];
		for (int j = 0; j < nTop; j++)
		{
			int num4 = t[3 * j];
			int num5 = t[3 * j + 1];
			int num6 = t[3 * j + 2];
			double num7 = v2[3 * num5] - v2[3 * num4];
			double num8 = v2[3 * num5 + 1] - v2[3 * num4 + 1];
			double num9 = v2[3 * num5 + 2] - v2[3 * num4 + 2];
			double num10 = v2[3 * num6] - v2[3 * num4];
			double num11 = v2[3 * num6 + 1] - v2[3 * num4 + 1];
			double num12 = v2[3 * num6 + 2] - v2[3 * num4 + 2];
			double num13 = num8 * num12 - num9 * num11;
			double num14 = num9 * num10 - num7 * num12;
			double num15 = num7 * num11 - num8 * num10;
			int[] array2 = new int[3] { num4, num5, num6 };
			foreach (int num16 in array2)
			{
				array[3 * num16] += num13;
				array[3 * num16 + 1] += num14;
				array[3 * num16 + 2] += num15;
			}
		}
		HashSet<long> hashSet = new HashSet<long>(MixedLongComparer.Instance);
		for (int l = 0; l < nTop; l++)
		{
			for (int m = 0; m < 3; m++)
			{
				hashSet.Add(((long)t[3 * l + m] << 32) | (uint)t[3 * l + (m + 1) % 3]);
			}
		}
		bool[] array3 = new bool[num2];
		foreach (long item in hashSet)
		{
			int num17 = (int)(item >> 32);
			int num18 = (int)(item & 0xFFFFFFFFu);
			if (!hashSet.Contains(((long)num18 << 32) | (uint)num17))
			{
				array3[num17] = true;
				array3[num18] = true;
			}
		}
		double num19 = 0.0;
		double val = 0.0;
		long num20 = 0L;
		long num21 = 0L;
		long num22 = 0L;
		for (int n = 0; n < num2; n++)
		{
			double num23 = Math.Sqrt(array[3 * n] * array[3 * n] + array[3 * n + 1] * array[3 * n + 1] + array[3 * n + 2] * array[3 * n + 2]);
			if (num23 == 0.0)
			{
				continue;
			}
			num22++;
			double num24 = array[3 * n] / num23;
			double num25 = array[3 * n + 1] / num23;
			double num26 = array[3 * n + 2] / num23;
			double num27 = v2[3 * n] - v2[3 * (num2 + n)];
			double num28 = v2[3 * n + 1] - v2[3 * (num2 + n) + 1];
			double num29 = v2[3 * n + 2] - v2[3 * (num2 + n) + 2];
			double num30 = Math.Sqrt(num27 * num27 + num28 * num28 + num29 * num29);
			num19 = Math.Max(num19, Math.Abs(num30 - shellThickness));
			double num31 = ((num30 > 0.0) ? ((num27 * num24 + num28 * num25 + num29 * num26) / num30) : (-1.0));
			if ((spec.ShellSmoothing == 0) ? (num31 <= 0.0) : (num29 <= 0.0))
			{
				num21++;
			}
			if (spec.ShellSmoothing == 0 && !array3[n])
			{
				double num32 = Math.Max(Math.Abs(num27 - shellThickness * num24), Math.Max(Math.Abs(num28 - shellThickness * num25), Math.Abs(num29 - shellThickness * num26)));
				val = Math.Max(val, num32);
				if (num32 > num3)
				{
					num20++;
				}
			}
		}
		long num33 = 0L;
		for (int num34 = 0; num34 < nTop; num34++)
		{
			int num35 = t[3 * num34];
			int num36 = t[3 * num34 + 1];
			int num37 = t[3 * num34 + 2];
			Cr(v2, num35, num36, num37, 0.0, out var x, out var y, out var z);
			Cr(v2, num35 + num2, num36 + num2, num37 + num2, 0.0, out var x2, out var y2, out var z2);
			if (x * x2 + y * y2 + z * z2 <= 0.0)
			{
				num33++;
			}
		}
		Kahan vol = default(Kahan);
		Kahan mx = default(Kahan);
		Kahan my = default(Kahan);
		Kahan mz = default(Kahan);
		for (int num38 = 0; num38 < nTop; num38++)
		{
			int num39 = t[3 * num38];
			int num40 = t[3 * num38 + 1];
			int num41 = t[3 * num38 + 2];
			Face(num39, num40, num41);
			Face(num39 + num2, num41 + num2, num40 + num2);
			for (int num42 = 0; num42 < 3; num42++)
			{
				int num43 = t[3 * num38 + num42];
				int num44 = t[3 * num38 + (num42 + 1) % 3];
				if (!hashSet.Contains(((long)num44 << 32) | (uint)num43) || num43 < num44)
				{
					Face(num43, num43 + num2, num44 + num2);
					Face(num43, num44 + num2, num44);
				}
				else
				{
					Face(num43, num43 + num2, num44);
					Face(num43 + num2, num44 + num2, num44);
				}
			}
		}
		double sum = vol.Sum;
		List<string> list = new List<string>();
		bool flag = true;
		if (num19 > num3)
		{
			flag = false;
			list.Add("offsets differ from the thickness " + shellThickness.ToString("R", CultureInfo.InvariantCulture) + " by up to " + num19.ToString("E2", CultureInfo.InvariantCulture));
		}
		if (num20 > 0)
		{
			flag = false;
			list.Add(System.FormattableString.Invariant($"{num20:N0} vertices are not offset exactly along their vertex normal (largest difference {val.ToString("E2", CultureInfo.InvariantCulture)})"));
		}
		if (num21 > 0)
		{
			flag = false;
			list.Add(System.FormattableString.Invariant($"{num21:N0} vertices are offset to the wrong side of the surface"));
		}
		if (num33 > 0)
		{
			flag = false;
			list.Add(System.FormattableString.Invariant($"{num33:N0} bottom triangles are inverted: the offset surface folds"));
		}
		string text = System.FormattableString.Invariant($"{num22:N0} offsets of exactly the thickness {shellThickness.ToString("R", CultureInfo.InvariantCulture)} ") + ((spec.ShellSmoothing == 0) ? "along the exact vertex normals" : $"along vertex normals smoothed with {spec.ShellSmoothing} passes (direction checked to be on the outer side)") + ", none inverted";
		return (Volume: sum, Cx: (sum != 0.0) ? (mx.Sum / sum + ox) : double.NaN, Cy: (sum != 0.0) ? (my.Sum / sum + oy) : double.NaN, Cz: (sum != 0.0) ? (mz.Sum / sum + oz) : double.NaN, Ok: flag, Rules: flag ? text : string.Join("; ", list));
		void Face(int p0, int p1, int p2)
		{
			double num45 = v2[3 * p0] - ox;
			double num46 = v2[3 * p0 + 1] - oy;
			double num47 = v2[3 * p0 + 2] - oz;
			double num48 = v2[3 * p1] - ox;
			double num49 = v2[3 * p1 + 1] - oy;
			double num50 = v2[3 * p1 + 2] - oz;
			double num51 = v2[3 * p2] - ox;
			double num52 = v2[3 * p2 + 1] - oy;
			double num53 = v2[3 * p2 + 2] - oz;
			double num54 = (num45 * (num49 * num53 - num50 * num52) - num46 * (num48 * num53 - num50 * num51) + num47 * (num48 * num52 - num49 * num51)) / 6.0;
			vol.Add(num54);
			mx.Add(num54 * (num45 + num48 + num51) / 4.0);
			my.Add(num54 * (num46 + num49 + num52) / 4.0);
			mz.Add(num54 * (num47 + num50 + num53) / 4.0);
		}
	}

	private static void Cr(double[] v, int a, int b, int c, double unused, out double x, out double y, out double z)
	{
		double num = v[3 * b] - v[3 * a];
		double num2 = v[3 * b + 1] - v[3 * a + 1];
		double num3 = v[3 * b + 2] - v[3 * a + 2];
		double num4 = v[3 * c] - v[3 * a];
		double num5 = v[3 * c + 1] - v[3 * a + 1];
		double num6 = v[3 * c + 2] - v[3 * a + 2];
		x = num2 * num6 - num3 * num5;
		y = num3 * num4 - num * num6;
		z = num * num5 - num2 * num4;
	}

	public static Comparison Compare(double[] v, int[] t, int? terrainTriangles, SolidSpec? modelSpec, double meshVolume, double slack = 0.0)
	{
		if (!(slack >= 0.0) || !Compat.IsFinite(slack))
		{
			slack = 0.0;
		}
		SolidMeasures solidMeasures = Compute(v, t, terrainTriangles, modelSpec, slack);
		SolidMeasures solidMeasures2 = FromMesh(v, t);
		double num = 0.0;
		double num2 = double.MaxValue;
		double num3 = double.MinValue;
		double num4 = num2;
		double num5 = num3;
		double num6 = num2;
		double num7 = num3;
		for (int i = 0; i + 2 < v.Length; i += 3)
		{
			num2 = Math.Min(num2, v[i]);
			num3 = Math.Max(num3, v[i]);
			num4 = Math.Min(num4, v[i + 1]);
			num5 = Math.Max(num5, v[i + 1]);
			num6 = Math.Min(num6, v[i + 2]);
			num7 = Math.Max(num7, v[i + 2]);
		}
		num = ((v.Length == 0) ? 0.0 : Math.Max(num3 - num2, Math.Max(num5 - num4, num7 - num6)));
		if (solidMeasures == null)
		{
			return new Comparison(null, solidMeasures2, 0.0, 0.0, 0.0, Ok: true);
		}
		double num8 = ((solidMeasures.Volume != 0.0) ? (Math.Abs(meshVolume - solidMeasures.Volume) / Math.Abs(solidMeasures.Volume)) : 0.0);
		double num9 = ((solidMeasures2.Area != 0.0) ? (Math.Abs(solidMeasures2.Area - solidMeasures.Area) / solidMeasures2.Area) : 0.0);
		double num10 = solidMeasures.MaxCentroidDifference(solidMeasures2);
		double num11 = 1E-09;
		double num12 = 1E-09;
		double num13 = 1E-09 * Math.Max(1.0, num);
		if (slack > 0.0)
		{
			Kahan kahan = default(Kahan);
			for (int j = 0; j < t.Length; j += 3)
			{
				kahan.Add(Dist(v, t[j], t[j + 1]) + Dist(v, t[j + 1], t[j + 2]) + Dist(v, t[j + 2], t[j]));
			}
			if (solidMeasures.Volume != 0.0)
			{
				num11 += 2.0 * slack * solidMeasures2.Area / Math.Abs(solidMeasures.Volume);
			}
			if (solidMeasures2.Area != 0.0)
			{
				num12 += 2.0 * slack * kahan.Sum / solidMeasures2.Area;
			}
			num13 += 2.0 * slack;
		}
		bool ok = num8 <= num11 && num9 <= num12 && !(num10 > num13) && solidMeasures.RulesOk;
		return new Comparison(solidMeasures, solidMeasures2, num8, num9, num10, ok, num11, num12);
	}
}
