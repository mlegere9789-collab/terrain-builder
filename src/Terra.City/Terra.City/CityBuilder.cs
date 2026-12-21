using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Terra.Core;

namespace Terra.City;

/// <summary>A step of the build, reported on the calling thread.</summary>
public sealed class CityProgress
{
	public string Step { get; }

	public int Done { get; }

	public int Total { get; }

	public CityProgress(string step, int done, int total)
	{
		Step = step;
		Done = done;
		Total = total;
	}
}

/// <summary>What a city build needs.</summary>
public sealed class CityRequest
{
	public CityCloud Cloud { get; set; }

	public CityOptions Options { get; set; } = new CityOptions();

	public string Name { get; set; } = "City";

	public string Credit { get; set; } = "";

	public string Licence { get; set; } = "";

	/// <summary>Outlines known from elsewhere (a cadastre, a map): when set, buildings are made from these outlines instead of from the clustering.</summary>
	public IList<Polygon> GivenFootprints { get; set; }

	/// <summary>Called on the calling thread between steps; throw OperationCanceledException from it (or set <see cref="Cancelled"/>) to stop.</summary>
	public Action<CityProgress> Progress { get; set; }

	public Func<bool> Cancelled { get; set; }
}

/// <summary>The summary of a run, in numbers.</summary>
public sealed class CityReport
{
	public int Buildings;

	public int Sheds;

	public int Towers;

	public int Walls;

	public int Fences;

	public int Bridges;

	public long Points;

	public double CellSize;

	public double PointsPerM2;

	public double AreaM2;

	public string ClassMode = "";

	public Dictionary<RoofType, int> Roofs = new Dictionary<RoofType, int>();

	public int Lod1Fallbacks;

	public double MeanCoverage;

	public double TotalFootprintArea;

	public double TotalVolume;

	public string Hash = "";

	public int Objects => Buildings + Sheds + Towers + Walls + Fences + Bridges;
}

/// <summary>The outcome of <see cref="CityBuilder.Build"/>.</summary>
public sealed class CityResult
{
	public CityModel Model { get; set; }

	public CityReport Report { get; set; }

	public ClassifyReport Classes { get; set; }

	public List<Msg> Messages { get; } = new List<Msg>();

	/// <summary>Number of objects whose roof was fitted in this run (the others were taken over unchanged).</summary>
	public int Processed { get; set; }

	public GroundModel Ground { get; set; }

	/// <summary>After an update: unchanged, changed, added, removed.</summary>
	public int[] UpdateCounts { get; set; }
}

/// <summary>M1: finds and models the buildings and other structures of a LiDAR point cloud.</summary>
public static class CityBuilder
{
	/// <summary>A building smaller than this and lower than <see cref="ShedMaxHeight"/> is a shed.</summary>
	public const double ShedMaxArea = 25.0;

	public const double ShedMaxHeight = 3.6;

	public static CityResult Build(CityRequest req)
	{
		return Run(req, null);
	}

	/// <summary>
	/// Re-runs the city on new data and changes only what changed: a building whose points and settings are the same keeps its geometry;
	/// a new or changed one is made again; an object you edited or locked is kept (with the option on).
	/// </summary>
	public static CityResult Update(CityRequest req, CityModel previous)
	{
		if (previous == null)
		{
			throw new ArgumentNullException("previous");
		}
		return Run(req, previous);
	}

