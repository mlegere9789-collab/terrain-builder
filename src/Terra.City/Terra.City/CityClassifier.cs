using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.City;

/// <summary>What the classification step did.</summary>
public sealed class ClassifyReport
{
	/// <summary>"file" (classes of the file used), "self" (all points classified here), "file-ground+self" (ground of the file kept, the rest classified here).</summary>
	public string Mode = "file";

	public ClassSummary Before = new ClassSummary();

	public long Ground;

	public long Building;

	public long Vegetation;

	public long Structure;

	public long Unclassified;

	public double GroundCell;

	public List<string> Notes = new List<string>();

	public override string ToString()
	{
		return string.Format(CultureInfo.InvariantCulture, "{0}: ground {1}, building {2}, vegetation {3}, structure {4}, other {5}", Mode, Ground, Building, Vegetation, Structure, Unclassified);
	}
}

/// <summary>
/// M1.2 classification anywhere: uses the LAS classes when the file has them, and otherwise sorts the points itself into
/// ground, building, vegetation and other structures (progressive morphological ground filter, local shape of the points,
/// connected roof regions).
/// </summary>
public static class CityClassifier
{
	/// <summary>Smallest plan area a classified building region may have (sheds).</summary>
	public static bool DebugNotes;

	public const double ShedMinArea = 4.0;

	/// <summary>Smallest roof region the classification accepts as a building (the outline is refined from the points afterwards).</summary>
	public const double ClassifyMinArea = 2.0;

	/// <summary>Lowest median height of a classified building region (sheds).</summary>
	public const double ShedMinHeight = 1.8;

	public static ClassifyReport Run(CityCloud cloud, CityOptions opt, double cell, Func<bool> cancelled = null)
	{
		ClassifyReport rep = new ClassifyReport();
		ClassSummary sum = cloud.ClassCounts().Summarize();
		rep.Before = sum;
		bool useFile = opt.ClassMode == CityClassMode.UseFile || opt.ClassMode == CityClassMode.Auto && sum.Informative;
		if (useFile)
		{
			rep.Mode = "file";
			if (!sum.HasGround)
			{
				rep.Notes.Add("The file is classified but has almost no ground points: the ground is interpolated from what there is.");
			}
		}
		else
		{
			bool keepGround = opt.ClassMode == CityClassMode.Auto && sum.HasGround;
			rep.Mode = keepGround ? "file-ground+self" : "self";
			SelfClassify(cloud, opt, cell, keepGround, rep, cancelled);
		}
		long[] counts = cloud.ClassCounts();
		ClassSummary after = counts.Summarize();
		rep.Ground = counts[LasClass.Ground];
		rep.Building = counts[LasClass.Building];
		rep.Vegetation = after.Vegetation;
		rep.Structure = counts[LasClass.PermanentOverground] + counts[LasClass.BridgeDeck];
		rep.Unclassified = counts[LasClass.Unclassified] + counts[LasClass.NeverClassified];
		return rep;
	}

	/// <summary>The grid cell the city run uses for a cloud of this density: about 2.5 point spacings, between 0.25 and 2 m.</summary>
	public static double AutoCell(CityCloud cloud, double requested)
	{
		if (requested > 0.0)
		{
			return requested;
		}
		cloud.Bounds(out double x0, out double y0, out double _, out double x1, out double y1, out double _);
		double area = Math.Max(1.0, (x1 - x0) * (y1 - y0));
		double density = cloud.Count / area;
		double spacing = 1.0 / Math.Sqrt(Math.Max(1E-6, density));
		double c = 2.5 * spacing;
		c = Math.Max(0.25, Math.Min(2.0, c));
		return Math.Round(c * 20.0) / 20.0;
	}

	private static void SelfClassify(CityCloud cloud, CityOptions opt, double cell, bool keepGround, ClassifyReport rep, Func<bool> cancelled)
	{
		if (cloud.Count == 0)
		{
			return;
		}
		cloud.Bounds(out double bx0, out double by0, out double _, out double bx1, out double by1, out double _);
		double gcell = Math.Max(1.0, cell);
		rep.GroundCell = gcell;
		GridSpec gspec = GridSpec.Cover(bx0, by0, bx1, by1, gcell, 2);
		if (!keepGround)
		{
			ClassifyGround(cloud, gspec);
		}
		if (cancelled != null && cancelled())
		{
			throw new OperationCanceledException();
		}
		// ground model from the ground points, a finer grid for heights above ground
		GridSpec fspec = GridSpec.Cover(bx0, by0, bx1, by1, Math.Max(gcell, 1.0), 2);
		GroundModel gm = GroundModel.Build(cloud, fspec, (int i) => cloud.Class[i] == LasClass.Ground);
		ClassifyObjects(cloud, opt, cell, gm, rep, cancelled);
	}

