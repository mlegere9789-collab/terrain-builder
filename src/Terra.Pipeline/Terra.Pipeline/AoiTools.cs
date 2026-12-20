using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Terra.Core;
using Terra.IO;
using Terra.Mosaic;

namespace Terra.Pipeline;

public static class AoiTools
{
	public static Aoi WholeMosaic(GridInfo g, string name = "Whole mosaic")
	{
		return Aoi.Rect(g.X0, g.Y(g.Rows - 1), g.X(g.Cols - 1), g.Y0, name);
	}

	public static IReadOnlyList<(string Name, GridWindow Rect)> Tiles(IElevationSource s)
	{
		if (!(s is MosaicSource mosaicSource))
		{
			return new List<(string, GridWindow)> { ("source", s.Info.Full) };
		}
		return mosaicSource.Tiles.Select((TilePlacement t) => (Name: t.Name, new GridWindow(t.Col0, t.Row0, t.Source.Info.Cols, t.Source.Info.Rows))).ToList();
	}

	private static bool Matches(string tileName, string wanted)
	{
		string text = tileName.ToLowerInvariant();
		string text2 = wanted.Trim().ToLowerInvariant();
		if (text == text2 || Path.GetFileNameWithoutExtension(text) == text2)
		{
			return true;
		}
		if (text2.Length > 0)
		{
			if (!text.Contains("_" + text2 + "_"))
			{
				return text.EndsWith("_" + text2);
			}
			return true;
		}
		return false;
	}

	public static List<Aoi> FromTiles(IElevationSource source, IEnumerable<string> names, string? baseName = null)
	{
		GridInfo info = source.Info;
		IReadOnlyList<(string, GridWindow)> readOnlyList = Tiles(source);
		List<GridWindow> list = new List<GridWindow>();
		foreach (string i in names)
		{
			List<(string, GridWindow)> list2 = readOnlyList.Where<(string, GridWindow)>(((string Name, GridWindow Rect) t) => Matches(t.Name, i)).ToList();
			if (list2.Count == 0)
			{
				throw new TerraException(Messages.E130($"no tile matches '{i}' (tiles: {string.Join(", ", readOnlyList.Select<(string, GridWindow), string>(((string Name, GridWindow Rect) t) => t.Name))})"));
			}
			list.AddRange(list2.Select<(string, GridWindow), GridWindow>(((string Name, GridWindow Rect) h) => h.Rect));
		}
		list = list.Distinct().ToList();
		if (list.Count == 0)
		{
			throw new TerraException(Messages.E130("no tile selected"));
		}
		List<List<GridWindow>> list3 = Components(list);
		List<Aoi> list4 = new List<Aoi>();
		int num = 0;
		foreach (List<GridWindow> piece in list3)
		{
			num++;
			string text = baseName ?? ((list3.Count == 1 && piece.Count == 1 && readOnlyList.Count > 1) ? readOnlyList.First<(string, GridWindow)>(((string Name, GridWindow Rect) t) => t.Rect == piece[0]).Item1 : "Tiles");
			if (list3.Count > 1)
			{
				text += $"_{num}";
			}
			list4.Add(UnionAoi(info, piece, text));
		}
		return list4;
	}

	private static List<List<GridWindow>> Components(List<GridWindow> rects)
	{
		int[] parent = Enumerable.Range(0, rects.Count).ToArray();
		for (int j = 0; j < rects.Count; j++)
		{
			for (int k = j + 1; k < rects.Count; k++)
			{
				GridWindow gridWindow = rects[j];
				GridWindow gridWindow2 = rects[k];
				bool num = Math.Min(gridWindow.Col1, gridWindow2.Col1) - Math.Max(gridWindow.Col0, gridWindow2.Col0) > 0;
				bool flag = Math.Min(gridWindow.Row1, gridWindow2.Row1) - Math.Max(gridWindow.Row0, gridWindow2.Row0) > 0;
				bool flag2 = Math.Min(gridWindow.Col1, gridWindow2.Col1) - Math.Max(gridWindow.Col0, gridWindow2.Col0) >= 0;
				bool flag3 = Math.Min(gridWindow.Row1, gridWindow2.Row1) - Math.Max(gridWindow.Row0, gridWindow2.Row0) >= 0;
				if ((num && flag3) || (flag && flag2))
				{
					parent[Find(j)] = Find(k);
				}
			}
		}
		return (from t in rects.Select((GridWindow r, int i) => (r: r, root: Find(i)))
			group t by t.root into gp
			orderby gp.Min(((GridWindow r, int root) t) => t.r.Row0), gp.Min(((GridWindow r, int root) t) => t.r.Col0)
			select gp.Select(((GridWindow r, int root) t) => t.r).ToList()).ToList();
		int Find(int x)
		{
			while (parent[x] != x)
			{
				x = (parent[x] = parent[parent[x]]);
			}
			return x;
		}
	}