	private static CityResult Run(CityRequest req, CityModel previous)
	{
		if (req.Cloud == null || req.Cloud.Count == 0)
		{
			throw new TerraException(CityMessages.NoPoints());
		}
		CityOptions opt = req.Options ?? new CityOptions();
		CityCloud c = req.Cloud;
		if (previous != null)
		{
			c.Rebase(previous.OriginX, previous.OriginY, previous.OriginZ);
		}
		CityResult res = new CityResult();
		Action<string, int, int> step = delegate(string s, int d, int t)
		{
			req.Progress?.Invoke(new CityProgress(s, d, t));
			if (req.Cancelled != null && req.Cancelled())
			{
				throw new OperationCanceledException();
			}
		};
		step("city.step.prepare", 0, 6);
		c.Bounds(out double x0, out double y0, out double _, out double x1, out double y1, out double _);
		double area = Math.Max(1.0, (x1 - x0) * (y1 - y0));
		double cell = CityClassifier.AutoCell(c, opt.CellSize);
		CityReport rep = new CityReport
		{
			Points = c.Count,
			CellSize = cell,
			AreaM2 = area,
			PointsPerM2 = c.Count / area
		};
		step("city.step.classify", 1, 6);
		ClassifyReport cr = CityClassifier.Run(c, opt, cell, req.Cancelled);
		res.Classes = cr;
		rep.ClassMode = cr.Mode;
		if (cr.Mode == "self")
		{
			res.Messages.Add(CityMessages.SelfClassified(cr.ToString()));
		}
		else if (cr.Mode == "file-ground+self")
		{
			res.Messages.Add(CityMessages.GroundOnlyFile(cr.ToString()));
		}
		step("city.step.ground", 2, 6);
		GridSpec spec = GridSpec.Cover(x0, y0, x1, y1, cell, 2);
		GroundModel gm = GroundModel.Build(c, spec, (int i) => LasClass.IsGroundLike(c.Class[i]));
		res.Ground = gm;
		if (gm.Empty)
		{
			res.Messages.Add(CityMessages.NoGround(gm.Fallback));
		}
		step("city.step.blocks", 3, 6);
		List<BuildingBlock> blocks = FindBlocks(req, opt, c, spec, gm, cell);
		step("city.step.roofs", 4, 6);
		CityModel model = new CityModel
		{
			Name = req.Name,
			Crs = c.Crs,
			VerticalCrs = c.VerticalCrs,
			HorizontalToMetre = c.HorizontalToMetre,
			VerticalToMetre = c.VerticalToMetre,
			OriginX = c.OriginX,
			OriginY = c.OriginY,
			OriginZ = c.OriginZ,
			Credit = req.Credit,
			Licence = req.Licence
		};
		if (previous == null)
		{
			List<CityObject> buildings = BuildObjects(c, blocks, gm, opt, cell, req, step);
			res.Processed = buildings.Count;
			model.Objects.AddRange(buildings);
			step("city.step.structures", 5, 6);
			List<CityObject> others = StructureFinder.Find(c, spec, gm, opt, cell, blocks, req.Cancelled);
			res.Processed += others.Count;
			model.Objects.AddRange(others);
		}
		else
		{
			UpdateObjects(c, spec, gm, opt, cell, blocks, previous, model, res, req, step);
		}
		AssignIds(model);
		FinishReport(model, rep, res, opt);
		res.Model = model;
		res.Report = rep;
		step("city.step.done", 6, 6);
		return res;
	}

	private static List<BuildingBlock> FindBlocks(CityRequest req, CityOptions opt, CityCloud c, GridSpec spec, GroundModel gm, double cell)
	{
		BlockFinderOptions bo = new BlockFinderOptions
		{
			Cell = cell,
			MinArea = opt.DetectSheds ? CityClassifier.ShedMinArea : opt.MinArea,
			MinHeight = opt.DetectSheds ? CityClassifier.ShedMinHeight : opt.MinHeight,
			Regularize = opt.RegularizeFootprints,
			SquareAngle = opt.SquareAngle
		};
		if (req.GivenFootprints != null && req.GivenFootprints.Count > 0)
		{
			return BlocksFromFootprints(c, spec, gm, req.GivenFootprints, bo);
		}
		List<BuildingBlock> found = BlockFinder.Find(c, spec, gm, (int i) => c.Class[i] == LasClass.Building, bo, req.Cancelled);
		BlockFinder.RefineSmall(c, spec, found, ShedMaxArea * 1.6, bo);
		return found;
	}