	/// <summary>Progressive morphological filter (Zhang et al. 2003) on the lowest-point raster.</summary>
	private static void ClassifyGround(CityCloud c, GridSpec spec)
	{
		int cells = (int)spec.Cells;
		int nx = spec.Nx;
		int ny = spec.Ny;
		float[] low = new float[cells];
		float[] low2 = new float[cells];
		int[] cnt = new int[cells];
		for (int i = 0; i < cells; i++)
		{
			low[i] = float.MaxValue;
			low2[i] = float.MaxValue;
		}
		for (int i = 0; i < c.Count; i++)
		{
			if (c.Class[i] == LasClass.LowPoint || c.Class[i] == LasClass.HighNoise)
			{
				continue;
			}
			int ix = spec.Index(spec.Col(c.X[i]), spec.Row(c.Y[i]));
			float z = (float)c.Z[i];
			cnt[ix]++;
			if (z < low[ix])
			{
				low2[ix] = low[ix];
				low[ix] = z;
			}
			else if (z < low2[ix])
			{
				low2[ix] = z;
			}
		}
		float[] z0 = new float[cells];
		bool[] known = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			if (cnt[i] > 0)
			{
				// a single stray low return does not set the ground of a cell that has many points
				z0[i] = (cnt[i] >= 5 && low2[i] < float.MaxValue && low2[i] - low[i] > 1.0f) ? low2[i] : low[i];
				known[i] = true;
			}
		}
		float[] zOriginal = (float[])z0.Clone();
		GroundModel.FillVoids(z0, known, nx, ny, 40);
		float[] prev = z0;
		bool[] flagged = new bool[cells];
		double dh0 = 0.3;
		double slope = 0.3;
		double dhMax = 5.0;
		int maxRadius = Math.Max(2, (int)Math.Ceiling(75.0 / spec.Cell));
		int[] radii = new int[] { 1, 2, 3, 4, 6, 8, 12, 16, 24, 32, 48, 64, 96, 128, 192, 256 };
		int prevR = 0;
		foreach (int r in radii)
		{
			if (r > maxRadius && prevR >= maxRadius)
			{
				break;
			}
			int rr = Math.Min(r, maxRadius);
			float[] opened = GridFilters.Dilate(GridFilters.Erode(prev, nx, ny, rr), nx, ny, rr);
			double thr = Math.Min(dhMax, dh0 + slope * 2.0 * (rr - prevR) * spec.Cell);
			for (int i = 0; i < cells; i++)
			{
				if (prev[i] - opened[i] > thr)
				{
					flagged[i] = true;
				}
			}
			prev = opened;
			prevR = rr;
			if (r >= maxRadius)
			{
				break;
			}
		}
		// a point is ground when its cell was never flagged and it lies within the tolerance above the lowest point of the cell
		double tol = 0.25 + 0.3 * spec.Cell;
		for (int i = 0; i < c.Count; i++)
		{
			byte k = c.Class[i];
			if (LasClass.IsNoise(k))
			{
				continue;
			}
			int ix = spec.Index(spec.Col(c.X[i]), spec.Row(c.Y[i]));
			double z = c.Z[i];
			bool ground = !flagged[ix] && z <= z0[ix] + tol;
			if (!ground && !flagged[ix] && z <= zOriginal[ix] + tol)
			{
				ground = true;
			}
			c.Class[i] = ground ? LasClass.Ground : LasClass.Unclassified;
		}
	}

	private static double BilinearRaster(float[] g, GridSpec s, double x, double y)
	{
		double fx = (x - s.X0) / s.Cell - 0.5;
		double fy = (y - s.Y0) / s.Cell - 0.5;
		int c0 = (int)Math.Floor(fx);
		int r0 = (int)Math.Floor(fy);
		double tx = fx - c0;
		double ty = fy - r0;
		double A(int c, int r)
		{
			c = Math.Max(0, Math.Min(s.Nx - 1, c));
			r = Math.Max(0, Math.Min(s.Ny - 1, r));
			return g[r * s.Nx + c];
		}
		return (A(c0, r0) * (1.0 - tx) + A(c0 + 1, r0) * tx) * (1.0 - ty) + (A(c0, r0 + 1) * (1.0 - tx) + A(c0 + 1, r0 + 1) * tx) * ty;
	}

	private static void ClassifyObjects(CityCloud c, CityOptions opt, double cell, GroundModel gm, ClassifyReport rep, Func<bool> cancelled)
	{
		int n = c.Count;
		List<int> ng = new List<int>();
		double[] h = new double[n];
		for (int i = 0; i < n; i++)
		{
			byte k = c.Class[i];
			if (k == LasClass.Ground || LasClass.IsNoise(k))
			{
				continue;
			}
			h[i] = c.Z[i] - gm.ZAt(c.X[i], c.Y[i]);
			ng.Add(i);
		}
		if (ng.Count == 0)
		{
			return;
		}
		c.Bounds(out double bx0, out double by0, out double _, out double bx1, out double by1, out double _);
		double area = Math.Max(1.0, (bx1 - bx0) * (by1 - by0));
		double spacing = 1.0 / Math.Sqrt(Math.Max(1E-6, c.Count / area));
		double radius = Math.Max(0.5, Math.Min(2.0, 2.2 * spacing));
		GridSpec nspec = GridSpec.Cover(bx0, by0, bx1, by1, radius, 1);
		HashSet<int> inNg = new HashSet<int>(ng);
		PointGrid pg = new PointGrid(c, nspec, (int i) => c.Class[i] != LasClass.Ground && !LasClass.IsNoise(c.Class[i]));
		float[] sigma = new float[n];
		float[] nz = new float[n];
		float[] lin = new float[n];
		byte[] nn = new byte[n];
		int[] ngArr = ng.ToArray();
		Parallel.For(0, ngArr.Length, delegate(int t)
		{
			int i = ngArr[t];
			double sx = 0.0;
			double sy = 0.0;
			double sz = 0.0;
			int k = 0;
			pg.Radius(c, c.X[i], c.Y[i], radius, delegate(int j)
			{
				sx += c.X[j];
				sy += c.Y[j];
				sz += c.Z[j];
				k++;
			});
			if (k < 4)
			{
				sigma[i] = 1f;
				nz[i] = 1f;
				lin[i] = 0f;
				nn[i] = (byte)k;
				return;
			}
			double mx = sx / k;
			double my = sy / k;
			double mz = sz / k;
			double cxx = 0.0;
			double cxy = 0.0;
			double cxz = 0.0;
			double cyy = 0.0;
			double cyz = 0.0;
			double czz = 0.0;
			pg.Radius(c, c.X[i], c.Y[i], radius, delegate(int j)
			{
				double dx = c.X[j] - mx;
				double dy = c.Y[j] - my;
				double dz = c.Z[j] - mz;
				cxx += dx * dx;
				cxy += dx * dy;
				cxz += dx * dz;
				cyy += dy * dy;
				cyz += dy * dz;
				czz += dz * dz;
			});
			CityMath.Eigen3(cxx, cxy, cxz, cyy, cyz, czz, out double[] ev, out double[][] vec);
			double tr = Math.Max(1E-18, ev[0] + ev[1] + ev[2]);
			sigma[i] = (float)(Math.Max(0.0, ev[2]) / tr);
			nz[i] = (float)Math.Abs(vec[2][2]);
			lin[i] = (float)((ev[0] - ev[1]) / Math.Max(1E-18, ev[0]));
			nn[i] = (byte)Math.Min(255, k);
		});
		if (cancelled != null && cancelled())
		{
			throw new OperationCanceledException();
		}
		const float roofSigma = 0.02f;
		byte[] label = new byte[n];
		// 1 roof-like, 2 wall-like, 3 linear, 4 vegetation-like, 0 other
		for (int t = 0; t < ngArr.Length; t++)
		{
			int i = ngArr[t];
			if (nn[i] >= 4 && sigma[i] < roofSigma)
			{
				label[i] = (byte)(nz[i] >= 0.35f ? 1 : 2);
			}
			else if (nn[i] >= 4 && lin[i] > 0.85f && sigma[i] < 0.04f)
			{
				label[i] = 3;
			}
			else
			{
				label[i] = 4;
			}
		}
		// thin walls and fences are not planar at the scale of a single return's neighbourhood, but their points lie on a line seen from above
		PointGrid pg2 = new PointGrid(c, GridSpec.Cover(bx0, by0, bx1, by1, 1.6, 1), (int i) => c.Class[i] != LasClass.Ground && !LasClass.IsNoise(c.Class[i]));
		byte[] linePlan = new byte[n];
		Parallel.For(0, ngArr.Length, delegate(int t)
		{
			int i = ngArr[t];
			if (label[i] != 4 || h[i] < 0.5)
			{
				return;
			}
			double sx = 0.0;
			double sy = 0.0;
			int k = 0;
			pg2.Radius(c, c.X[i], c.Y[i], 1.6, delegate(int j)
			{
				sx += c.X[j];
				sy += c.Y[j];
				k++;
			});
			if (k < 12)
			{
				return;
			}
			double mx = sx / k;
			double my = sy / k;
			double cxx = 0.0;
			double cxy = 0.0;
			double cyy = 0.0;
			pg2.Radius(c, c.X[i], c.Y[i], 1.6, delegate(int j)
			{
				double dx = c.X[j] - mx;
				double dy = c.Y[j] - my;
				cxx += dx * dx;
				cxy += dx * dy;
				cyy += dy * dy;
			});
			cxx /= k;
			cxy /= k;
			cyy /= k;
			double tr = cxx + cyy;
			double det = cxx * cyy - cxy * cxy;
			double disc = Math.Sqrt(Math.Max(0.0, tr * tr / 4.0 - det));
			double l1 = tr / 2.0 + disc;
			double l2 = Math.Max(0.0, tr / 2.0 - disc);
			if (Math.Sqrt(l1) >= 0.45 && Math.Sqrt(l2) <= 0.22 * Math.Sqrt(l1))
			{
				linePlan[i] = 1;
			}
		});
		for (int t = 0; t < ngArr.Length; t++)
		{
			int i = ngArr[t];
			if (linePlan[i] == 1)
			{
				label[i] = 3;
			}
		}
		// roof regions on the working grid
		GridSpec spec = GridSpec.Cover(bx0, by0, bx1, by1, cell, 2);
		int cells = (int)spec.Cells;
		int[] roofCount = new int[cells];
		double[] roofZ = new double[cells];
		int[] allCount = new int[cells];
		int[] multi = new int[cells];
		for (int t = 0; t < ngArr.Length; t++)
		{
			int i = ngArr[t];
			if (h[i] < 0.5)
			{
				continue;
			}
			int ix = spec.Index(spec.Col(c.X[i]), spec.Row(c.Y[i]));
			allCount[ix]++;
			if (label[i] == 1)
			{
				roofCount[ix]++;
				roofZ[ix] += c.Z[i];
			}
			if (c.NumberOfReturns[i] > 1 && c.ReturnNumber[i] < c.NumberOfReturns[i])
			{
				multi[ix]++;
			}
		}
		bool[] mask = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			mask[i] = roofCount[i] > 0 && roofCount[i] * 100 >= allCount[i] * 35;
		}
		mask = Morph.Close(mask, spec.Nx, spec.Ny, 1);
		int[] comp = Morph.Label(mask, spec.Nx, spec.Ny, out int ncomp);
		double[] compArea = new double[ncomp + 1];
		long[] compPts = new long[ncomp + 1];
		long[] compRoof = new long[ncomp + 1];
		long[] compMulti = new long[ncomp + 1];
		List<double>[] compH = new List<double>[ncomp + 1];
		for (int k = 0; k <= ncomp; k++)
		{
			compH[k] = new List<double>();
		}
		for (int i = 0; i < cells; i++)
		{
			if (comp[i] > 0)
			{
				compArea[comp[i]] += spec.Cell * spec.Cell;
				compPts[comp[i]] += allCount[i];
				compRoof[comp[i]] += roofCount[i];
				compMulti[comp[i]] += multi[i];
			}
		}
		for (int t = 0; t < ngArr.Length; t++)
		{
			int i = ngArr[t];
			if (label[i] != 1 || h[i] < 0.5)
			{
				continue;
			}
			int col = spec.Col(c.X[i]);
			int row = spec.Row(c.Y[i]);
			if (!spec.In(col, row))
			{
				continue;
			}
			int cp = comp[spec.Index(col, row)];
			if (cp > 0 && compH[cp].Count < 4096)
			{
				compH[cp].Add(h[i]);
			}
		}
		bool[] accepted = new bool[ncomp + 1];
		bool[] thin = new bool[ncomp + 1];
		List<Pt>[] centres = new List<Pt>[ncomp + 1];
		for (int k = 0; k <= ncomp; k++)
		{
			centres[k] = new List<Pt>();
		}
		for (int i = 0; i < cells; i++)
		{
			if (comp[i] > 0)
			{
				int r = i / spec.Nx;
				int cc = i - r * spec.Nx;
				centres[comp[i]].Add(new Pt(spec.CenterX(cc), spec.CenterY(r)));
			}
		}
		for (int k = 1; k <= ncomp; k++)
		{
			double medH = CityMath.Median(compH[k]);
			double roofFrac = compPts[k] == 0L ? 0.0 : (double)compRoof[k] / compPts[k];
			double multiFrac = compPts[k] == 0L ? 0.0 : (double)compMulti[k] / compPts[k];
			bool ok = compArea[k] >= ClassifyMinArea && medH >= ShedMinHeight && roofFrac >= 0.5 && multiFrac <= 0.35;
			// the top of a wall is a long thin level strip: that is a structure, not a roof
			OrientedRect rr = Poly.MinAreaRect(centres[k]);
			if (compArea[k] >= ClassifyMinArea && medH >= 0.6 && rr.Width + spec.Cell < 1.5 && rr.Length >= 3.0)
			{
				thin[k] = true;
				ok = false;
			}
			accepted[k] = ok;
			if (DebugNotes && compArea[k] < 40.0)
			{
				rep.Notes.Add("comp " + k.ToString(CultureInfo.InvariantCulture) + " area " + compArea[k].ToString("F1", CultureInfo.InvariantCulture) + " medH " + medH.ToString("F1", CultureInfo.InvariantCulture) + " roofFrac " + roofFrac.ToString("F2", CultureInfo.InvariantCulture) + " multi " + multiFrac.ToString("F2", CultureInfo.InvariantCulture) + " ok " + ok + " thin " + thin[k] + " at " + centres[k][0].ToString());
			}
		}
		// mark building cells (dilated by one cell for facade points)
		bool[] bcell = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			bcell[i] = comp[i] > 0 && accepted[comp[i]];
		}
		bool[] bnear = Morph.Dilate(bcell, spec.Nx, spec.Ny, Math.Max(1, (int)Math.Ceiling(1.0 / spec.Cell)));
		List<int> candidates = new List<int>();
		for (int t = 0; t < ngArr.Length; t++)
		{
			int i = ngArr[t];
			int col = spec.Col(c.X[i]);
			int row = spec.Row(c.Y[i]);
			bool inB = spec.In(col, row) && bcell[spec.Index(col, row)];
			bool nearB = spec.In(col, row) && bnear[spec.Index(col, row)];
			byte cls;
			if (h[i] <= 0.3)
			{
				cls = LasClass.Ground;
			}
			else if (label[i] == 1 && nearB && h[i] >= 0.5)
			{
				cls = LasClass.Building;
			}
			else if (label[i] == 4 && inB && h[i] >= 0.5 && roofCount[spec.Index(col, row)] > 0 && Math.Abs(c.Z[i] - roofZ[spec.Index(col, row)] / roofCount[spec.Index(col, row)]) <= 0.3)
			{
				// a return that the small neighbourhood could not call planar but that lies in the roof's own level
				cls = LasClass.Building;
			}
			else if (label[i] == 2 && nearB && h[i] >= 0.5)
			{
				cls = LasClass.Building;
			}
			else if (label[i] == 1 && spec.In(col, row) && comp[spec.Index(col, row)] > 0 && thin[comp[spec.Index(col, row)]] && h[i] >= 0.5)
			{
				cls = LasClass.PermanentOverground;
				candidates.Add(i);
			}
			else if (label[i] == 2 || label[i] == 3)
			{
				cls = (h[i] >= 0.5) ? LasClass.PermanentOverground : LasClass.Unclassified;
				if (cls == LasClass.PermanentOverground)
				{
					candidates.Add(i);
				}
			}
			else if (label[i] == 4)
			{
				cls = (h[i] < 0.5) ? LasClass.LowVegetation : ((h[i] < 2.0) ? LasClass.MediumVegetation : LasClass.HighVegetation);
				if (nn[i] < 4 && h[i] >= 0.5)
				{
					// a point with no neighbours: a stray return, not a plant
					cls = LasClass.Unclassified;
				}
			}
			else
			{
				cls = LasClass.Unclassified;
			}
			c.Class[i] = cls;
		}
		KeepLinearStructures(c, candidates, h);
	}

	/// <summary>
	/// Wall and fence candidates stay "structure" only where they form a long thin group; a compact group of such points is a plant
	/// (the edge of a crown looks like a plane or a line when seen in a small neighbourhood).
	/// </summary>
	private static void KeepLinearStructures(CityCloud c, List<int> candidates, double[] h)
	{
		if (candidates.Count == 0)
		{
			return;
		}
		double x0 = double.MaxValue;
		double y0 = double.MaxValue;
		double x1 = double.MinValue;
		double y1 = double.MinValue;
		foreach (int i in candidates)
		{
			x0 = Math.Min(x0, c.X[i]);
			x1 = Math.Max(x1, c.X[i]);
			y0 = Math.Min(y0, c.Y[i]);
			y1 = Math.Max(y1, c.Y[i]);
		}
		GridSpec ls = GridSpec.Cover(x0, y0, x1, y1, 1.5, 1);
		HashSet<int> cand = new HashSet<int>(candidates);
		PointGrid pg = new PointGrid(c, ls, (int i) => cand.Contains(i));
		int cells = (int)ls.Cells;
		bool[] mask = new bool[cells];
		for (int i = 0; i < cells; i++)
		{
			mask[i] = pg.Start[i + 1] > pg.Start[i];
		}
		int[] lab = Morph.Label(mask, ls.Nx, ls.Ny, out int n);
		List<int>[] groups = new List<int>[n + 1];
		for (int k = 0; k <= n; k++)
		{
			groups[k] = new List<int>();
		}
		for (int i = 0; i < cells; i++)
		{
			if (lab[i] > 0)
			{
				for (int k = pg.Start[i]; k < pg.Start[i + 1]; k++)
				{
					groups[lab[i]].Add(pg.Order[k]);
				}
			}
		}
		for (int k = 1; k <= n; k++)
		{
			List<int> g = groups[k];
			bool keep = false;
			if (g.Count >= 12)
			{
				List<Pt> xy = g.Select((int i) => new Pt(c.X[i], c.Y[i])).ToList();
				OrientedRect r = Poly.MinAreaRect(xy);
				keep = r.Length >= 3.0 && r.Length / Math.Max(0.3, r.Width) >= 4.0;
			}
			if (!keep)
			{
				foreach (int i in g)
				{
					c.Class[i] = h[i] < 0.5 ? LasClass.LowVegetation : (h[i] < 2.0 ? LasClass.MediumVegetation : LasClass.Unclassified);
				}
			}
		}
	}
}