	private static Aoi UnionAoi(GridInfo g, List<GridWindow> rects, string name)
	{
		int num = rects.Min((GridWindow r) => r.Col0);
		int num2 = rects.Max((GridWindow r) => r.Col1);
		int num3 = rects.Min((GridWindow r) => r.Row0);
		int num4 = rects.Max((GridWindow r) => r.Row1);
		rects.Sum((GridWindow r) => r.Count);
		int[] xs = (from v in rects.SelectMany((GridWindow r) => new int[2] { r.Col0, r.Col1 }).Distinct()
			orderby v
			select v).ToArray();
		int[] ys = (from v in rects.SelectMany((GridWindow r) => new int[2] { r.Row0, r.Row1 }).Distinct()
			orderby v
			select v).ToArray();
		bool[,] filled = new bool[xs.Length - 1, ys.Length - 1];
		long num5 = 0L;
		for (int m = 0; m < xs.Length - 1; m++)
		{
			int n;
			for (n = 0; n < ys.Length - 1; n++)
			{
				bool flag = rects.Any((GridWindow r) => r.Col0 <= xs[m] && r.Col1 >= xs[m + 1] && r.Row0 <= ys[n] && r.Row1 >= ys[n + 1]);
				filled[m, n] = flag;
				if (flag)
				{
					num5 += (long)(xs[m + 1] - xs[m]) * (long)(ys[n + 1] - ys[n]);
				}
			}
		}
		if (num5 == (long)(num2 - num) * (long)(num4 - num3))
		{
			return Aoi.Rect(g.X(num), g.Y(num4 - 1), g.X(num2 - 1), g.Y(num3), name);
		}
		Dictionary<(int, int), List<(int, int)>> edges = new Dictionary<(int, int), List<(int, int)>>();
		for (int num6 = 0; num6 < xs.Length - 1; num6++)
		{
			for (int num7 = 0; num7 < ys.Length - 1; num7++)
			{
				if (filled[num6, num7])
				{
					if (!F(num6, num7 - 1))
					{
						E((xs[num6], ys[num7]), (xs[num6 + 1], ys[num7]));
					}
					if (!F(num6 + 1, num7))
					{
						E((xs[num6 + 1], ys[num7]), (xs[num6 + 1], ys[num7 + 1]));
					}
					if (!F(num6, num7 + 1))
					{
						E((xs[num6 + 1], ys[num7 + 1]), (xs[num6], ys[num7 + 1]));
					}
					if (!F(num6 - 1, num7))
					{
						E((xs[num6], ys[num7 + 1]), (xs[num6], ys[num7]));
					}
				}
			}
		}
		List<double[]> list = new List<double[]>();
		foreach (var item2 in (from k in edges.Keys
			orderby k.Item2, k.Item1
			select k).ToList())
		{
			List<(int, int)> value;
			while (edges.TryGetValue(item2, out value) && value.Count > 0)
			{
				List<(int, int)> list2 = new List<(int, int)>();
				(int, int) tuple = item2;
				(int, int)? tuple2 = null;
				(int, int) tuple4;
				(int, int) tuple5;
				List<(int, int)> value2;
				do
				{
					list2.Add(tuple);
					List<(int, int)> list3 = edges[tuple];
					(int, int) tuple3 = ((list3.Count == 1 || !tuple2.HasValue) ? list3[0] : PickRightmost(tuple2.Value, tuple, list3));
					list3.Remove(tuple3);
					tuple2 = tuple;
					tuple = tuple3;
					tuple4 = tuple;
					tuple5 = item2;
				}
				while ((tuple4.Item1 != tuple5.Item1 || tuple4.Item2 != tuple5.Item2) && edges.TryGetValue(tuple, out value2) && value2.Count > 0);
				List<(int, int)> list4 = new List<(int, int)>();
				for (int num8 = 0; num8 < list2.Count; num8++)
				{
					(int, int) tuple6 = list2[(num8 + list2.Count - 1) % list2.Count];
					(int, int) item = list2[num8];
					(int, int) tuple7 = list2[(num8 + 1) % list2.Count];
					if ((long)(item.Item1 - tuple6.Item1) * (long)(tuple7.Item2 - item.Item2) - (long)(item.Item2 - tuple6.Item2) * (long)(tuple7.Item1 - item.Item1) != 0L)
					{
						list4.Add(item);
					}
				}
				list.Add(list4.SelectMany(((int, int) p) => new double[2]
				{
					X(p.Item1),
					Y(p.Item2)
				}).ToArray());
			}
		}
		List<double[]> list5 = list.OrderByDescending((double[] l) => Math.Abs(AoiImport.SignedArea(l))).ToList();
		return Aoi.Polygon(AoiImport.Bridge(holes: list5.Skip(1).ToList(), outer: list5[0]), name);
		void E((int, int) a, (int, int) b)
		{
			if (!edges.TryGetValue(a, out List<(int, int)> value3))
			{
				value3 = (edges[a] = new List<(int, int)>());
			}
			value3.Add(b);
		}
		bool F(int i, int j)
		{
			if (i >= 0 && j >= 0 && i < xs.Length - 1 && j < ys.Length - 1)
			{
				return filled[i, j];
			}
			return false;
		}
		double X(int col)
		{
			return g.X0 + ((double)col - 0.5) * g.Dx;
		}
		double Y(int row)
		{
			return g.Y0 + ((double)row - 0.5) * g.Dy;
		}
	}

