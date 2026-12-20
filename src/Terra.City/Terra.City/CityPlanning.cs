using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;
using Terra.Geodesy;

namespace Terra.City;

/// <summary>What a city run is expected to need.</summary>
public sealed class CityEstimate
{
	public double Bytes;

	public double Megabytes => Bytes / 1048576.0;

	public long Points;

	public long Cells;

	public int Buildings;

	public double Seconds;

	public double Cell;

	public override string ToString()
	{
		return string.Format(CultureInfo.InvariantCulture, "{0:F0} MB, {1} points, {2} cells, about {3} buildings, about {4:F0} s", Megabytes, Points, Cells, Buildings, Seconds);
	}
}

/// <summary>
/// M1.6 memory model of a city run (the same shape as the terrain estimator): a fixed part, a part per point, a part per grid cell
/// and a part per building. The constants were fitted on the test matrix; <c>CityGuardTests</c> checks that the estimate
/// stays above the measured peak.
/// </summary>
public static class CityGuard
{
	/// <summary>Runtime, catalogs, tables: independent of the data.</summary>
	public static double FixedBytes = 48000000.0;

	/// <summary>Cloud arrays (29 bytes), the point grid order (4), classification features and working lists.</summary>
	public static double BytesPerPoint = 190.0;

	/// <summary>Extra bytes per point when the points have to be classified here (neighbourhood features, labels, ground rasters).</summary>
	public static double SelfClassifyBytesPerPoint = 300.0;

	/// <summary>Ground, height, count, label, mask and temporary grids of the working cell.</summary>
	public static double BytesPerCell = 250.0;

	/// <summary>Footprint rings, roof planes, meshes and the exporters' buffers.</summary>
	public static double BytesPerBuilding = 160000.0;

	/// <summary>Seconds per million points (classification, clustering).</summary>
	public static double SecondsPerMillionPoints = 2.2;

	/// <summary>Seconds per building (roof fit).</summary>
	public static double SecondsPerBuilding = 0.012;

	/// <summary>Share of the area that is roof, used to guess the number of buildings when it is not known.</summary>
	public const double TypicalBuiltShare = 0.12;

	/// <summary>Mean building footprint (square metres), used to guess the number of buildings.</summary>
	public const double TypicalFootprint = 110.0;

	public static CityEstimate Estimate(long points, double areaM2, double cell, int buildings = -1, bool selfClassify = false)
	{
		cell = Math.Max(0.05, cell);
		long cells = (long)Math.Ceiling(areaM2 / (cell * cell));
		int b = buildings >= 0 ? buildings : (int)Math.Max(0.0, Math.Round(areaM2 * TypicalBuiltShare / TypicalFootprint));
		double bytes = FixedBytes + (BytesPerPoint + (selfClassify ? SelfClassifyBytesPerPoint : 0.0)) * points + BytesPerCell * cells + BytesPerBuilding * b;
		return new CityEstimate
		{
			Bytes = bytes,
			Points = points,
			Cells = cells,
			Buildings = b,
			Cell = cell,
			Seconds = SecondsPerMillionPoints * points / 1000000.0 + SecondsPerBuilding * b
		};
	}

	/// <summary>The estimate for a cloud already in memory.</summary>
	public static CityEstimate Estimate(CityCloud c, double cell, int buildings = -1, bool? selfClassify = null)
	{
		c.Bounds(out double x0, out double y0, out double _, out double x1, out double y1, out double _);
		return Estimate(c.Count, Math.Max(1.0, (x1 - x0) * (y1 - y0)), cell, buildings, selfClassify ?? !c.HasClassification());
	}

	/// <summary>The message for an estimate against a budget: null when it fits, a block when even a tile of the minimum size does not.</summary>
	public static Msg Check(CityEstimate e, double budgetMb)
	{
		return e.Megabytes <= budgetMb ? null : CityMessages.TooBig(e.Megabytes, budgetMb);
	}

