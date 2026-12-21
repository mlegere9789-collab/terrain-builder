using System;
using System.Collections.Generic;
using System.Globalization;
using Terra.Core;
using Terra.Surface;

namespace Terra.Verify;

public static class PrinterReadiness
{
	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	private static string F(double d, int n = 1)
	{
		return d.ToString("F" + n, Terra.Core.FrFormat.RunCulture);
	}

	/// <summary>A scale ratio in percent with two significant digits (fix round U, QC-7 m-6: a 0.7 percent scale was suggested as "0 percent"): 50, 4.7, 0.70, 0.070.</summary>
	public static string ScalePercent(double percent)
	{
		if (!(percent > 0.0) || double.IsInfinity(percent))
		{
			return F(percent, 0);
		}
		int decimals = Math.Max(0, 1 - (int)Math.Floor(Math.Log10(percent)));
		if (percent < 100.0 && percent >= 99.5)
		{
			decimals = 1;   // never "reduce to 100 percent"
		}
		return F(percent, Math.Min(decimals, 6));
	}

	public static ReadinessReport Check(double[] verts, int[] tris, MachineProfile profile, double unitsToMm = 1000.0, int slices = 12, int maxRaster = 700)
	{
		profile.Validate();
		if (!(unitsToMm > 0.0) || !Compat.IsFinite(unitsToMm))
		{
			throw new TerraException(SolidMessages.E787($"units to millimetres {unitsToMm}"));
		}
		List<ReadinessFinding> list = new List<ReadinessFinding>();
		double num = double.MaxValue;
		double num2 = double.MaxValue;
		double num3 = double.MaxValue;
		double num4 = double.MinValue;
		double num5 = double.MinValue;
		double num6 = double.MinValue;
		for (int i = 0; i < verts.Length; i += 3)
		{
			num = Math.Min(num, verts[i]);
			num4 = Math.Max(num4, verts[i]);
			num2 = Math.Min(num2, verts[i + 1]);
			num5 = Math.Max(num5, verts[i + 1]);
			num3 = Math.Min(num3, verts[i + 2]);
			num6 = Math.Max(num6, verts[i + 2]);
		}
		double num7 = (num4 - num) * unitsToMm;
		double num8 = (num5 - num2) * unitsToMm;
		double num9 = (num6 - num3) * unitsToMm;
		TopologyReport topologyReport = Topology.Check(verts, tris);
		list.Add(topologyReport.IsValidSolid ? new ReadinessFinding("TOPOLOGY", "OK", "Watertight solid", System.FormattableString.Invariant($"The model is closed with {topologyReport.Faces:N0} faces; slicers can print it."), "") : new ReadinessFinding("TOPOLOGY", "FAIL", "Not a watertight solid", $"The mesh has holes, flipped faces or duplicate points ({topologyReport}).", "Rebuild the solid; do not send an open mesh to a slicer."));
		double num10 = topologyReport.SignedVolume * unitsToMm * unitsToMm * unitsToMm;
		list.Add(new ReadinessFinding("VOLUME", "INFO", "Material volume", F(num10 / 1000.0) + " cm3 of material (about " + F(num10 / 1000.0 * 1.24, 0) + " g in PLA).", "", num10 / 1000.0));
		bool flag = num7 <= profile.BuildX && num8 <= profile.BuildY;
		bool flag2 = num7 <= profile.BuildY && num8 <= profile.BuildX;
		bool flag3 = num9 <= profile.BuildZ;
		(int, int)? suggestedSplit = null;
		if (flag3 && (flag || flag2))
		{
			list.Add(new ReadinessFinding("SIZE", "OK", "Fits the machine", $"{F(num7)} x {F(num8)} x {F(num9)} mm fits {profile.Name}{(flag ? "" : " when turned 90 degrees")}.", "", Math.Max(num7, num8), Math.Max(profile.BuildX, profile.BuildY)));
		}
		else
		{
			int num11 = Math.Max(1, (int)Math.Ceiling(num7 / (profile.BuildX * 0.95)));
			int num12 = Math.Max(1, (int)Math.Ceiling(num8 / (profile.BuildY * 0.95)));
			int num13 = Math.Max(1, (int)Math.Ceiling(num7 / (profile.BuildY * 0.95)));
			int num14 = Math.Max(1, (int)Math.Ceiling(num8 / (profile.BuildX * 0.95)));
			if (num13 * num14 < num11 * num12)
			{
				num11 = num13;
				num12 = num14;
			}
			suggestedSplit = (num11, num12);
			double val = Math.Min(Math.Max(profile.BuildX, profile.BuildY) / Math.Max(num7, num8), Math.Min(profile.BuildX, profile.BuildY) / Math.Min(num7, num8));
			val = Math.Min(val, profile.BuildZ / num9);
			string text = ((!flag3) ? $"the height {F(num9)} mm exceeds {F(profile.BuildZ, 0)} mm" : $"{F(num7)} x {F(num8)} mm does not fit {F(profile.BuildX, 0)} x {F(profile.BuildY, 0)} mm");
			string suggestion = (flag3 ? $"Split the model into {num11} x {num12} blocks (Split into tiles, columns {num11}, rows {num12}), or reduce the scale to {ScalePercent(val * 100.0)} percent of the current one." : ("Reduce the scale to " + ScalePercent(val * 100.0) + " percent of the current one or lower the model (a thinner base); splitting in the plan does not reduce the height."));
			list.Add(new ReadinessFinding("SIZE", "FAIL", "Too big for the machine", text + ".", suggestion, Math.Max(num7, num8), Math.Max(profile.BuildX, profile.BuildY)));
		}
		double num15 = num3 + 1E-09 * Math.Max(1.0, Math.Abs(num3));
		double num16 = 0.0;
		double num17 = 0.0;
		double num18 = 0.0;
		double num19 = 0.0;
		long num20 = 0L;
		double num21 = Math.Sin(profile.MaxOverhangDeg * Math.PI / 180.0);
		for (int j = 0; j < tris.Length; j += 3)
		{
			int num22 = tris[j];
			int num23 = tris[j + 1];
			int num24 = tris[j + 2];
			double num25 = verts[3 * num23] - verts[3 * num22];
			double num26 = verts[3 * num23 + 1] - verts[3 * num22 + 1];
			double num27 = verts[3 * num23 + 2] - verts[3 * num22 + 2];
			double num28 = verts[3 * num24] - verts[3 * num22];
			double num29 = verts[3 * num24 + 1] - verts[3 * num22 + 1];
			double num30 = verts[3 * num24 + 2] - verts[3 * num22 + 2];
			double num31 = num26 * num30 - num27 * num29;
			double num32 = num27 * num28 - num25 * num30;
			double num33 = num25 * num29 - num26 * num28;
			double num34 = Math.Sqrt(num31 * num31 + num32 * num32 + num33 * num33);
			if (num34 == 0.0)
			{
				continue;
			}
			double num35 = num34 / 2.0 * unitsToMm * unitsToMm;
			num17 += num35;
			double num36 = (-num33) / num34;
			if (!(num36 <= 1E-09) && (!(verts[3 * num22 + 2] <= num15) || !(verts[3 * num23 + 2] <= num15) || !(verts[3 * num24 + 2] <= num15)))
			{
				num19 += num35;
				if (num36 > num21 + 1E-12)
				{
					num16 += num35;
					num20++;
					num18 = Math.Max(num18, Math.Asin(Math.Min(1.0, num36)) * 180.0 / Math.PI);
				}
			}
		}
		if (profile.MillsFromTop)
		{
			if (num19 > 1E-06)
			{
				list.Add(new ReadinessFinding("OVERHANG", "FAIL", "Undercuts the router cannot reach", F(num19 / 100.0) + " cm2 of the surface faces downwards above the stock bottom (steepest " + F(num18, 0) + " degrees); a 3-axis router cuts from above only.", "Use the flat base, or cut the stepped base as separate sheets.", num19));
			}
			else
			{
				list.Add(new ReadinessFinding("OVERHANG", "OK", "No undercuts", "Every surface faces upwards or is vertical, so a 3-axis router can cut it from above.", ""));
			}
		}
		else if (num16 > 1E-06)
		{
			list.Add(new ReadinessFinding("OVERHANG", "WARN", "Overhangs need supports", $"{F(num16 / 100.0)} cm2 ({F(100.0 * num16 / Math.Max(num17, 1E-09))} percent of the surface) leans out more than {F(profile.MaxOverhangDeg, 0)} degrees from vertical (steepest {F(num18, 0)} degrees).", "Print with supports under the overhang, or choose the flat base (the stepped base and alignment-key slots have flat ceilings).", num16));
		}
		else
		{
			list.Add(new ReadinessFinding("OVERHANG", "OK", "No overhangs beyond the limit", "No surface leans out more than " + F(profile.MaxOverhangDeg, 0) + " degrees from vertical; it prints without supports.", ""));
		}
		if (profile.LayerHeight > 0.0)
		{
			double num37 = num9 / profile.LayerHeight;
			string detail = $"{F(num37, 0)} layers of {F(profile.LayerHeight, 2)} mm; heights are rounded to the layer, so details lower than {F(profile.LayerHeight, 2)} mm vanish.";
			if (profile.Sheets)
			{
				detail = F(num37) + " sheets of " + F(profile.LayerHeight) + " mm for the full height.";
			}
			list.Add(new ReadinessFinding("LAYERS", (num37 < 10.0) ? "WARN" : "INFO", "Layer height", detail, (num37 < 10.0) ? "The model is only a few layers tall; the terrain relief will look flat. Raise the vertical exaggeration or the scale." : "", num37, 10.0));
		}
		Thickness(verts, tris, profile, unitsToMm, list, num, num2, num3, num4, num5, num6, Math.Max(2, slices), maxRaster);
		return new ReadinessReport
		{
			Profile = profile,
			UnitsToMm = unitsToMm,
			Findings = list,
			SizeMm = (x: num7, y: num8, z: num9),
			SuggestedSplit = suggestedSplit
		};
	}

