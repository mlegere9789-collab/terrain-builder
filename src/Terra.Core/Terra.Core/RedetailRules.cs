using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Terra.Core;

public static class RedetailRules
{
	public const int MaxRegions = 256;

	public static readonly OptionRange FineErrorRange = new OptionRange(0.0, 5.0, "m", ZeroMeansOff: false, "finer than the e of the model");

	public static List<RedetailRegion> Ordered(IEnumerable<RedetailRegion> regions)
	{
		return (from x in (from x in regions.Select((RedetailRegion r, int i) => (r: r, i: i))
				orderby x.r.FineError descending
				select x).ThenBy<(RedetailRegion, int), string>(((RedetailRegion r, int i) x) => x.r.Name, StringComparer.Ordinal).ThenBy<(RedetailRegion, int), string>(((RedetailRegion r, int i) x) => ShapeKey(x.r), StringComparer.Ordinal).ThenBy<(RedetailRegion, int), int>(((RedetailRegion r, int i) x) => x.i)
			select x.r).ToList();
	}

	private static string ShapeKey(RedetailRegion r)
	{
		Aoi region = r.Region;
		if (region == null)
		{
			return "";
		}
		return region.Shape switch
		{
			AoiShape.Circle => $"c{D(region.CenterX)},{D(region.CenterY)},{D(region.Radius)}", 
			AoiShape.Polygon => "p" + string.Join(",", (region.PolygonXY ?? Array.Empty<double>()).Select(D)), 
			_ => $"r{D(region.XMin)},{D(region.YMin)},{D(region.XMax)},{D(region.YMax)}", 
		};
		static string D(double v)
		{
			return v.ToString("R", CultureInfo.InvariantCulture);
		}
	}

	public static Msg? Find(Job job)
	{
		List<RedetailRegion> list = job.Tin?.Redetails;
		if (list == null)
		{
			return null;
		}
		if (list.Count > 256)
		{
			return JobValidator.E192("Tin.Redetails", list.Count.ToString(CultureInfo.InvariantCulture), $"at most {256} regions");
		}
		HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		for (int i = 0; i < list.Count; i++)
		{
			RedetailRegion redetailRegion = list[i];
			string text = $"Tin.Redetails[{i}]";
			if (redetailRegion == null)
			{
				return JobValidator.E192(text, "null", "a region with a name, a shape and a FineError");
			}
			if (string.IsNullOrWhiteSpace(redetailRegion.Name))
			{
				return JobValidator.E192(text + ".Name", "\"\"", "a name that is not empty");
			}
			if (!hashSet.Add(redetailRegion.Name.Trim()))
			{
				return JobValidator.E192(text + ".Name", redetailRegion.Name, "a name that no other region uses");
			}
			string value = redetailRegion.FineError.ToString("R", CultureInfo.InvariantCulture);
			if (!Compat.IsFinite(redetailRegion.FineError))
			{
				return JobValidator.E192(text + ".FineError", value, "a finite number");
			}
			if (!FineErrorRange.Allows(redetailRegion.FineError))
			{
				return JobValidator.E192(text + ".FineError", value, FineErrorRange.Describe());
			}
			if (redetailRegion.Region == null)
			{
				return JobValidator.E192(text + ".Region", "none", "a rectangle, a circle or a polygon");
			}
			Aoi region = redetailRegion.Region;
			if (!Enum.IsDefined(typeof(AoiShape), region.Shape))
			{
				return JobValidator.E192(text + ".Region.Shape", region.Shape.ToString(), "one of " + string.Join(", ", Enum.GetNames(typeof(AoiShape))));
			}
			string text2 = ShapeProblem(region);
			if (text2 != null)
			{
				return JobValidator.E192(text + ".Region", redetailRegion.Name, text2);
			}
		}
		return null;
	}

	private static string? ShapeProblem(Aoi a)
	{
		switch (a.Shape)
		{
		case AoiShape.Rectangle:
			if (!Compat.IsFinite(a.XMin) || !Compat.IsFinite(a.XMax) || !Compat.IsFinite(a.YMin) || !Compat.IsFinite(a.YMax) || !(a.XMax > a.XMin) || !(a.YMax > a.YMin))
			{
				return "a rectangle with finite corners and xmax > xmin, ymax > ymin";
			}
			return null;
		case AoiShape.Circle:
			if (!Compat.IsFinite(a.CenterX) || !Compat.IsFinite(a.CenterY) || !Compat.IsFinite(a.Radius) || !(a.Radius > 0.0))
			{
				return "a circle with a finite centre and a positive radius";
			}
			return null;
		default:
			if (a.PolygonXY == null || a.PolygonXY.Length < 6 || a.PolygonXY.Length % 2 != 0 || !a.PolygonXY.All(Compat.IsFinite))
			{
				return "a polygon with at least three finite points";
			}
			return null;
		}
	}
}