	private static (int, int) PickRightmost((int, int) from, (int, int) at, List<(int, int)> options)
	{
		double num = Math.Atan2(at.Item2 - from.Item2, at.Item1 - from.Item1);
		(int, int) result = options[0];
		double num2 = double.MinValue;
		foreach (var option in options)
		{
			double num3;
			for (num3 = Math.Atan2(option.Item2 - at.Item2, option.Item1 - at.Item1) - num; num3 <= -Math.PI; num3 += Math.PI * 2.0)
			{
			}
			while (num3 > Math.PI)
			{
				num3 -= Math.PI * 2.0;
			}
			if (num3 > num2)
			{
				num2 = num3;
				result = option;
			}
		}
		return result;
	}

	public static Aoi Resolve(Job job, IElevationSource source, List<Msg> messages)
	{
		AoiRequest aoiFrom = job.DataOps.AoiFrom;
		GridInfo info = source.Info;
		Aoi aoi;
		if (aoiFrom.FilePath.Length > 0)
		{
			AoiImportResult imp = AoiImport.Load(aoiFrom.FilePath, (aoiFrom.FileCrs.Length > 0) ? aoiFrom.FileCrs : null, (source.Info.Horizontal.Length > 0) ? source.Info.Horizontal : "EPSG:2154");
			messages.AddRange(imp.Messages);
			if (imp.Aois.Count == 0)
			{
				throw new TerraException(Messages.E130("the file contains no area"));
			}
			int num = ((aoiFrom.FileFeature >= 0) ? aoiFrom.FileFeature : (from i in Enumerable.Range(0, imp.Aois.Count)
				orderby (imp.Aois[i].XMax - imp.Aois[i].XMin) * (imp.Aois[i].YMax - imp.Aois[i].YMin) descending
				select i).First());
			if (num >= imp.Aois.Count)
			{
				throw new TerraException(Messages.E130($"the file has {imp.Aois.Count} area(s); feature {num} does not exist"));
			}
			aoi = imp.Aois[num];
			if (imp.Aois.Count > 1)
			{
				messages.Add(new Msg("W336", Severity.Info, $"The file holds {imp.Aois.Count} areas; area {num} ({aoi.Name}) was used.", string.Join(", ", imp.Aois.Select((Aoi a) => a.Name)), "Use the multi-area job to build several."));
			}
		}
		else if (aoiFrom.Tiles.Count > 0)
		{
			List<Aoi> list = FromTiles(source, aoiFrom.Tiles);
			aoi = list[0];
			if (list.Count > 1)
			{
				messages.Add(new Msg("W337", Severity.Info, $"The selected tiles form {list.Count} separate pieces; the first was used.", string.Join(", ", list.Select((Aoi a) => a.Name)), "Select touching tiles, or use the multi-area job."));
			}
		}
		else
		{
			aoi = WholeMosaic(info);
		}
		job.Aoi = aoi;
		return aoi;
	}
}