	private static void Thickness(double[] v, int[] t, MachineProfile prof, double u2mm, List<ReadinessFinding> list, double x0, double y0, double z0, double x1, double y1, double z1, int slices, int maxRaster)
	{
		double num = prof.MinWall / u2mm;
		double num2 = prof.MinFeature / u2mm;
		double num3 = Math.Max(num / 4.0, Math.Max(x1 - x0, y1 - y0) / (double)maxRaster);
		int num4 = (int)Math.Ceiling((x1 - x0) / num3) + 8 + 1;
		int num5 = (int)Math.Ceiling((y1 - y0) / num3) + 8 + 1;
		double num6 = x0 - 4.0 * num3;
		double num7 = y0 - 4.0 * num3;
		double num8 = 0.38196601 * num3;
		double num9 = 0.61803399 * num3 * 0.5 + 0.1 * num3;
		List<(float, float)>[] array = new List<(float, float)>[(long)num4 * (long)num5];
		for (int i = 0; i < t.Length; i += 3)
		{
			int num10 = t[i];
			int num11 = t[i + 1];
			int num12 = t[i + 2];
			double num13 = v[3 * num10];
			double num14 = v[3 * num10 + 1];
			double num15 = v[3 * num10 + 2];
			double num16 = v[3 * num11];
			double num17 = v[3 * num11 + 1];
			double num18 = v[3 * num11 + 2];
			double num19 = v[3 * num12];
			double num20 = v[3 * num12 + 1];
			double num21 = v[3 * num12 + 2];
			double num22 = (num16 - num13) * (num20 - num14) - (num17 - num14) * (num19 - num13);
			if (num22 == 0.0)
			{
				continue;
			}
			double num23 = (num17 - num14) * (num21 - num15) - (num18 - num15) * (num20 - num14);
			double num24 = (num18 - num15) * (num19 - num13) - (num16 - num13) * (num21 - num15);
			double num25 = Math.Abs(num22) / Math.Sqrt(num23 * num23 + num24 * num24 + num22 * num22);
			int num26 = Math.Max(0, (int)Math.Floor((Math.Min(num13, Math.Min(num16, num19)) - num6 - num8) / num3));
			int num27 = Math.Min(num4 - 1, (int)Math.Ceiling((Math.Max(num13, Math.Max(num16, num19)) - num6 - num8) / num3));
			int num28 = Math.Max(0, (int)Math.Floor((Math.Min(num14, Math.Min(num17, num20)) - num7 - num9) / num3));
			int num29 = Math.Min(num5 - 1, (int)Math.Ceiling((Math.Max(num14, Math.Max(num17, num20)) - num7 - num9) / num3));
			for (int j = num28; j <= num29; j++)
			{
				for (int k = num26; k <= num27; k++)
				{
					double num30 = num6 + num8 + (double)k * num3;
					double num31 = num7 + num9 + (double)j * num3;
					double num32 = ((num30 - num13) * (num20 - num14) - (num31 - num14) * (num19 - num13)) / num22;
					double num33 = ((num16 - num13) * (num31 - num14) - (num17 - num14) * (num30 - num13)) / num22;
					double num34 = 1.0 - num32 - num33;
					if (!(num34 < 0.0) && !(num32 < 0.0) && !(num33 < 0.0))
					{
						List<(float, float)>[] array2 = array;
						long num35 = (long)j * (long)num4 + k;
						(array2[num35] ?? (array2[num35] = new List<(float, float)>())).Add(((float)(num34 * num15 + num32 * num18 + num33 * num21), (float)num25));
					}
				}
			}
		}
		long num36 = 0L;
		long num37 = 0L;
		long num38 = 0L;
		long num39 = 0L;
		double num40 = double.MaxValue;
		int num41 = -1;
		int num42 = -1;
		foreach (var item2 in Enumerate(array, num4))
		{
			List<(float, float)> item = item2.list;
			item.Sort(((float z, float cos) p, (float z, float cos) q) => p.z.CompareTo(q.z));
			if (item.Count % 2 != 0)
			{
				num36++;
				continue;
			}
			num37++;
			for (int l = 0; l + 1 < item.Count; l += 2)
			{
				double num43 = (double)(item[l + 1].Item1 - item[l].Item1) * u2mm * (double)item[l + 1].Item2;
				if (num43 < num40)
				{
					num40 = num43;
					(num41, num42, _) = item2;
				}
				if (num43 < prof.MinFeature)
				{
					num38++;
				}
				else if (num43 < prof.MinWall)
				{
					num39++;
				}
			}
		}
		double num44 = num3 * num3 * u2mm * u2mm;
		if (num37 == 0L)
		{
			list.Add(new ReadinessFinding("THICKNESS", "INFO", "Thickness", "No solid columns could be measured (is the model closed?).", ""));
			return;
		}
		if (prof.Sheets)
		{
			list.Add(new ReadinessFinding("THICKNESS", "INFO", "Sheet stack", $"Thinnest column {F(num40, 2)} mm; sheets are cut at {F(prof.LayerHeight)} mm, so vertical thickness is set by the stack.", "", num40, prof.MinWall));
		}
		else if (num38 > 0)
		{
			list.Add(new ReadinessFinding("THICKNESS", "FAIL", "Solid thinner than the machine can make", System.FormattableString.Invariant($"{num38:N0} spots ({F((double)num38 * num44 / 100.0)} cm2) are thinner than {F(prof.MinFeature, 2)} mm from top to bottom (thinnest {F(num40, 2)} mm near x {F(num6 + num8 + (double)num41 * num3, 2)}, y {F(num7 + num9 + (double)num42 * num3, 2)})."), "Lower the base elevation, use a thicker shell or raise the scale.", num40, prof.MinFeature));
		}
		else if (num39 > 0)
		{
			list.Add(new ReadinessFinding("THICKNESS", "WARN", "Thin solid", System.FormattableString.Invariant($"{num39:N0} spots ({F((double)num39 * num44 / 100.0)} cm2) are thinner than the minimum wall {F(prof.MinWall, 2)} mm from top to bottom (thinnest {F(num40, 2)} mm)."), "Lower the base elevation, use a thicker shell or raise the scale.", num40, prof.MinWall));
		}
		else
		{
			list.Add(new ReadinessFinding("THICKNESS", "OK", "Thickness top to bottom", $"Thinnest column {F(num40, 2)} mm, above the minimum wall {F(prof.MinWall, 2)} mm.", "", num40, prof.MinWall));
		}
		if (num36 > num37 / 100 + 5)
		{
			list.Add(new ReadinessFinding("THICKNESS-RAYS", "INFO", "Open or touching surfaces", System.FormattableString.Invariant($"{num36:N0} measurement columns crossed an odd number of faces (an open or self-touching mesh)."), "Check the solid with the topology report."));
		}
		double r = num / 2.0 / num3;
		double r2 = num2 / 2.0 / num3;
		long num45 = 0L;
		long num46 = 0L;
		long num47 = 0L;
		double d = 0.0;
		double d2 = 0.0;
		double d3 = 0.0;
		int num48 = 0;
		int num49 = 0;
		int num50 = 0;
		(double, double) tuple2 = (0.0, 0.0);
		(double, double) tuple3 = (0.0, 0.0);
		(double, double) tuple4 = (0.0, 0.0);
		bool[] array3 = new bool[(long)num4 * (long)num5];
		for (int m = 0; m < slices; m++)
		{
			double num51 = z0 + ((double)m + 0.5) / (double)slices * (z1 - z0);
			int num52 = 0;
			for (long num53 = 0L; num53 < array3.Length; num53++)
			{
				bool flag = false;
				List<(float, float)> list2 = array[num53];
				if (list2 != null && list2.Count % 2 == 0)
				{
					for (int n = 0; n + 1 < list2.Count; n += 2)
					{
						if ((double)list2[n].Item1 <= num51 && num51 < (double)list2[n + 1].Item1)
						{
							flag = true;
							break;
						}
					}
				}
				array3[num53] = flag;
				if (flag)
				{
					num52++;
				}
			}
			if (num52 == 0)
			{
				continue;
			}
			List<int> largest;
			long num54 = ThinCount(array3, num4, num5, r, out largest);
			List<int> largest2;
			long num55 = ThinCount(array3, num4, num5, r2, out largest2);
			if (num54 > 0)
			{
				num48++;
				if (num54 > num45)
				{
					num45 = num54;
					d = num51;
					tuple2 = Centroid(largest, num4, num6 + num8, num7 + num9, num3);
				}
			}
			if (num55 > 0)
			{
				num49++;
				if (num55 > num46)
				{
					num46 = num55;
					d2 = num51;
					tuple3 = Centroid(largest2, num4, num6 + num8, num7 + num9, num3);
				}
			}
			if (!prof.MillsFromTop)
			{
				continue;
			}
			bool[] array4 = new bool[array3.Length];
			for (long num56 = 0L; num56 < array4.Length; num56++)
			{
				array4[num56] = !array3[num56];
			}
			List<int> largest3;
			long num57 = ThinCount(array4, num4, num5, r2, out largest3);
			if (num57 > 0)
			{
				num50++;
				if (num57 > num47)
				{
					num47 = num57;
					d3 = num51;
					tuple4 = Centroid(largest3, num4, num6 + num8, num7 + num9, num3);
				}
			}
		}
		double d4 = num3 * u2mm;
		if (!prof.Sheets)
		{
			if (num46 > 0)
			{
				list.Add(new ReadinessFinding("WALLS", "FAIL", "Features too small to make", $"In {num49} of {slices} slices some parts are narrower than the minimum feature {F(prof.MinFeature, 2)} mm (largest {F((double)num46 * num44)} mm2 at height {F(d2, 3)}, near x {F(tuple3.Item1, 2)}, y {F(tuple3.Item2, 2)}); they will not print. Measured to about {F(d4, 2)} mm.", "Raise the scale, use the plinth or a thicker base, or smooth sharp ridges outside the verified surface.", Math.Sqrt((double)num46 * num44), prof.MinFeature));
			}
			else if (num45 > 0)
			{
				list.Add(new ReadinessFinding("WALLS", "WARN", "Thin walls", $"In {num48} of {slices} slices some walls are narrower than the minimum wall {F(prof.MinWall, 2)} mm (largest {F((double)num45 * num44)} mm2 at height {F(d, 3)}, near x {F(tuple2.Item1, 2)}, y {F(tuple2.Item2, 2)}). Measured to about {F(d4, 2)} mm.", "Raise the scale or widen the plinth and key walls; thin walls may break or print incompletely.", Math.Sqrt((double)num45 * num44), prof.MinWall));
			}
			else
			{
				list.Add(new ReadinessFinding("WALLS", "OK", "Wall thickness", $"No wall is narrower than {F(prof.MinWall, 2)} mm in {slices} horizontal slices (resolution {F(d4, 2)} mm).", "", prof.MinWall, prof.MinWall));
			}
		}
		if (prof.MillsFromTop)
		{
			if (num47 > 0)
			{
				list.Add(new ReadinessFinding("GAPS", "FAIL", "Gaps narrower than the tool", $"In {num50} of {slices} slices there are gaps narrower than the {F(prof.MinFeature, 2)} mm tool (largest {F((double)num47 * num44)} mm2 at height {F(d3, 3)}, near x {F(tuple4.Item1, 2)}, y {F(tuple4.Item2, 2)}).", "Use a smaller tool, a larger scale, or accept that the cutter rounds narrow valleys.", Math.Sqrt((double)num47 * num44), prof.MinFeature));
			}
			else
			{
				list.Add(new ReadinessFinding("GAPS", "OK", "Gaps wide enough for the tool", "No gap is narrower than the " + F(prof.MinFeature, 2) + " mm tool.", ""));
			}
		}
	}

