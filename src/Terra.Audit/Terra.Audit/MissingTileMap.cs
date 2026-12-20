using System.Collections.Generic;
using System.Linq;
using Terra.Core;

namespace Terra.Audit;

public static class MissingTileMap
{
	public static List<MissingTileInfo> Compute(IReadOnlyList<TileInfo> ok, Aoi? aoi)
	{
		List<TileInfo> list = ok.Where((TileInfo t) => t.NameInfo != null).ToList();
		List<MissingTileInfo> list2 = new List<MissingTileInfo>();
		if (list.Count == 0)
		{
			return list2;
		}
		int num = list.Min((TileInfo t) => t.NameInfo.XKm);
		int num2 = list.Max((TileInfo t) => t.NameInfo.XKm);
		int num3 = list.Min((TileInfo t) => t.NameInfo.YKm);
		int num4 = list.Max((TileInfo t) => t.NameInfo.YKm);
		HashSet<(int, int)> hashSet = list.Select((TileInfo t) => (XKm: t.NameInfo.XKm, YKm: t.NameInfo.YKm)).ToHashSet();
		double num5 = ((aoi == null) ? 0.0 : AoiOverlap.Area(aoi));
		for (int num6 = num4; num6 >= num3; num6--)
		{
			for (int i = num; i <= num2; i++)
			{
				if (!hashSet.Contains((i, num6)))
				{
					double num7 = (double)i * 1000.0;
					double num8 = (double)(num6 - 1) * 1000.0;
					double num9 = num7 + 1000.0;
					double num10 = num8 + 1000.0;
					double num11 = ((aoi == null) ? 0.0 : AoiOverlap.Area(aoi, num7, num8, num9, num10));
					list2.Add(new MissingTileInfo($"{i}_{num6}", num7, num8, num9, num10, num11, (num5 > 0.0) ? (num11 / num5) : 0.0));
				}
			}
		}
		return list2;
	}

	public static string Effect(MissingTileInfo m, Aoi? aoi)
	{
		if (aoi != null)
		{
			if (!m.TouchesAoi)
			{
				return Bi.T("the area of interest does not touch it: no effect on the model", "la zone d'intérêt ne la touche pas : aucun effet sur le modèle");
			}
			return Bi.T(System.FormattableString.Invariant($"the area of interest overlaps it by {m.AoiOverlapM2:N0} m2 ({100.0 * m.AoiOverlapFraction:0.#} % of the area): that part has no data and will be clipped or left void"), System.FormattableString.Invariant($"la zone d'intérêt la recouvre sur {m.AoiOverlapM2:N0} m2 ({100.0 * m.AoiOverlapFraction:0.#} % de la zone) : cette partie n'a pas de données et sera découpée ou laissée vide"));
		}
		return Bi.T("effect on the area of interest not known (no area chosen yet)", "effet sur la zone d'intérêt inconnu (aucune zone choisie)");
	}
}