/// <summary>Binary raster morphology and connected components.</summary>
public static class Morph
{
	public static bool[] Dilate(bool[] m, int nx, int ny, int r)
	{
		float[] f = new float[m.Length];
		for (int i = 0; i < m.Length; i++)
		{
			f[i] = m[i] ? 1f : 0f;
		}
		float[] d = GridFilters.Dilate(f, nx, ny, r);
		bool[] o = new bool[m.Length];
		for (int i = 0; i < m.Length; i++)
		{
			o[i] = d[i] > 0.5f;
		}
		return o;
	}

	public static bool[] Erode(bool[] m, int nx, int ny, int r)
	{
		float[] f = new float[m.Length];
		for (int i = 0; i < m.Length; i++)
		{
			f[i] = m[i] ? 1f : 0f;
		}
		float[] d = GridFilters.Erode(f, nx, ny, r);
		bool[] o = new bool[m.Length];
		for (int i = 0; i < m.Length; i++)
		{
			o[i] = d[i] > 0.5f;
		}
		return o;
	}

	public static bool[] Close(bool[] m, int nx, int ny, int r)
	{
		return Erode(Dilate(m, nx, ny, r), nx, ny, r);
	}

	public static bool[] Open(bool[] m, int nx, int ny, int r)
	{
		return Dilate(Erode(m, nx, ny, r), nx, ny, r);
	}