	/// <summary>
	/// The largest square tile edge (metres) whose run fits in the budget, with a margin of <paramref name="margin"/> metres around it.
	/// Returns 0 when the whole area fits, and the minimum tile (100 m) when nothing larger does.
	/// </summary>
	public static double TileSize(double areaM2, long points, double cell, double budgetMb, double margin, bool selfClassify = false)
	{
		if (Estimate(points, areaM2, cell, -1, selfClassify).Megabytes <= budgetMb)
		{
			return 0.0;
		}
		double density = points / Math.Max(1.0, areaM2);
		double lo = 100.0;
		double hi = Math.Sqrt(areaM2);
		double best = lo;
		for (int i = 0; i < 40; i++)
		{
			double mid = (lo + hi) / 2.0;
			double side = mid + 2.0 * margin;
			double a = side * side;
			CityEstimate e = Estimate((long)(density * a), a, cell, -1, selfClassify);
			if (e.Megabytes <= budgetMb * 0.85)
			{
				best = mid;
				lo = mid;
			}
			else
			{
				hi = mid;
			}
		}
		return Math.Floor(best / 10.0) * 10.0;
	}
}

/// <summary>What is known about a dataset before it is built.</summary>
public sealed class CityFacts
{
	public long Points;

	public double AreaM2;

	public string Crs = "";

	public bool Geographic;

	public double HorizontalToMetre = 1.0;

	public double VerticalToMetre = 1.0;

	/// <summary>Share of ground, building, vegetation in the file's classes.</summary>
	public ClassSummary Classes = new ClassSummary();

	public bool HasBridgeClass;

	public double CentreLon;

	public double CentreLat;
}

public sealed class AdviceItem
{
	public string Code { get; set; } = "";

	public Severity Severity { get; set; }

	/// <summary>The Loc key of the advice sentence.</summary>
	public string Key { get; set; } = "";

	public object[] Args { get; set; } = new object[0];

	public override string ToString()
	{
		return Localization.F(Key, Args);
	}
}

public sealed class CityAdvice
{
	public List<AdviceItem> Items { get; } = new List<AdviceItem>();

	public CityLod Lod { get; set; } = CityLod.Lod2;

	public double Cell { get; set; }

	/// <summary>0 when the whole area runs at once, otherwise the tile edge in metres.</summary>
	public double TileSize { get; set; }

	public bool CanRun { get; set; } = true;

	public CityEstimate Estimate { get; set; }

	public double PointsPerM2 { get; set; }

	public string ClassPlan { get; set; } = "";
}

