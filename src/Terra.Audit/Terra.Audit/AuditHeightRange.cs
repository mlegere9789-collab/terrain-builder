using System.Collections.Generic;
using Terra.Core;

namespace Terra.Audit;

/// <summary>
/// The lowest and highest ground height of the tiles an audit loaded, used to scale the colour ramp editor of the wizard.
/// It lives here (not in the dialog) so that the cases a dialog cannot be asked headlessly are tested: no audit yet, an audit without tiles,
/// tiles that failed to load, and tiles with no valid node at all (their statistics are zeros, not heights).
/// </summary>
public static class AuditHeightRange
{
	/// <summary>The height range of the loaded tiles with valid nodes, or null when there is none.</summary>
	public static (double, double)? Of(AuditReport? report)
	{
		IReadOnlyList<TileInfo>? tiles = report?.Tiles;
		if (tiles == null)
		{
			return null;
		}
		bool any = false;
		double lo = 0.0;
		double hi = 0.0;
		foreach (TileInfo t in tiles)
		{
			TileStats? s = t?.Stats;
			if (t == null || t.LoadError != null || s == null || s.Valid <= 0 || !Compat.IsFinite(s.Min) || !Compat.IsFinite(s.Max))
			{
				continue;
			}
			if (!any || s.Min < lo)
			{
				lo = s.Min;
			}
			if (!any || s.Max > hi)
			{
				hi = s.Max;
			}
			any = true;
		}
		return any ? (lo, hi) : null;
	}
}