	private static IEnumerable<(int i, int j, List<(float z, float cos)> list)> Enumerate(List<(float z, float cos)>?[] hits, int nx)
	{
		for (long idx = 0L; idx < hits.LongLength; idx++)
		{
			List<(float, float)> list = hits[idx];
			if (list != null)
			{
				yield return (i: (int)(idx % nx), j: (int)(idx / nx), list: list);
			}
		}
	}

	private static (double x, double y) Centroid(List<int> cells, int nx, double ox, double oy, double s)
	{
		if (cells.Count == 0)
		{
			return (x: 0.0, y: 0.0);
		}
		double num = 0.0;
		double num2 = 0.0;
		foreach (int cell in cells)
		{
			num += (double)(cell % nx);
			num2 += (double)(cell / nx);
		}
		return (x: ox + num / (double)cells.Count * s, y: oy + num2 / (double)cells.Count * s);
	}

	public static long ThinCount(bool[] mask, int nx, int ny, double r, out List<int> largest)
	{
		largest = new List<int>();
		long num = (long)nx * (long)ny;
		float[] array = new float[num];
		for (long num2 = 0L; num2 < num; num2++)
		{
			array[num2] = (mask[num2] ? 1E+12f : 0f);
		}
		Edt2D(array, nx, ny);
		float[] array2 = new float[num];
		for (long num3 = 0L; num3 < num; num3++)
		{
			array2[num3] = ((mask[num3] && Math.Sqrt(array[num3]) > r) ? 0f : 1E+12f);
		}
		Edt2D(array2, nx, ny);
		bool[] array3 = new bool[num];
		long num4 = 0L;
		for (long num5 = 0L; num5 < num; num5++)
		{
			if (mask[num5] && Math.Sqrt(array2[num5]) > r + 1E-09)
			{
				array3[num5] = true;
				num4++;
			}
		}
		if (num4 == 0L)
		{
			return 0L;
		}
		double num6 = 2.0 * r * r + 2.0;
		long num7 = 0L;
		bool[] array4 = new bool[num];
		Stack<int> stack = new Stack<int>();
		for (int i = 0; i < num; i++)
		{
			if (!array3[i] || array4[i])
			{
				continue;
			}
			List<int> list = new List<int>();
			stack.Push(i);
			array4[i] = true;
			while (stack.Count > 0)
			{
				int num8 = stack.Pop();
				list.Add(num8);
				int num9 = num8 % nx;
				int num10 = num8 / nx;
				if (num9 > 0 && array3[num8 - 1] && !array4[num8 - 1])
				{
					array4[num8 - 1] = true;
					stack.Push(num8 - 1);
				}
				if (num9 < nx - 1 && array3[num8 + 1] && !array4[num8 + 1])
				{
					array4[num8 + 1] = true;
					stack.Push(num8 + 1);
				}
				if (num10 > 0 && array3[num8 - nx] && !array4[num8 - nx])
				{
					array4[num8 - nx] = true;
					stack.Push(num8 - nx);
				}
				if (num10 < ny - 1 && array3[num8 + nx] && !array4[num8 + nx])
				{
					array4[num8 + nx] = true;
					stack.Push(num8 + nx);
				}
			}
			if (!((double)list.Count < num6))
			{
				num7 += list.Count;
				if (list.Count > largest.Count)
				{
					largest = list;
				}
			}
		}
		return num7;
	}