/// <summary>M1.6 advisor: looks at the dataset and says, in plain words, what will happen and what to change.</summary>
public static class CityAdvisor
{
	public static CityAdvice Advise(CityFacts f, CityOptions opt)
	{
		CityAdvice a = new CityAdvice();
		double area = Math.Max(1.0, f.AreaM2);
		a.PointsPerM2 = f.Points / area;
		if (string.IsNullOrWhiteSpace(f.Crs))
		{
			a.CanRun = false;
			a.Items.Add(new AdviceItem { Code = "E201", Severity = Severity.Block, Key = "city.advice.nocrs" });
		}
		else if (f.Geographic)
		{
			a.CanRun = false;
			string sug = CityPreflight.SuggestMetricCrs(f.CentreLon, f.CentreLat);
			a.Items.Add(new AdviceItem { Code = "E902", Severity = Severity.Block, Key = "city.advice.geographic", Args = new object[2] { f.Crs, sug } });
		}
		if (Math.Abs(f.HorizontalToMetre - 1.0) > 1E-9)
		{
			a.Items.Add(new AdviceItem { Code = "W904", Severity = Severity.Warn, Key = "city.advice.units", Args = new object[2] { CityPreflight.UnitName(f.HorizontalToMetre), f.HorizontalToMetre.ToString("0.########", CultureInfo.InvariantCulture) } });
		}
		if (Math.Abs(f.VerticalToMetre - f.HorizontalToMetre) > 1E-9)
		{
			a.Items.Add(new AdviceItem { Code = "W905", Severity = Severity.Warn, Key = "city.advice.vunits", Args = new object[2] { CityPreflight.UnitName(f.VerticalToMetre), CityPreflight.UnitName(f.HorizontalToMetre) } });
		}
		// level of detail from the density
		a.Lod = opt.Lod;
		if (a.PointsPerM2 < 2.0)
		{
			a.Lod = CityLod.Lod1;
			a.Items.Add(new AdviceItem { Code = "W902", Severity = Severity.Warn, Key = "city.advice.lowdensity", Args = new object[1] { a.PointsPerM2.ToString("F1", CultureInfo.InvariantCulture) } });
		}
		else if (a.PointsPerM2 < 4.0 && opt.Lod == CityLod.Lod2)
		{
			a.Items.Add(new AdviceItem { Code = "W902", Severity = Severity.Info, Key = "city.advice.middensity", Args = new object[1] { a.PointsPerM2.ToString("F1", CultureInfo.InvariantCulture) } });
		}
		// classes
		if (opt.ClassMode == CityClassMode.SelfClassify || opt.ClassMode == CityClassMode.Auto && !f.Classes.HasGround && !f.Classes.Informative)
		{
			a.ClassPlan = "self";
			a.Items.Add(new AdviceItem { Code = "W900", Severity = Severity.Warn, Key = "city.advice.selfclass" });
		}
		else if (opt.ClassMode == CityClassMode.Auto && f.Classes.HasGround && !f.Classes.Informative)
		{
			a.ClassPlan = "file-ground+self";
			a.Items.Add(new AdviceItem { Code = "W901", Severity = Severity.Warn, Key = "city.advice.groundonly" });
		}
		else
		{
			a.ClassPlan = "file";
			a.Items.Add(new AdviceItem { Code = "I000", Severity = Severity.Info, Key = "city.advice.fileclass" });
		}
		if (opt.DetectBridges && !f.HasBridgeClass)
		{
			a.Items.Add(new AdviceItem { Code = "W911", Severity = Severity.Info, Key = "city.advice.nobridgeclass" });
		}
		// the working cell, then the memory
		a.Cell = opt.CellSize > 0.0 ? opt.CellSize : Math.Round(Math.Max(0.25, Math.Min(2.0, 2.5 / Math.Sqrt(Math.Max(1E-6, a.PointsPerM2)))) * 20.0) / 20.0;
		bool self = a.ClassPlan != "file";
		a.Estimate = CityGuard.Estimate(f.Points, area, a.Cell, -1, self);
		if (a.Estimate.Megabytes > opt.MemoryBudgetMb)
		{
			double margin = 60.0;
			double tile = opt.TileSize > 0.0 ? opt.TileSize : CityGuard.TileSize(area, f.Points, a.Cell, opt.MemoryBudgetMb, margin, self);
			a.TileSize = tile;
			CityEstimate te = CityGuard.Estimate((long)(a.PointsPerM2 * (tile + 2 * margin) * (tile + 2 * margin)), (tile + 2 * margin) * (tile + 2 * margin), a.Cell, -1, self);
			if (te.Megabytes > opt.MemoryBudgetMb)
			{
				a.CanRun = false;
				a.Items.Add(new AdviceItem { Code = "E903", Severity = Severity.Block, Key = "city.advice.toobig", Args = new object[2] { ((long)Math.Ceiling(te.Megabytes)).ToString("N0", CultureInfo.InvariantCulture), ((long)Math.Ceiling(opt.MemoryBudgetMb)).ToString("N0", CultureInfo.InvariantCulture) } });
			}
			else
			{
				int tiles = (int)(Math.Ceiling(Math.Sqrt(area) / tile) * Math.Ceiling(Math.Sqrt(area) / tile));
				a.Items.Add(new AdviceItem { Code = "W906", Severity = Severity.Warn, Key = "city.advice.tiles", Args = new object[2] { tiles.ToString(CultureInfo.InvariantCulture), tile.ToString("F0", CultureInfo.InvariantCulture) } });
			}
		}
		a.Items.Add(new AdviceItem { Code = "I000", Severity = Severity.Info, Key = "city.advice.estimate", Args = new object[2] { ((long)Math.Ceiling(a.Estimate.Megabytes)).ToString("N0", CultureInfo.InvariantCulture), ((long)Math.Ceiling(a.Estimate.Seconds)).ToString("N0", CultureInfo.InvariantCulture) } });
		return a;
	}
}

/// <summary>The outcome of the unit and CRS check of a point source.</summary>
public sealed class PreflightResult
{
	public bool Ok { get; set; }

	public double HorizontalToMetre { get; set; } = 1.0;

	public double VerticalToMetre { get; set; } = 1.0;

	public bool Geographic { get; set; }

