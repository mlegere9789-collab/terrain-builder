using System;
using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Audit;

/// <summary>Two data tiles that face each other across a strip of missing nodes narrower than a tile (fix round Q: audit A-08 named only the tiles missing from the name grid, A-10 only the tiles that touch).</summary>
public sealed record TileGap(string A, string B, bool Horizontal, int Nodes, double Metres, int SharedNodes);

public static class TileGaps
{
	/// <summary>
	/// The gaps between the data tiles: tiles of the same node step that overlap in the other axis and leave one or more node columns (or rows) between their facing edges,
	/// fewer than the nodes of the smaller tile (a gap as wide as a tile is a missing tile and is named by its name). A tile of the strip between them hides the gap.
	/// One node of gap is the case of two tiles cut one node apart: their seam has no pair of neighbouring nodes.
	/// </summary>
	public static List<TileGap> Find(IReadOnlyList<TileInfo> ok)
	{
		List<TileGap> gaps = new List<TileGap>();
		for (int i = 0; i < ok.Count; i++)
		{
			for (int j = i + 1; j < ok.Count; j++)
			{
				GridInfo a = ok[i].Grid;
				GridInfo b = ok[j].Grid;
				double step = a.Step;
				if (!(step > 0.0) || Math.Abs(a.Step - b.Step) > 1E-9 * step)
				{
					continue;
				}
				AddIfGap(gaps, ok, i, j, step, horizontal: true);
				AddIfGap(gaps, ok, i, j, step, horizontal: false);
			}
		}
		return gaps.OrderBy((TileGap g) => g.A, StringComparer.Ordinal).ThenBy((TileGap g) => g.B, StringComparer.Ordinal).ToList();
	}

	private static double XMax(GridInfo g) => g.X(g.Cols - 1);

	private static double YMin(GridInfo g) => g.Y(g.Rows - 1);

	private static void AddIfGap(List<TileGap> gaps, IReadOnlyList<TileInfo> ok, int i, int j, double step, bool horizontal)
	{
		GridInfo a = ok[i].Grid;
		GridInfo b = ok[j].Grid;
		bool aFirst;
		double distance;
		double shared;
		int smaller;
		if (horizontal)
		{
			aFirst = a.X0 <= b.X0;
			GridInfo first = aFirst ? a : b;
			GridInfo second = aFirst ? b : a;
			distance = second.X0 - XMax(first);
			shared = Math.Min(first.Y0, second.Y0) - Math.Max(YMin(first), YMin(second));
			smaller = Math.Min(first.Cols, second.Cols);
		}
		else
		{
			aFirst = a.Y0 >= b.Y0;
			GridInfo first = aFirst ? a : b;
			GridInfo second = aFirst ? b : a;
			distance = YMin(first) - second.Y0;
			shared = Math.Min(XMax(first), XMax(second)) - Math.Max(first.X0, second.X0);
			smaller = Math.Min(first.Rows, second.Rows);
		}
		int nodes = (int)Math.Round(distance / step) - 1;
		if (nodes < 1 || nodes >= smaller || shared < -1E-9 * step)
		{
			return;
		}
		int sharedNodes = (int)Math.Round(shared / step) + 1;
		// a third tile that reaches into the strip hides the gap
		GridInfo f = aFirst ? a : b;
		GridInfo s = aFirst ? b : a;
		double tol = 1E-9 * step;
		for (int t = 0; t < ok.Count; t++)
		{
			if (t == i || t == j)
			{
				continue;
			}
			GridInfo c = ok[t].Grid;
			bool reaches;
			if (horizontal)
			{
				double bandBottom = Math.Max(YMin(f), YMin(s));
				double bandTop = Math.Min(f.Y0, s.Y0);
				reaches = c.X0 < s.X0 - tol && XMax(c) > XMax(f) + tol && YMin(c) < bandTop - tol && c.Y0 > bandBottom + tol;
			}
			else
			{
				double bandLeft = Math.Max(f.X0, s.X0);
				double bandRight = Math.Min(XMax(f), XMax(s));
				reaches = YMin(c) < YMin(f) - tol && c.Y0 > s.Y0 + tol && c.X0 < bandRight - tol && XMax(c) > bandLeft + tol;
			}
			if (reaches)
			{
				return;
			}
		}
		TileInfo first1 = aFirst ? ok[i] : ok[j];
		TileInfo second1 = aFirst ? ok[j] : ok[i];
		gaps.Add(new TileGap(first1.Name, second1.Name, horizontal, nodes, nodes * step, sharedNodes));
	}
}