	/// <summary>Blocks from outlines known elsewhere: the points of class building inside each outline.</summary>
	public static List<BuildingBlock> BlocksFromFootprints(CityCloud c, GridSpec spec, GroundModel gm, IList<Polygon> given, BlockFinderOptions bo)
	{
		PointGrid pg = new PointGrid(c, spec, (int i) => c.Class[i] == LasClass.Building);
		List<BuildingBlock> res = new List<BuildingBlock>();
		foreach (Polygon g0 in given)
		{
			Polygon g = g0.Clone();
			g.Normalize();
			if (g.Outer.Length < 3 || g.Area < 1.0)
			{
				continue;
			}
			g.Bounds(out double bx0, out double by0, out double bx1, out double by1);
			List<int> mine = new List<int>();
			int c0 = Math.Max(0, spec.Col(bx0 - 0.3));
			int c1 = Math.Min(spec.Nx - 1, spec.Col(bx1 + 0.3));
			int r0 = Math.Max(0, spec.Row(by0 - 0.3));
			int r1 = Math.Min(spec.Ny - 1, spec.Row(by1 + 0.3));
			for (int r = r0; r <= r1; r++)
			{
				for (int col = c0; col <= c1; col++)
				{
					int ix = spec.Index(col, r);
					for (int k = pg.Start[ix]; k < pg.Start[ix + 1]; k++)
					{
						int p = pg.Order[k];
						if (g.Contains(c.X[p], c.Y[p]) || Poly.DistToRing(new Pt(c.X[p], c.Y[p]), g.Outer) < 0.3)
						{
							mine.Add(p);
						}
					}
				}
			}
			if (mine.Count < 6)
			{
				continue;
			}
			List<double> hs = mine.Select((int p) => c.Z[p] - gm.ZAt(c.X[p], c.Y[p])).ToList();
			double med = CityMath.Percentile(hs, 0.75);
			if (med < bo.MinHeight)
			{
				continue;
			}
			res.Add(new BuildingBlock
			{
				Footprint = g,
				CellOutline = g,
				Points = mine.ToArray(),
				MedianHeight = med,
				MaxHeight = hs.Max(),
				CellCount = (int)(g.Area / (spec.Cell * spec.Cell))
			});
		}
		res = res.OrderBy((BuildingBlock b) => Math.Round(b.Footprint.Centroid.Y, 3)).ThenBy((BuildingBlock b) => Math.Round(b.Footprint.Centroid.X, 3)).ToList();
		for (int i = 0; i < res.Count; i++)
		{
			res[i].Index = i;
		}
		return res;
	}

	private static List<CityObject> BuildObjects(CityCloud c, List<BuildingBlock> blocks, GroundModel gm, CityOptions opt, double cell, CityRequest req, Action<string, int, int> step)
	{
		CityObject[] made = new CityObject[blocks.Count];
		int threads = opt.Threads > 0 ? opt.Threads : Math.Max(1, Environment.ProcessorCount);
		ParallelOptions po = new ParallelOptions { MaxDegreeOfParallelism = threads };
		int batch = Math.Max(1, threads * 4);
		string optHash = OptionsHash(opt, cell);
		for (int start = 0; start < blocks.Count; start += batch)
		{
			int s0 = start;
			int s1 = Math.Min(blocks.Count, start + batch);
			Parallel.For(s0, s1, po, delegate(int k)
			{
				made[k] = MakeObject(c, blocks[k], gm, opt, cell, optHash);
			});
			step("city.step.roofs", Math.Min(blocks.Count, s1), Math.Max(1, blocks.Count));
		}
		return made.Where((CityObject o) => o != null).ToList();
	}