	public string SuggestedCrs { get; set; } = "";

	public List<Msg> Messages { get; } = new List<Msg>();
}

/// <summary>M1.6 preflight: finds the units of a point source (feet, US survey feet, metres) so that everything is done in metres.</summary>
public static class CityPreflight
{
	public static string UnitName(double toMetre)
	{
		if (Math.Abs(toMetre - 1.0) < 1E-9)
		{
			return "metres";
		}
		if (Math.Abs(toMetre - 0.3048) < 1E-9)
		{
			return "international feet";
		}
		if (Math.Abs(toMetre - 0.30480060960121924) < 1E-9)
		{
			return "US survey feet";
		}
		return "units of " + toMetre.ToString("0.########", CultureInfo.InvariantCulture) + " m";
	}

	/// <summary>The UTM zone (WGS 84) that holds a position, with the Norway and Svalbard exceptions: "EPSG:326zz" or "EPSG:327zz".</summary>
	public static string SuggestMetricCrs(double lon, double lat)
	{
		if (!Compat.IsFinite(lon) || !Compat.IsFinite(lat))
		{
			return "EPSG:3857";
		}
		lon = ((lon + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;
		int zone = (int)Math.Floor((lon + 180.0) / 6.0) + 1;
		if (lat >= 56.0 && lat < 64.0 && lon >= 3.0 && lon < 12.0)
		{
			zone = 32;
		}
		if (lat >= 72.0 && lat < 84.0)
		{
			if (lon >= 0.0 && lon < 9.0)
			{
				zone = 31;
			}
			else if (lon >= 9.0 && lon < 21.0)
			{
				zone = 33;
			}
			else if (lon >= 21.0 && lon < 33.0)
			{
				zone = 35;
			}
			else if (lon >= 33.0 && lon < 42.0)
			{
				zone = 37;
			}
		}
		zone = Math.Max(1, Math.Min(60, zone));
		if (lat >= 84.0 || lat <= -80.0)
		{
			return lat > 0.0 ? "EPSG:32661" : "EPSG:32761";
		}
		return (lat >= 0.0 ? "EPSG:326" : "EPSG:327") + zone.ToString("D2", CultureInfo.InvariantCulture);
	}

	/// <summary>Reads the units of a CRS and decides whether a city can be built in it.</summary>
	public static PreflightResult Check(string crs, string verticalCrs, double minX, double minY, double maxX, double maxY)
	{
		PreflightResult r = new PreflightResult();
		if (string.IsNullOrWhiteSpace(crs))
		{
			r.Messages.Add(Messages.E201("city"));
			return r;
		}
		ICrs resolved = ModelCrs.TryResolve(crs);
		if (resolved == null)
		{
			r.Messages.Add(Messages.E201(crs));
			return r;
		}
		ProjectedCrs projected = resolved as ProjectedCrs;
		VerticalCrs vertical = null;
		if (resolved is CompoundCrs compound)
		{
			projected = compound.Horizontal as ProjectedCrs;
			vertical = compound.Vertical;
		}
		if (resolved is GeographicCrs || projected == null && !(resolved is ProjectedCrs))
		{
			r.Geographic = true;
			double lon = (minX + maxX) / 2.0;
			double lat = (minY + maxY) / 2.0;
			r.SuggestedCrs = SuggestMetricCrs(lon, lat);
			r.Messages.Add(CityMessages.GeographicCrs(crs, r.SuggestedCrs));
			return r;
		}
		r.HorizontalToMetre = projected.UnitToMetre;
		r.VerticalToMetre = projected.UnitToMetre;
		if (vertical != null)
		{
			r.VerticalToMetre = vertical.UnitToMetre;
		}
		else if (!string.IsNullOrWhiteSpace(verticalCrs))
		{
			ICrs v = ModelCrs.TryResolve(verticalCrs);
			if (v is VerticalCrs vc)
			{
				r.VerticalToMetre = vc.UnitToMetre;
			}
		}
		if (Math.Abs(r.HorizontalToMetre - 1.0) > 1E-9)
		{
			r.Messages.Add(CityMessages.UnitsConverted(UnitName(r.HorizontalToMetre), r.HorizontalToMetre));
		}
		if (Math.Abs(r.VerticalToMetre - r.HorizontalToMetre) > 1E-9)
		{
			r.Messages.Add(CityMessages.VerticalUnits(UnitName(r.VerticalToMetre), UnitName(r.HorizontalToMetre)));
		}
		r.Ok = true;
		return r;
	}

	/// <summary>Builds the working cloud of a point set: units converted to metres, the CRS recorded. Throws for a blocking preflight.</summary>
	public static CityCloud ToCloud(PointSet ps, string crs, string verticalCrs, List<Msg> messages)
	{
		double x0 = double.MaxValue;
		double y0 = double.MaxValue;
		double x1 = double.MinValue;
		double y1 = double.MinValue;
		for (int i = 0; i < ps.Count; i++)
		{
			x0 = Math.Min(x0, ps.X[i]);
			x1 = Math.Max(x1, ps.X[i]);
			y0 = Math.Min(y0, ps.Y[i]);
			y1 = Math.Max(y1, ps.Y[i]);
		}
		if (ps.Count == 0)
		{
			throw new TerraException(CityMessages.NoPoints());
		}
		PreflightResult p = Check(crs, verticalCrs, x0, y0, x1, y1);
		messages?.AddRange(p.Messages);
		if (!p.Ok)
		{
			throw new TerraException(p.Messages.First((Msg m) => m.Severity == Severity.Block));
		}
		CityCloud c = CityCloud.FromPointSet(ps, p.HorizontalToMetre, p.VerticalToMetre, crs);
		c.VerticalCrs = verticalCrs ?? "";
		return c;
	}
}

/// <summary>Cuts a large area into tiles with a margin, builds each, and keeps every building once (in the tile that holds its centre).</summary>
public static class CityTiler
{
	public sealed class Tile
	{
		public double X0;

		public double Y0;

		public double X1;

		public double Y1;

		public double MarginX0;

		public double MarginY0;

		public double MarginX1;

		public double MarginY1;
	}

	public static List<Tile> Plan(double x0, double y0, double x1, double y1, double size, double margin)
	{
		List<Tile> tiles = new List<Tile>();
		int nx = Math.Max(1, (int)Math.Ceiling((x1 - x0) / size));
		int ny = Math.Max(1, (int)Math.Ceiling((y1 - y0) / size));
		for (int j = 0; j < ny; j++)
		{
			for (int i = 0; i < nx; i++)
			{
				double tx0 = x0 + i * size;
				double ty0 = y0 + j * size;
				double tx1 = i == nx - 1 ? x1 + 1E-9 : tx0 + size;
				double ty1 = j == ny - 1 ? y1 + 1E-9 : ty0 + size;
				tiles.Add(new Tile
				{
					X0 = tx0,
					Y0 = ty0,
					X1 = tx1,
					Y1 = ty1,
					MarginX0 = tx0 - margin,
					MarginY0 = ty0 - margin,
					MarginX1 = tx1 + margin,
					MarginY1 = ty1 + margin
				});
			}
		}
		return tiles;
	}

	/// <summary>
	/// True when the object reaches an edge of the tile's cropped data (so it may be truncated there) AND touches the tile proper:
	/// objects only in the margin ring are the neighbour's business, and edges that lie outside the whole cloud cut nothing.
	/// </summary>
	internal static bool IsCutByCrop(CityObject o, Tile t, double margin, double cx0, double cy0, double cx1, double cy1)
	{
		const double eps = 1.5;
		double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
		foreach (Pt p in o.Footprint.Outer.Concat(o.Line ?? new Pt[0]))
		{
			minX = Math.Min(minX, p.X);
			minY = Math.Min(minY, p.Y);
			maxX = Math.Max(maxX, p.X);
			maxY = Math.Max(maxY, p.Y);
		}
		if (minX > maxX)
		{
			return false;
		}
		bool touchesCore = maxX >= t.X0 && minX <= t.X1 && maxY >= t.Y0 && minY <= t.Y1;
		if (!touchesCore)
		{
			return false;
		}
		double ex0 = t.X0 - margin, ey0 = t.Y0 - margin, ex1 = t.X1 + margin, ey1 = t.Y1 + margin;
		return (minX <= ex0 + eps && ex0 > cx0 + eps) || (maxX >= ex1 - eps && ex1 < cx1 - eps) || (minY <= ey0 + eps && ey0 > cy0 + eps) || (maxY >= ey1 - eps && ey1 < cy1 - eps);
	}

	/// <summary>
	/// Builds a city tile by tile. <paramref name="load"/> returns the points inside a rectangle (local metres of <paramref name="cloud"/>);
	/// only one tile's points are in working memory at a time.
	/// </summary>
	public static CityResult Build(CityCloud cloud, CityOptions opt, double size, double margin, CityRequest template, double maxMargin = 0.0)
	{
		cloud.Bounds(out double x0, out double y0, out double _, out double x1, out double y1, out double _);
		// the margin is a MINIMUM: a building longer than the margin would be cut at the edge of a tile's data and its truncated copy
		// would have a displaced centre (kept twice or not at all), so a tile whose data cut a building is rebuilt with a larger margin,
		// up to maxMargin (default: four times the margin, or the tile size when that is larger)
		double minMargin = margin;
		maxMargin = Math.Max(minMargin, maxMargin > 0.0 ? maxMargin : Math.Max(4.0 * minMargin, size));
		List<Tile> tiles = Plan(x0, y0, x1, y1, size, minMargin);
		CityResult total = new CityResult();
		CityModel model = null;
		ClassifyReport firstClasses = null;
		long points = 0L;
		int done = 0;
		double raisedTo = 0.0;
		int stillCut = 0;
		foreach (Tile t in tiles)
		{
			template.Progress?.Invoke(new CityProgress("city.step.tile", done++, tiles.Count));
			if (template.Cancelled != null && template.Cancelled())
			{
				throw new OperationCanceledException();
			}
			double m = minMargin;
			CityCloud part;
			CityResult r;
			List<CityObject> found;
			while (true)
			{
				part = cloud.Crop(t.X0 - m, t.Y0 - m, t.X1 + m, t.Y1 + m);
				if (part.Count < 50)
				{
					r = null;
					found = null;
					break;
				}
				CityRequest req = new CityRequest
				{
					Cloud = part,
					Options = opt,
					Name = template.Name,
					Credit = template.Credit,
					Licence = template.Licence,
					Cancelled = template.Cancelled
				};
				r = CityBuilder.Build(req);
				found = r.Model.Objects.ToList();
				int cut = found.Count((CityObject o) => IsCutByCrop(o, t, m, x0, y0, x1, y1));
				if (cut == 0)
				{
					break;
				}
				if (m >= maxMargin)
				{
					stillCut += cut;
					break;
				}
				m = Math.Min(maxMargin, m * 2.0);
				raisedTo = Math.Max(raisedTo, m);
			}
			if (r == null)
			{
				continue;
			}
			if (model == null)
			{
				model = r.Model;
				model.Objects.Clear();
				firstClasses = r.Classes;
			}
			foreach (CityObject o in found)
			{
				Pt c = CityBuilder.Centre(o);
				bool inside = c.X >= t.X0 && c.X < t.X1 && c.Y >= t.Y0 && c.Y < t.Y1;
				if (inside)
				{
					o.Id = "";
					o.Name = "";
					model.Objects.Add(o);
				}
			}
			points += part.Count;
			total.Processed += r.Processed;
			foreach (Msg msg in r.Messages)
			{
				if (!total.Messages.Any((Msg q) => q.Code == msg.Code))
				{
					total.Messages.Add(msg);
				}
			}
		}
		if (model == null)
		{
			throw new TerraException(CityMessages.NoPoints());
		}
		if (raisedTo > 0.0)
		{
			total.Messages.Add(CityMessages.TileMarginRaised(raisedTo));
		}
		if (stillCut > 0)
		{
			total.Messages.Add(CityMessages.TileMarginTooSmall(stillCut, maxMargin));
		}
		CityBuilder.AssignIds(model);
		total.Model = model;
		total.Classes = firstClasses;
		total.Messages.Add(CityMessages.Tiled(tiles.Count, size));
		total.Report = new CityReport
		{
			Points = cloud.Count,
			CellSize = CityClassifier.AutoCell(cloud, opt.CellSize),
			ClassMode = firstClasses?.Mode ?? ""
		};
		CityBuilder.FinishReport(model, total.Report, total, opt);
		return total;
	}
}