	/// <summary>Connected components (8-neighbourhood); labels 1..n, 0 = background.</summary>
	public static int[] Label(bool[] m, int nx, int ny, out int n)
	{
		return Label(m, nx, ny, out n, null);
	}

	/// <summary>Connected components where two neighbouring cells connect only if <paramref name="link"/> allows it.</summary>
	public static int[] Label(bool[] m, int nx, int ny, out int n, Func<int, int, bool> link, bool eight = true)
	{
		int[] lab = new int[m.Length];
		n = 0;
		Stack<int> st = new Stack<int>();
		for (int s = 0; s < m.Length; s++)
		{
			if (!m[s] || lab[s] != 0)
			{
				continue;
			}
			n++;
			lab[s] = n;
			st.Push(s);
			while (st.Count > 0)
			{
				int p = st.Pop();
				int pr = p / nx;
				int pc = p - pr * nx;
				for (int dr = -1; dr <= 1; dr++)
				{
					for (int dc = -1; dc <= 1; dc++)
					{
						if (dr == 0 && dc == 0 || !eight && dr != 0 && dc != 0)
						{
							continue;
						}
						int rr = pr + dr;
						int cc = pc + dc;
						if (rr < 0 || cc < 0 || rr >= ny || cc >= nx)
						{
							continue;
						}
						int q = rr * nx + cc;
						if (m[q] && lab[q] == 0 && (link == null || link(p, q)))
						{
							lab[q] = n;
							st.Push(q);
						}
					}
				}
			}
		}
		return lab;
	}