	/// <summary>Makes the object of one block (roof, base, kind). Returns null when the block is not a building.</summary>
	public static CityObject MakeObject(CityCloud c, BuildingBlock b, GroundModel gm, CityOptions opt, double cell, string optHash)
	{
		Polygon fp = b.Footprint;
		RoofFit fit = RoofFitter.FitAnchored(c, fp, b.Points, opt, opt.Seed + b.Index * 7919);
		double baseZ = BaseHeight(fp, gm, opt.BaseMode);
		RoofSpec roof = fit.Roof;
		double top = roof.ZAt(fp.Centroid.X, fp.Centroid.Y);
		CityObject o = new CityObject
		{
			Kind = CityKind.Building,
			Footprint = fp,
			BaseZ = baseZ,
			Roof = roof,
			Lod = (opt.Lod == CityLod.Lod2 && roof.Type != RoofType.Complex) ? 2 : 1,
			PointCount = b.Points.Length,
			Confidence = Math.Max(0.0, Math.Min(1.0, roof.Type == RoofType.Complex ? 0.5 : (roof.Coverage > 0.0 ? roof.Coverage : 1.0)))
		};
		_ = top;
		double height = o.TopZ - baseZ;
		OrientedRect mr = Poly.MinAreaRect(fp.Outer);
		double shortSide = Math.Min(mr.Length, mr.Width);
		double area = fp.Area;
		if (opt.DetectBridges && roof.Planes.Count == 1 && StructureFinder.LooksLikeBridge(fp, roof, gm))
		{
			double lowest = double.MaxValue;
			foreach (Pt v in fp.Outer)
			{
				lowest = Math.Min(lowest, roof.ZAt(v.X, v.Y));
			}
			o.Kind = CityKind.Bridge;
			o.BaseZ = lowest - StructureFinder.DeckThickness;
			o.Lod = 1;
			o.Attributes["deckThickness"] = StructureFinder.DeckThickness.ToString("R", CultureInfo.InvariantCulture);
			o.Fingerprint = Fingerprint(c, b.Points, optHash + "|" + baseZ.ToString("F3", CultureInfo.InvariantCulture));
			return o;
		}
		if (opt.DetectTowers && height >= 10.0 && shortSide <= 8.0 && height / Math.Max(0.5, shortSide) >= 2.5)
		{
			o.Kind = CityKind.Tower;
			roof = RoofSpec.Flat(fit.Lod1Z);
			o.Roof = roof;
			o.Lod = 1;
		}
		else if (area < opt.MinArea || area < ShedMaxArea && height < ShedMaxHeight)
		{
			if (!opt.DetectSheds)
			{
				return null;
			}
			o.Kind = CityKind.Shed;
		}
		else if (height < opt.MinHeight)
		{
			return null;
		}
		if (roof.Type == RoofType.Complex)
		{
			o.Warnings.Add("roof:" + fit.Note);
		}
		if (fit.Detail.Length > 0)
		{
			o.Attributes["facets"] = fit.Detail;
		}
		o.Fingerprint = Fingerprint(c, b.Points, optHash + "|" + baseZ.ToString("F3", CultureInfo.InvariantCulture));
		o.Attributes["roof"] = o.Roof.Type.ToString();
		return o;
	}

