using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Terra.Core;

namespace Terra.Audit;

public static class AreaFit
{
	public const double ViewMargin = 0.1;

	public const double MinMargin = 10.0;

	public static DataRect? Footprint(TileInfo t)
	{
		if (t.LoadError != null || t.Grid.Cols < 1 || t.Grid.Rows < 1 || !(t.Grid.Step > 0.0))
		{
			return null;
		}
		GridInfo grid = t.Grid;
		double x = grid.X0;
		double val = grid.X(grid.Cols - 1);
		double val2 = grid.Y(grid.Rows - 1);
		double y = grid.Y0;
		return new DataRect(Math.Min(x, val), Math.Min(val2, y), Math.Max(x, val), Math.Max(val2, y));
	}

	public static IReadOnlyList<DataRect> Footprints(IEnumerable<TileInfo> tiles)
	{
		return (from r in tiles.Select(Footprint)
			where r.HasValue
			select r.Value).ToList();
	}

	public static DataRect? DataBounds(IEnumerable<TileInfo> tiles)
	{
		DataRect? result = null;
		foreach (DataRect item in Footprints(tiles))
		{
			result = ((!result.HasValue) ? item : result.Value.Union(item));
		}
		return result;
	}

	public static bool IsOutsideData(Aoi? aoi, IEnumerable<TileInfo> tiles)
	{
		if (aoi == null)
		{
			return false;
		}
		IReadOnlyList<DataRect> readOnlyList = Footprints(tiles);
		if (readOnlyList.Count == 0)
		{
			return false;
		}
		if (!Compat.IsFinite(aoi.XMin) || !Compat.IsFinite(aoi.XMax) || !Compat.IsFinite(aoi.YMin) || !Compat.IsFinite(aoi.YMax))
		{
			return true;
		}
		DataRect a = new DataRect(aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax);
		return !readOnlyList.Any((DataRect f) => f.Intersects(a));
	}

	public static DataRect ViewBounds(IEnumerable<TileInfo> tiles, Aoi? aoi)
	{
		IReadOnlyCollection<TileInfo> tiles2 = (tiles as IReadOnlyCollection<TileInfo>) ?? tiles.ToList();
		DataRect? dataRect = DataBounds(tiles2);
		if (!dataRect.HasValue)
		{
			return new DataRect(0.0, 0.0, 100.0, 100.0);
		}
		DataRect dataRect2 = dataRect.Value;
		if (aoi != null && !IsOutsideData(aoi, tiles2))
		{
			dataRect2 = dataRect2.Union(new DataRect(aoi.XMin, aoi.YMin, aoi.XMax, aoi.YMax));
		}
		return dataRect2.Grow(0.1, 10.0);
	}

	public static double Snap(double v, double origin, double step)
	{
		if (!(step > 0.0))
		{
			return v;
		}
		return origin + Math.Round((v - origin) / step) * step;
	}

	public static Aoi? DefaultArea(IReadOnlyList<TileInfo> tiles, TileInfo? selected = null)
	{
		List<TileInfo> list = tiles.Where((TileInfo t) => Footprint(t).HasValue).ToList();
		if (list.Count == 0)
		{
			return null;
		}
		GridInfo grid = list[0].Grid;
		DataRect dataRect2;
		string name;
		if (selected != null)
		{
			DataRect? dataRect = Footprint(selected);
			if (dataRect.HasValue)
			{
				DataRect valueOrDefault = dataRect.GetValueOrDefault();
				dataRect2 = valueOrDefault;
				name = selected.Name;
				goto IL_00b5;
			}
		}
		if (list.Count == 1)
		{
			dataRect2 = Footprint(list[0]).Value;
			name = list[0].Name;
		}
		else
		{
			dataRect2 = DataBounds(list).Value;
			name = "Mosaic";
		}
		goto IL_00b5;
		IL_00b5:
		double step = grid.Step;
		double num = Snap(dataRect2.X0, grid.X0, step);
		double num2 = Snap(dataRect2.X1, grid.X0, step);
		double num3 = Snap(dataRect2.Y0, grid.Y0, step);
		double num4 = Snap(dataRect2.Y1, grid.Y0, step);
		if (num2 <= num || num4 <= num3)
		{
			return null;
		}
		return Aoi.Rect(num, num3, num2, num4, name);
	}

	public static string SizeSentence(Aoi? a, bool french)
	{
		if (a == null)
		{
			if (!french)
			{
				return "No area chosen";
			}
			return "Aucune zone choisie";
		}
		double num = a.XMax - a.XMin;
		double num2 = a.YMax - a.YMin;
		double num3 = ((a.Shape == AoiShape.Circle) ? (Math.PI * a.Radius * a.Radius) : (num * num2)) / 10000.0;
		string text = ((num >= 2000.0 || num2 >= 2000.0) ? (N(num / 1000.0, "0.##") + " km x " + N(num2 / 1000.0, "0.##") + " km") : (N(num, "0.#") + " m x " + N(num2, "0.#") + " m"));
		string text2 = ((num3 >= 100.0) ? (N(num3 / 100.0, "0.##") + " km²") : (N(num3, "0.##") + " ha"));
		if (french)
		{
			text = text.Replace('.', ',');
			text2 = text2.Replace('.', ',');
		}
		return text + " (" + text2 + ")";
		static string N(double v, string f)
		{
			return v.ToString(f, CultureInfo.InvariantCulture);
		}
	}
}