	/// <summary>Fills background regions of the mask that are not connected to the border and are no bigger than <paramref name="maxHoleCells"/> cells.</summary>
	public static bool[] FillHoles(bool[] m, int nx, int ny, int maxHoleCells)
	{
		bool[] inv = new bool[m.Length];
		for (int i = 0; i < m.Length; i++)
		{
			inv[i] = !m[i];
		}
		int[] lab = Label(inv, nx, ny, out int n);
		int[] size = new int[n + 1];
		bool[] border = new bool[n + 1];
		for (int i = 0; i < m.Length; i++)
		{
			if (lab[i] > 0)
			{
				size[lab[i]]++;
				int r = i / nx;
				int c = i - r * nx;
				if (r == 0 || c == 0 || r == ny - 1 || c == nx - 1)
				{
					border[lab[i]] = true;
				}
			}
		}
		bool[] o = (bool[])m.Clone();
		for (int i = 0; i < m.Length; i++)
		{
			if (lab[i] > 0 && !border[lab[i]] && size[lab[i]] <= maxHoleCells)
			{
				o[i] = true;
			}
		}
		return o;
	}

	/// <summary>Connected components with the 4-neighbourhood (used for background regions).</summary>
	public static int[] LabelFour(bool[] m, int nx, int ny, out int n)
	{
		int[] lab = new int[m.Length];
		n = 0;
		Stack<int> st = new Stack<int>();
		for (int s = 0; s < m.Length; s++)
		{
			if (!m[s] || lab[s] != 0)
			{
				continue;
			}
			n++;
			lab[s] = n;
			st.Push(s);
			while (st.Count > 0)
			{
				int p = st.Pop();
				int pr = p / nx;
				int pc = p - pr * nx;
				for (int k = 0; k < 4; k++)
				{
					int rr = pr + (k == 0 ? -1 : (k == 1 ? 1 : 0));
					int cc = pc + (k == 2 ? -1 : (k == 3 ? 1 : 0));
					if (rr < 0 || cc < 0 || rr >= ny || cc >= nx)
					{
						continue;
					}
					int q = rr * nx + cc;
					if (m[q] && lab[q] == 0)
					{
						lab[q] = n;
						st.Push(q);
					}
				}
			}
		}
		return lab;
	}
}