	public static void Edt2D(float[] f, int nx, int ny)
	{
		int num = Math.Max(nx, ny);
		float[] array = new float[num];
		float[] array2 = new float[num];
		int[] v = new int[num];
		float[] z = new float[num + 1];
		for (int i = 0; i < nx; i++)
		{
			for (int j = 0; j < ny; j++)
			{
				array[j] = f[(long)j * (long)nx + i];
			}
			Edt1D(array, array2, ny, v, z);
			for (int k = 0; k < ny; k++)
			{
				f[(long)k * (long)nx + i] = array2[k];
			}
		}
		for (int l = 0; l < ny; l++)
		{
			for (int m = 0; m < nx; m++)
			{
				array[m] = f[(long)l * (long)nx + m];
			}
			Edt1D(array, array2, nx, v, z);
			for (int n = 0; n < nx; n++)
			{
				f[(long)l * (long)nx + n] = array2[n];
			}
		}
	}

	private static void Edt1D(float[] f, float[] d, int n, int[] v, float[] z)
	{
		int num = 0;
		v[0] = 0;
		z[0] = float.NegativeInfinity;
		z[1] = float.PositiveInfinity;
		for (int i = 1; i < n; i++)
		{
			float num2;
			for (num2 = (f[i] + (float)i * (float)i - (f[v[num]] + (float)v[num] * (float)v[num])) / (2f * (float)i - 2f * (float)v[num]); num2 <= z[num]; num2 = (f[i] + (float)i * (float)i - (f[v[num]] + (float)v[num] * (float)v[num])) / (2f * (float)i - 2f * (float)v[num]))
			{
				num--;
			}
			num++;
			v[num] = i;
			z[num] = num2;
			z[num + 1] = float.PositiveInfinity;
		}
		num = 0;
		for (int j = 0; j < n; j++)
		{
			for (; z[num + 1] < (float)j; num++)
			{
			}
			float num3 = j - v[num];
			d[j] = num3 * num3 + f[v[num]];
		}
	}
}