	public static double BaseHeight(Polygon fp, GroundModel gm, CityBaseMode mode)
	{
		List<double> zs = new List<double>();
		foreach (Pt[] ring in fp.Rings())
		{
			int n = ring.Length;
			for (int i = 0; i < n; i++)
			{
				Pt a = ring[i];
				Pt b = ring[(i + 1) % n];
				int m = Math.Max(1, (int)Math.Ceiling(a.Dist(b) / 1.0));
				for (int k = 0; k < m; k++)
				{
					double t = (double)k / m;
					zs.Add(gm.ZAt(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
				}
			}
		}
		if (zs.Count == 0)
		{
			return 0.0;
		}
		return mode == CityBaseMode.Median ? CityMath.Median(zs) : zs.Min();
	}

	/// <summary>A hash of the settings that change a building's geometry.</summary>
	public static string OptionsHash(CityOptions o, double cell)
	{
		string s = string.Join("|", new string[]
		{
			((int)o.Lod).ToString(CultureInfo.InvariantCulture),
			o.RegularizeFootprints ? "1" : "0",
			o.SquareAngle.ToString("R", CultureInfo.InvariantCulture),
			o.PlaneTolerance.ToString("R", CultureInfo.InvariantCulture),
			o.MinPlaneArea.ToString("R", CultureInfo.InvariantCulture),
			o.FlatSlope.ToString("R", CultureInfo.InvariantCulture),
			o.MergeAngle.ToString("R", CultureInfo.InvariantCulture),
			((int)o.BaseMode).ToString(CultureInfo.InvariantCulture),
			o.MinArea.ToString("R", CultureInfo.InvariantCulture),
			o.MinHeight.ToString("R", CultureInfo.InvariantCulture),
			o.DetectSheds ? "1" : "0",
			o.DetectTowers ? "1" : "0",
			o.Seed.ToString(CultureInfo.InvariantCulture),
			cell.ToString("R", CultureInfo.InvariantCulture)
		});
		return Hex(Sha(Encoding.UTF8.GetBytes(s)), 8);
	}

	/// <summary>A hash of the points of an object (world coordinates to the millimetre, order independent) and the settings.</summary>
	public static string Fingerprint(CityCloud c, IList<int> pts, string optHash)
	{
		long[] keys = new long[pts.Count * 3];
		List<(long, long, long)> q = new List<(long, long, long)>(pts.Count);
		foreach (int i in pts)
		{
			q.Add(((long)Math.Round((c.X[i] + c.OriginX) * 1000.0), (long)Math.Round((c.Y[i] + c.OriginY) * 1000.0), (long)Math.Round((c.Z[i] + c.OriginZ) * 1000.0)));
		}
		q.Sort();
		using (SHA256 sha = SHA256.Create())
		{
			byte[] head = Encoding.UTF8.GetBytes(optHash);
			sha.TransformBlock(head, 0, head.Length, null, 0);
			byte[] buf = new byte[24];
			foreach ((long, long, long) t in q)
			{
				BitConverter.GetBytes(t.Item1).CopyTo(buf, 0);
				BitConverter.GetBytes(t.Item2).CopyTo(buf, 8);
				BitConverter.GetBytes(t.Item3).CopyTo(buf, 16);
				sha.TransformBlock(buf, 0, 24, null, 0);
			}
			sha.TransformFinalBlock(new byte[0], 0, 0);
			_ = keys;
			return Hex(sha.Hash, 12);
		}
	}

	private static byte[] Sha(byte[] b)
	{
		using (SHA256 sha = SHA256.Create())
		{
			return sha.ComputeHash(b);
		}
	}

	internal static string Hex(byte[] h, int n)
	{
		StringBuilder sb = new StringBuilder();
		for (int i = 0; i < Math.Min(n, h.Length); i++)
		{
			sb.Append(h[i].ToString("x2", CultureInfo.InvariantCulture));
		}
		return sb.ToString();
	}


	/// <summary>The update path: matches the fresh blocks and structures with the previous objects and regenerates only what changed.</summary>
	private static void UpdateObjects(CityCloud c, GridSpec spec, GroundModel gm, CityOptions opt, double cell, List<BuildingBlock> blocks, CityModel previous, CityModel model, CityResult res, CityRequest req, Action<string, int, int> step)
	{
		string optHash = OptionsHash(opt, cell);
		HashSet<string> used = new HashSet<string>(StringComparer.Ordinal);
		List<CityObject> kept = new List<CityObject>();
		int unchanged = 0;
		int changed = 0;
		int added = 0;
		int keptEdited = 0;
		// blocks: decide per block
		List<(BuildingBlock block, CityObject match, string fp)> work = new List<(BuildingBlock, CityObject, string)>();
		foreach (BuildingBlock b in blocks)
		{
			double baseZ = BaseHeight(b.Footprint, gm, opt.BaseMode);
			string fp = Fingerprint(c, b.Points, optHash + "|" + baseZ.ToString("F3", CultureInfo.InvariantCulture));
			CityObject match = FindMatch(previous, used, b.Footprint, k => k == CityKind.Building || k == CityKind.Shed || k == CityKind.Tower || k == CityKind.Bridge);
			if (match != null)
			{
				used.Add(match.Id);
			}
			work.Add((b, match, fp));
		}
		List<(BuildingBlock block, CityObject match, string fp)> todo = work.Where(((BuildingBlock block, CityObject match, string fp) w) => w.match == null || w.match.Fingerprint != w.fp).ToList();
		CityObject[] fresh = new CityObject[todo.Count];
		int threads = opt.Threads > 0 ? opt.Threads : Math.Max(1, Environment.ProcessorCount);
		System.Threading.Tasks.Parallel.For(0, todo.Count, new ParallelOptions { MaxDegreeOfParallelism = threads }, delegate(int k)
		{
			fresh[k] = MakeObject(c, todo[k].block, gm, opt, cell, optHash);
		});
		step("city.step.roofs", 5, 6);
		Dictionary<BuildingBlock, CityObject> made = new Dictionary<BuildingBlock, CityObject>();
		for (int k = 0; k < todo.Count; k++)
		{
			made[todo[k].block] = fresh[k];
		}
		foreach ((BuildingBlock block, CityObject match, string fp) w in work)
		{
			if (w.match != null && w.match.Fingerprint == w.fp)
			{
				kept.Add(w.match.Clone());
				unchanged++;
				continue;
			}
			CityObject f = made[w.block];
			if (w.match == null)
			{
				if (f != null)
				{
					kept.Add(f);
					added++;
				}
				continue;
			}
			if (w.match.Locked || opt.KeepEdits && w.match.Edited)
			{
				CityObject k = w.match.Clone();
				k.Warnings.Add("stale: the data changed but your edit was kept");
				kept.Add(k);
				keptEdited++;
				continue;
			}
			if (f == null)
			{
				used.Remove(w.match.Id);
				continue;
			}
			f.Id = w.match.Id;
			f.Name = w.match.Name;
			kept.Add(f);
			changed++;
		}
		res.Processed = todo.Count(((BuildingBlock block, CityObject match, string fp) w) => made[w.block] != null);
		// structures
		step("city.step.structures", 5, 6);
		List<CityObject> others = StructureFinder.Find(c, spec, gm, opt, cell, blocks, req.Cancelled);
		foreach (CityObject o in others)
		{
			CityObject match = FindMatch(previous, used, o.Footprint, k => k == o.Kind);
			if (match != null)
			{
				used.Add(match.Id);
				if (match.Fingerprint == o.Fingerprint)
				{
					kept.Add(match.Clone());
					unchanged++;
				}
				else if (match.Locked || opt.KeepEdits && match.Edited)
				{
					CityObject k = match.Clone();
					k.Warnings.Add("stale: the data changed but your edit was kept");
					kept.Add(k);
					keptEdited++;
				}
				else
				{
					o.Id = match.Id;
					o.Name = match.Name;
					kept.Add(o);
					changed++;
					res.Processed++;
				}
			}
			else
			{
				kept.Add(o);
				added++;
				res.Processed++;
			}
		}
		// previous objects that were not matched: removed, unless the user edited or locked them
		int orphans = 0;
		int removed = 0;
		foreach (CityObject o in previous.Objects)
		{
			if (used.Contains(o.Id))
			{
				continue;
			}
			if (o.Locked || opt.KeepEdits && o.Edited)
			{
				CityObject k = o.Clone();
				k.Warnings.Add("orphan: no longer found in the new data");
				kept.Add(k);
				orphans++;
			}
			else
			{
				removed++;
			}
		}
		model.Objects.AddRange(kept);
		res.Messages.Add(CityMessages.Updated(unchanged, changed, added, removed));
		if (keptEdited > 0)
		{
			res.Messages.Add(CityMessages.EditsKept(keptEdited));
		}
		if (orphans > 0)
		{
			res.Messages.Add(CityMessages.EditedOrphans(orphans));
		}
		res.UpdateCounts = new int[4] { unchanged, changed, added, removed };
	}

	/// <summary>The unmatched previous object whose outline overlaps the given outline most (by centre containment, then nearest centre).</summary>
	private static CityObject FindMatch(CityModel previous, HashSet<string> used, Polygon fp, Func<CityKind, bool> kindOk)
	{
		Pt c = fp.Centroid;
		CityObject best = null;
		double bestD = double.MaxValue;
		foreach (CityObject o in previous.Objects)
		{
			if (used.Contains(o.Id) || !kindOk(o.Kind) || o.Footprint == null || o.Footprint.Outer.Length < 3)
			{
				continue;
			}
			Pt oc = o.Footprint.Centroid;
			bool overlap = o.Footprint.Contains(c.X, c.Y) || fp.Contains(oc.X, oc.Y);
			if (!overlap)
			{
				continue;
			}
			double d = c.Dist(oc);
			if (d < bestD)
			{
				bestD = d;
				best = o;
			}
		}
		return best;
	}

	/// <summary>Gives every object a stable id: kind prefix and a running number in south-to-north, west-to-east order.</summary>
	public static void AssignIds(CityModel model)
	{
		List<CityObject> ordered = model.Objects.OrderBy((CityObject o) => (int)o.Kind).ThenBy((CityObject o) => Math.Round(Centre(o).Y, 2)).ThenBy((CityObject o) => Math.Round(Centre(o).X, 2)).ToList();
		model.Objects.Clear();
		Dictionary<CityKind, int> n = new Dictionary<CityKind, int>();
		foreach (CityObject o in ordered)
		{
			if (string.IsNullOrEmpty(o.Id))
			{
				int k = n.TryGetValue(o.Kind, out int v) ? v + 1 : 1;
				n[o.Kind] = k;
				string id = CityModel.IdPrefix(o.Kind) + k.ToString("D4", CultureInfo.InvariantCulture);
				while (ordered.Any((CityObject q) => q.Id == id))
				{
					k++;
					n[o.Kind] = k;
					id = CityModel.IdPrefix(o.Kind) + k.ToString("D4", CultureInfo.InvariantCulture);
				}
				o.Id = id;
			}
			if (string.IsNullOrEmpty(o.Name))
			{
				o.Name = o.Id;
			}
			model.Objects.Add(o);
		}
	}

	public static Pt Centre(CityObject o)
	{
		if (o.Footprint != null && o.Footprint.Outer.Length >= 3)
		{
			return o.Footprint.Centroid;
		}
		if (o.Line != null && o.Line.Length > 0)
		{
			return new Pt(o.Line.Average((Pt p) => p.X), o.Line.Average((Pt p) => p.Y));
		}
		return new Pt(0.0, 0.0);
	}

	public static void FinishReport(CityModel model, CityReport rep, CityResult res, CityOptions opt)
	{
		double cov = 0.0;
		int nCov = 0;
		foreach (CityObject o in model.Objects)
		{
			switch (o.Kind)
			{
			case CityKind.Building:
				rep.Buildings++;
				break;
			case CityKind.Shed:
				rep.Sheds++;
				break;
			case CityKind.Tower:
				rep.Towers++;
				break;
			case CityKind.Wall:
				rep.Walls++;
				break;
			case CityKind.Fence:
				rep.Fences++;
				break;
			case CityKind.Bridge:
				rep.Bridges++;
				break;
			}
			if (o.Kind == CityKind.Building || o.Kind == CityKind.Shed)
			{
				rep.Roofs[o.Roof.Type] = rep.Roofs.TryGetValue(o.Roof.Type, out int v) ? v + 1 : 1;
				if (o.Lod == 1 && opt.Lod == CityLod.Lod2)
				{
					rep.Lod1Fallbacks++;
				}
				if (o.Roof.Coverage > 0.0)
				{
					cov += o.Roof.Coverage;
					nCov++;
				}
			}
			if (o.Footprint != null)
			{
				rep.TotalFootprintArea += o.Footprint.Area;
			}
		}
		rep.MeanCoverage = nCov == 0 ? 0.0 : cov / nCov;
		foreach (CityObject o in model.Objects)
		{
			CityMesh m = RoofMesher.BuildSolid(o);
			rep.TotalVolume += Math.Max(0.0, m.Volume());
		}
		if (rep.Lod1Fallbacks > 0)
		{
			res.Messages.Add(CityMessages.BlockRoofs(rep.Lod1Fallbacks));
		}
		if (rep.PointsPerM2 < 2.0 && opt.Lod == CityLod.Lod2)
		{
			res.Messages.Add(CityMessages.LowDensity(rep.PointsPerM2));
		}
		if (rep.Objects == 0)
		{
			res.Messages.Add(CityMessages.NoBuildings());
		}
		else
		{
			res.Messages.Add(CityMessages.Built(rep.Buildings, rep.Objects - rep.Buildings, rep.Points));
		}
		rep.Hash = ModelHash(model);
	}

	/// <summary>The report of a model alone (no points known): counts, roof forms, volume, hash.</summary>
	public static CityReport ReportOf(CityModel model, CityOptions opt = null)
	{
		CityReport rep = new CityReport();
		CityResult res = new CityResult { Model = model };
		FinishReport(model, rep, res, opt ?? new CityOptions { Lod = CityLod.Lod1 });
		return rep;
	}

	/// <summary>A hash of the geometry of a model (ids, kinds, outlines, roofs to the millimetre).</summary>
	public static string ModelHash(CityModel m)
	{
		StringBuilder sb = new StringBuilder();
		foreach (CityObject o in m.Objects.OrderBy((CityObject q) => q.Id, StringComparer.Ordinal))
		{
			sb.Append(o.Id).Append('|').Append(o.Kind).Append('|').Append(o.Roof.Type).Append('|').Append(Q(o.BaseZ));
			foreach (Pt[] ring in o.Footprint.Rings())
			{
				sb.Append('[');
				foreach (Pt p in ring)
				{
					sb.Append(Q(p.X)).Append(',').Append(Q(p.Y)).Append(';');
				}
				sb.Append(']');
			}
			foreach (Plane3 p in o.Roof.Planes)
			{
				sb.Append('{').Append(Q(p.A)).Append(',').Append(Q(p.B)).Append(',').Append(Q(p.C)).Append('}');
			}
			sb.Append('\n');
		}
		return Hex(Sha(Encoding.UTF8.GetBytes(sb.ToString())), 16);
	}

	private static string Q(double v)
	{
		return Math.Round(v * 1000.0).ToString("R", CultureInfo.InvariantCulture);
	}
}
